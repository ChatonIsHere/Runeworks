using UnityEngine;

namespace Runeworks;

// The Bifrost as a column: swirling rainbow from the sky to the ground, streaks and motes swept up it, a faint core.
// Pattern "down" is an arrival: the motes and streaks pour down it instead, and dust puffs out at the foot.
// 2.5 s by default (negative holds). Thins to a glow seen from inside. Scale: width (1 = 2 m radius).
internal sealed class Bifrost : Effect
{
    private const float Sky = 180f, Drop = 0.12f;
    private float _height = Sky, _foot;
    private Transform _column;
    private Material _outer, _inner, _core;
    private Mesh[] _meshes;
    private Vector3[][] _verts;
    private float[][] _alphas;
    private Color[][] _cols;
    private Light _light;
    private bool _landed, _stopped;

    protected override void Build()
    {
        if (Options.Duration == 0f) Length = 2.5f;
        float w = Options.Scale;
        if (Meshes.Solid(At + Vector3.up * 2.5f, Vector3.up, Sky, out float roof)) _height = roof + 2.5f;
        // Down past the lowest ground under its edge, so there's no gap beneath it on a slope.
        float lowest = 0f;
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI / 4f;
            var edge = At + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 2f * w;
            if (Meshes.Ground(edge + Vector3.up * 2f, 6f, out float y)) lowest = Mathf.Min(lowest, y - At.y);
        }
        _foot = Mathf.Clamp(lowest - 0.3f, -3f, -0.5f);
        _column = new GameObject("column").transform;
        _column.SetParent(Root.transform, false);
        _outer = Own(Materials.Instance(Textures.Beam, glow: true));
        _inner = Own(Materials.Instance(Textures.Beam, glow: true));
        _core = Own(Materials.Instance(Textures.Beam, glow: true));
        var clear = new Color(1f, 1f, 1f, 0f);
        var outer = Own(Meshes.Tube(2f * w, _height, 40, 12, new Color(1f, 1f, 1f, 0.55f), clear, 5f, 4f));
        var inner = Own(Meshes.Tube(1.35f * w, _height, 32, 12, new Color(1f, 1f, 1f, 0.4f), clear, 3f, 6f));
        var core = Own(Meshes.Tube(0.35f * w, _height, 16, 8, new Color(1f, 1f, 1f, 0.25f), clear, 1f, 8f));
        _meshes = new[] { outer, inner };
        _verts = new[] { outer.vertices, inner.vertices };
        _alphas = new[] { Meshes.Alphas(outer), Meshes.Alphas(inner) };
        _cols = new[] { new Color[_verts[0].Length], new Color[_verts[1].Length] };
        foreach (var (mesh, mat) in new[] { (outer, _outer), (inner, _inner), (core, _core) })
        {
            var go = new GameObject("tube");
            go.transform.SetParent(_column, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        Motes(w);
        // Light as far as the mark the Bifrost burns, no further.
        _light = AddLight(Color.white, GroundScorch.Radius * w * 1.1f, 0f, perPixel: false);
        Apply();
    }

    private bool Down => Options.Pattern == "down";

    // Rainbow motes from all round the foot, pulled in and swept up the column, and a little dust off the ground; or
    // for an arrival, motes pouring down from above and dust pushed out.
    private void Motes(float w)
    {
        var rainbow = new Gradient();
        rainbow.SetKeys(new[]
        {
            new GradientColorKey(new Color(1f, 0.35f, 0.35f), 0f), new GradientColorKey(new Color(1f, 0.75f, 0.3f), 0.2f),
            new GradientColorKey(new Color(1f, 1f, 0.4f), 0.4f), new GradientColorKey(new Color(0.4f, 1f, 0.5f), 0.6f),
            new GradientColorKey(new Color(0.4f, 0.7f, 1f), 0.8f), new GradientColorKey(new Color(0.8f, 0.45f, 1f), 1f),
        }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        var motes = Particles(Color.white, Color.white, 0, 0.9f, 1.6f, 0f, 0f, 0.32f, 0.12f, 0f, shapeRadius: 3f * w,
            glow: true, texture: Textures.Spark, rate: 140f * w, height: Down ? 16f * w : 0.3f);
        var main = motes.main;
        main.startColor = new ParticleSystem.MinMaxGradient(rainbow) { mode = ParticleSystemGradientMode.RandomColor };
        main.maxParticles = Mathf.CeilToInt(140f * w * 1.6f) + 20;
        var shape = motes.shape;
        shape.radiusThickness = 0.2f;
        Sweep(motes, inward: Down ? 0.8f : 2.6f, up: Down ? -12f : 16f, swirl: 2.4f);
        var dust = Particles(new Color(0.85f, 0.78f, 0.65f, 0.7f), new Color(0.6f, 0.55f, 0.45f, 0f), 0, 0.8f, 1.4f, 0f, 0f, 0.22f, 0.1f, 0f,
            shapeRadius: 2.6f * w, glow: false, texture: Textures.Soft, rate: 50f * w, height: 0.1f);
        var dustShape = dust.shape;
        dustShape.radiusThickness = 0.3f;
        Sweep(dust, inward: Down ? -3f : 2.2f, up: Down ? 1f : 4f, swirl: 1.6f);
    }

    private static void Sweep(ParticleSystem ps, float inward, float up, float swirl)
    {
        var v = ps.velocityOverLifetime;
        v.enabled = true;
        v.space = ParticleSystemSimulationSpace.Local;
        v.x = new ParticleSystem.MinMaxCurve(0f);
        v.y = new ParticleSystem.MinMaxCurve(up);
        v.z = new ParticleSystem.MinMaxCurve(0f);
        v.radial = new ParticleSystem.MinMaxCurve(-inward);
        v.orbitalY = new ParticleSystem.MinMaxCurve(swirl);
    }

    public override bool Tick()
    {
        Apply();
        return base.Tick();
    }

    public override void Release(float fade = 0.6f) => base.Release(Mathf.Max(fade, 0.5f));

    private void Apply()
    {
        float a = Age;
        // It drops from the sky in a moment, then swirls.
        float drop = Mathf.Clamp01(a / Drop);
        float bottom = Mathf.Lerp(_height, _foot, drop * drop);
        float fade = Mathf.Clamp01((Length - a) / 0.5f);
        if (!_stopped && Length - a < 0.6f)
        {
            _stopped = true;
            StopEmitting();
        }
        float breathe = 1f + 0.03f * Mathf.Sin(a * 7f);
        _column.localPosition = new Vector3(0f, bottom, 0f);
        _column.localScale = new Vector3(breathe, (_height - bottom) / _height + 0.001f, breathe);
        float inside = Inside(2f * Options.Scale);
        float flash = drop >= 1f ? 1f + 0.5f * Mathf.Clamp01(1f - (a - Drop) / 0.4f) : 0.6f;
        Materials.SetColor(_outer, new Color(1f, 1f, 1f, Mathf.Min(1f, 0.8f * flash) * fade * inside));
        Materials.SetColor(_inner, new Color(1f, 1f, 1f, Mathf.Min(1f, 0.6f * flash) * fade * inside));
        Materials.SetColor(_core, new Color(1f, 1f, 1f, 0.35f * fade * inside));
        // The bands of colour turn round the column, the two layers opposite ways, and the streaks rush up (or down).
        Meshes.Rainbow(_meshes[0], _verts[0], _alphas[0], a * 0.25f, 0.05f, _cols[0]);
        Meshes.Rainbow(_meshes[1], _verts[1], _alphas[1], -a * 0.35f, 0.2f, _cols[1]);
        float rush = Down ? a : -a;
        _outer.mainTextureOffset = new Vector2(a * 0.12f, rush * 1.4f);
        _inner.mainTextureOffset = new Vector2(-a * 0.18f, rush * 2.2f);
        _core.mainTextureOffset = new Vector2(0f, rush * 3f);
        if (_light != null) _light.intensity = drop >= 1f ? 1.3f * fade * flash : 0f;
        if (!_landed && drop >= 1f)
        {
            _landed = true;
            Sound(SoundEffect.LightbeamShotImpact);
            Fx.Show("shockwave", At, Sub(new FxOptions { Scale = 1.6f * Options.Scale, Duration = 0.8f, Rainbow = true }));
        }
    }

    // 1 when the camera is well outside the column, down to 0.15 at its axis.
    private float Inside(float radius)
    {
        var eye = Eye.Now;
        if (eye == null) return 1f;
        var d = eye.position - At;
        float across = new Vector2(d.x, d.z).magnitude;
        return Mathf.Lerp(0.15f, 1f, Mathf.SmoothStep(0f, 1f, (across - 0.3f * radius) / (1.2f * radius)));
    }
}
