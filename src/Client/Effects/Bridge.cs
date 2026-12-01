using UnityEngine;

namespace Runeworks;

// The Bifrost bridge: a long walkway of rainbow glass in the sky with unseen walls, drawn from above only. The
// colliders exist on each player's game, so players stand on it but dropped items fall through. Place it with
// Fx.Place; it runs along the yaw. Scale: 1 = 8 m wide, 120 m long.
internal sealed class Bridge : Effect
{
    public const float HalfWidth = 4f, HalfLength = 60f;
    // One pane of glass along the bridge, metres.
    private const float Pane = 2f;
    private const float WallHeight = 2.5f;

    protected override void Build()
    {
        float w = HalfWidth * Options.Scale, l = HalfLength * Options.Scale;
        Child("floor", Own(Floor(w, l)), Own(Materials.OneSided(Textures.BridgeGlass)), new Vector3(0f, 0.02f, 0f));
        // Players only stand on the ground layers, so the floor and walls go on "Ground".
        int ground = LayerMask.NameToLayer("Ground");
        Box(ground, new Vector3(0f, -0.2f, 0f), new Vector3(2f * w, 0.4f, 2f * l));
        Box(ground, new Vector3(-w + 0.15f, WallHeight / 2f, 0f), new Vector3(0.3f, WallHeight, 2f * l));
        Box(ground, new Vector3(w - 0.15f, WallHeight / 2f, 0f), new Vector3(0.3f, WallHeight, 2f * l));
        Box(ground, new Vector3(0f, WallHeight / 2f, -l + 0.15f), new Vector3(2f * w, WallHeight, 0.3f));
        Box(ground, new Vector3(0f, WallHeight / 2f, l - 0.15f), new Vector3(2f * w, WallHeight, 0.3f));
    }

    private void Box(int layer, Vector3 centre, Vector3 size)
    {
        var go = new GameObject("collider") { layer = layer >= 0 ? layer : 0 };
        go.transform.SetParent(Root.transform, false);
        go.transform.localPosition = centre;
        go.AddComponent<BoxCollider>().size = size;
    }

    // The floor facing up: the rainbow runs across it, and the panes repeat along it.
    private static Mesh Floor(float w, float l)
    {
        var mesh = new Mesh
        {
            name = "Runeworks bridge floor",
            vertices = new[] { new Vector3(-w, 0f, -l), new Vector3(w, 0f, -l), new Vector3(w, 0f, l), new Vector3(-w, 0f, l) },
            uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 2f * l / Pane), new Vector2(0f, 2f * l / Pane) },
            // Clockwise seen from above, so the face points up.
            triangles = new[] { 0, 2, 1, 0, 3, 2 },
        };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
