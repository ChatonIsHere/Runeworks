using System.Collections.Generic;
using UnityEngine;

namespace Runeworks;

// The Elder Futhark, by name, for Decals.Runes.
public static class Rune
{
    public const int Fehu = 0, Uruz = 1, Thurisaz = 2, Ansuz = 3, Raidho = 4, Kaunan = 5, Gebo = 6, Wunjo = 7, Hagalaz = 8,
        Naudiz = 9, Isa = 10, Jera = 11, Eihwaz = 12, Perth = 13, Algiz = 14, Sowilo = 15, Tiwaz = 16, Berkanan = 17,
        Ehwaz = 18, Mannaz = 19, Laguz = 20, Ingwaz = 21, Dagaz = 22, Othala = 23;
}

public static partial class Decals
{
    // Runes cut into both flat faces of a part (its largest mesh): a row of `runes` along the face's length, each its
    // own mark that can glow and flare on its own, and `bands` thin rows of small runes across the face at the hand end
    // (a legendary's ranks). handleAxis (world, toward the hand; zero: guess) says which way the part is held: the
    // faces are the pair across the part's thinner side that doesn't face the hand. otherFaces takes the other pair
    // (the faces another mark already uses). fill: share of the face's length the row may take. ownOnly: only the part's
    // own meshes, not those of crafting parts joined onto it (a guard carrying a blade). Null with no mesh, or on a
    // headless client.
    public static RuneRow Runes(Transform part, int[] runes, Vector3 handleAxis, int bands = 0, bool otherFaces = false, float fill = 0.8f,
        bool ownOnly = false)
    {
        if (part == null || runes == null || runes.Length == 0 || ApplicationManager.IsHeadless) return null;
        if (Biggest(part, ownOnly) is not { } found) return null;
        var (b, mesh, t) = found;
        var e = b.extents;
        var scale = t.lossyScale;
        bool held = handleAxis.sqrMagnitude > 1e-6f;
        var localHand = held ? t.InverseTransformDirection(handleAxis).normalized : Vector3.zero;
        int h = held ? Largest(Mathf.Abs(localHand.x), Mathf.Abs(localHand.y), Mathf.Abs(localHand.z)) : Largest(e.x, e.y, e.z);
        int o1 = (h + 1) % 3, o2 = (h + 2) % 3;
        float M(int axis) => 2f * e[axis] * Mathf.Abs(scale[axis]);
        int n = M(o1) <= M(o2) ? o1 : o2, w = n == o1 ? o2 : o1;
        if (otherFaces) (n, w) = (w, n);
        // The row runs along the face's longer side; each rune stands across it.
        int along = M(h) >= M(w) ? h : w, across = along == h ? w : h;
        float length = M(along), width = M(across);
        if (length < 1e-4f || width < 1e-4f) return null;
        // The hand end of the row: toward the hand if the row runs that way, else its negative end.
        float handSign = along == h && held ? Mathf.Sign(localHand[h]) : -1f;
        // Mesh units per metre along each axis, to step in mesh space.
        float perAlong = 1f / Mathf.Max(1e-6f, Mathf.Abs(scale[along])), perAcross = 1f / Mathf.Max(1e-6f, Mathf.Abs(scale[across]));
        // Where the face really is: a curved axe's doesn't fill its box. The row keeps to the longest stretch the mesh
        // covers, rune-wide, on both faces (without a readable mesh, the whole box).
        var faces = Faces.Of(mesh);
        float mid = 0f, line = 0f;
        if (faces != null)
        {
            float half = Mathf.Min(width * 0.3f, length * fill / (2f * runes.Length)) * 0.9f;
            if (!faces.Fit(b.center, n, along, across, perAlong, perAcross, length, width, half, out mid, out length, out line)) return null;
        }
        float bandRoom = bands > 0 ? Mathf.Min(0.35f, 0.09f * bands + 0.04f) * length : 0f;
        float rowLength = (length - bandRoom) * fill;
        float size = Mathf.Min(width * 0.6f, rowLength / runes.Length);
        float small = Mathf.Min(size * 0.5f, bandRoom > 0f ? bandRoom / (bands * 1.6f) : size);
        var colliders = part.GetComponentsInChildren<Collider>();
        var root = new GameObject("Runeworks runes");
        root.transform.SetParent(part, false);
        var row = root.AddComponent<RuneRow>();
        // The row's middle, nudged away from the bands.
        float rowMid = mid - handSign * bandRoom * 0.5f;
        foreach (float side in new[] { 1f, -1f })
        {
            var normal = Axis(n) * side;
            var outward = t.TransformDirection(normal).normalized;
            // The face under a point of the row (null: no mesh there, for a band's rune off a curved edge).
            Vector3? OnFace(float a, float c)
            {
                var p = b.center + Axis(along) * (a * perAlong) + Axis(across) * (c * perAcross) + normal * e[n];
                if (faces != null)
                {
                    if (!faces.Depth(n, along, across, p[along], p[across], side, out float depth)) return null;
                    p[n] = depth;
                    return p;
                }
                return Surface(colliders, t.TransformPoint(p), outward, out var hit) ? t.InverseTransformPoint(hit) : p;
            }
            for (int i = 0; i < runes.Length; i++)
            {
                // Read in order from the hand end outward on both faces.
                float a = rowMid + handSign * (rowLength * 0.5f - (i + 0.5f) * (rowLength / runes.Length));
                // The fit found mesh here; the face's plane if a line just misses.
                var at = OnFace(a, line) ?? b.center + Axis(along) * (a * perAlong) + Axis(across) * (line * perAcross) + normal * e[n];
                row.Add(i, Scorch(t, at, normal, Axis(across), size * 0.9f, Runeworks.Scorches.RuneName(runes[i])));
            }
            for (int k = 0; k < bands; k++)
            {
                float a = mid + handSign * (length * 0.5f - bandRoom * (k + 0.5f) / bands);
                int count = Mathf.Max(3, Mathf.FloorToInt(width * 0.85f / (small * 1.05f)));
                for (int j = 0; j < count; j++)
                {
                    float c = (j + 0.5f - count * 0.5f) * (width * 0.85f / count);
                    if (OnFace(a, c) is not { } at) continue;
                    // A band's runes stand along the row, away from the hand; the same sequence on every band of a rank.
                    row.AddBand(Scorch(t, at, normal, Axis(along) * -handSign, small * 0.9f, Runeworks.Scorches.RuneName(7 * k + 3 * j)));
                }
            }
        }
        return row;
    }

    // A part's mesh as triangles, to find its faces where they really are. Null if the mesh can't be read.
    private sealed class Faces
    {
        private const int Samples = 32;
        private readonly Vector3[] _v;
        private readonly int[] _t;

        private Faces(Vector3[] v, int[] t)
        {
            _v = v;
            _t = t;
        }

        public static Faces Of(Mesh mesh) => mesh != null && mesh.isReadable ? new Faces(mesh.vertices, mesh.triangles) : null;

        // Where the line along axis n through (a, c) on the other two axes leaves the mesh on the side's face, as its
        // n coordinate (mesh units). False if the line misses the mesh.
        public bool Depth(int n, int along, int across, float a, float c, float side, out float depth)
        {
            depth = 0f;
            bool found = false;
            for (int i = 0; i + 2 < _t.Length; i += 3)
            {
                Vector3 p0 = _v[_t[i]], p1 = _v[_t[i + 1]], p2 = _v[_t[i + 2]];
                float x0 = p0[along] - a, y0 = p0[across] - c, x1 = p1[along] - a, y1 = p1[across] - c, x2 = p2[along] - a, y2 = p2[across] - c;
                float w0 = x1 * y2 - x2 * y1, w1 = x2 * y0 - x0 * y2, w2 = x0 * y1 - x1 * y0, d = w0 + w1 + w2;
                if (Mathf.Abs(d) < 1e-12f) continue;
                w0 /= d;
                w1 /= d;
                w2 /= d;
                if (w0 < -1e-4f || w1 < -1e-4f || w2 < -1e-4f) continue;
                float z = w0 * p0[n] + w1 * p1[n] + w2 * p2[n];
                if (!found || z * side > depth * side) depth = z;
                found = true;
            }
            return found;
        }

        // The longest stretch along the face (metres from the box's middle) where a rune `half` wide fits on both faces,
        // on the centre line or a little to either side: its middle, its length and the line it runs on.
        public bool Fit(Vector3 centre, int n, int along, int across, float perAlong, float perAcross, float length, float width, float half,
            out float mid, out float span, out float line)
        {
            mid = span = line = 0f;
            float step = length / Samples, best = 0f;
            foreach (float c in new[] { 0f, -0.2f * width, 0.2f * width })
            {
                int start = -1;
                for (int k = 0; k <= Samples; k++)
                {
                    bool on = k < Samples && Covered(centre, n, along, across, (k + 0.5f) * step - length * 0.5f, c, half, perAlong, perAcross);
                    if (on && start < 0) start = k;
                    if (on || start < 0) continue;
                    float run = (k - start) * step;
                    if (run > best + 1e-5f)
                    {
                        best = run;
                        mid = (start + k) * 0.5f * step - length * 0.5f;
                        line = c;
                    }
                    start = -1;
                }
            }
            span = best;
            return best > 0f;
        }

        private bool Covered(Vector3 centre, int n, int along, int across, float a, float c, float half, float perAlong, float perAcross)
        {
            float am = centre[along] + a * perAlong;
            foreach (float dc in new[] { 0f, -half, half })
            {
                float cm = centre[across] + (c + dc) * perAcross;
                if (!Depth(n, along, across, am, cm, 1f, out _) || !Depth(n, along, across, am, cm, -1f, out _)) return false;
            }
            return true;
        }
    }
}

// Runes cut into a part (Decals.Runes): glow each one, flare it when what it stands for fires, light the rank bands.
// It goes with the part; Remove() takes it away sooner.
public sealed class RuneRow : MonoBehaviour
{
    private sealed class One
    {
        public readonly List<Decal> Marks = new();
        public Color Colour;
        public float Level;
        public Color FlareColour;
        public float FlareStart, FlareEnd;
    }

    private readonly List<One> _runes = new();
    private readonly List<Decal> _bands = new();
    private bool _flaring;

    public int Count => _runes.Count;

    internal void Add(int index, Decal mark)
    {
        while (_runes.Count <= index) _runes.Add(new One());
        if (mark != null) _runes[index].Marks.Add(mark);
    }

    internal void AddBand(Decal mark)
    {
        if (mark != null) _bands.Add(mark);
    }

    // A steady glow on one rune (level 0: dark).
    public void Glow(int index, Color colour, float level)
    {
        if (index < 0 || index >= _runes.Count) return;
        var one = _runes[index];
        one.Colour = colour;
        one.Level = Mathf.Clamp01(level);
        if (Time.time >= one.FlareEnd) Show(one, colour, one.Level);
    }

    public void GlowAll(Color colour, float level)
    {
        for (int i = 0; i < _runes.Count; i++) Glow(i, colour, level);
    }

    // The rank bands' glow (level 0: just cut, dark).
    public void GlowBands(Color colour, float level)
    {
        foreach (var m in _bands)
            if (m != null) m.Glow(colour, level);
    }

    // A bright flash on one rune that fades back to its steady glow over `seconds`.
    public void Flare(int index, Color colour, float seconds = 0.8f)
    {
        if (index < 0 || index >= _runes.Count) return;
        var one = _runes[index];
        one.FlareColour = colour;
        one.FlareStart = Time.time;
        one.FlareEnd = Time.time + Mathf.Max(0.05f, seconds);
        _flaring = true;
    }

    private void Update()
    {
        if (!_flaring) return;
        float now = Time.time;
        bool any = false;
        foreach (var one in _runes)
        {
            if (one.FlareEnd <= 0f) continue;
            if (now >= one.FlareEnd)
            {
                one.FlareEnd = 0f;
                Show(one, one.Colour, one.Level);
                continue;
            }
            any = true;
            float k = 1f - (now - one.FlareStart) / (one.FlareEnd - one.FlareStart);
            Show(one, Color.Lerp(one.Colour, one.FlareColour, k), Mathf.Max(one.Level, k * k * (3f - 2f * k)));
        }
        _flaring = any;
    }

    private static void Show(One one, Color colour, float level)
    {
        foreach (var m in one.Marks)
            if (m != null) m.Glow(colour, level);
    }

    public void Remove()
    {
        if (this != null) Destroy(gameObject);
    }

    // The marks sit on the part's mesh, not under this object: they go with it.
    private void OnDestroy()
    {
        foreach (var one in _runes)
            foreach (var m in one.Marks)
                if (m != null) m.Remove();
        foreach (var m in _bands)
            if (m != null) m.Remove();
    }
}
