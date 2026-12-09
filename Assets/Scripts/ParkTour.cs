using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using Process = System.Diagnostics.Process;
using ProcessStartInfo = System.Diagnostics.ProcessStartInfo;

// An offline run of the same first-person avatar. Each movie frame uses the measured walk
// after an initial physics traversal, so encoder speed does not affect movement or timing.
public sealed class ParkTour : MonoBehaviour
{
    [Serializable] private class Route
    {
        public Vector3 spawn;
        public float yaw;
        public Waypoint[] stops;
    }

    [Serializable] private class Waypoint
    {
        public string label;
        public float x, z, speed, hold;
        public bool lookMoving, hasLook;
        public Vector3 look;
    }

    [Serializable] private class Frame
    {
        public float time;
        public Vector3 feet, eye;
        public float yaw, pitch, floorHeight, eyeHeight;
        public string floor;
    }

    [Serializable] private class Visit
    {
        public string label;
        public float arrival, settled, end;
        public Vector3 observer, subject;
        public bool hasLook;
    }

    [Serializable] private class Audit
    {
        public string result, problem;
        public int frames, fps = Fps;
        public float duration, distance, minEyeHeight = 2, maxEyeHeight;
        public List<Visit> stops = new List<Visit>();
        public List<Frame> samples = new List<Frame>();
    }

    private const int Fps = 30;
    private const int Width = 1920;
    private const int Height = 1080;
    private const float Dt = 1f / Fps;
    private ParkWalker walker;
    private Camera view;
    private readonly List<Frame> frames = new List<Frame>();
    private readonly Audit audit = new Audit();
    private readonly HashSet<int> proofFrames = new HashSet<int>();
    private float yaw, pitch;
    private string output, auditPath, proofDir, temporaryMovie;
    private Process encoder;
    private Stream pipe;
    private readonly StringBuilder encoderTail = new StringBuilder();
    private RenderTexture surface;
    private Texture2D readback;
    private byte[] buffer;
    private int position;
    private bool preview, rendering;

    private static string[] arguments;
    private static string Arg(string key, string fallback = null)
    {
        int i = Array.IndexOf(arguments, key);
        return i >= 0 && i + 1 < arguments.Length ? arguments[i + 1] : fallback;
    }

    private static bool Flag(string key) { return Array.IndexOf(arguments, key) >= 0; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Launch()
    {
        arguments = Environment.GetCommandLineArgs();
        if (Flag("-parkTour"))
            new GameObject("Recorded park walkthrough").AddComponent<ParkTour>();
    }

    private void Awake()
    {
        walker = UnityEngine.Object.FindFirstObjectByType<ParkWalker>();
        if (walker != null) walker.guidedMode = true;
    }

    private void Start()
    {
        try
        {
            output = Path.GetFullPath(Arg("-tourOutput", Path.Combine(Application.dataPath, "../../Honey_Locust_Park_Walkthrough.mp4")));
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            auditPath = Arg("-tourAudit", Path.ChangeExtension(output, ".json"));
            proofDir = Arg("-tourProof", null);
            if (proofDir != null) Directory.CreateDirectory(proofDir);
            if (walker == null) throw new InvalidOperationException("Scene has no ParkWalker");
            view = walker.GetComponentInChildren<Camera>(true);
            if (view == null) throw new InvalidOperationException("ParkWalker has no camera");
            string path = Arg("-tourRoute");
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("Missing -tourRoute route.json");
            var route = JsonUtility.FromJson<Route>(File.ReadAllText(path, Encoding.UTF8));
            if (route == null || route.stops == null || route.stops.Length < 1) throw new InvalidDataException("Empty route");
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Application.runInBackground = true;
            Physics.SyncTransforms();
            Traverse(route);
            audit.frames = frames.Count;
            audit.duration = frames.Count * Dt;
            audit.result = "route verified";
            WriteAudit();
            if (Flag("-tourCheck"))
            {
                Application.Quit(0);
                return;
            }

            preview = Flag("-tourPreview");
            if (preview && proofDir == null) throw new ArgumentException("Preview needs -tourProof folder");
            if (!preview) StartEncoder();
            view.enabled = false;
            walker.GetComponent<CharacterController>().enabled = false;
            walker.enabled = false;
            view.aspect = (float)Width / Height;
            surface = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            surface.antiAliasing = 1;
            surface.Create();
            readback = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            buffer = new byte[Width * Height * 3];
            view.targetTexture = surface;
            rendering = true;
        }
        catch (Exception e) { Fail(e); }
    }

    private void Traverse(Route route)
    {
        walker.Teleport(route.spawn, route.yaw);
        for (int i = 0; i < 36; i++) walker.SimulateStep(Vector2.zero, Vector2.zero, false, Dt);
        yaw = route.yaw;
        pitch = 0;
        RecordPose();
        foreach (Waypoint stop in route.stops)
        {
            var goal = new Vector2(stop.x, stop.z);
            int stalled = 0;
            float previous = float.MaxValue;
            for (int tick = 0; ; tick++)
            {
                Vector3 feet = walker.transform.position;
                Vector2 gap = goal - new Vector2(feet.x, feet.z);
                float distance = gap.magnitude;
                if (distance < .055f) break;
                if (tick > Fps * 75 || stalled > Fps)
                {
                    RaycastHit obstacle;
                    Vector3 forward = new Vector3(gap.x, 0, gap.y).normalized;
                    string hit = Physics.SphereCast(feet + Vector3.up * .55f, .24f, forward, out obstacle,
                        1.0f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                        ? obstacle.collider.name : "no forward hit";
                    throw new InvalidOperationException("Path blocked before " + stop.label + " at " + feet.ToString("F3") + ", " + hit);
                }
                stalled = previous - distance < .001f ? stalled + 1 : 0;
                previous = distance;
                Vector2 travel = gap / distance;
                Vector3 gaze = stop.lookMoving && stop.hasLook ? stop.look - view.transform.position
                    : new Vector3(travel.x, -.055f, travel.y);
                Vector2 look = Turn(gaze);
                float radians = yaw * Mathf.Deg2Rad;
                Vector2 local = new Vector2(travel.x * Mathf.Cos(radians) - travel.y * Mathf.Sin(radians),
                    travel.x * Mathf.Sin(radians) + travel.y * Mathf.Cos(radians));
                float speed = Mathf.Min(Mathf.Clamp(stop.speed, .6f, 1.95f), distance / Dt);
                walker.SimulateStep(local * (speed / 2f), look, false, Dt);
                Vector3 actual = walker.transform.position - feet;
                audit.distance += new Vector2(actual.x, actual.z).magnitude;
                RecordPose();
            }
            var visit = new Visit { label = stop.label, arrival = frames.Count * Dt, observer = walker.transform.position,
                subject = stop.look, hasLook = stop.hasLook };
            int holdFrames = Mathf.CeilToInt(stop.hold * Fps);
            for (int i = 0; i < holdFrames; i++)
            {
                Vector2 look = stop.hasLook ? Turn(stop.look - view.transform.position) : Vector2.zero;
                walker.SimulateStep(Vector2.zero, look, false, Dt);
                RecordPose();
            }
            visit.end = frames.Count * Dt;
            visit.settled = Mathf.Max(visit.arrival, visit.end - .65f);
            audit.stops.Add(visit);
            if (holdFrames > 0) proofFrames.Add(Mathf.Min(frames.Count-1,Mathf.FloorToInt(visit.settled * Fps)));
        }
        proofFrames.Add(0);
        proofFrames.Add(frames.Count - 1);
    }

    private Vector2 Turn(Vector3 direction)
    {
        if (direction.sqrMagnitude < .00001f) return Vector2.zero;
        float targetYaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
        float targetPitch = Mathf.Atan2(direction.y, new Vector2(direction.x, direction.z).magnitude) * Mathf.Rad2Deg;
        float fraction = 1f - Mathf.Exp(-3.1f * Dt);
        float dy = Mathf.Clamp(Mathf.DeltaAngle(yaw, targetYaw) * fraction, -64f * Dt, 64f * Dt);
        float dp = Mathf.Clamp((Mathf.Clamp(targetPitch,-58,58) - pitch) * fraction, -40f * Dt, 40f * Dt);
        yaw = Mathf.Repeat(yaw + dy, 360f);
        pitch += dp;
        return new Vector2(dy, dp);
    }

    private void RecordPose()
    {
        Vector3 feet = walker.transform.position;
        if (!ParkWalker.TryGetSupport(feet, out RaycastHit floor))
            throw new InvalidOperationException("Missing walkable floor within character footprint at " + feet.ToString("F3"));
        Vector3 eye = new Vector3(feet.x, floor.point.y + ParkWalker.EyeHeight, feet.z);
        var frame = new Frame { time = frames.Count * Dt, feet = feet, eye = eye, yaw = yaw, pitch = pitch,
            floorHeight = floor.point.y, eyeHeight = eye.y-floor.point.y, floor = floor.collider.name };
        if (frames.Count % 15 == 0) audit.samples.Add(frame);
        audit.minEyeHeight = Mathf.Min(audit.minEyeHeight, frame.eyeHeight);
        audit.maxEyeHeight = Mathf.Max(audit.maxEyeHeight, frame.eyeHeight);
        frames.Add(frame);
    }

    private static string Quote(string s)
    {
        if (s.IndexOf('"') >= 0) throw new ArgumentException("Unsupported quote in file path");
        return "\"" + s + "\"";
    }

    private void StartEncoder()
    {
        string ffmpeg = Arg("-ffmpeg", "ffmpeg");
        temporaryMovie = Path.Combine(Path.GetDirectoryName(output), Path.GetFileNameWithoutExtension(output) + ".encoding.mp4");
        string codec = Arg("-tourEncoder", "nvenc") == "software"
            ? "-c:v libx264 -preset veryfast -crf 18" : "-c:v h264_nvenc -preset p4 -cq 18 -b:v 0";
        var start = new ProcessStartInfo
        {
            FileName = ffmpeg,
            Arguments = "-hide_banner -loglevel error -nostdin -y -f rawvideo -pixel_format rgb24 -video_size 1920x1080 -framerate 30 -i pipe:0 " +
                "-an -vf vflip -pix_fmt yuv420p " + codec + " -movflags +faststart " + Quote(temporaryMovie),
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardError = true
        };
        encoder = new Process { StartInfo = start };
        encoder.ErrorDataReceived += (_, e) =>
        {
            if (string.IsNullOrEmpty(e.Data)) return;
            lock (encoderTail)
            {
                if (encoderTail.Length > 3000) encoderTail.Remove(0,1500);
                encoderTail.AppendLine(e.Data);
            }
        };
        if (!encoder.Start()) throw new IOException("Unable to start FFmpeg");
        encoder.BeginErrorReadLine();
        pipe = encoder.StandardInput.BaseStream;
    }

    private void LateUpdate()
    {
        if (!rendering) return;
        try
        {
            if (preview)
            {
                while (position < frames.Count && !proofFrames.Contains(position)) position++;
            }
            if (position == frames.Count)
            {
                Finish();
                return;
            }
            Frame f = frames[position];
            view.transform.SetPositionAndRotation(f.eye, Quaternion.Euler(-f.pitch, f.yaw, 0f));
            view.Render();
            RenderTexture old = RenderTexture.active;
            RenderTexture.active = surface;
            readback.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
            RenderTexture.active = old;
            if (proofDir != null && proofFrames.Contains(position))
            {
                File.WriteAllBytes(Path.Combine(proofDir, "frame_" + position.ToString("D5") + ".jpg"),
                    readback.EncodeToJPG(84));
            }
            if (!preview)
            {
                readback.GetRawTextureData<byte>().CopyTo(buffer);
                pipe.Write(buffer,0,buffer.Length);
            }
            position++;
            if (position % 300 == 0)
                Debug.Log("ParkTour encoded " + position + "/" + frames.Count);
        }
        catch (Exception e) { Fail(e); }
    }

    private void Finish()
    {
        rendering = false;
        if (!preview)
        {
            pipe.Close();
            pipe = null;
            encoder.WaitForExit();
            if (encoder.ExitCode != 0) throw new IOException("FFmpeg failed: " + encoderTail);
            if (File.Exists(output)) File.Replace(temporaryMovie,output,null);
            else File.Move(temporaryMovie,output);
        }
        audit.result = preview ? "preview verified" : "encoded";
        WriteAudit();
        Application.Quit(0);
    }

    private void WriteAudit()
    {
        if (auditPath == null) return;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(auditPath)));
        File.WriteAllText(auditPath, JsonUtility.ToJson(audit, true), new UTF8Encoding(false));
    }

    private void Fail(Exception ex)
    {
        rendering = false;
        audit.result = "failed";
        audit.problem = ex.ToString();
        if (encoder != null)
        {
            try { if (!encoder.HasExited) encoder.Kill(); } catch (InvalidOperationException) { }
        }
        Debug.LogError(ex);
        WriteAudit();
        Application.Quit(2);
    }

    private void OnDestroy()
    {
        if (encoder != null) encoder.Dispose();
        if (surface != null) surface.Release();
        if (readback != null) Destroy(readback);
    }
}


