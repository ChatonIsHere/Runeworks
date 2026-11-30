using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Runeworks;

// Meshes effects draw on. The ground disc is the "projected" rune circle: a polar grid whose every point is dropped
// onto whatever solid ground is under it (the client has the world's colliders), so a circle lies over slopes, steps
// and roots instead of floating flat or cutting into them.
internal static class Meshes
{
    // What effects lie on under a point: the first solid thing straight down that isn't a player or an item, or the
    // water's surface (`water`, looked up once by the caller) when that's higher: a circle on a river lies on the water.
    public static bool Ground(Vector3 from, float down, out float y, float? water = null)
    {
        bool hit = Solid(from, Vector3.down, down, out float distance);
        y = from.y - distance;
        if (water is { } w && w < from.y && (!hit || w > y))
        {
            y = w;
            return true;
        }
        return hit;
    }

    // The first thing along the ray that isn't a player or an item, and how far.
    public static bool Solid(Vector3 from, Vector3 direction, float length, out float distance) =>
        Spot.Solid(from, direction, length, out distance);

    // A disc of `radius` around `centre` lying on the ground, in the root's local space (the root sits at centre).
    // UVs are filled by SetDiscUVs, so it can turn without being rebuilt.
    public static Mesh GroundDisc(Vector3 centre, float radius, int rings, int segments, out Vector2[] polar)
    {
        var verts = new Vector3[1 + rings * segments];
        polar = new Vector2[verts.Length]; // (r 0-1, angle radians)
        // One water check for the whole disc (a pond is flat); one ground ray per vertex.
        float? water = Spot.WaterSurface(centre, out float w) ? w : null;
        verts[0] = new Vector3(0f, Lift(centre, centre, radius, water), 0f);
        for (int r = 1; r <= rings; r++)
        for (int s = 0; s < segments; s++)
        {
            float t = r / (float)rings, a = 2f * Mathf.PI * s / segments;
            var p = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius * t;
            int i = 1 + (r - 1) * segments + s;
            verts[i] = new Vector3(p.x - centre.x, Lift(p, centre, radius, water), p.z - centre.z);
            polar[i] = new Vector2(t, a);
        }
        var tris = new int[3 * segments * (2 * rings - 1)];
        int k = 0;
        for (int s = 0; s < segments; s++)
        {
            tris[k++] = 0;
            tris[k++] = 1 + (s + 1) % segments;
            tris[k++] = 1 + s;
        }
        for (int r = 1; r < rings; r++)
        for (int s = 0; s < segments; s++)
        {
            int a = 1 + (r - 1) * segments + s, b = 1 + (r - 1) * segments + (s + 1) % segments;
            int c = a + segments, d = b + segments;
            tris[k++] = a; tris[k++] = b; tris[k++] = c;
            tris[k++] = b; tris[k++] = d; tris[k++] = c;
        }
        var mesh = new Mesh { name = "Runeworks ground disc", vertices = verts, triangles = Gentle(verts, tris, 0.45f) };
        mesh.uv = new Vector2[verts.Length];
        mesh.RecalculateBounds();
        return mesh;
    }

    // The triangles that don't span a drop (their corners within `step` metres of each other in height): over a ledge
    // or a wall the disc stops, instead of stretching into a curtain down it.
    private static int[] Gentle(Vector3[] verts, int[] tris, float step)
    {
        var kept = new List<int>(tris.Length);
        for (int i = 0; i < tris.Length; i += 3)
        {
            float a = verts[tris[i]].y, b = verts[tris[i + 1]].y, c = verts[tris[i + 2]].y;
            if (Mathf.Max(a, Mathf.Max(b, c)) - Mathf.Min(a, Mathf.Min(b, c)) > step) continue;
            kept.Add(tris[i]);
            kept.Add(tris[i + 1]);
            kept.Add(tris[i + 2]);
        }
        return kept.ToArray();
    }

    // Height above the centre of the ground under a point, lifted a little off it; the centre's height if there's no
    // ground near (over a drop).
    private static float Lift(Vector3 p, Vector3 centre, float radius, float? water)
    {
        float reach = 2f + radius * 0.6f;
        return (Ground(new Vector3(p.x, centre.y + reach, p.z), reach * 2f, out float y, water) ? y : centre.y) - centre.y + 0.04f;
    }

    // The disc's texture coordinates, turned `turn` radians and scaled (1: the texture fills the disc).
    public static void SetDiscUVs(Mesh mesh, Vector2[] polar, float turn, float scale, Vector2[] buffer)
    {
        for (int i = 0; i < polar.Length; i++)
        {
            float r = polar[i].x / Mathf.Max(0.01f, scale), a = polar[i].y + turn;
            buffer[i] = new Vector2(0.5f + 0.5f * r * Mathf.Cos(a), 0.5f + 0.5f * r * Mathf.Sin(a));
        }
        mesh.uv = buffer;
    }

    // A square in the XZ plane (lying flat), `size` across, centred.
    public static Mesh Flat(float size)
    {
        float h = size * 0.5f;
        return new Mesh
        {
            name = "Runeworks flat",
            vertices = new[] { new Vector3(-h, 0, -h), new Vector3(h, 0, -h), new Vector3(h, 0, h), new Vector3(-h, 0, h) },
            uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) },
            triangles = new[] { 0, 2, 1, 0, 3, 2 },
        };
    }

    // Colours a mesh round its vertical axis through the rainbow: hue by angle, turned by `phase` (0-1 a full turn),
    // mixed `white` of the way to white, each vertex keeping its alpha from `alpha` (null: opaque).
    public static void Rainbow(Mesh mesh, Vector3[] verts, float[] alpha, float phase, float white, Color[] buffer)
    {
        for (int i = 0; i < verts.Length; i++)
        {
            float hue = Mathf.Repeat(Mathf.Atan2(verts[i].z, verts[i].x) / (2f * Mathf.PI) + phase, 1f);
            var c = Color.Lerp(Color.HSVToRGB(hue, 0.9f, 1f), Color.white, white);
            c.a = alpha != null ? alpha[i] : 1f;
            buffer[i] = c;
        }
        mesh.colors = buffer;
    }

    public static float[] Alphas(Mesh mesh) => mesh.colors.Length == mesh.vertexCount ? mesh.colors.Select(c => c.a).ToArray() : null;

    // A square standing up in the XY plane, facing +Z, `size` across, centred.
    public static Mesh Upright(float size)
    {
        float h = size * 0.5f;
        return new Mesh
        {
            name = "Runeworks upright",
            vertices = new[] { new Vector3(-h, -h, 0), new Vector3(h, -h, 0), new Vector3(h, h, 0), new Vector3(-h, h, 0) },
            uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) },
            triangles = new[] { 0, 1, 2, 0, 2, 3 },
        };
    }

    // An open tube from y=0 to y=height, its colour fading from `bottom` to `top` (alpha too). UV u goes round it
    // `wraps` times, v goes up `vTiles` times.
    public static Mesh Tube(float radius, float height, int segments, int rows, Color bottom, Color top, float wraps, float vTiles)
    {
        var verts = new Vector3[(segments + 1) * (rows + 1)];
        var uvs = new Vector2[verts.Length];
        var cols = new Color[verts.Length];
        for (int r = 0; r <= rows; r++)
        for (int s = 0; s <= segments; s++)
        {
            float t = r / (float)rows, a = 2f * Mathf.PI * s / segments;
            int i = r * (segments + 1) + s;
            verts[i] = new Vector3(Mathf.Cos(a) * radius, t * height, Mathf.Sin(a) * radius);
            uvs[i] = new Vector2(wraps * s / segments, vTiles * t);
            // Fade fast near the top, slowly near the ground.
            cols[i] = Color.Lerp(bottom, top, Mathf.Pow(t, 0.6f));
        }
        var tris = new int[6 * segments * rows];
        int k = 0;
        for (int r = 0; r < rows; r++)
        for (int s = 0; s < segments; s++)
        {
            int a = r * (segments + 1) + s, b = a + 1, c = a + segments + 1, d = c + 1;
            tris[k++] = a; tris[k++] = c; tris[k++] = b;
            tris[k++] = b; tris[k++] = c; tris[k++] = d;
        }
        var mesh = new Mesh { name = "Runeworks tube", vertices = verts, uv = uvs, colors = cols, triangles = tris };
        mesh.RecalculateBounds();
        return mesh;
    }
}
