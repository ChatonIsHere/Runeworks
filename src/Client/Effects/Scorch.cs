using UnityEngine;

namespace Runeworks;

// A mark burnt into the ground where something powerful touched down (the Bifrost): rings, runes and a knot, lying on
// the ground's shape. The lines glow like embers for the first few seconds and cool; the whole mark fades over its last
// five. 30 s unless told otherwise (negative: held until stopped). The design: the Bifrost's ("bifrost-scorch") or
// cracks split into the ground ("earth-crack", amber, 12 s).
internal sealed class GroundScorch : Effect
{
    private readonly string _design;

    public GroundScorch(string design = Scorches.BifrostName) => _design = design;

    // The mark's radius at Scale 1, metres (a beam's light reaches as far).
    public const float Radius = 1.6f;
    private static readonly Color Ember = new(1f, 0.45f, 0.12f, 1f);
    private Material _scorch, _ember;
    private Renderer _emberRenderer;
    private Color _colour;
    private bool _sparksOut;
    // Embers rise off the mark for this long after it lands.
    private const float SparkSeconds = 3f;

    protected override void Build()
    {
        bool cracks = _design == Scorches.CracksName;
        if (Options.Duration == 0f) Length = cracks ? 12f : 30f;
        float radius = Radius * Options.Scale;
        _colour = Options.ColorOr(cracks ? new Color(1f, 0.7f, 0.25f, 1f) : Ember);
        var mesh = Own(Meshes.GroundDisc(At, radius, 10, 48, out var polar));
        var uvs = new Vector2[polar.Length];
        Meshes.SetDiscUVs(mesh, polar, 0f, 1f, uvs);
        // A burn doesn't hang down a drop: the disc fades out where the ground falls or rises away from the middle,
        // instead of stretching into a curtain over a ledge.
        var verts = mesh.vertices;
        var colours = new Color[verts.Length];
        for (int i = 0; i < verts.Length; i++)
            colours[i] = new Color(1f, 1f, 1f, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f * Options.Scale, 0.6f * Options.Scale, Mathf.Abs(verts[i].y))));
        mesh.colors = colours;
        _scorch = Own(new Material(Decals.ScorchMaterial(_design)));
        _ember = Own(Materials.Instance(Scorches.Lines(_design), glow: true));
        // Just under anything glowing drawn on the same spot (a rune circle), and a hair above it so they don't flicker.
        Child("scorch", mesh, _scorch, new Vector3(0f, -0.005f, 0f));
        _emberRenderer = Child("embers", mesh, _ember).GetComponent<Renderer>();
        // Embers drifting up off the burn.
        Particles(new Color(1f, 0.55f, 0.15f, 1f), new Color(0.8f, 0.15f, 0.02f, 0f), 0, 0.8f, 1.8f, 0.05f, 0.35f, 0.3f, 0.1f, -0.25f,
            shapeRadius: radius * 0.85f, glow: true, texture: Textures.Spark, rate: 45f * Options.Scale, height: 0.05f);
        Apply();
    }

    public override bool Tick()
    {
        if (!_sparksOut && Age > SparkSeconds)
        {
            _sparksOut = true;
            StopEmitting();
        }
        Apply();
        return base.Tick();
    }

    private void Apply()
    {
        float fade = Envelope(0.6f, 5f);
        Materials.SetColor(_scorch, new Color(1f, 1f, 1f, fade));
        float heat = Mathf.Clamp01(1f - Age / 4f);
        heat *= heat * fade;
        if (_emberRenderer != null) _emberRenderer.enabled = heat > 0.005f;
        var c = _colour;
        c.a *= heat * (0.85f + 0.15f * Mathf.Sin(Age * 9f));
        Materials.SetColor(_ember, c);
    }
}
