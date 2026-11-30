using System;
using System.Collections.Generic;
using UnityEngine;

namespace Runeworks;

// The Elder Futhark as strokes, and the rune circle designs built from them. Each design is drawn once into a
// texture the first time it's needed and kept for the session.
internal static class Runes
{
    // Each rune: line segments (x1, y1, x2, y2) in a unit box, y up.
    private static readonly float[][] Futhark =
    {
        new[] { .35f, 0f, .35f, 1f, .35f, .55f, .8f, .8f, .35f, .8f, .8f, 1f },                       // fehu
        new[] { .3f, 0f, .3f, 1f, .3f, 1f, .75f, .75f, .75f, .75f, .75f, 0f },                          // uruz
        new[] { .3f, 0f, .3f, 1f, .3f, .75f, .7f, .5f, .7f, .5f, .3f, .25f },                           // thurisaz
        new[] { .35f, 0f, .35f, 1f, .35f, 1f, .75f, .8f, .35f, .75f, .75f, .55f },                      // ansuz
        new[] { .3f, 0f, .3f, 1f, .3f, 1f, .72f, .8f, .72f, .8f, .3f, .55f, .3f, .55f, .72f, 0f },      // raido
        new[] { .65f, 1f, .3f, .5f, .3f, .5f, .65f, 0f },                                               // kaunan
        new[] { .2f, 0f, .8f, 1f, .2f, 1f, .8f, 0f },                                                   // gebo
        new[] { .3f, 0f, .3f, 1f, .3f, 1f, .72f, .8f, .72f, .8f, .3f, .6f },                            // wunjo
        new[] { .25f, 0f, .25f, 1f, .75f, 0f, .75f, 1f, .25f, .65f, .75f, .35f },                       // hagalaz
        new[] { .5f, 0f, .5f, 1f, .3f, .65f, .7f, .35f },                                               // naudiz
        new[] { .5f, 0f, .5f, 1f },                                                                     // isaz
        new[] { .45f, .85f, .2f, .6f, .2f, .6f, .45f, .35f, .55f, .65f, .8f, .4f, .8f, .4f, .55f, .15f }, // jera
        new[] { .5f, 0f, .5f, 1f, .5f, 1f, .75f, .8f, .5f, 0f, .25f, .2f },                             // eihwaz
        new[] { .3f, 0f, .3f, 1f, .3f, 1f, .7f, .8f, .3f, 0f, .7f, .2f, .7f, .8f, .7f, .65f, .7f, .2f, .7f, .35f }, // perth
        new[] { .5f, 0f, .5f, 1f, .5f, .6f, .2f, .95f, .5f, .6f, .8f, .95f },                           // algiz
        new[] { .65f, 1f, .3f, .65f, .3f, .65f, .7f, .35f, .7f, .35f, .35f, 0f },                       // sowilo
        new[] { .5f, 0f, .5f, 1f, .5f, 1f, .2f, .7f, .5f, 1f, .8f, .7f },                               // tiwaz
        new[] { .3f, 0f, .3f, 1f, .3f, 1f, .7f, .75f, .7f, .75f, .3f, .5f, .3f, .5f, .7f, .25f, .7f, .25f, .3f, 0f }, // berkanan
        new[] { .25f, 0f, .25f, 1f, .75f, 0f, .75f, 1f, .25f, 1f, .5f, .7f, .5f, .7f, .75f, 1f },       // ehwaz
        new[] { .25f, 0f, .25f, 1f, .75f, 0f, .75f, 1f, .25f, 1f, .75f, .6f, .75f, 1f, .25f, .6f },     // mannaz
        new[] { .35f, 0f, .35f, 1f, .35f, 1f, .7f, .75f },                                              // laguz
        new[] { .5f, 1f, .75f, .5f, .75f, .5f, .5f, 0f, .5f, 0f, .25f, .5f, .25f, .5f, .5f, 1f },       // ingwaz
        new[] { .2f, 0f, .2f, 1f, .8f, 0f, .8f, 1f, .2f, 1f, .8f, 0f, .2f, 0f, .8f, 1f },               // dagaz
        new[] { .5f, 1f, .8f, .65f, .8f, .65f, .5f, .3f, .5f, .3f, .2f, .65f, .2f, .65f, .5f, 1f, .4f, .42f, .2f, 0f, .6f, .42f, .8f, 0f }, // othala
    };

    public static int Count => Futhark.Length;

    // Draws a rune centred at (cx, cy), `height` tall, turned `angle` degrees (0 is upright).
    public static void Glyph(Canvas c, int rune, float cx, float cy, float height, float angle, float width)
    {
        var s = Futhark[((rune % Count) + Count) % Count];
        float cos = Mathf.Cos(angle * Mathf.Deg2Rad), sin = Mathf.Sin(angle * Mathf.Deg2Rad);
        Vector2 P(float x, float y)
        {
            float lx = (x - 0.5f) * height, ly = (y - 0.5f) * height;
            return new Vector2(cx + lx * cos - ly * sin, cy + lx * sin + ly * cos);
        }
        for (int i = 0; i + 3 < s.Length; i += 4)
        {
            var a = P(s[i], s[i + 1]);
            var b = P(s[i + 2], s[i + 3]);
            c.Line(a.x, a.y, b.x, b.y, width);
        }
    }

    // A ring of runes between two radii, each standing out from the centre.
    internal static void Band(Canvas c, float radius, float height, int count, int seed, float width)
    {
        var rng = new System.Random(seed);
        for (int i = 0; i < count; i++)
        {
            float deg = 90f - 360f * i / count;
            float a = deg * Mathf.Deg2Rad;
            Glyph(c, seed == 0 ? i : rng.Next(Count), radius * Mathf.Cos(a), radius * Mathf.Sin(a), height, deg - 90f, width);
        }
    }

    private static readonly Dictionary<string, Texture2D> Circles = new();

    public static readonly string[] Designs = { "futhark", "heimdall", "valknut", "star6", "star8", "compass", "spiral", "frost" };

    private static string Known(string design) =>
        Array.IndexOf(Designs, (design ?? "").ToLowerInvariant()) >= 0 ? design.ToLowerInvariant() : "futhark";

    // A rune circle design as a texture (an unknown name gets "futhark"). Drawn now if Warm hasn't got to it yet.
    public static Texture2D Circle(string design)
    {
        design = Known(design);
        if (Circles.TryGetValue(design, out var t) && t != null) return t;
        return Circles[design] = Draw(design).ToTexture("Runeworks circle " + design);
    }

    // Drawing every design takes a while, so it's done on a worker thread at start (pure maths, no Unity objects);
    // the main thread then turns one finished drawing a frame into a texture.
    private static readonly System.Collections.Concurrent.ConcurrentQueue<(string design, Canvas canvas)> Drawn = new();

    public static void Prewarm() => System.Threading.Tasks.Task.Run(() =>
    {
        foreach (var d in Designs)
        {
            try
            {
                Drawn.Enqueue((d, Draw(d)));
            }
            catch (Exception e)
            {
                Core.Log.Warning($"Drawing rune design {d} failed: {e.Message}");
            }
        }
    });

    public static void Warm()
    {
        if (!Drawn.TryDequeue(out var next)) return;
        if (!Circles.ContainsKey(next.design)) Circles[next.design] = next.canvas.ToTexture("Runeworks circle " + next.design);
    }

    private static Canvas Draw(string design)
    {
        var c = new Canvas(512);
        const float w = 0.012f;
        bool runeBand = design != "frost";
        c.Ring(0, 0, 0.965f, w * 1.4f);
        c.Ring(0, 0, 0.93f, w * 0.7f);
        if (runeBand)
        {
            Band(c, 0.84f, 0.1f, 24, 0, w);
            c.Ring(0, 0, 0.745f, w);
        }
        switch (design)
        {
            case "futhark":
                c.Star(0, 0, 0.72f, 4, 1, 0f, w);
                c.Star(0, 0, 0.72f, 4, 1, 45f, w);
                c.Ring(0, 0, 0.36f, w);
                c.Star(0, 0, 0.36f, 8, 3, 22.5f, w * 0.8f);
                c.Ring(0, 0, 0.1f, w);
                break;
            case "heimdall":
                // Eight staves out from a small ring, each ending differently (vegvisir style), and a bridge of arcs.
                c.Ring(0, 0, 0.12f, w);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * 45f * Mathf.Deg2Rad, cos = Mathf.Cos(a), sin = Mathf.Sin(a);
                    c.Line(0.12f * cos, 0.12f * sin, 0.66f * cos, 0.66f * sin, w * 1.2f);
                    float ex = 0.66f * cos, ey = 0.66f * sin, px = -sin, py = cos;
                    switch (i % 4)
                    {
                        case 0: c.Line(ex + px * 0.07f, ey + py * 0.07f, ex - px * 0.07f, ey - py * 0.07f, w); break;
                        case 1: c.Ring(ex, ey, 0.04f, w); break;
                        case 2:
                            c.Line(ex, ey, ex + (cos + px) * 0.06f, ey + (sin + py) * 0.06f, w);
                            c.Line(ex, ey, ex + (cos - px) * 0.06f, ey + (sin - py) * 0.06f, w);
                            break;
                        default:
                            c.Line(0.45f * cos + px * 0.05f, 0.45f * sin + py * 0.05f, 0.45f * cos - px * 0.05f, 0.45f * sin - py * 0.05f, w);
                            c.Line(ex + px * 0.05f, ey + py * 0.05f, ex - px * 0.05f, ey - py * 0.05f, w);
                            break;
                    }
                }
                for (int k = 0; k < 3; k++) c.Arc(0, 0, 0.5f + 0.06f * k, 20f + 90f * k, 70f + 90f * k, w * 0.8f);
                break;
            case "valknut":
                for (int k = 0; k < 3; k++)
                {
                    float off = 90f + 120f * k, ox = 0.16f * Mathf.Cos(off * Mathf.Deg2Rad), oy = 0.16f * Mathf.Sin(off * Mathf.Deg2Rad);
                    c.Star(ox, oy, 0.5f, 3, 1, 90f + 40f * k, w * 1.3f);
                }
                c.Ring(0, 0, 0.62f, w * 0.7f);
                break;
            case "star6":
                c.Star(0, 0, 0.7f, 6, 2, 90f, w * 1.2f);
                for (int i = 0; i < 6; i++)
                {
                    float a = (90f + 60f * i) * Mathf.Deg2Rad;
                    c.Ring(0.7f * Mathf.Cos(a), 0.7f * Mathf.Sin(a), 0.045f, w);
                }
                c.Ring(0, 0, 0.4f, w);
                c.Star(0, 0, 0.4f, 6, 1, 0f, w * 0.8f);
                break;
            case "star8":
                c.Star(0, 0, 0.7f, 8, 3, 22.5f, w * 1.2f);
                c.Ring(0, 0, 0.5f, w * 0.8f);
                c.Star(0, 0, 0.5f, 8, 1, 22.5f, w * 0.8f);
                c.Ring(0, 0, 0.18f, w);
                break;
            case "compass":
                for (int i = 0; i < 8; i++)
                {
                    float a = i * 45f * Mathf.Deg2Rad, len = i % 2 == 0 ? 0.7f : 0.45f;
                    float cos = Mathf.Cos(a), sin = Mathf.Sin(a), px = -sin * 0.07f, py = cos * 0.07f;
                    c.Line(px, py, cos * len, sin * len, w);
                    c.Line(-px, -py, cos * len, sin * len, w);
                }
                c.Ring(0, 0, 0.3f, w * 0.8f);
                for (int i = 0; i < 32; i++)
                {
                    float a = i * 11.25f * Mathf.Deg2Rad, r0 = i % 4 == 0 ? 0.66f : 0.7f;
                    c.Line(r0 * Mathf.Cos(a), r0 * Mathf.Sin(a), 0.73f * Mathf.Cos(a), 0.73f * Mathf.Sin(a), w * 0.7f);
                }
                break;
            case "spiral":
                // A triskele: three spirals out from the middle.
                for (int k = 0; k < 3; k++)
                {
                    float baseDeg = 90f + 120f * k;
                    Vector2 prev = Vector2.zero;
                    for (int s = 0; s <= 90; s++)
                    {
                        float t = s / 90f, r = 0.02f + 0.62f * t, deg = baseDeg + 540f * t;
                        var p = new Vector2(r * Mathf.Cos(deg * Mathf.Deg2Rad), r * Mathf.Sin(deg * Mathf.Deg2Rad));
                        if (s > 0) c.Line(prev.x, prev.y, p.x, p.y, w * 1.2f);
                        prev = p;
                    }
                }
                break;
            case "frost":
                // Six branches with side shoots, like a snowflake.
                for (int i = 0; i < 6; i++)
                {
                    float a = (90f + 60f * i) * Mathf.Deg2Rad, cos = Mathf.Cos(a), sin = Mathf.Sin(a);
                    c.Line(0, 0, 0.86f * cos, 0.86f * sin, w * 1.3f);
                    for (int b = 1; b <= 3; b++)
                    {
                        float at = 0.22f * b, len = 0.2f - 0.04f * b;
                        foreach (var side in new[] { 1f, -1f })
                        {
                            float ba = a + side * 50f * Mathf.Deg2Rad;
                            c.Line(at * cos, at * sin, at * cos + len * Mathf.Cos(ba), at * sin + len * Mathf.Sin(ba), w);
                        }
                    }
                }
                c.Star(0, 0, 0.2f, 6, 1, 90f, w);
                break;
        }
        c.Glow(6, 0.55f);
        return c;
    }

    private static Texture2D[] _glyphs;

    // One rune on its own, glowing, for the floating ones.
    public static Texture2D Single(int rune)
    {
        _glyphs ??= new Texture2D[Count];
        rune = ((rune % Count) + Count) % Count;
        if (_glyphs[rune] != null) return _glyphs[rune];
        var c = new Canvas(128);
        Glyph(c, rune, 0, 0, 1.3f, 0f, 0.09f);
        c.Glow(4, 0.6f);
        return _glyphs[rune] = c.ToTexture("Runeworks rune " + rune);
    }
}
