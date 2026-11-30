using Alta.Utilities;
using UnityEngine;

namespace Runeworks;

// A big, soft beam of light from the sky onto the spot: a faint wide column round a brighter core, streaks scrolling
// up it. It comes down fast, lights the ground (with a shockwave ring), then narrows and fades. Under a roof or in a
// cave it comes from the ceiling instead of through it.
internal sealed class SkyBeam : Effect
{
    private static readonly Color Default = new(0.75f, 0.9f, 1f, 1f);
    private const float Sky = 180f, Fall = 0.15f;
    private float _height = Sky;
    // Where the foot ends up, below the spot (negative): past the lowest ground under the beam.
    private float _foot = -0.5f;
    private Transform _beam;
    private Material _outer, _core;
    private Light _light;
    private Color _colour;
    private bool _landed;
    private static SkyBeam _pixelBeam;
    // Rainbow: the tubes' vertices, their own alphas, and a buffer.
    private Mesh[] _meshes;
    private Vector3[][] _verts;
    private float[][] _alphas;
    private Color[][] _cols;

    protected override void Build()
    {
        _colour = Options.ColorOr(Default);
        float width = Options.Scale;
        if (Meshes.Solid(At + Vector3.up * 2.5f, Vector3.up, Sky, out float roof)) _height = roof + 2.5f;
        // On uneven ground the foot goes on down past the lowest ground under the beam's edge, so no gap shows
        // beneath it on a slope (at least half a metre down, at most three).
        float lowest = 0f;
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI / 4f;
            var edge = At + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 1.7f * width;
            if (Meshes.Ground(edge + Vector3.up * 2f, 6f, out float y)) lowest = Mathf.Min(lowest, y - At.y);
        }
        _foot = Mathf.Clamp(lowest - 0.3f, -3f, -0.5f);
        _beam = new GameObject("beam").transform;
        _beam.SetParent(Root.transform, false);
        _outer = Own(Materials.Instance(Textures.Beam, glow: true));
        _core = Own(Materials.Instance(Textures.Beam, glow: true));
        var clear = new Color(1f, 1f, 1f, 0f);
        var outerMesh = Own(Meshes.Tube(1.7f * width, _height, 32, 12, new Color(1f, 1f, 1f, 0.2f), clear, 3f, 6f));
        var coreMesh = Own(Meshes.Tube(0.55f * width, _height, 24, 12, new Color(1f, 1f, 1f, 0.6f), clear, 2f, 8f));
        if (Options.Rainbow)
        {
            _meshes = new[] { outerMesh, coreMesh };
            _verts = new[] { outerMesh.vertices, coreMesh.vertices };
            _alphas = new[] { Meshes.Alphas(outerMesh), Meshes.Alphas(coreMesh) };
            _cols = new[] { new Color[_verts[0].Length], new Color[_verts[1].Length] };
            _colour = new Color(1f, 1f, 1f, _colour.a);
        }
        foreach (var (mesh, mat) in new[] { (outerMesh, _outer), (coreMesh, _core) })
        {
            var go = new GameObject("tube");
            go.transform.SetParent(_beam, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        // Only one beam at a time lights per pixel (each is an extra pass for everything it reaches); the rest per vertex.
        bool pixel = _pixelBeam == null || _pixelBeam.Root == null;
        if (pixel) _pixelBeam = this;
        // Its light reaches as far as the mark it burns (a rune circle's ground), no further.
        _light = AddLight(_colour, GroundScorch.Radius * width * 1.1f, 0f, perPixel: pixel);
        Apply();
    }

    public override bool Tick()
    {
        Apply();
        return base.Tick();
    }

    private void Apply()
    {
        float a = Age;
        // Coming down: the beam's foot falls from the sky to the ground.
        float fall = Mathf.Clamp01(a / Fall);
        float bottom = Mathf.Lerp(_height, _foot, fall * fall);
        float fade = Mathf.Clamp01((Length - a) / 0.5f);
        float thin = Mathf.Lerp(0.35f, 1f, fade) * (1f + 0.04f * Mathf.Sin(a * 9f));
        _beam.localPosition = new Vector3(0f, bottom, 0f);
        _beam.localScale = new Vector3(thin, (_height - bottom) / _height + 0.001f, thin);
        float flash = fall >= 1f ? 1f + 0.8f * Mathf.Clamp01(1f - (a - Fall) / 0.35f) : 0.4f;
        // Seen from inside (the player it lands on), it's a soft glow round them, not a white-out.
        float inside = Inside(1.7f * Options.Scale * thin);
        var c = _colour;
        c.a = fade * Mathf.Min(1f, (_meshes != null ? 0.85f : 0.55f) * flash) * inside;
        Materials.SetColor(_outer, c);
        Materials.SetColor(_core, new Color(Mathf.Lerp(c.r, 1f, 0.5f), Mathf.Lerp(c.g, 1f, 0.5f), Mathf.Lerp(c.b, 1f, 0.5f), fade * inside));
        if (_meshes != null)
            for (int i = 0; i < 2; i++) Meshes.Rainbow(_meshes[i], _verts[i], _alphas[i], a * 0.3f, i == 0 ? 0f : 0.3f, _cols[i]);
        // Streaks drifting up.
        _outer.mainTextureOffset = new Vector2(a * 0.05f, -a * 0.6f);
        _core.mainTextureOffset = new Vector2(-a * 0.08f, -a * 1.1f);
        if (_light != null) _light.intensity = fall >= 1f ? 1.4f * fade * flash : 0f;
        if (!_landed && fall >= 1f)
        {
            _landed = true;
            Sound(SoundEffect.LightbeamShotImpact);
            Fx.Show("shockwave", At, Sub(new FxOptions { Color = _colour, Scale = 1.4f * Options.Scale, Duration = 0.8f }));
        }
    }

    // 1 when the camera is well outside the beam, down to 0.12 at its axis.
    private float Inside(float radius)
    {
        var eye = PlayerController.Current != null && PlayerController.Current.Head != null ? PlayerController.Current.Head
            : Camera.main != null ? Camera.main.transform : null;
        if (eye == null) return 1f;
        var d = eye.position - At;
        float across = new Vector2(d.x, d.z).magnitude;
        return Mathf.Lerp(0.12f, 1f, Mathf.SmoothStep(0f, 1f, (across - 0.3f * radius) / (1.2f * radius)));
    }
}
