using System.Collections.Generic;
using UnityEngine;

namespace Runeworks;

// Marks burnt onto things, for other mods: a flat scorch stuck to a Transform. It moves with the Transform and goes
// when it does. Client only; main thread only.
public static class Decals
{
    // How far off the surface the mark sits, metres (enough not to flicker into it, too little to see the gap).
    private const float Lift = 0.0015f;

    private static Mesh _quad;
    private static readonly Dictionary<string, Material> Scorches = new();

    // Burns `design` ("knot") onto `parent`: a square `size` metres across, centred at `localPosition`, facing out
    // along `localNormal`, the top of the design toward `localUp` (all in the parent's own space). Null on a headless
    // client.
    public static Decal Scorch(Transform parent, Vector3 localPosition, Vector3 localNormal, Vector3 localUp, float size,
        string design = Runeworks.Scorches.KnotName)
    {
        if (parent == null || ApplicationManager.IsHeadless) return null;
        var normal = parent.TransformDirection(localNormal).normalized;
        var up = Vector3.ProjectOnPlane(parent.TransformDirection(localUp), normal);
        if (up.sqrMagnitude < 1e-6f) up = Vector3.ProjectOnPlane(Vector3.up, normal);
        if (up.sqrMagnitude < 1e-6f) up = Vector3.ProjectOnPlane(Vector3.forward, normal);
        var root = new GameObject("Runeworks scorch " + design);
        var t = root.transform;
        t.SetParent(parent, false);
        // The quad faces +Z: point it out of the surface (Sprites/Default draws both sides anyway).
        t.SetPositionAndRotation(parent.TransformPoint(localPosition) + normal * Lift, Quaternion.LookRotation(-normal, up.normalized));
        var lossy = parent.lossyScale;
        float s = Mathf.Max(1e-4f, (Mathf.Abs(lossy.x) + Mathf.Abs(lossy.y) + Mathf.Abs(lossy.z)) / 3f);
        t.localScale = Vector3.one * (size / s);
        var decal = root.AddComponent<Decal>();
        decal.Set(design, Quad, ScorchMaterial(design));
        return decal;
    }

    // Two marks on opposite flat sides of a blocky part, from its largest mesh's bounds: skipping the axis along
    // handleAxis (zero: guess) and the longer remaining one, the marks face across the shorter. They sit on the real
    // surface where colliders show it. fill: share of the side covered. Null with no mesh.
    public static Decal[] ScorchSides(Transform head, Vector3 handleAxis, float fill = 0.75f, string design = Runeworks.Scorches.KnotName)
    {
        if (head == null || ApplicationManager.IsHeadless) return null;
        var mf = Biggest(head);
        if (mf == null) return null;
        var t = mf.transform;
        var b = mf.sharedMesh.bounds;
        var e = b.extents;
        int h, n, s;
        if (handleAxis.sqrMagnitude > 1e-6f)
        {
            var local = t.InverseTransformDirection(handleAxis).normalized;
            h = Largest(Mathf.Abs(local.x), Mathf.Abs(local.y), Mathf.Abs(local.z));
            int o1 = (h + 1) % 3, o2 = (h + 2) % 3;
            s = e[o1] >= e[o2] ? o1 : o2;
            n = s == o1 ? o2 : o1;
        }
        else
        {
            n = Smallest(e.x, e.y, e.z);
            int o1 = (n + 1) % 3, o2 = (n + 2) % 3;
            s = e[o1] >= e[o2] ? o1 : o2;
            h = s == o1 ? o2 : o1;
        }
        var scale = t.lossyScale;
        float size = 2f * Mathf.Min(e[h] * Mathf.Abs(scale[h]), e[s] * Mathf.Abs(scale[s])) * fill;
        // The design's top points away from the hand end.
        var up = Axis(h);
        if (handleAxis.sqrMagnitude > 1e-6f && Vector3.Dot(t.TransformDirection(up), handleAxis) > 0f) up = -up;
        var colliders = head.GetComponentsInChildren<Collider>();
        var marks = new List<Decal>(2);
        foreach (float side in new[] { 1f, -1f })
        {
            var normal = Axis(n) * side;
            var face = b.center + normal * e[n];
            var surface = Surface(colliders, t.TransformPoint(face), t.TransformDirection(normal).normalized, out var hit) ? t.InverseTransformPoint(hit) : face;
            var mark = Scorch(t, new Vector3(b.center.x, b.center.y, b.center.z) + normal * Vector3.Dot(surface - b.center, normal), normal, up, size, design);
            if (mark != null) marks.Add(mark);
        }
        return marks.ToArray();
    }

    // The part's outer surface along this line: a ray from just outside the bounds face, back in, against its own colliders.
    private static bool Surface(Collider[] colliders, Vector3 face, Vector3 outward, out Vector3 point)
    {
        point = face;
        var ray = new UnityEngine.Ray(face + outward * 0.1f, -outward);
        float best = float.MaxValue;
        foreach (var c in colliders)
        {
            if (c == null || c.isTrigger || !c.enabled) continue;
            if (c.Raycast(ray, out var hit, 0.3f) && hit.distance < best)
            {
                best = hit.distance;
                point = hit.point;
            }
        }
        return best < float.MaxValue;
    }

    private static MeshFilter Biggest(Transform root)
    {
        MeshFilter best = null;
        float most = 0f;
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null || mf.GetComponent<Renderer>() is not { enabled: true }) continue;
            if (mf.GetComponent<Decal>() != null || mf.transform.parent?.GetComponent<Decal>() != null) continue;
            var size = Vector3.Scale(mf.sharedMesh.bounds.size, mf.transform.lossyScale);
            float volume = Mathf.Abs(size.x * size.y * size.z);
            if (volume > most)
            {
                most = volume;
                best = mf;
            }
        }
        return best;
    }

    private static int Largest(float x, float y, float z) => x >= y && x >= z ? 0 : y >= z ? 1 : 2;
    private static int Smallest(float x, float y, float z) => x <= y && x <= z ? 0 : y <= z ? 1 : 2;
    private static Vector3 Axis(int i) => i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward;

    internal static Mesh Quad
    {
        get
        {
            if (_quad != null) return _quad;
            _quad = new Mesh
            {
                name = "Runeworks decal",
                vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) },
                uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) },
                triangles = new[] { 0, 2, 1, 0, 3, 2 },
                hideFlags = HideFlags.DontUnloadUnusedAsset,
            };
            _quad.RecalculateBounds();
            return _quad;
        }
    }

    // One material per design, shared by every mark of it (they never change colour; a glow is a separate layer).
    internal static Material ScorchMaterial(string design)
    {
        if (Scorches.TryGetValue(design, out var m) && m != null) return m;
        m = new Material(Materials.For(Runeworks.Scorches.Scorch(design), glow: false)) { hideFlags = HideFlags.DontUnloadUnusedAsset };
        // Before the shade and glow layers, so a glowing effect drawn on the same spot sits on top of the burn.
        m.renderQueue = 3098;
        Materials.SetColor(m, Color.white);
        return Scorches[design] = m;
    }
}

// One burnt mark. Remove() takes it away; it also goes with whatever it's stuck to.
public sealed class Decal : MonoBehaviour
{
    private string _design;
    private Mesh _mesh;
    private MeshRenderer _glow;
    private Material _glowMat;

    public bool Alive => this != null;

    internal void Set(string design, Mesh mesh, Material scorch)
    {
        _design = design;
        _mesh = mesh;
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = gameObject.AddComponent<MeshRenderer>();
        r.sharedMaterial = scorch;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    // A glow over the burnt lines: lightning blue when charged, ember orange when fresh. Level 0 hides it.
    public void Glow(Color colour, float level)
    {
        if (level <= 0.001f)
        {
            if (_glow != null) _glow.enabled = false;
            return;
        }
        if (_glow == null)
        {
            var go = new GameObject("glow");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, -0.002f);
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _glow = go.AddComponent<MeshRenderer>();
            _glowMat = Materials.Instance(Scorches.Lines(_design), glow: true);
            _glow.sharedMaterial = _glowMat;
            _glow.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _glow.receiveShadows = false;
        }
        _glow.enabled = true;
        colour.a *= Mathf.Clamp01(level);
        Materials.SetColor(_glowMat, colour);
    }

    public void Remove()
    {
        if (this != null) Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (_glowMat != null) Destroy(_glowMat);
    }
}
