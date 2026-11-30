using UnityEngine;

namespace Runeworks;

// The Bifrost hall: a rainbow glass floor in the sky with unseen walls, drawn from above only. The colliders exist
// on each player's game, so players stand on it but dropped items fall through. Place it with Fx.Place. Scale: 1 = 9 m radius.
internal sealed class Hall : Effect
{
    public const float Radius = 9f;
    private const int Walls = 32;

    protected override void Build()
    {
        float r = Radius * Options.Scale;
        Child("floor", Own(Disc(r, 64)), Own(Materials.OneSided(Textures.Glass)), new Vector3(0f, 0.02f, 0f));
        // Players only stand on the ground layers, so the floor and walls go on "Ground".
        int ground = LayerMask.NameToLayer("Ground");
        var floor = new GameObject("floor collider") { layer = ground >= 0 ? ground : 0 };
        floor.transform.SetParent(Root.transform, false);
        var box = floor.AddComponent<BoxCollider>();
        box.size = new Vector3(2f * r, 0.4f, 2f * r);
        box.center = new Vector3(0f, -0.2f, 0f);
        // A ring of wall pieces, 2.5 m high, just inside the rim.
        float width = 2f * r * Mathf.Sin(Mathf.PI / Walls) * 1.1f;
        for (int i = 0; i < Walls; i++)
        {
            float a = 2f * Mathf.PI * i / Walls;
            var wall = new GameObject("wall") { layer = floor.layer };
            wall.transform.SetParent(Root.transform, false);
            wall.transform.localPosition = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (r - 0.2f) + Vector3.up * 1.25f;
            wall.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg + 90f, 0f);
            wall.AddComponent<BoxCollider>().size = new Vector3(width, 2.5f, 0.3f);
        }
    }

    // A flat disc facing up, the texture laid across it.
    private static Mesh Disc(float radius, int segments)
    {
        var verts = new Vector3[segments + 1];
        var uv = new Vector2[segments + 1];
        var tris = new int[segments * 3];
        uv[0] = new Vector2(0.5f, 0.5f);
        for (int i = 0; i < segments; i++)
        {
            float a = 2f * Mathf.PI * i / segments, c = Mathf.Cos(a), s = Mathf.Sin(a);
            verts[i + 1] = new Vector3(c * radius, 0f, s * radius);
            uv[i + 1] = new Vector2(0.5f + 0.5f * c, 0.5f + 0.5f * s);
            // Clockwise seen from above, so the face points up.
            tris[i * 3] = 0;
            tris[i * 3 + 1] = 1 + (i + 1) % segments;
            tris[i * 3 + 2] = 1 + i;
        }
        var mesh = new Mesh { name = "Runeworks hall floor", vertices = verts, uv = uv, triangles = tris };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
