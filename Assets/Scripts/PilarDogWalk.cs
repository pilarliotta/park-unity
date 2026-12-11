using UnityEngine;

// The dog trots beside its owner (a PilarPathWalker figure), and a leash line runs from the owner's hand to the collar.
public sealed class PilarDogWalk : MonoBehaviour
{
    public Transform owner;          // the walking figure
    public Transform hand;           // empty placed at the owner's hand
    public Transform collarPoint;    // empty on the dog's collar
    public Vector3 sideOffset = new Vector3(0.75f, 0f, 0.35f);   // owner's right / ahead, in owner-facing space
    public Vector3 ownerFacingLocal = Vector3.forward;
    public float maxSpeed = 2.6f;
    public Quaternion modelRot = Quaternion.identity;   // the model's own import rotation (kept under the yaw)
    LineRenderer leash; Renderer[] ownerRends; Vector3 lastDir = Vector3.forward;

    void Start()
    {
        ownerRends = owner.GetComponentsInChildren<Renderer>();
        leash = gameObject.GetComponent<LineRenderer>();
        var pw = owner.GetComponent<PilarPathWalker>(); if (pw) ownerFacingLocal = pw.localFacing;
    }

    static float Floor(Vector3 p, float fallback)
    {
        float best = float.NegativeInfinity;
        foreach (var h in Physics.RaycastAll(new Vector3(p.x, p.y + 20f, p.z), Vector3.down, 60f))
        { var b = h.collider.bounds; if (Mathf.Max(b.size.x, b.size.z) > 4f && b.size.y < 1.5f && h.normal.y > 0.7f && h.point.y > best) best = h.point.y; }
        return float.IsNegativeInfinity(best) ? fallback : best;
    }

    void LateUpdate()
    {
        var ob = ownerRends[0].bounds; foreach (var r in ownerRends) ob.Encapsulate(r.bounds);
        var fwd = owner.TransformDirection(ownerFacingLocal); fwd.y = 0; fwd.Normalize();
        var right = Vector3.Cross(Vector3.up, fwd);
        var target = new Vector3(ob.center.x, 0, ob.center.z) + right * sideOffset.x + fwd * sideOffset.z;
        var here = new Vector3(transform.position.x, 0, transform.position.z);
        var to = target - here;
        if (Application.isPlaying)
        {
            var step = Vector3.ClampMagnitude(to, maxSpeed * Time.deltaTime);
            transform.position += step;
            var dir = step.magnitude > 0.002f ? step.normalized : fwd;
            lastDir = Vector3.Slerp(lastDir, dir, 8f * Time.deltaTime);
            transform.rotation = Quaternion.LookRotation(lastDir, Vector3.up) * modelRot;
            var p = transform.position; p.y = Floor(p, p.y); transform.position = p;
        }
        // leash: hand -> collar with a little sag
        if (leash && hand && collarPoint)
        {
            var a = hand.position; var c = collarPoint.position;
            int n = leash.positionCount = 12;
            float sag = Mathf.Clamp(0.35f - Vector3.Distance(a, c) * 0.12f, 0.04f, 0.3f);
            for (int i = 0; i < n; i++) { float t = i / (n - 1f); var q = Vector3.Lerp(a, c, t); q.y -= Mathf.Sin(t * Mathf.PI) * sag; leash.SetPosition(i, q); }
        }
    }
}
