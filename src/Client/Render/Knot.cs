using System.Collections.Generic;
using UnityEngine;

namespace Runeworks;

// Knotwork drawn as woven bands: each band passes over, then under, then over the bands it crosses, with a gap either
// side of the band on top. The designs are traditional (the triquetra is centuries old), drawn from geometry.
internal static class Knot
{
    // A triquetra (three pointed lobes, one pointing up) interlaced with a circle. tip: how far the lobe tips reach
    // from the middle (canvas units); band: band width; gap: the gap either side of a band where another passes over.
    public static void Triquetra(Canvas c, float tip, float band, float gap, bool ring = true)
    {
        var knot = TriquetraPath(tip);
        var strands = new List<List<Vector2>> { knot };
        if (ring) strands.Add(CirclePath(tip * 0.74f, 240));
        Weave(c, strands, band, gap);
    }

    // The triquetra as one closed path: three circles of radius R whose centres sit on an equilateral triangle (each
    // passes through the other two centres); each contributes the half of itself that lies inside the other two.
    private static List<Vector2> TriquetraPath(float tip)
    {
        float d = tip * 0.5f, r = d * Mathf.Sqrt(3f);
        var centres = new Vector2[3];
        for (int k = 0; k < 3; k++)
        {
            float a = (270f + 120f * k) * Mathf.Deg2Rad;
            centres[k] = new Vector2(d * Mathf.Cos(a), d * Mathf.Sin(a));
        }
        var arcs = new List<List<Vector2>>();
        for (int i = 0; i < 3; i++)
        {
            var ci = centres[i];
            var cj = centres[(i + 1) % 3];
            var ck = centres[(i + 2) % 3];
            float aj = Mathf.Atan2(cj.y - ci.y, cj.x - ci.x) * Mathf.Rad2Deg, ak = Mathf.Atan2(ck.y - ci.y, ck.x - ci.x) * Mathf.Rad2Deg;
            float from, to;
            if (Mathf.DeltaAngle(aj, ak) > 0f)
            {
                from = aj - 60f;
                to = aj + Mathf.DeltaAngle(aj, ak) + 60f;
            }
            else
            {
                from = ak - 60f;
                to = ak + Mathf.DeltaAngle(ak, aj) + 60f;
            }
            var arc = new List<Vector2>();
            for (int s = 0; s <= 125; s++)
            {
                float a = Mathf.Lerp(from, to, s / 125f) * Mathf.Deg2Rad;
                arc.Add(ci + new Vector2(r * Mathf.Cos(a), r * Mathf.Sin(a)));
            }
            arcs.Add(arc);
        }
        // Join the arcs end to end at the lobe tips.
        var path = new List<Vector2>(arcs[0]);
        arcs.RemoveAt(0);
        while (arcs.Count > 0)
        {
            var last = path[path.Count - 1];
            int best = 0;
            bool reverse = false;
            float bestD = float.MaxValue;
            for (int k = 0; k < arcs.Count; k++)
            {
                float ds = (arcs[k][0] - last).sqrMagnitude, de = (arcs[k][arcs[k].Count - 1] - last).sqrMagnitude;
                if (ds < bestD) { bestD = ds; best = k; reverse = false; }
                if (de < bestD) { bestD = de; best = k; reverse = true; }
            }
            var next = new List<Vector2>(arcs[best]);
            if (reverse) next.Reverse();
            next.RemoveAt(0);
            path.AddRange(next);
            arcs.RemoveAt(best);
        }
        path.RemoveAt(path.Count - 1); // closed: the last point is the first
        return path;
    }

    private static List<Vector2> CirclePath(float radius, int points)
    {
        var path = new List<Vector2>(points);
        for (int s = 0; s < points; s++)
        {
            float a = (90f + 360f * s / points) * Mathf.Deg2Rad;
            path.Add(new Vector2(radius * Mathf.Cos(a), radius * Mathf.Sin(a)));
        }
        return path;
    }

    // How many crossings the last weave found (for checks).
    public static int LastCrossings;

    private struct Crossing
    {
        public Vector2 At;
        public int StrandA, StrandB;
        public float IndexA, IndexB;
        public bool AOver;
    }

    // Draws closed strands as bands, then opens a gap in whichever band goes under at each crossing. Over and under
    // alternate along the first strand (planar curves always allow it); the others follow from it.
    private static void Weave(Canvas c, List<List<Vector2>> strands, float band, float gap)
    {
        var crossings = new List<Crossing>();
        for (int a = 0; a < strands.Count; a++)
        for (int b = a; b < strands.Count; b++)
            Find(strands, a, b, crossings);
        // Every passage through a crossing, in order along each strand, alternates over and under.
        var assigned = new bool[crossings.Count];
        for (int s = 0; s < strands.Count; s++)
        {
            var visits = new List<(float index, int crossing, bool isA)>();
            for (int k = 0; k < crossings.Count; k++)
            {
                if (crossings[k].StrandA == s) visits.Add((crossings[k].IndexA, k, true));
                if (crossings[k].StrandB == s) visits.Add((crossings[k].IndexB, k, false));
            }
            visits.Sort((x, y) => x.index.CompareTo(y.index));
            // Start from a crossing already decided, if this strand has one, so the strands agree.
            int start = visits.FindIndex(v => assigned[v.crossing]);
            bool over;
            if (start < 0)
            {
                start = 0;
                over = true;
            }
            else over = visits[start].isA ? crossings[visits[start].crossing].AOver : !crossings[visits[start].crossing].AOver;
            for (int n = 0; n < visits.Count; n++)
            {
                var v = visits[(start + n) % visits.Count];
                bool thisOver = n % 2 == 0 ? over : !over;
                if (assigned[v.crossing]) continue;
                var cr = crossings[v.crossing];
                cr.AOver = v.isA ? thisOver : !thisOver;
                crossings[v.crossing] = cr;
                assigned[v.crossing] = true;
            }
        }
        LastCrossings = crossings.Count;
        foreach (var s in strands) Closed(c, s, band);
        // The eraser clears the band underneath; the band on top is then drawn back further than the eraser reached,
        // so the eraser's round ends don't nick it.
        float erase = band * 1.1f + gap * 1.5f, redraw = erase + band + gap * 2f;
        foreach (var cr in crossings)
        {
            var strand = strands[cr.AOver ? cr.StrandA : cr.StrandB];
            float index = cr.AOver ? cr.IndexA : cr.IndexB;
            c.Erasing = true;
            c.Polyline(Around(strand, index, erase), band + 2f * gap);
            c.Erasing = false;
            c.Polyline(Around(strand, index, redraw), band);
        }
    }

    private static void Closed(Canvas c, List<Vector2> s, float width)
    {
        c.Polyline(s, width);
        c.Line(s[s.Count - 1].x, s[s.Count - 1].y, s[0].x, s[0].y, width);
    }

    // Where segments of strands a and b cross (for a strand with itself, segments far enough apart along it).
    private static void Find(List<List<Vector2>> strands, int a, int b, List<Crossing> into)
    {
        var sa = strands[a];
        var sb = strands[b];
        int na = sa.Count, nb = sb.Count;
        for (int i = 0; i < na; i++)
        for (int j = a == b ? i + 4 : 0; j < nb; j++)
        {
            if (a == b && (na - (j - i)) < 4) continue; // neighbours across the wrap
            if (!Segments(sa[i], sa[(i + 1) % na], sb[j], sb[(j + 1) % nb], out float t, out float u)) continue;
            var at = Vector2.Lerp(sa[i], sa[(i + 1) % na], t);
            // A tip where two arcs meet isn't a crossing, and a crossing found twice (on a shared point) counts once.
            bool seen = false;
            foreach (var cr in into)
                if ((cr.At - at).sqrMagnitude < 1e-5f) { seen = true; break; }
            if (seen) continue;
            into.Add(new Crossing { At = at, StrandA = a, StrandB = b, IndexA = i + t, IndexB = j + u });
        }
    }

    private static bool Segments(Vector2 p1, Vector2 p2, Vector2 q1, Vector2 q2, out float t, out float u)
    {
        t = u = 0f;
        var r = p2 - p1;
        var s = q2 - q1;
        float den = r.x * s.y - r.y * s.x;
        if (Mathf.Abs(den) < 1e-9f) return false;
        var qp = q1 - p1;
        t = (qp.x * s.y - qp.y * s.x) / den;
        u = (qp.x * r.y - qp.y * r.x) / den;
        // Half-open, so a crossing on a shared point counts once (Find also drops repeats). Tips are joins between
        // neighbouring segments, which Find never pairs.
        return t >= 0f && t < 1f && u >= 0f && u < 1f;
    }

    // The part of a closed strand within `reach` (along it) of a point on it.
    private static List<Vector2> Around(List<Vector2> s, float index, float reach)
    {
        int n = s.Count, i0 = Mathf.FloorToInt(index);
        var piece = new List<Vector2> { Vector2.Lerp(s[i0 % n], s[(i0 + 1) % n], index - i0) };
        float back = 0f, fwd = 0f;
        for (int k = i0; back < reach; k--)
        {
            var p = s[((k % n) + n) % n];
            back += (p - piece[0]).magnitude;
            piece.Insert(0, p);
            if (k < i0 - n) break;
        }
        for (int k = i0 + 1; fwd < reach; k++)
        {
            var p = s[k % n];
            fwd += (p - piece[piece.Count - 1]).magnitude;
            piece.Add(p);
            if (k > i0 + n) break;
        }
        return piece;
    }
}
