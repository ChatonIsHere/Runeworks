using Alta.Utilities;
using UnityEngine;

namespace Runeworks;

// A rune circle lying on the ground: it draws itself in from the middle out, turns slowly with a faint pulse, and
// fades. Radius 1.6 m times Scale; the design is the Pattern ("futhark" by default).
internal sealed class RuneCircle : Effect
{
    private static readonly Color Default = new(0.55f, 0.85f, 1f, 1f);
    private Mesh _mesh;
    private Vector2[] _polar, _uvs;
    private Material _mat, _shade;
    private Light _light;
    private Color _colour;
    private Vector3[] _verts;
    private Color[] _cols;

    protected override void Build()
    {
        float radius = 1.6f * Options.Scale;
        _colour = Options.ColorOr(Default);
        _mesh = Own(Meshes.GroundDisc(At, radius, 10, 48, out _polar));
        _uvs = new Vector2[_polar.Length];
        if (Options.Rainbow)
        {
            _verts = _mesh.vertices;
            _cols = new Color[_verts.Length];
        }
        var texture = Runes.Circle(Options.Pattern);
        _shade = Own(Materials.Shade(texture));
        _mat = Own(Materials.Instance(texture, glow: true));
        Child("shade", _mesh, _shade);
        Child("circle", _mesh, _mat);
        _light = AddLight(_colour, radius * 2.5f, 0f, perPixel: false);
        Sound(SoundEffect.ShrineActivate);
        Apply();
    }

    public override bool Tick()
    {
        Apply();
        return base.Tick();
    }

    private void Apply()
    {
        float drawIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Age / 0.8f));
        float fade = Envelope(0.15f, 0.6f);
        float pulse = 0.85f + 0.15f * Mathf.Sin(Age * 4f);
        // Drawing in: the texture starts small in the middle and grows to fill the disc.
        Meshes.SetDiscUVs(_mesh, _polar, Age * 0.35f, Mathf.Lerp(0.15f, 1f, drawIn), _uvs);
        if (_verts != null) Meshes.Rainbow(_mesh, _verts, null, -Age * 0.15f, 0.25f, _cols);
        var c = _verts != null ? new Color(1f, 1f, 1f, _colour.a) : _colour;
        c.a = _colour.a * fade * pulse;
        Materials.SetColor(_mat, c);
        Materials.SetColor(_shade, Materials.ShadeOf(_colour, 0.6f * fade));
        if (_light != null) _light.intensity = 2.2f * fade * pulse;
    }

}

// A rune circle hovering at chest height, spinning and bobbing: the "floating" kind.
internal sealed class RuneFloat : Effect
{
    private static readonly Color Default = new(1f, 0.85f, 0.45f, 1f);
    private Transform _disc, _under;
    private Material _mat, _shade;
    private Color _colour;
    private float _height;

    protected override void Build()
    {
        _colour = Options.ColorOr(Default);
        // Above head height, so it's seen from below, not edge on.
        _height = 2.4f * Mathf.Sqrt(Options.Scale);
        var texture = Runes.Circle(string.IsNullOrEmpty(Options.Pattern) ? "star6" : Options.Pattern);
        var mesh = Own(Meshes.Flat(2.2f * Options.Scale));
        _shade = Own(Materials.Shade(texture));
        _mat = Own(Materials.Instance(texture, glow: true));
        _under = Child("shade", mesh, _shade, new Vector3(0f, _height, 0f)).transform;
        _disc = Child("disc", mesh, _mat, new Vector3(0f, _height, 0f)).transform;
        AddLight(_colour, 4f * Options.Scale, 1.2f, perPixel: false);
        Sound(SoundEffect.SkillOrbInteract);
    }

    public override bool Tick()
    {
        float fade = Envelope(0.4f, 0.6f);
        _disc.localPosition = new Vector3(0f, _height + 0.06f * Mathf.Sin(Age * 2.2f), 0f);
        _disc.localRotation = Quaternion.Euler(12f + 4f * Mathf.Sin(Age * 1.3f), Age * 40f, 4f * Mathf.Cos(Age * 1.1f));
        _disc.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Age / 0.5f)));
        _under.localPosition = _disc.localPosition;
        _under.localRotation = _disc.localRotation;
        _under.localScale = _disc.localScale;
        var c = _colour;
        c.a *= fade;
        Materials.SetColor(_mat, c);
        Materials.SetColor(_shade, Materials.ShadeOf(_colour, 0.5f * fade));
        return base.Tick();
    }
}

// Single runes standing upright in a ring, orbiting and bobbing at about 1.2 m.
internal sealed class RuneRing : Effect
{
    private static readonly Color Default = new(0.7f, 0.95f, 1f, 1f);
    private Transform _ring;
    private Transform[] _runes;
    private Material[] _mats;
    private Color _colour;

    protected override void Build()
    {
        _colour = Options.ColorOr(Default);
        int count = 8;
        float radius = 1.1f * Options.Scale;
        _ring = new GameObject("ring").transform;
        _ring.SetParent(Root.transform, false);
        _ring.localPosition = new Vector3(0f, 1.4f, 0f);
        _runes = new Transform[count];
        _mats = new Material[count];
        var quad = Own(Meshes.Upright(0.65f * Options.Scale));
        for (int i = 0; i < count; i++)
        {
            float a = 360f * i / count;
            _mats[i] = Own(Materials.Instance(Runes.Single(Rng.Next(Runes.Count)), glow: true));
            var go = new GameObject("rune");
            go.transform.SetParent(_ring, false);
            go.transform.localPosition = Quaternion.Euler(0f, a, 0f) * Vector3.forward * radius;
            go.transform.localRotation = Quaternion.Euler(0f, a, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = quad;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = _mats[i];
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _runes[i] = go.transform;
        }
        AddLight(_colour, 4f * Options.Scale, 1f, perPixel: false);
        Sound(SoundEffect.PhantomMaterialize);
    }

    public override bool Tick()
    {
        float fade = Envelope(0.4f, 0.5f);
        _ring.localRotation = Quaternion.Euler(0f, Age * 50f, 0f);
        for (int i = 0; i < _runes.Length; i++)
        {
            var p = _runes[i].localPosition;
            p.y = 0.08f * Mathf.Sin(Age * 3f + i);
            _runes[i].localPosition = p;
            var c = _colour;
            c.a *= fade;
            Materials.SetColor(_mats[i], c);
        }
        return base.Tick();
    }
}
