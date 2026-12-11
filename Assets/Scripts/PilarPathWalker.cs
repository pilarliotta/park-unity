using UnityEngine;

// Moves a static "scale figure" back and forth along a list of points while Play is running:
// it glides in its walking pose with a small step bounce, turns to face where it's going,
// follows the ground (paving, ramps), and pauses briefly at each end. Added by Pilar's local helper.
public sealed class PilarPathWalker : MonoBehaviour
{
    public Vector3[] points;              // world XZ waypoints (Y ignored)
    public float speed = 1.25f;           // m/s, normal walking pace
    public float pauseAtEnds = 1.5f;
    public Vector3 localFacing = Vector3.forward;   // which way the figure faces, in its own space
    public float bobHeight = 0.018f;

    int target = 1, dir = 1;
    float pause, phase, baseLift;
    Renderer[] rends;

    void Start()
    {
        rends = GetComponentsInChildren<Renderer>();
        if (points == null || points.Length < 2) { enabled = false; return; }
        phase = Random.value * 10f;
        Place(points[0]);
    }

    Bounds Bnds() { var b = rends[0].bounds; foreach (var r in rends) b.Encapsulate(r.bounds); return b; }

    // highest big, flat surface under a point = the walking surface (never a bench, bin or planter top)
    static float Floor(Vector3 p, float fallback)
    {
        float best = float.NegativeInfinity;
        foreach (var h in Physics.RaycastAll(new Vector3(p.x, p.y + 20f, p.z), Vector3.down, 60f))
        {
            var b = h.collider.bounds;
            if (Mathf.Max(b.size.x, b.size.z) > 4f && b.size.y < 1.5f && h.normal.y > 0.7f && h.point.y > best) best = h.point.y;
        }
        return float.IsNegativeInfinity(best) ? fallback : best;
    }

    void Place(Vector3 xz)
    {
        var b = Bnds();
        transform.position += new Vector3(xz.x - b.center.x, 0, xz.z - b.center.z);
        b = Bnds();
        transform.position += Vector3.up * (Floor(b.center, b.min.y) - b.min.y);
    }

    void Update()
    {
        if (pause > 0f) { pause -= Time.deltaTime; return; }
        var b = Bnds();
        var here = new Vector3(b.center.x, 0, b.center.z);
        var goal = new Vector3(points[target].x, 0, points[target].z);
        var to = goal - here;
        float step = speed * Time.deltaTime;
        if (to.magnitude <= step)
        {
            target += dir;
            if (target >= points.Length || target < 0) { dir = -dir; target += 2 * dir; pause = pauseAtEnds; }
            return;
        }
        var move = to.normalized;
        // turn smoothly toward the direction of travel
        var face = transform.TransformDirection(localFacing); face.y = 0;
        float ang = Vector3.SignedAngle(face, move, Vector3.up);
        transform.RotateAround(b.center, Vector3.up, Mathf.Clamp(ang, -240f * Time.deltaTime, 240f * Time.deltaTime));
        // walk + stay on the ground with a light step bounce
        transform.position += move * step;
        b = Bnds();
        phase += Time.deltaTime * speed * 2.6f;
        float lift = Mathf.Abs(Mathf.Sin(phase * Mathf.PI)) * bobHeight;
        transform.position += Vector3.up * (Floor(b.center, b.min.y) + lift - baseLift - b.min.y);
        baseLift = 0f;
    }
}
