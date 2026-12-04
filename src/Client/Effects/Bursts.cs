using Alta.Utilities;
using UnityEngine;

namespace Runeworks;

// "lightning" and "sparks" as templates (the Lightning class does the drawing and the clean-up).
internal sealed class LightningEffect : Effect
{
    private readonly bool _sparks;

    public LightningEffect(bool sparks) => _sparks = sparks;

    protected override void Build()
    {
        if (_sparks)
        {
            Lightning.Shock(At);
            Sound(SoundEffect.StingerCast);
        }
        else
        {
            Lightning.Strike(At);
            Sound(SoundEffect.HugeExplosion);
        }
        Length = Mathf.Min(Length, 0.6f);
    }
}

// A crackling bolt held from where it plays to Target: a lightning wall along a path (Runeforged's Thunder cleave).
// 2 s unless told otherwise.
internal sealed class ArcEffect : Effect
{
    private static uint _keys = 0x70000000u;
    private uint _key;

    protected override void Build()
    {
        _key = _keys++;
        if (Options.Duration == 0f) Length = 2f;
        if (!Options.Silent) Sound(SoundEffect.StingerCast);
    }

    public override bool Tick()
    {
        bool on = base.Tick();
        if (on) Lightning.Arc(_key, At, Options.Target ?? At + Vector3.up);
        return on;
    }

    public override void End()
    {
        Lightning.StopArc(_key);
        base.End();
    }
}

// A ring sweeping out across the ground, following its shape.
internal sealed class Shockwave : Effect
{
    private static readonly Color Default = new(0.8f, 0.92f, 1f, 1f);
    private Mesh _mesh;
    private Vector2[] _polar, _uvs;
    private Vector3[] _verts;
    private Color[] _cols;
    private Material _mat;
    private Color _colour;

    protected override void Build()
    {
        _colour = Options.ColorOr(Default);
        _mesh = Own(Meshes.GroundDisc(At, 3f * Options.Scale, 8, 40, out _polar));
        _uvs = new Vector2[_polar.Length];
        if (Options.Rainbow)
        {
            _verts = _mesh.vertices;
            _cols = new Color[_verts.Length];
            _colour = Color.white;
        }
        _mat = Own(Materials.Instance(Textures.Ring, glow: true));
        Child("wave", _mesh, _mat);
        if (Options.Duration <= 0f) Length = 0.9f;
        Sound(SoundEffect.ShockwaveHit);
        Apply();
    }

    public override bool Tick()
    {
        Apply();
        return base.Tick();
    }

    private void Apply()
    {
        float t = Mathf.Clamp01(Age / Length);
        Meshes.SetDiscUVs(_mesh, _polar, 0f, Mathf.Lerp(0.08f, 1f, 1f - (1f - t) * (1f - t)), _uvs);
        if (_verts != null) Meshes.Rainbow(_mesh, _verts, null, Age * 0.5f, 0.2f, _cols);
        var c = _colour;
        c.a *= 1f - t * t;
        Materials.SetColor(_mat, c);
    }
}

// Particle bursts for the elements. Built from code with the game's own particle system; each stops emitting
// quickly and the effect ends once its particles have died.
internal sealed class Burst : Effect
{
    public enum Kind { Fire, Frost, Arcane, Holy, Smoke, Water, Poison, Nature, Earth, Wind }

    private readonly Kind _kind;
    private Light _light;
    private float _lightPeak;

    public Burst(Kind kind) => _kind = kind;

    private void Len(float own) => Length = Options.Duration > 0f ? Options.Duration : own;

    protected override void Build()
    {
        float s = Options.Scale;
        switch (_kind)
        {
            case Kind.Fire:
                Len(1.6f);
                Particles(Options.ColorOr(new Color(1f, 0.75f, 0.3f, 1f)), new Color(1f, 0.25f, 0.05f, 0f), 90, 0.5f, 1.1f, 1.5f, 3.5f, 0.8f * s, 0.2f, -0.5f, shapeRadius: 0.4f * s, glow: true);
                Particles(new Color(1f, 0.95f, 0.7f, 1f), new Color(1f, 0.5f, 0.1f, 0f), 40, 0.3f, 0.6f, 0.5f, 1.5f, 0.6f * s, 0.15f, -0.8f, shapeRadius: 0.25f * s, glow: true);
                Particles(new Color(1f, 0.85f, 0.4f, 1f), new Color(1f, 0.35f, 0f, 0f), 40, 0.8f, 1.6f, 2f, 5f, 0.1f * s, 0.03f, -0.2f, shapeRadius: 0.3f * s, glow: true, texture: Textures.Spark);
                _light = AddLight(new Color(1f, 0.55f, 0.2f), 6f * s, _lightPeak = 3f, perPixel: false);
                Sound(SoundEffect.SmallExplosion);
                break;
            case Kind.Frost:
                Len(2f);
                Particles(Options.ColorOr(new Color(0.8f, 0.95f, 1f, 1f)), new Color(0.6f, 0.85f, 1f, 0f), 80, 0.8f, 1.4f, 2f, 4.5f, 0.3f * s, 0.08f, 0.6f, shapeRadius: 0.2f * s, glow: true, texture: Textures.Spark);
                Particles(new Color(0.92f, 0.97f, 1f, 0.75f), new Color(0.8f, 0.9f, 1f, 0f), 24, 1f, 1.8f, 0.3f, 0.8f, 0.6f * s, 0.2f, -0.05f, shapeRadius: 0.6f * s, glow: false);
                Fx.Show("rune-circle", At, Sub(new FxOptions { Pattern = "frost", Color = new Color(0.7f, 0.9f, 1f, 0.8f), Scale = 0.9f * s, Duration = Length + 0.5f, Seed = Options.Seed }));
                _light = AddLight(new Color(0.6f, 0.85f, 1f), 5f * s, _lightPeak = 2f, perPixel: false);
                Sound(SoundEffect.GeodeBreak);
                break;
            case Kind.Arcane:
                Len(1.8f);
                var ps = Particles(Options.ColorOr(new Color(0.85f, 0.55f, 1f, 1f)), new Color(0.45f, 0.25f, 1f, 0f), 130, 0.9f, 1.6f, 0.6f, 1.4f, 0.32f * s, 0.08f, -0.6f, shapeRadius: 0.6f * s, glow: true, texture: Textures.Spark);
                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.orbitalY = new ParticleSystem.MinMaxCurve(3f);
                vel.y = new ParticleSystem.MinMaxCurve(1.2f);
                _light = AddLight(new Color(0.7f, 0.4f, 1f), 5f * s, _lightPeak = 2.5f, perPixel: false);
                Sound(SoundEffect.PhantomDematerialize);
                break;
            case Kind.Holy:
                Len(2.4f);
                Particles(Options.ColorOr(new Color(1f, 0.92f, 0.6f, 1f)), new Color(1f, 0.95f, 0.8f, 0f), 110, 1.4f, 2.2f, 0.4f, 1.1f, 0.32f * s, 0.08f, -0.5f, shapeRadius: 0.8f * s, glow: true, texture: Textures.Spark);
                Fx.Show("rune-float", At, Sub(new FxOptions { Pattern = "star8", Color = new Color(1f, 0.9f, 0.6f, 0.7f), Scale = 0.8f * s, Duration = Length }));
                _light = AddLight(new Color(1f, 0.9f, 0.6f), 6f * s, _lightPeak = 2.5f, perPixel: false);
                Sound(SoundEffect.HealthUpgraded);
                break;
            case Kind.Smoke:
                Len(2.2f);
                Particles(Options.ColorOr(new Color(0.38f, 0.37f, 0.36f, 0.8f)), new Color(0.5f, 0.5f, 0.5f, 0f), 30, 1.2f, 2f, 0.3f, 0.9f, 1f * s, 0.3f, -0.08f, shapeRadius: 0.3f * s, glow: false);
                Sound(SoundEffect.DecraftingPop);
                break;
            case Kind.Water:
                Len(1.8f);
                Upward(Particles(Options.ColorOr(new Color(0.55f, 0.8f, 1f, 0.95f)), new Color(0.4f, 0.7f, 1f, 0f), 80, 0.6f, 1.1f, 3f, 6f, 0.09f * s, 0.03f, 1.5f, shapeRadius: 0.3f * s, glow: true, stretch: true, height: 0.1f), 25f);
                Particles(new Color(0.85f, 0.93f, 1f, 0.5f), new Color(0.8f, 0.9f, 1f, 0f), 20, 0.8f, 1.4f, 0.5f, 1.2f, 0.6f * s, 0.2f, -0.05f, shapeRadius: 0.4f * s, glow: false);
                Fx.Show("shockwave", At, Sub(new FxOptions { Color = new Color(0.5f, 0.8f, 1f, 0.8f), Scale = 0.7f * s, Duration = 1f }));
                Sound(SoundEffect.WaterSplash);
                break;
            case Kind.Poison:
                Len(3f);
                Particles(Options.ColorOr(new Color(0.45f, 0.85f, 0.25f, 0.6f)), new Color(0.3f, 0.6f, 0.15f, 0f), 28, 2f, 3f, 0.2f, 0.6f, 0.9f * s, 0.3f, -0.03f, shapeRadius: 0.5f * s, glow: false, spin: true);
                Particles(new Color(0.7f, 1f, 0.4f, 1f), new Color(0.5f, 1f, 0.2f, 0f), 35, 1f, 1.8f, 0.3f, 0.9f, 0.14f * s, 0.04f, -0.3f, shapeRadius: 0.6f * s, glow: true, texture: Textures.Spark);
                _light = AddLight(new Color(0.5f, 1f, 0.3f), 4f * s, _lightPeak = 1.5f, perPixel: false);
                Sound(SoundEffect.PoisonCloud);
                break;
            case Kind.Nature:
                Len(2.4f);
                Particles(Options.ColorOr(new Color(0.45f, 0.8f, 0.2f, 0.95f)), new Color(0.8f, 0.75f, 0.2f, 0f), 40, 1.5f, 2.4f, 1f, 2.5f, 0.16f * s, 0.05f, 0.15f, shapeRadius: 0.4f * s, glow: false, texture: Textures.Chunk, spin: true);
                Particles(new Color(0.75f, 1f, 0.5f, 1f), new Color(1f, 1f, 0.6f, 0f), 60, 1.2f, 2f, 0.3f, 1f, 0.22f * s, 0.06f, -0.4f, shapeRadius: 0.7f * s, glow: true, texture: Textures.Spark);
                Fx.Show("rune-circle", At, Sub(new FxOptions { Pattern = "spiral", Color = new Color(0.5f, 1f, 0.4f, 0.8f), Scale = 0.8f * s, Duration = Length + 0.4f }));
                _light = AddLight(new Color(0.6f, 1f, 0.4f), 4f * s, _lightPeak = 1.5f, perPixel: false);
                Sound(SoundEffect.LeavesBreak);
                break;
            case Kind.Earth:
                Len(2f);
                Upward(Particles(Options.ColorOr(new Color(0.42f, 0.31f, 0.2f, 1f)), new Color(0.35f, 0.26f, 0.18f, 0f), 45, 0.8f, 1.3f, 3f, 6.5f, 0.17f * s, 0.07f, 1.8f, shapeRadius: 0.3f * s, glow: false, texture: Textures.Chunk, spin: true, height: 0.05f), 35f);
                Particles(new Color(0.6f, 0.5f, 0.38f, 0.6f), new Color(0.55f, 0.47f, 0.36f, 0f), 25, 1.2f, 2f, 0.5f, 1.5f, 0.8f * s, 0.3f, -0.02f, shapeRadius: 0.5f * s, glow: false);
                Fx.Show("shockwave", At, Sub(new FxOptions { Color = new Color(0.9f, 0.65f, 0.35f, 0.8f), Scale = 1.1f * s, Duration = 0.9f }));
                Sound(SoundEffect.RockDestroyed);
                break;
            case Kind.Wind:
                Len(1.4f);
                // Blowing the way Yaw faces, through the spot: from 3 m before it.
                foreach (var gust in new[]
                {
                    Particles(Options.ColorOr(new Color(1f, 1f, 1f, 0.55f)), new Color(0.9f, 0.95f, 1f, 0f), 45, 0.5f, 0.9f, 7f, 11f, 0.06f * s, 0.02f, 0f, shapeRadius: 0.8f * s, glow: true, stretch: true),
                    Particles(new Color(0.9f, 0.95f, 1f, 0.3f), new Color(0.9f, 0.95f, 1f, 0f), 18, 0.7f, 1.1f, 4f, 7f, 0.5f * s, 0.15f, 0f, shapeRadius: 0.6f * s, glow: false),
                })
                {
                    var shape = gust.shape;
                    shape.shapeType = ParticleSystemShapeType.Cone;
                    shape.angle = 10f;
                    gust.transform.localPosition = new Vector3(0f, 1f, -3f * s);
                    gust.transform.localRotation = Quaternion.identity;
                }
                Sound(SoundEffect.ArrowWoosh);
                break;
        }
    }

    // Thrown up in a cone instead of every way (splashes, clods).
    private static void Upward(ParticleSystem ps, float angle)
    {
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = angle;
        ps.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
    }

    public override bool Tick()
    {
        if (_light != null) _light.intensity = _lightPeak * Mathf.Clamp01(1f - Age / (Length * 0.7f)) * Random.Range(0.8f, 1.1f);
        return base.Tick();
    }
}
