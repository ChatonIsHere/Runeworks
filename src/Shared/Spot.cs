using System.Linq;
using Alta.Caves;
using Alta.Chunks;
using Alta.Forests;
using UnityEngine;

namespace Runeworks;

// Questions about a point in the world, for effects and for other mods: open sky, a roof, the ground, water, line of
// sight, which area, day or night. Players and items (held, worn or lying about) never count as solid. Both builds;
// main thread only. Water and ground answers need the area loaded where they're asked (always, around players).
public static class Spot
{
    private static readonly RaycastHit[] Hits = new RaycastHit[32];
    private static int _solid = -1, _water = -1;

    // Whatever an ordinary (Default layer) thing would bump into.
    private static int SolidMask
    {
        get
        {
            if (_solid != -1) return _solid;
            int mask = 0;
            for (int l = 0; l < 32; l++)
                if (!Physics.GetIgnoreLayerCollision(0, l)) mask |= 1 << l;
            return _solid = mask & ~WaterMask;
        }
    }

    private static int WaterMask
    {
        get
        {
            if (_water != -1) return _water;
            int layer = LayerMask.NameToLayer("Water");
            return _water = layer < 0 ? 0 : 1 << layer;
        }
    }

    private static bool Ignored(Collider c)
    {
        if (c.GetComponentInParent<PlayerController>() != null) return true;
        var body = c.attachedRigidbody;
        if (body != null && body.GetComponent<Pickup>() != null) return true;
        return c.GetComponentInParent<Pickup>() != null;
    }

    // The first solid thing along the ray, and how far.
    public static bool Solid(Vector3 from, Vector3 direction, float length, out float distance)
    {
        direction = direction.normalized;
        if (!Physics.Raycast(from, direction, out var first, length, SolidMask, QueryTriggerInteraction.Ignore))
        {
            distance = 0f;
            return false;
        }
        if (!Ignored(first.collider))
        {
            distance = first.distance;
            return true;
        }
        int n = Physics.RaycastNonAlloc(from, direction.normalized, Hits, length, SolidMask, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            var h = Hits[i];
            Hits[i] = default;
            if (h.collider == null || h.distance >= best || Ignored(h.collider)) continue;
            best = h.distance;
        }
        distance = best < float.MaxValue ? best : 0f;
        return best < float.MaxValue;
    }

    // Nothing solid straight above (what lightning and a sky beam need).
    public static bool OpenSky(Vector3 at) => !Solid(at, Vector3.up, 300f, out _);

    // How far above the point the first roof, ceiling or overhang is; false when there's open sky.
    public static bool Roof(Vector3 at, out float height) => Solid(at, Vector3.up, 300f, out height);

    // Under a roof within a few metres (a building, a cave, under a bridge).
    public static bool Covered(Vector3 at, float within = 12f) => Roof(at + Vector3.up * 0.2f, out float h) && h <= within;

    // The ground straight below (or at) the point.
    public static bool Ground(Vector3 at, out float y)
    {
        var from = at + Vector3.up * 0.5f;
        bool hit = Solid(from, Vector3.down, 300f, out float d);
        y = from.y - d;
        return hit;
    }

    // Metres between the point and the ground below; float.PositiveInfinity with no ground in 300 m.
    public static float AboveGround(Vector3 at) => Ground(at, out float y) ? Mathf.Max(0f, at.y - y) : float.PositiveInfinity;

    // The water surface at this spot (a river, a lake, the sea), if there's water here at all.
    public static bool WaterSurface(Vector3 at, out float y)
    {
        y = 0f;
        if (WaterMask == 0) return false;
        int n = Physics.RaycastNonAlloc(at + Vector3.up * 50f, Vector3.down, Hits, 150f, WaterMask, QueryTriggerInteraction.Collide);
        float best = float.MinValue;
        for (int i = 0; i < n; i++)
        {
            if (Hits[i].collider != null && Hits[i].point.y > best) best = Hits[i].point.y;
            Hits[i] = default;
        }
        if (best == float.MinValue) return false;
        y = best;
        return true;
    }

    // The point is below a water surface (feet: wading or swimming; a head: underwater).
    public static bool InWater(Vector3 at) => WaterSurface(at, out float y) && y > at.y;

    // How far below the surface the point is; 0 when it isn't in water.
    public static float Depth(Vector3 at) => WaterSurface(at, out float y) ? Mathf.Max(0f, y - at.y) : 0f;

    // Nothing solid between the two points (players and items don't block).
    public static bool CanSee(Vector3 from, Vector3 to)
    {
        var line = to - from;
        return line.sqrMagnitude < 0.0001f || !Solid(from, line, line.magnitude, out _);
    }

    // "overworld", "forest", "cave layer N" (with the layer), or "" outside every known area.
    public static string Area(Vector3 at, out int caveLayer, Chunk chunk = null)
    {
        caveLayer = -1;
        chunk ??= LocationChunkHelper.GetBestContaining(at);
        if (chunk == null) return "";
        if (chunk.ProceduralStreamer is CaveLayerStreamer cave)
        {
            caveLayer = cave.LayerIdentifier;
            return $"cave layer {caveLayer}";
        }
        if (chunk.ProceduralStreamer is ForestChunk forest && forest.Forests.Any(f =>
                f.GetGenerated(isThrowingError: false) is { } g && g.Contains(new Vector2(at.x, at.z))))
            return "forest";
        return LocationChunkHelper.IsInOverworldChunk(at) ? "overworld" : "";
    }

    public static bool InCave(Vector3 at)
    {
        Area(at, out int layer);
        return layer >= 0;
    }

    // The game's clock.
    public static bool IsNight => GameTimeManager.IsNight;

    // 0-1 through the day (the game's own timeline).
    public static float TimeOfDay => GameTimeManager.Instance != null ? GameTimeManager.Instance.CurrentNormalizedTime : 0f;
}
