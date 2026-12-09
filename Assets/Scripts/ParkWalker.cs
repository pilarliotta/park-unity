using System;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController))]
public sealed class ParkWalker : MonoBehaviour
{
    public const float EyeHeight = 1.6256f; // 64 inches above the feet.
    [HideInInspector] public bool guidedMode;
    public const float CapsuleRadius = 0.27f;

    [SerializeField, Min(0.1f)] private float walkSpeed = 2.0f;
    [SerializeField, Min(0.1f)] private float fastSpeed = 3.8f;
    [SerializeField, Range(0.5f, 6f)] private float mouseSensitivity = 2.2f;

    private CharacterController capsule;
    private Transform eyes;
    private Vector3 spawnFeet;
    private float spawnYaw;
    private float spawnPitch;
    private float yaw;
    private float pitch;
    private float verticalSpeed;
    private bool ready;
    private bool captured;
    private int lockFrame;
    private float helpUntil;

    private GUIStyle helpStyle;
    private Font helpFont;
    private bool hasChineseFont;

    public static void ConfigureCapsule(CharacterController controller)
    {
        controller.height = 1.78f;
        controller.radius = CapsuleRadius;
        controller.center = Vector3.up * (controller.height * 0.5f);
        controller.skinWidth = 0.03f;
        controller.stepOffset = 0.27f;
        controller.slopeLimit = 48f;
        controller.minMoveDistance = 0f;
        controller.enableOverlapRecovery = true;
        controller.detectCollisions = true;
    }

    private bool Bind()
    {
        if (ready)
            return true;

        capsule = GetComponent<CharacterController>();
        Camera view = GetComponentInChildren<Camera>(true);
        if (capsule == null || view == null || view.transform == transform)
        {
            Debug.LogError("ParkWalker needs a CharacterController and a child Camera.", this);
            enabled = false;
            return false;
        }

        ConfigureCapsule(capsule);
        eyes = view.transform;
        eyes.localPosition = Vector3.up * EyeHeight;
        spawnFeet = transform.position;
        spawnYaw = transform.eulerAngles.y;
        spawnPitch = Mathf.Clamp(-Mathf.DeltaAngle(0f, eyes.localEulerAngles.x), -85f, 85f);
        yaw = spawnYaw;
        pitch = spawnPitch;
        ApplyLook();
        ready = true;
        return true;
    }

    private void Start()
    {
        if (!Bind())
            return;

        helpUntil = Time.unscaledTime + 9f;
        if (!guidedMode && Application.isFocused && !Application.isBatchMode)
            SetCapture(true);
    }

    private void Update()
    {
        if (guidedMode)
        {
            if (captured)
                SetCapture(false);
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            SetCapture(false);
            return;
        }

        if (Input.GetMouseButtonDown(0) && !captured)
            SetCapture(true);

        if (captured && Cursor.lockState != CursorLockMode.Locked)
            SetCapture(false);

        if (Input.GetKeyDown(KeyCode.R))
        {
            ResetToSpawn();
            return;
        }

        Vector2 move = Vector2.zero;
        Vector2 lookDegrees = Vector2.zero;
        bool fast = false;
        if (captured)
        {
            move.x = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
            move.y = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
            fast = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (Time.frameCount > lockFrame)
            {
                lookDegrees = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"))
                              * mouseSensitivity;
            }
        }

        SimulateStep(move, lookDegrees, fast, Time.deltaTime);
    }

    // Move is (right, forward). Look is a mouse delta in degrees (right, up).
    public void SimulateStep(Vector2 move, Vector2 lookDegrees, bool fast, float seconds)
    {
        if (!Bind() || !capsule.enabled)
            return;

        yaw = Mathf.Repeat(yaw + lookDegrees.x, 360f);
        pitch = Mathf.Clamp(pitch + lookDegrees.y, -85f, 85f);
        ApplyLook();

        float dt = Mathf.Clamp(seconds, 0f, 0.12f);
        Vector2 input = Vector2.ClampMagnitude(move, 1f);
        Vector3 horizontal = (transform.right * input.x + transform.forward * input.y)
                             * (fast ? fastSpeed : walkSpeed);
        // Short move steps keep stair descent and thin rail collisions consistent at low FPS.
        while (dt > 0.00001f)
        {
            float step = Mathf.Min(dt, 1f / 45f);
            verticalSpeed = capsule.isGrounded
                ? -3.2f
                : Mathf.Max(verticalSpeed - 20f * step, -24f);
            capsule.Move((horizontal + Vector3.up * verticalSpeed) * step);
            dt -= step;
        }

        if (!guidedMode)
        {
            Vector3 feet = transform.position;
            float floorOffset = capsule.isGrounded && TryGetSupport(feet, out RaycastHit ground)
                ? ground.point.y - feet.y : 0f;
            eyes.localPosition = Vector3.up * (EyeHeight + floorOffset);
        }

        if (transform.position.y < spawnFeet.y - 12f)
            ResetToSpawn();
    }

    public static bool TryGetSupport(Vector3 feet, out RaycastHit floor)
    {
        // The landing is made of individual pavers with millimetre-wide open joints.
        // A capsule bridges such joints, so sample nearby floor only if its central ray misses.
        floor = default;
        bool supported = SampleSupport(feet, Vector2.zero, out floor);
        for (int ring = 1; !supported && ring <= 2; ring++)
        {
            float radius = ring == 1 ? .045f : .13f;
            for (int n = 0; !supported && n < 8; n++)
            {
                float angle = n * Mathf.PI * .25f;
                var offset = new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);
                supported = SampleSupport(feet, offset, out floor);
            }
        }
        return supported;
    }

    private static bool SampleSupport(Vector3 feet, Vector2 offset, out RaycastHit hit)
    {
        Vector3 origin = feet + new Vector3(offset.x, .24f, offset.y);
        return Physics.Raycast(origin, Vector3.down, out hit, .8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
               && hit.normal.y >= .40f && Mathf.Abs(feet.y - hit.point.y) <= .30f;
    }

    public void Teleport(Vector3 feet, float yawDegrees, float lookUpDegrees = 0f)
    {
        if (!Bind())
            return;

        capsule.enabled = false;
        transform.position = feet;
        eyes.localPosition = Vector3.up * EyeHeight;
        yaw = yawDegrees;
        pitch = Mathf.Clamp(lookUpDegrees, -85f, 85f);
        ApplyLook();
        verticalSpeed = 0f;
        capsule.enabled = true;
        Physics.SyncTransforms();
    }

    public void ResetToSpawn()
    {
        if (Bind())
            Teleport(spawnFeet, spawnYaw, spawnPitch);
    }

    private void ApplyLook()
    {
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        eyes.localRotation = Quaternion.Euler(-pitch, 0f, 0f);
    }

    private void SetCapture(bool value)
    {
        captured = value;
        Cursor.lockState = value ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !value;
        lockFrame = Time.frameCount;
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused && captured)
            SetCapture(false);
    }

    private void OnDisable()
    {
        if (captured)
            SetCapture(false);
    }

    private void OnGUI()
    {
        if (guidedMode || Event.current.type != EventType.Repaint || (captured && Time.unscaledTime > helpUntil))
            return;

        if (helpStyle == null)
            CreateHelpStyle();

        string message;
        if (hasChineseFont)
        {
            message = captured
                ? "WASD 移动　·　鼠标环顾　·　Shift 快走　·　R 回到入口　·　Esc 释放鼠标"
                : "点击画面继续行走　·　R 回到入口";
        }
        else
        {
            message = captured
                ? "WASD to walk  ·  Mouse to look  ·  Shift to walk faster  ·  R to return  ·  Esc to release cursor"
                : "Click to continue walking  ·  R to return to the entrance";
        }

        helpStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height / 55f), 13, 24);
        GUIContent content = new GUIContent(message);
        float width = Mathf.Max(1f, Mathf.Min(Screen.width - 20f, helpStyle.CalcSize(content).x + 32f));
        float height = Mathf.Max(32f, helpStyle.CalcHeight(content, Mathf.Max(1f, width - 20f)) + 10f);
        Rect panel = new Rect((Screen.width - width) * 0.5f, Screen.height - height - 14f, width, height);
        Color originalColor = GUI.color;
        GUI.color = new Color(0.04f, 0.07f, 0.06f, 0.78f);
        GUI.DrawTexture(panel, Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 10f, panel.y, panel.width - 20f, height), content, helpStyle);
        GUI.color = originalColor;
    }

    private void CreateHelpStyle()
    {
        helpStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0),
            wordWrap = true
        };
        helpStyle.normal.textColor = Color.white;
        string[] fonts = Font.GetOSInstalledFontNames();
        foreach (string candidate in new[] { "Microsoft YaHei UI", "Microsoft YaHei", "Noto Sans CJK SC", "SimHei" })
        {
            if (!Array.Exists(fonts, installed => string.Equals(installed, candidate, StringComparison.OrdinalIgnoreCase)))
                continue;
            helpFont = Font.CreateDynamicFontFromOSFont(candidate, 24);
            if (helpFont == null)
                continue;
            helpStyle.font = helpFont;
            hasChineseFont = true;
            break;
        }
    }

    private void OnDestroy()
    {
        if (helpFont != null)
            Destroy(helpFont);
    }
}


