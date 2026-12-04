using UnityEngine;

namespace Runeworks;

// Marks burnt into things: each design as a scorched texture (char and soot, alpha-blended) and as a white line
// texture for an ember or lightning glow over it.
internal static class Scorches
{
    public const string KnotName = "knot", BifrostName = "bifrost", CracksName = "cracks", RunePrefix = "rune:";

    private static Texture2D _knot, _knotLines, _bifrost, _bifrostLines, _cracks, _cracksLines;
    private static Texture2D[] _runes, _runeLines;

    // One rune's design name ("rune:0" is Fehu, in futhark order).
    public static string RuneName(int rune) => RunePrefix + (((rune % Runes.Count) + Runes.Count) % Runes.Count);

    private static bool IsRune(string design, out int rune)
    {
        rune = 0;
        return design != null && design.StartsWith(RunePrefix, System.StringComparison.Ordinal)
            && int.TryParse(design.Substring(RunePrefix.Length), out rune) && rune >= 0 && rune < Runes.Count;
    }

    // A rune cut into metal: one glyph filling the square, its strokes thick enough to read at a few centimetres.
    private static void MakeRune(int rune)
    {
        _runes ??= new Texture2D[Runes.Count];
        _runeLines ??= new Texture2D[Runes.Count];
        if (_runes[rune] != null) return;
        var c = new Canvas(128);
        Runes.Glyph(c, rune, 0, 0, 1.7f, 0f, 0.17f);
        _runes[rune] = c.Scorched("Runeworks scorch rune " + rune, 23 + rune);
        _runeLines[rune] = c.ToTexture("Runeworks scorch rune lines " + rune);
    }

    // The triquetra knot, interlaced with a circle: burnt into the sides of a bound hammer.
    public static Canvas KnotDrawing()
    {
        var c = new Canvas(512);
        Knot.Triquetra(c, 0.86f, 0.085f, 0.03f);
        return c;
    }

    // What the Bifrost leaves where it lands, in the spirit of the films' burnt rings (an original design, generated):
    // a labyrinth of broken concentric bands, a band across the middle, nested eye-shaped loops below it, small knots at
    // the sides and a row of chevrons along the bottom, all mirrored left to right, over a scorched disc.
    public static Canvas BifrostDrawing()
    {
        var c = new Canvas(512);
        const float w = 0.034f;
        var rng = new System.Random(19);
        // Seared ground under it all.
        c.Disc(0, 0, 0.9f, 0.12f, 0.16f);
        // Outer rings, broken into segments, with an opening at the top.
        Broken(c, 0.95f, w * 1.15f, 8f, 172f, rng, 4);
        Broken(c, 0.87f, w, 14f, 166f, rng, 5);
        // Upper half: arcs nested round the middle, each broken where the maze turns.
        for (int k = 0; k < 4; k++) Broken(c, 0.77f - 0.085f * k, w, 18f + 6f * k, 88f, rng, 2, lower: false);
        // A chevron at the top centre, its arms reaching down to the band, and a loop where they meet.
        c.Line(0f, 0.36f, -0.3f, 0.07f, w);
        c.Line(0f, 0.36f, 0.3f, 0.07f, w);
        c.Line(0f, 0.22f, -0.16f, 0.07f, w);
        c.Line(0f, 0.22f, 0.16f, 0.07f, w);
        c.Arc(0f, 0.43f, 0.07f, 200f, 340f, w * 0.9f);
        // The band across the middle, with a twist at each side.
        foreach (float y in new[] { 0.035f, -0.045f })
        {
            c.Line(-0.78f, y, -0.12f, y, w);
            c.Line(0.12f, y, 0.78f, y, w);
        }
        foreach (float x in new[] { -0.55f, 0.55f })
        {
            c.Arc(x - 0.06f, -0.005f, 0.06f, 90f, 270f, w * 0.8f);
            c.Arc(x + 0.06f, -0.005f, 0.06f, -90f, 90f, w * 0.8f);
        }
        // Lower half: arcs nested round the sides, leaving the bottom for the chevrons.
        for (int k = 0; k < 2; k++) LowerSides(c, 0.77f - 0.085f * k, w, rng);
        // Eye-shaped loops nested in the middle, each open at the top, and a bar in the smallest.
        for (int k = 0; k < 3; k++)
        {
            float rx = 0.38f - 0.1f * k, ry = 0.2f - 0.055f * k;
            Ellipse(c, 0f, -0.3f, rx, ry, 100f + 6f * k, 440f - 6f * k, w);
        }
        c.Line(-0.08f, -0.3f, 0.08f, -0.3f, w);
        // Curls at the lower sides.
        foreach (float side in new[] { -1f, 1f })
        {
            c.Arc(side * 0.5f, -0.28f, 0.085f, side > 0 ? -70f : 110f, side > 0 ? 170f : 350f, w);
            c.Arc(side * 0.5f, -0.28f, 0.03f, 0f, 360f, w * 0.8f);
        }
        // A row of chevrons along the bottom, between two arcs.
        c.Arc(0, 0, 0.79f, 228f, 312f, w);
        c.Arc(0, 0, 0.66f, 236f, 304f, w);
        for (int k = -2; k <= 2; k++)
        {
            float a = (270f + 13f * k) * Mathf.Deg2Rad, b = (270f + 13f * k + 6.5f) * Mathf.Deg2Rad, a2 = (270f + 13f * k - 6.5f) * Mathf.Deg2Rad;
            c.Line(0.69f * Mathf.Cos(a2), 0.69f * Mathf.Sin(a2), 0.76f * Mathf.Cos(a), 0.76f * Mathf.Sin(a), w * 0.8f);
            c.Line(0.76f * Mathf.Cos(a), 0.76f * Mathf.Sin(a), 0.69f * Mathf.Cos(b), 0.69f * Mathf.Sin(b), w * 0.8f);
        }
        return c;
    }

    // A ring (or its upper half) mirrored left to right, broken into `pieces` per side with small gaps. The gap at the
    // top spans `topGap` degrees; the arc runs down to `reach` degrees from the top on each side.
    private static void Broken(Canvas c, float r, float w, float topGap, float reach, System.Random rng, int pieces, bool lower = true)
    {
        float from = topGap * 0.5f, to = lower ? reach : Mathf.Min(reach, 88f);
        float span = to - from, at = from;
        for (int p = 0; p < pieces; p++)
        {
            float len = span / pieces * (0.7f + 0.5f * (float)rng.NextDouble());
            float end = Mathf.Min(to, at + len), gap = 4f + 5f * (float)rng.NextDouble();
            if (p == pieces - 1) end = to;
            if (end - at > 2f)
            {
                // Measured from the top: right side is 90 - angle, the left mirrors it.
                c.Arc(0, 0, r, 90f - end, 90f - at, w);
                c.Arc(0, 0, r, 90f + at, 90f + end, w);
            }
            at = end + gap;
            if (at >= to) break;
        }
    }

    // A ring's lower sides, mirrored: from just under the middle band round to where the bottom chevrons start.
    private static void LowerSides(Canvas c, float r, float w, System.Random rng)
    {
        // Degrees below level where the arc breaks; angles run anticlockwise from the right, the left side mirrors.
        float split = 18f + 16f * (float)rng.NextDouble();
        c.Arc(0, 0, r, -split + 3f, -6f, w);
        c.Arc(0, 0, r, -46f, -split - 3f, w);
        c.Arc(0, 0, r, 186f, 180f + split - 3f, w);
        c.Arc(0, 0, r, 180f + split + 3f, 226f, w);
    }

    // Part of an ellipse, as a polyline, from one angle to another (degrees, 0 to the right, anticlockwise).
    private static void Ellipse(Canvas c, float cx, float cy, float rx, float ry, float fromDeg, float toDeg, float w)
    {
        var pts = new System.Collections.Generic.List<Vector2>();
        for (int s = 0; s <= 64; s++)
        {
            float a = Mathf.Lerp(fromDeg, toDeg, s / 64f) * Mathf.Deg2Rad;
            pts.Add(new Vector2(cx + rx * Mathf.Cos(a), cy + ry * Mathf.Sin(a)));
        }
        c.Polyline(pts, w);
    }

    // Ground split by a blow from above (a pick slammed down): jagged cracks running out from the middle, thinning as
    // they go, some forking, over a scuffed patch.
    public static Canvas CracksDrawing()
    {
        var c = new Canvas(512);
        var rng = new System.Random(7);
        c.Disc(0, 0, 0.35f, 0.25f, 0.5f);
        for (int k = 0; k < 9; k++)
        {
            float a = (k + (float)rng.NextDouble() * 0.6f) / 9f * 2f * Mathf.PI;
            Crack(c, rng, 0f, 0f, a, 0.55f + 0.4f * (float)rng.NextDouble(), 0.045f, 2);
        }
        return c;
    }

    // One crack from (x, y) along angle a, `length` long, `width` at its start, wandering and forking `forks` deep.
    private static void Crack(Canvas c, System.Random rng, float x, float y, float a, float length, float width, int forks)
    {
        const int steps = 6;
        for (int i = 0; i < steps; i++)
        {
            a += ((float)rng.NextDouble() - 0.5f) * 0.9f;
            float step = length / steps, w = width * (1f - i / (float)steps) + 0.006f;
            float nx = x + Mathf.Cos(a) * step, ny = y + Mathf.Sin(a) * step;
            c.Line(x, y, nx, ny, w);
            x = nx;
            y = ny;
            if (forks > 0 && i >= 1 && i <= 3 && rng.NextDouble() < 0.35)
                Crack(c, rng, x, y, a + (rng.NextDouble() < 0.5 ? -1f : 1f) * (0.5f + 0.4f * (float)rng.NextDouble()), length * 0.45f, w * 0.8f, forks - 1);
        }
    }

    public static Texture2D Scorch(string design)
    {
        if (IsRune(design, out int rune))
        {
            MakeRune(rune);
            return _runes[rune];
        }
        Make(design);
        return design == BifrostName ? _bifrost : design == CracksName ? _cracks : _knot;
    }

    public static Texture2D Lines(string design)
    {
        if (IsRune(design, out int rune))
        {
            MakeRune(rune);
            return _runeLines[rune];
        }
        Make(design);
        return design == BifrostName ? _bifrostLines : design == CracksName ? _cracksLines : _knotLines;
    }

    // Both textures of a design, drawn once (warmed at start, one a frame).
    public static void Make(string design)
    {
        if (IsRune(design, out int rune)) MakeRune(rune);
        else if (design == BifrostName)
        {
            if (_bifrost != null) return;
            var c = BifrostDrawing();
            _bifrost = c.Scorched("Runeworks scorch bifrost", 11);
            _bifrostLines = c.ToTexture("Runeworks scorch bifrost lines");
        }
        else if (design == CracksName)
        {
            if (_cracks != null) return;
            var c = CracksDrawing();
            _cracks = c.Scorched("Runeworks scorch cracks", 13);
            _cracksLines = c.ToTexture("Runeworks scorch cracks lines");
        }
        else
        {
            if (_knot != null) return;
            var c = KnotDrawing();
            _knot = c.Scorched("Runeworks scorch knot", 5);
            _knotLines = c.ToTexture("Runeworks scorch knot lines");
        }
    }
}
