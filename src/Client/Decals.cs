using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Runeworks;

// Marks burnt onto things, for other mods: a flat scorch stuck to a Transform. It moves with the Transform and goes
// when it does. Client only; main thread only.
public static partial class Decals
{
    // How far off the surface the mark sits, metres (enough not to flicker into it, too little to see the gap).
    private const float Lift = 0.0015f;

    private static Mesh _quad;
    private static readonly Dictionary<string, Material> Scorches = new();
    // Meshes already described in the log (once each).
    private static readonly HashSet<string> Logged = new();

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
    // surface where colliders show it, and only as big as the face really is there. fill: share of that covered.
    // Null with no mesh.
    public static Decal[] ScorchSides(Transform head, Vector3 handleAxis, float fill = 0.75f, string design = Runeworks.Scorches.KnotName)
    {
        if (head == null || ApplicationManager.IsHeadless) return null;
        if (Biggest(head) is not { } found) return null;
        var (b, mesh, t) = found;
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
        float most = 2f * Mathf.Min(e[h] * Mathf.Abs(scale[h]), e[s] * Mathf.Abs(scale[s]));
        // The design's top points away from the hand end.
        var up = Axis(h);
        if (handleAxis.sqrMagnitude > 1e-6f && Vector3.Dot(t.TransformDirection(up), handleAxis) > 0f) up = -up;
        var colliders = head.GetComponentsInChildren<Collider>();
        var verts = mesh != null && mesh.isReadable ? mesh.vertices : null;
        var tris = mesh != null && mesh.isReadable ? mesh.triangles : null;
        string shape = mesh != null ? mesh.name : t.name;
        var marks = new List<Decal>(2);
        foreach (float side in new[] { 1f, -1f })
        {
            var normal = Axis(n) * side;
            var face = b.center + normal * e[n];
            var surface = Surface(colliders, t.TransformPoint(face), t.TransformDirection(normal).normalized, out var hit) ? t.InverseTransformPoint(hit) : face;
            var centre = b.center + normal * Vector3.Dot(surface - b.center, normal);
            // As big as fits on the face round the centre (a waisted head is narrower in the middle than its bounds).
            float fit = Fit(t, verts, tris, colliders, centre, n, side, h, s, most);
            if (side > 0f && Logged.Add(shape)) Core.Log.Msg($"Knot on {head.name}: mesh {shape} {(verts != null ? "readable" : "not readable")}, "
                + $"{colliders.Length} collider(s), side {most:F3} m, fits {fit:F3} m.");
            var mark = Scorch(t, centre, normal, up, fit * fill, design);
            if (mark != null) marks.Add(mark);
        }
        return marks.ToArray();
    }

    // The largest square (metres across) centred at `centre` on the face facing `side` along axis n that the part
    // covers everywhere: checked on a grid against the mesh's own face triangles when it's readable, else against
    // its colliders.
    private static float Fit(Transform t, Vector3[] verts, int[] tris, Collider[] colliders, Vector3 centre, int n, float side, int h, int s, float most)
    {
        var scale = t.lossyScale;
        float perH = Mathf.Abs(scale[h]), perS = Mathf.Abs(scale[s]);
        if (perH < 1e-6f || perS < 1e-6f) return most;
        // The face's triangles, flattened onto the face (mesh space, axes h and s).
        List<(Vector2 a, Vector2 b, Vector2 c)> face = null;
        if (verts != null && tris != null)
        {
            float edge = side > 0f ? verts.Max(v => v[n]) : verts.Min(v => v[n]);
            float tol = Mathf.Max(1e-4f, (verts.Max(v => v[n]) - verts.Min(v => v[n])) * 0.15f);
            face = new List<(Vector2, Vector2, Vector2)>();
            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                Vector3 a = verts[tris[i]], b = verts[tris[i + 1]], c = verts[tris[i + 2]];
                if (Mathf.Abs(a[n] - edge) > tol || Mathf.Abs(b[n] - edge) > tol || Mathf.Abs(c[n] - edge) > tol) continue;
                face.Add((new Vector2(a[h], a[s]), new Vector2(b[h], b[s]), new Vector2(c[h], c[s])));
            }
            if (face.Count == 0) face = null;
        }
        var outward = t.TransformDirection(Axis(n) * side).normalized;
        bool Covered(float dh, float ds)
        {
            var p = centre + Axis(h) * dh + Axis(s) * ds;
            if (face != null)
            {
                var q = new Vector2(p[h], p[s]);
                return face.Any(f => Inside(q, f.a, f.b, f.c));
            }
            var world = t.TransformPoint(p);
            return Surface(colliders, world, outward, out var hit) && Vector3.Dot(world - hit, outward) < 0.01f;
        }
        // Shrink in steps until a 7 by 7 grid over the square is all on the part.
        for (float size = most; size > most * 0.2f; size *= 0.9f)
        {
            float halfH = size / 2f / perH, halfS = size / 2f / perS;
            bool all = true;
            for (int i = 0; i < 7 && all; i++)
            for (int j = 0; j < 7 && all; j++)
                all = Covered(halfH * (i / 3f - 1f), halfS * (j / 3f - 1f));
            if (all) return size;
        }
        return most * 0.2f;
    }

    private static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float d1 = Cross(p, a, b), d2 = Cross(p, b, c), d3 = Cross(p, c, a);
        bool neg = d1 < 0f || d2 < 0f || d3 < 0f, pos = d1 > 0f || d2 > 0f || d3 > 0f;
        return !(neg && pos);
    }

    private static float Cross(Vector2 p, Vector2 a, Vector2 b) => (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);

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

    // The part's shape: its largest shown mesh's bounds and the Transform it's drawn in (a plain mesh, or a skinned one),
    // or, where its mesh can't be read (some forged parts), its largest box collider's. Null with neither; what it has
    // is logged once.
    internal static (Bounds bounds, Mesh mesh, Transform t)? Biggest(Transform root, bool ownOnly = false)
    {
        (Bounds, Mesh, Transform)? best = null;
        float most = 0f;
        var own = ownOnly ? root.GetComponentInParent<Alta.Crafting.CraftingPart>() : null;
        void Consider(Mesh mesh, Renderer r, Transform t)
        {
            if (mesh == null || r == null || !r.enabled || t.GetComponent<Decal>() != null || t.parent?.GetComponent<Decal>() != null) return;
            if (own != null && t.GetComponentInParent<Alta.Crafting.CraftingPart>() != own) return;
            var size = Vector3.Scale(mesh.bounds.size, t.lossyScale);
            float volume = Mathf.Abs(size.x * size.y * size.z);
            if (volume <= most) return;
            most = volume;
            best = (mesh.bounds, mesh, t);
        }
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
            Consider(mf.sharedMesh, mf.GetComponent<Renderer>(), mf.transform);
        foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>())
            Consider(smr.sharedMesh, smr, smr.transform);
        if (best == null)
            foreach (var box in root.GetComponentsInChildren<BoxCollider>())
            {
                if (box.isTrigger) continue;
                var size = Vector3.Scale(box.size, box.transform.lossyScale);
                float volume = Mathf.Abs(size.x * size.y * size.z);
                if (volume <= most) continue;
                most = volume;
                best = (new Bounds(box.center, box.size), null, box.transform);
            }
        if (best == null && Logged.Add("none " + root.name))
        {
            var seen = new System.Text.StringBuilder();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                seen.Append($" {r.GetType().Name} on {r.name} ({(r.enabled ? "on" : "off")}, {(r.gameObject.activeInHierarchy ? "active" : "inactive")});");
            Core.Log.Msg($"No mesh to mark on {root.name}:{(seen.Length > 0 ? seen.ToString() : " no renderers")}");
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
