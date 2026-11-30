using System.Collections.Generic;
using UnityEngine;

namespace Runeworks;

// Lightning, drawn here only (moved here from Mjolnir, for any mod): a forked bolt from the sky, a bolt from one point
// to another, arcs crackling round something (a flying hammer's head), and a burst of sparks. Line renderers with jagged points redrawn every few frames, and a short light.
// Every effect ends on its own (or when its flight does) and is destroyed, so nothing builds up.
// Kept cheap for VR: a full (per-pixel) light redraws everything in its range, so only one strike at a time has one;
// crackles and sparks get per-vertex lights. At most MaxStrikes strikes at once, and a crackle is retuned in place
// as its charge grows instead of being rebuilt.
public static class Lightning
{
    private static readonly Color Core = new(0.85f, 0.95f, 1f, 1f);
    private static readonly Color Glow = new(0.45f, 0.75f, 1f, 1f);
    private const float Rejag = 0.06f;
    // A group teleport strikes each player at once; past this the oldest goes. Only one has a per-pixel light.
    private const int MaxStrikes = 8;

    private sealed class Bolt
    {
        public LineRenderer Line;
        public Vector3 From, To;
        public float Spread;
    }

    private sealed class Effect
    {
        public GameObject Root;
        public Light Light;
        public float Intensity;
        public readonly List<Bolt> Bolts = new();
        public float Ends;        // 0: until stopped (a flight's crackle)
        public float NextJag;
        public Transform Follow;  // the hammer head a crackle stays on
        public uint Entity;
        public float Reach = 0.45f;  // how far a crackle's arcs jump out
        public bool Strike;
        public bool Arc;          // a point-to-point bolt, kept while refreshed
        public uint ArcKey;
        public float Refreshed;
    }

    private static readonly List<Effect> Effects = new();
    private static Material _material;

    private static Material Material
    {
        get
        {
            if (_material != null) return _material;
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
            _material = new Material(shader) { hideFlags = HideFlags.DontUnloadUnusedAsset };
            return _material;
        }
    }

    // A forked bolt from high above onto the point.
    public static void Strike(Vector3 at)
    {
        // Too many at once: the oldest goes. Only the first live strike lights the scene fully.
        int strikes = 0, oldest = -1;
        bool lit = false;
        for (int i = 0; i < Effects.Count; i++)
        {
            if (!Effects[i].Strike) continue;
            strikes++;
            if (oldest < 0) oldest = i;
            lit |= Effects[i].Light != null && Effects[i].Light.renderMode != LightRenderMode.ForceVertex;
        }
        if (strikes >= MaxStrikes && oldest >= 0) End(oldest);
        var e = New("Runeworks strike", at, 9f, 14f, 0.5f, perPixel: !lit);
        e.Strike = true;
        var top = at + Vector3.up * 30f + Random.insideUnitSphere * 3f;
        AddBolt(e, top, at, 1.6f, 0.18f, 24);
        for (int i = 0; i < 3; i++)
        {
            var from = Vector3.Lerp(top, at, Random.Range(0.3f, 0.7f));
            AddBolt(e, from, from + Random.insideUnitSphere * 5f + Vector3.down * 3f, 0.8f, 0.07f, 10);
        }
        Effects.Add(e);
    }

    // A burst of short sparks out from the point.
    public static void Shock(Vector3 at)
    {
        var e = New("Runeworks shock", at, 5f, 6f, 0.3f, perPixel: false);
        for (int i = 0; i < 6; i++)
            AddBolt(e, at, at + Random.onUnitSphere * Random.Range(0.6f, 1.3f), 0.25f, 0.05f, 6);
        Effects.Add(e);
    }

    // A bolt between two points (a stream of lightning from a weapon to its target, say), drawn while it's kept up:
    // calling it again with the same key moves its ends; left alone for ArcIdle it ends. Per-vertex light only, at most
    // MaxStrikes at once (the oldest goes).
    public static void Arc(uint key, Vector3 from, Vector3 to)
    {
        Effect e = null;
        int arcs = 0, oldest = -1;
        for (int i = 0; i < Effects.Count; i++)
        {
            if (!Effects[i].Arc) continue;
            if (Effects[i].ArcKey == key && Effects[i].Root != null) e = Effects[i];
            arcs++;
            if (oldest < 0) oldest = i;
        }
        float length = Vector3.Distance(from, to);
        if (e == null)
        {
            if (arcs >= MaxStrikes && oldest >= 0) End(oldest);
            e = New("Runeworks arc", to, 4f, 6f, 0f, perPixel: false);
            e.Arc = true;
            e.ArcKey = key;
            AddBolt(e, from, to, 0.3f, 0.09f, Mathf.Clamp(8 + Mathf.RoundToInt(length * 1.2f), 8, 40));
            for (int i = 0; i < 2; i++) AddBolt(e, from, to, 0.2f, 0.035f, 10);
            Effects.Add(e);
        }
        e.Refreshed = Time.time;
        e.Root.transform.position = to;
        var main = e.Bolts[0];
        main.From = from;
        main.To = to;
        main.Spread = Mathf.Min(1.2f, 0.15f + length * 0.04f);
        // The forks leave the main bolt partway and lick out round the far end.
        for (int i = 1; i < e.Bolts.Count; i++)
        {
            var fork = e.Bolts[i];
            fork.From = Vector3.Lerp(from, to, Random.Range(0.4f, 0.85f));
            fork.To = to + Random.insideUnitSphere * Mathf.Min(1.5f, 0.3f + length * 0.05f);
            fork.Spread = main.Spread * 0.5f;
        }
    }

    public static void StopArc(uint key)
    {
        for (int i = Effects.Count - 1; i >= 0; i--)
            if (Effects[i].Arc && Effects[i].ArcKey == key) End(i);
    }

    private const float ArcIdle = 0.3f;

    // Arcs round the head of a flying or charged hammer until Stop: more, brighter and reaching further with charge (0-1).
    public static void Crackle(uint entity, Transform head, float charge = 0f)
    {
        Effect e = null;
        foreach (var x in Effects)
            if (x.Entity == entity && x.Follow == head && x.Root != null) e = x;
        if (e == null)
        {
            Stop(entity);
            e = New("Runeworks crackle", head.position, 1f, 1f, 0f, perPixel: false);
            e.Follow = head;
            e.Entity = entity;
            Effects.Add(e);
        }
        // Retuned in place: more arcs, brighter and reaching further with charge.
        e.Intensity = 1.5f + 6f * charge;
        e.Light.range = 3f + 5f * charge;
        e.Reach = 0.45f + 0.6f * charge;
        int arcs = 3 + Mathf.RoundToInt(7f * charge);
        while (e.Bolts.Count > arcs)
        {
            var last = e.Bolts[e.Bolts.Count - 1];
            e.Bolts.RemoveAt(e.Bolts.Count - 1);
            if (last.Line != null) Object.Destroy(last.Line.gameObject);
        }
        while (e.Bolts.Count < arcs) AddBolt(e, head.position, head.position, 0.08f, 0.025f, 6);
        foreach (var b in e.Bolts)
        {
            b.Spread = 0.08f + 0.1f * charge;
            b.Line.startWidth = 0.025f + 0.02f * charge;
            b.Line.endWidth = b.Line.startWidth * 0.3f;
        }
    }

    public static void Stop(uint entity)
    {
        for (int i = Effects.Count - 1; i >= 0; i--)
            if (Effects[i].Entity == entity && Effects[i].Follow != null) End(i);
    }

    public static void Tick()
    {
        float now = Time.time;
        for (int i = Effects.Count - 1; i >= 0; i--)
        {
            var e = Effects[i];
            if (e.Root == null || (e.Ends > 0f && now >= e.Ends) || (e.Ends == 0f && e.Follow == null && !e.Arc)
                || (e.Arc && now - e.Refreshed > ArcIdle))
            {
                End(i);
                continue;
            }
            if (e.Follow != null) MoveCrackle(e);
            if (now >= e.NextJag)
            {
                e.NextJag = now + Rejag;
                foreach (var b in e.Bolts) Jag(b);
                if (e.Light != null) e.Light.intensity = e.Intensity * Random.Range(0.4f, 1.2f);
            }
            if (e.Ends > 0f && e.Light != null)
                e.Light.intensity *= Mathf.Clamp01((e.Ends - now) / 0.2f);
        }
    }

    public static void Clear()
    {
        for (int i = Effects.Count - 1; i >= 0; i--) End(i);
    }

    private static void End(int i)
    {
        if (Effects[i].Root != null) Object.Destroy(Effects[i].Root);
        Effects.RemoveAt(i);
    }

    private static Effect New(string name, Vector3 at, float intensity, float range, float seconds, bool perPixel)
    {
        var root = new GameObject(name);
        root.transform.position = at;
        var light = root.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = Glow;
        light.range = range;
        light.intensity = intensity;
        light.shadows = LightShadows.None;
        light.renderMode = perPixel ? LightRenderMode.Auto : LightRenderMode.ForceVertex;
        return new Effect { Root = root, Light = light, Intensity = intensity, Ends = seconds > 0f ? Time.time + seconds : 0f };
    }

    private static void AddBolt(Effect e, Vector3 from, Vector3 to, float spread, float width, int points)
    {
        var go = new GameObject("bolt");
        go.transform.SetParent(e.Root.transform, false);
        var line = go.AddComponent<LineRenderer>();
        line.sharedMaterial = Material;
        line.positionCount = points;
        line.useWorldSpace = true;
        line.startWidth = width;
        line.endWidth = width * 0.3f;
        line.startColor = Core;
        line.endColor = Glow;
        line.numCapVertices = 2;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        var b = new Bolt { Line = line, From = from, To = to, Spread = spread };
        Jag(b);
        e.Bolts.Add(b);
    }

    // Redraws a bolt as a jagged line, widest in the middle.
    private static void Jag(Bolt b)
    {
        int n = b.Line.positionCount;
        var along = b.To - b.From;
        var side = Vector3.Cross(along, Vector3.up);
        if (side.sqrMagnitude < 0.0001f) side = Vector3.Cross(along, Vector3.right);
        side.Normalize();
        var other = Vector3.Cross(along.normalized, side);
        for (int i = 0; i < n; i++)
        {
            float t = n == 1 ? 0f : i / (float)(n - 1);
            float sway = Mathf.Sin(t * Mathf.PI) * b.Spread;
            var p = b.From + along * t + (side * Random.Range(-1f, 1f) + other * Random.Range(-1f, 1f)) * sway;
            b.Line.SetPosition(i, p);
        }
    }

    // Each arc jumps between random points round the head.
    private static void MoveCrackle(Effect e)
    {
        var at = e.Follow.position;
        e.Root.transform.position = at;
        if (Time.time < e.NextJag) return;
        foreach (var b in e.Bolts)
        {
            b.From = at + Random.insideUnitSphere * 0.12f;
            b.To = at + Random.onUnitSphere * Random.Range(0.25f, e.Reach);
        }
    }
}
