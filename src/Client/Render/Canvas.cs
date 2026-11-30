using System;
using UnityEngine;

namespace Runeworks;

// A small drawing surface for the textures effects use: smooth lines, rings, arcs and dots into an alpha buffer, a
// soft glow around them, then a white texture (effects tint it). Coordinates run from -1 to 1 across the square.
internal sealed class Canvas
{
    private readonly int _size;
    private readonly float[] _a;

    public Canvas(int size)
    {
        _size = size;
        _a = new float[size * size];
    }

    // Pixels per canvas unit. The square keeps a 6% margin so nothing reaches its edge, where clamping (and the smaller
    // mip levels) would smear it across a disc drawn larger than the design.
    private float Unit => 0.47f * (_size - 1);
    private float Px(float u) => (_size - 1) * 0.5f + u * Unit;

    // Width is in canvas units (2 = the whole square).
    public void Line(float x1, float y1, float x2, float y2, float width, float alpha = 1f)
    {
        float ax = Px(x1), ay = Px(y1), bx = Px(x2), by = Px(y2);
        float half = width * 0.5f * Unit;
        int minX = Mathf.Max(0, (int)(Mathf.Min(ax, bx) - half - 2)), maxX = Mathf.Min(_size - 1, (int)(Mathf.Max(ax, bx) + half + 2));
        int minY = Mathf.Max(0, (int)(Mathf.Min(ay, by) - half - 2)), maxY = Mathf.Min(_size - 1, (int)(Mathf.Max(ay, by) + half + 2));
        float dx = bx - ax, dy = by - ay, len2 = Mathf.Max(dx * dx + dy * dy, 1e-6f);
        for (int y = minY; y <= maxY; y++)
        for (int x = minX; x <= maxX; x++)
        {
            float t = Mathf.Clamp01(((x - ax) * dx + (y - ay) * dy) / len2);
            float px = ax + t * dx - x, py = ay + t * dy - y;
            Put(x, y, Mathf.Clamp01(half + 0.5f - Mathf.Sqrt(px * px + py * py)) * alpha);
        }
    }

    public void Ring(float cx, float cy, float r, float width, float alpha = 1f) => Arc(cx, cy, r, 0f, 360f, width, alpha);

    public void Arc(float cx, float cy, float r, float fromDeg, float toDeg, float width, float alpha = 1f)
    {
        float pcx = Px(cx), pcy = Px(cy), pr = r * Unit, half = width * 0.5f * Unit;
        int min = (int)(-pr - half - 2), max = (int)(pr + half + 2);
        bool full = toDeg - fromDeg >= 359.9f;
        for (int y = Mathf.Max(0, (int)pcy + min); y <= Mathf.Min(_size - 1, (int)pcy + max); y++)
        for (int x = Mathf.Max(0, (int)pcx + min); x <= Mathf.Min(_size - 1, (int)pcx + max); x++)
        {
            float ox = x - pcx, oy = y - pcy;
            if (!full)
            {
                float a = Mathf.Atan2(oy, ox) * Mathf.Rad2Deg;
                if (!Within(a, fromDeg, toDeg)) continue;
            }
            float d = Mathf.Abs(Mathf.Sqrt(ox * ox + oy * oy) - pr);
            Put(x, y, Mathf.Clamp01(half + 0.5f - d) * alpha);
        }
    }

    private static bool Within(float a, float from, float to)
    {
        float span = to - from;
        float rel = Mathf.Repeat(a - from, 360f);
        return rel <= span;
    }

    public void Dot(float cx, float cy, float r, float alpha = 1f) => Disc(cx, cy, r, 0f, alpha);

    // A filled disc with a soft edge (softness in canvas units).
    public void Disc(float cx, float cy, float r, float softness, float alpha = 1f)
    {
        float pcx = Px(cx), pcy = Px(cy), pr = r * Unit, soft = Mathf.Max(0.5f, softness * Unit);
        int min = (int)(-pr - soft - 2), max = (int)(pr + soft + 2);
        for (int y = Mathf.Max(0, (int)pcy + min); y <= Mathf.Min(_size - 1, (int)pcy + max); y++)
        for (int x = Mathf.Max(0, (int)pcx + min); x <= Mathf.Min(_size - 1, (int)pcx + max); x++)
        {
            float d = Mathf.Sqrt((x - pcx) * (x - pcx) + (y - pcy) * (y - pcy));
            Put(x, y, Mathf.Clamp01((pr + soft - d) / (2f * soft)) * alpha);
        }
    }

    // A regular polygon or star polygon: `points` corners, joining every `step`th (5/2 is a pentagram).
    public void Star(float cx, float cy, float r, int points, int step, float rotationDeg, float width, float alpha = 1f)
    {
        for (int i = 0; i < points; i++)
        {
            float a1 = (rotationDeg + 360f * i / points) * Mathf.Deg2Rad, a2 = (rotationDeg + 360f * ((i + step) % points) / points) * Mathf.Deg2Rad;
            Line(cx + r * Mathf.Cos(a1), cy + r * Mathf.Sin(a1), cx + r * Mathf.Cos(a2), cy + r * Mathf.Sin(a2), width, alpha);
        }
    }

    // Erase: lines and polylines take away instead of adding (for the gaps where a knot band passes under another).
    public bool Erasing;

    private void Put(int x, int y, float a)
    {
        int i = y * _size + x;
        if (Erasing) _a[i] = Mathf.Min(_a[i], 1f - a);
        else if (a > _a[i]) _a[i] = a;
    }

    public void Polyline(System.Collections.Generic.IList<Vector2> points, float width, float alpha = 1f)
    {
        for (int i = 1; i < points.Count; i++) Line(points[i - 1].x, points[i - 1].y, points[i].x, points[i].y, width, alpha);
    }

    // Adds a soft glow round everything drawn so far (blur radius in pixels, strength 0-1).
    public void Glow(int radius, float strength)
    {
        var blurred = (float[])_a.Clone();
        var tmp = new float[_a.Length];
        for (int pass = 0; pass < 3; pass++)
        {
            Blur(blurred, tmp, radius, true);
            Blur(tmp, blurred, radius, false);
        }
        for (int i = 0; i < _a.Length; i++) _a[i] = Mathf.Max(_a[i], Mathf.Min(1f, blurred[i] * strength * 2.2f));
    }

    private void Blur(float[] src, float[] dst, int r, bool horizontal)
    {
        float inv = 1f / (2 * r + 1);
        for (int line = 0; line < _size; line++)
        {
            float sum = 0;
            for (int k = -r; k <= r; k++) sum += src[Index(line, Mathf.Clamp(k, 0, _size - 1), horizontal)];
            for (int p = 0; p < _size; p++)
            {
                dst[Index(line, p, horizontal)] = sum * inv;
                int add = Mathf.Min(_size - 1, p + r + 1), sub = Mathf.Max(0, p - r);
                sum += src[Index(line, add, horizontal)] - src[Index(line, sub, horizontal)];
            }
        }
    }

    private int Index(int line, int p, bool horizontal) => horizontal ? line * _size + p : p * _size + line;

    // The drawing burnt into a surface: near-black char where it was drawn, a sooty brown halo round it, both mottled.
    // Alpha-blended (it darkens what's under it), so it reads in daylight and simply goes dark at night.
    public Texture2D Scorched(string name, int seed)
    {
        var px = ScorchedPixels(seed);
        var tex = new Texture2D(_size, _size, TextureFormat.RGBA32, true)
        {
            name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4,
            hideFlags = HideFlags.DontUnloadUnusedAsset,
        };
        tex.SetPixels32(px);
        tex.Apply(true, true);
        return tex;
    }

    public int Size => _size;
    public float[] Alpha => _a;

    // Scorched's pixels (no Unity objects: it can run off the main thread).
    public Color32[] ScorchedPixels(int seed)
    {
        var halo = (float[])_a.Clone();
        var tmp = new float[_a.Length];
        int r = Mathf.Max(2, _size / 90);
        for (int pass = 0; pass < 3; pass++)
        {
            Blur(halo, tmp, r, true);
            Blur(tmp, halo, r, false);
        }
        var px = new Color32[_a.Length];
        float cell = _size / 24f;
        for (int y = 0; y < _size; y++)
        for (int x = 0; x < _size; x++)
        {
            int i = y * _size + x;
            float n = 0.55f * Noise(x / cell, y / cell, seed) + 0.3f * Noise(x / (cell * 0.4f), y / (cell * 0.4f), seed + 7) + 0.15f;
            float core = _a[i], soot = Mathf.Clamp01(halo[i] * 1.6f) * (0.35f + 0.5f * n);
            float a = Mathf.Max(core * (0.82f + 0.18f * n), soot * 0.75f);
            float t = core > 0.001f ? core / (core + soot + 0.0001f) : 0f;
            // Char is black with a little warmth; soot is a dark brown.
            float red = Mathf.Lerp(0.16f, 0.035f, t), green = Mathf.Lerp(0.1f, 0.028f, t), blue = Mathf.Lerp(0.05f, 0.022f, t);
            px[i] = new Color32((byte)(red * 255f), (byte)(green * 255f), (byte)(blue * 255f), (byte)(Mathf.Clamp01(a) * 255f));
        }
        for (int i = 0; i < _size; i++)
            px[i].a = px[(_size - 1) * _size + i].a = px[i * _size].a = px[i * _size + _size - 1].a = 0;
        return px;
    }

    // Smooth value noise, 0 to 1.
    private static float Noise(float x, float y, int seed)
    {
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        float a = Hash(x0, y0, seed), b = Hash(x0 + 1, y0, seed), c = Hash(x0, y0 + 1, seed), d = Hash(x0 + 1, y0 + 1, seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }

    private static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 2147483647);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0xFFFFFF;
        }
    }

    // White, with the drawing as alpha. Clamped, mipmapped, trilinear: it's seen at a slant on the ground.
    public Texture2D ToTexture(string name)
    {
        var px = new Color32[_a.Length];
        for (int i = 0; i < _a.Length; i++) px[i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(_a[i]) * 255f));
        // And a clear border, whatever glow reached it.
        for (int i = 0; i < _size; i++)
            px[i].a = px[(_size - 1) * _size + i].a = px[i * _size].a = px[i * _size + _size - 1].a = 0;
        var tex = new Texture2D(_size, _size, TextureFormat.RGBA32, true)
        {
            name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4,
            hideFlags = HideFlags.DontUnloadUnusedAsset,
        };
        tex.SetPixels32(px);
        tex.Apply(true, true);
        return tex;
    }
}
