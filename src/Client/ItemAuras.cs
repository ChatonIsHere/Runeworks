using UnityEngine;

namespace Runeworks;

// Effects that live on an item and go with it: a shimmer running along its edges, sparks crackling off it. Each is
// a looping particle system on the part's largest mesh; Remove() (or the part going) ends it. Client only.
public static class ItemAuras
{
    // A faint shimmer along a part's edges (rainbow: every colour of the Bifrost at once). Null with no mesh, or
    // headless.
    public static ItemAura Shimmer(Transform part, Color colour, bool rainbow = false) =>
        Make(part, "Runeworks shimmer", colour, rainbow, sparks: false);

    // Sparks crackling off a part now and then, drifting up off it: a weapon full of storm. Null with no mesh, or
    // headless.
    public static ItemAura Sparks(Transform part, Color colour) => Make(part, "Runeworks sparks", colour, false, sparks: true);

    private static ItemAura Make(Transform part, string name, Color colour, bool rainbow, bool sparks)
    {
        if (part == null || ApplicationManager.IsHeadless) return null;
        if (Decals.Biggest(part) is not { } found) return null;
        var (b, mesh, t) = found;
        var go = new GameObject(name);
        go.transform.SetParent(t, false);
        var aura = go.AddComponent<ItemAura>();
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        float reach = Vector3.Scale(b.size, t.lossyScale).magnitude;

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        // In the world: in the part's own space they'd shrink with it (some parts are drawn at a tiny scale). A shimmer
        // lives briefly, so it trails a swing only a little.
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = sparks ? new ParticleSystem.MinMaxCurve(0.25f, 0.6f) : new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
        main.startSpeed = sparks ? new ParticleSystem.MinMaxCurve(0.15f, 0.5f) : new ParticleSystem.MinMaxCurve(0f, 0.01f);
        main.startSize = sparks ? new ParticleSystem.MinMaxCurve(0.025f, 0.05f) : new ParticleSystem.MinMaxCurve(0.02f, 0.045f);
        main.gravityModifier = sparks ? -0.04f : 0f;
        main.startColor = rainbow ? new ParticleSystem.MinMaxGradient(Rainbow()) { mode = ParticleSystemGradientMode.RandomColor } : colour;
        float rate = sparks ? 4f + 6f * reach : 20f + 50f * reach;
        main.maxParticles = Mathf.CeilToInt(rate * 1f) + 10;

        var emission = ps.emission;
        emission.rateOverTime = rate;

        // Sparks from the mesh's corners where it can be read; a shimmer, or a mesh that can't be read, anywhere in its
        // box (a blade's box is thin, so that's along it).
        var shape = ps.shape;
        shape.enabled = true;
        if (sparks && mesh != null && mesh.isReadable)
        {
            shape.shapeType = ParticleSystemShapeType.Mesh;
            shape.mesh = mesh;
            // Its corners: on these low-poly parts they run along the edges (Edge emits nothing from some meshes).
            shape.meshShapeType = ParticleSystemMeshShapeType.Vertex;
        }
        else
        {
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.position = b.center;
            shape.scale = b.size;
        }

        // Fades in and out, so it twinkles rather than blinks.
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        aura.Material = Materials.Instance(Textures.Spark, true);
        renderer.sharedMaterial = aura.Material;
        renderer.renderMode = sparks ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
        if (sparks)
        {
            renderer.velocityScale = 0.08f;
            renderer.lengthScale = 2f;
        }
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        ps.Play();
        return aura;
    }

    private static Gradient Rainbow()
    {
        var g = new Gradient();
        g.SetKeys(new[]
        {
            new GradientColorKey(new Color(1f, 0.35f, 0.35f), 0f), new GradientColorKey(new Color(1f, 0.85f, 0.3f), 0.2f),
            new GradientColorKey(new Color(0.4f, 1f, 0.45f), 0.4f), new GradientColorKey(new Color(0.35f, 0.8f, 1f), 0.6f),
            new GradientColorKey(new Color(0.55f, 0.45f, 1f), 0.8f), new GradientColorKey(new Color(1f, 0.45f, 0.9f), 1f),
        }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        return g;
    }
}

// An effect on an item (ItemAuras). It goes with the item; Remove() ends it sooner.
public sealed class ItemAura : MonoBehaviour
{
    internal Material Material;

    public void Remove()
    {
        if (this != null) Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (Material != null) Destroy(Material);
    }
}
