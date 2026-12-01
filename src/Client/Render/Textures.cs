using UnityEngine;

namespace Runeworks;

// The plain textures: a soft dot for particles, a ring for shockwaves, and the beam's streaks. Made once.
internal static class Textures
{
    private static Texture2D _soft, _ring, _beam, _spark, _chunk, _glass;

    // Rainbow glass for the Bifrost bridge, one pane of it: the rainbow runs across (red at one edge, violet at the
    // other), a faint seam where panes meet, brighter edges. Mostly see-through. Repeats along the bridge.
    public static Texture2D BridgeGlass
    {
        get
        {
            if (_glass != null) return _glass;
            const int w = 512, h = 128;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                var c = Color.HSVToRGB(u * 0.8f, 0.65f, 1f);
                float edge = Mathf.Clamp01(1f - Mathf.Min(u, 1f - u) / 0.025f);
                float seam = Mathf.Clamp01(1f - Mathf.Min(v, 1f - v) / 0.02f);
                float a = 0.18f + 0.04f * Mathf.Sin(u * 40f + v * 6.283f) + 0.2f * seam + 0.4f * edge;
                px[y * w + x] = new Color32((byte)(c.r * 255f), (byte)(c.g * 255f), (byte)(c.b * 255f), (byte)(Mathf.Clamp01(a) * 255f));
            }
            _glass = Make("Runeworks bridge glass", w, h, px);
            _glass.wrapModeU = TextureWrapMode.Clamp;
            _glass.wrapModeV = TextureWrapMode.Repeat;
            return _glass;
        }
    }

    // Sharp at a distance and at a slant: mipmaps, trilinear and anisotropic filtering.
    private static Texture2D Make(string name, int w, int h, Color32[] px)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, true)
        {
            name = name, filterMode = FilterMode.Trilinear, anisoLevel = 8, hideFlags = HideFlags.DontUnloadUnusedAsset,
        };
        t.SetPixels32(px);
        t.Apply(true, true);
        return t;
    }

    public static Texture2D Soft
    {
        get
        {
            if (_soft != null) return _soft;
            var c = new Canvas(64);
            c.Disc(0, 0, 0.35f, 0.6f);
            return _soft = c.ToTexture("Runeworks soft");
        }
    }

    public static Texture2D Spark
    {
        get
        {
            if (_spark != null) return _spark;
            var c = new Canvas(64);
            c.Disc(0, 0, 0.12f, 0.25f);
            c.Glow(3, 0.7f);
            return _spark = c.ToTexture("Runeworks spark");
        }
    }

    // A hard-edged dot, for clods of earth.
    public static Texture2D Chunk
    {
        get
        {
            if (_chunk != null) return _chunk;
            var c = new Canvas(32);
            c.Disc(0, 0, 0.75f, 0.1f);
            return _chunk = c.ToTexture("Runeworks chunk");
        }
    }

    // A number 0-9, drawn as glowing strokes (a marker's label). Anything else: a dot.
    public static Texture2D Digit(char d)
    {
        if (d < '0' || d > '9') d = '.';
        if (Digits.TryGetValue(d, out var t) && t != null) return t;
        // Seven strokes, like a display: top, top right, bottom right, bottom, bottom left, top left, middle.
        const float x = 0.42f, y = 0.72f;
        var strokes = new (float, float, float, float)[]
        {
            (-x, y, x, y), (x, y, x, 0), (x, 0, x, -y), (-x, -y, x, -y), (-x, 0, -x, -y), (-x, y, -x, 0), (-x, 0, x, 0),
        };
        string[] lit = { "abcdef", "bc", "abged", "abgcd", "fgbc", "afgcd", "afgedc", "abc", "abcdefg", "abcdfg" };
        var c = new Canvas(128);
        if (d >= '0' && d <= '9')
            foreach (char s in lit[d - '0'])
            {
                var (x1, y1, x2, y2) = strokes[s - 'a'];
                c.Line(x1, y1, x2, y2, 0.2f);
            }
        else c.Disc(0, 0, 0.25f, 0.1f);
        c.Glow(4, 0.6f);
        return Digits[d] = c.ToTexture("Runeworks digit " + d);
    }

    private static readonly System.Collections.Generic.Dictionary<char, Texture2D> Digits = new();

    public static Texture2D Ring
    {
        get
        {
            if (_ring != null) return _ring;
            var c = new Canvas(256);
            c.Ring(0, 0, 0.9f, 0.05f);
            c.Ring(0, 0, 0.8f, 0.015f, 0.6f);
            c.Glow(5, 0.7f);
            return _ring = c.ToTexture("Runeworks ring");
        }
    }

    // Faint vertical streaks of different brightness, tiling both ways so it can scroll up the beam (the beam's own
    // vertex colours fade it towards the sky).
    public static Texture2D Beam
    {
        get
        {
            if (_beam != null) return _beam;
            const int w = 64, h = 256;
            var px = new Color32[w * h];
            var rng = new System.Random(7);
            var column = new float[w];
            for (int x = 0; x < w; x++) column[x] = 0.55f + 0.45f * (float)rng.NextDouble();
            for (int x = 0; x < w; x++)
            {
                // Smooth the streaks into each other.
                float v = (column[x] + column[(x + 1) % w] + column[(x + w - 1) % w]) / 3f;
                for (int y = 0; y < h; y++)
                {
                    float t = y / (h - 1f);
                    float wobble = 0.8f + 0.2f * Mathf.Sin(t * Mathf.PI * 2f * 6f + x * 0.7f);
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(v * wobble) * 255f));
                }
            }
            _beam = new Texture2D(w, h, TextureFormat.RGBA32, true)
            {
                name = "Runeworks beam", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontUnloadUnusedAsset,
            };
            _beam.SetPixels32(px);
            _beam.Apply(true, true);
            return _beam;
        }
    }
}
