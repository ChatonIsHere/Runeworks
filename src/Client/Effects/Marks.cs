using Alta.Utilities;
using UnityEngine;

namespace Runeworks;

// Where the local player's eyes are, for things that turn to face them.
internal static class Eye
{
    public static Transform Now =>
        PlayerController.Current != null && PlayerController.Current.Head != null ? PlayerController.Current.Head
        : Camera.main != null ? Camera.main.transform : null;
}

// A small spinning rune circle hovering just above what it follows (a cue on a hand, a halo over a head): 16 cm
// across times Scale. It holds until stopped when Duration is negative.
internal sealed class RuneHalo : Effect
{
    private static readonly Color Default = new(0.55f, 0.85f, 1f, 1f);
    private Transform _disc;
    private Material _mat;
    private Color _colour;

    protected override void Build()
    {
        _colour = Options.ColorOr(Default);
        if (Options.Duration == 0f) Length = 3f;
        _mat = Own(Materials.Instance(Runes.Circle(string.IsNullOrEmpty(Options.Pattern) ? "futhark" : Options.Pattern), glow: true));
        _disc = Child("halo", Own(Meshes.Flat(0.16f * Options.Scale)), _mat, new Vector3(0f, 0.08f * Options.Scale, 0f)).transform;
        Apply();
    }

    public override bool Tick()
    {
        Apply();
        return base.Tick();
    }

    private void Apply()
    {
        float fade = Envelope(0.25f, 0.4f);
        _disc.localRotation = Quaternion.Euler(0f, -Age * 70f, 0f);
        _disc.localScale = Vector3.one * (0.8f + 0.2f * fade) * (1f + 0.06f * Mathf.Sin(Age * 5f));
        var c = _colour;
        c.a *= fade * (0.8f + 0.2f * Mathf.Sin(Age * 5f));
        Materials.SetColor(_mat, c);
    }
}

// Marks a spot or a player (it follows them): a pulsing ring on the ground and, with a Pattern of 0-9, that number
// floating above head height, turned to face whoever sees it. 8 s unless told otherwise.
internal sealed class Marker : Effect
{
    private static readonly Color Default = new(1f, 0.82f, 0.35f, 1f);
    private Transform _ring, _label;
    private Material _ringMat, _shade, _labelMat;
    private Color _colour;

    protected override void Build()
    {
        _colour = Options.ColorOr(Default);
        if (Options.Duration == 0f) Length = 8f;
        var ring = Own(Meshes.Flat(1.4f * Options.Scale));
        _shade = Own(Materials.Shade(Textures.Ring));
        _ringMat = Own(Materials.Instance(Textures.Ring, glow: true));
        Child("shade", ring, _shade, new Vector3(0f, 0.05f, 0f));
        _ring = Child("ring", ring, _ringMat, new Vector3(0f, 0.06f, 0f)).transform;
        if (!string.IsNullOrEmpty(Options.Pattern))
        {
            _labelMat = Own(Materials.Instance(Textures.Digit(Options.Pattern[0]), glow: true));
            _label = Child("label", Own(Meshes.Upright(0.45f * Options.Scale)), _labelMat, new Vector3(0f, 2.3f, 0f)).transform;
        }
        AddLight(_colour, 3f * Options.Scale, 0.8f, perPixel: false);
        Sound(SoundEffect.PopUI);
        Apply();
    }

    public override bool Tick()
    {
        Apply();
        return base.Tick();
    }

    private void Apply()
    {
        float fade = Envelope(0.2f, 0.5f);
        float pulse = 0.85f + 0.15f * Mathf.Sin(Age * 4f);
        _ring.localScale = Vector3.one * Mathf.Lerp(1.4f, 1f, Mathf.Clamp01(Age / 0.3f)) * pulse;
        var c = _colour;
        c.a *= fade;
        Materials.SetColor(_ringMat, c);
        Materials.SetColor(_shade, Materials.ShadeOf(_colour, 0.5f * fade));
        if (_label == null) return;
        _label.localPosition = new Vector3(0f, 2.3f + 0.05f * Mathf.Sin(Age * 2.5f), 0f);
        // The quad reads right from its -Z side: point +Z away from the viewer, level.
        if (Eye.Now is { } eye)
        {
            var away = Vector3.ProjectOnPlane(_label.position - eye.position, Vector3.up);
            if (away.sqrMagnitude > 0.0001f) _label.rotation = Quaternion.LookRotation(away, Vector3.up);
        }
        Materials.SetColor(_labelMat, new Color(1f, 1f, 1f, fade));
    }
}

// A glow round a player (it follows them): motes rising, a soft light and a faint ring at their feet. 6 s, or until
// stopped when Duration is negative.
internal sealed class Aura : Effect
{
    private static readonly Color Default = new(1f, 0.85f, 0.45f, 1f);
    private Material _ringMat;
    private Light _light;
    private Color _colour;
    private bool _stopped;

    protected override void Build()
    {
        _colour = Options.ColorOr(Default);
        if (Options.Duration == 0f) Length = 6f;
        float s = Options.Scale;
        Particles(_colour, new Color(_colour.r, _colour.g, _colour.b, 0f), 0, 1.2f, 2f, 0.1f, 0.4f, 0.18f * s, 0.05f, -0.35f,
            shapeRadius: 0.45f * s, glow: true, texture: Textures.Spark, rate: 30f * s, height: 0.6f);
        _ringMat = Own(Materials.Instance(Textures.Ring, glow: true));
        Child("ring", Own(Meshes.Flat(1.3f * s)), _ringMat, new Vector3(0f, 0.05f, 0f));
        _light = AddLight(_colour, 4f * s, 0f, perPixel: false);
        Sound(SoundEffect.SkillOrbAcquire);
    }

    public override bool Tick()
    {
        float fade = Envelope(0.4f, 1.2f);
        if (!_stopped && Length - Age < 1.2f)
        {
            _stopped = true;
            StopEmitting();
        }
        var c = _colour;
        c.a *= fade * (0.55f + 0.15f * Mathf.Sin(Age * 3f));
        Materials.SetColor(_ringMat, c);
        if (_light != null) _light.intensity = 1.2f * fade;
        return base.Tick();
    }

    public override void Release(float fade = 0.6f) => base.Release(Mathf.Max(fade, 0f));
}

// A beam of light shot from the spot to Target (default: 10 m along Yaw): it reaches across fast, flares where it
// lands, and fades.
internal sealed class Ray : Effect
{
    private static readonly Color Default = new(0.7f, 0.9f, 1f, 1f);
    private const float Reach = 0.12f;
    private Transform _beam;
    private Material _core, _glow;
    private Color _colour;
    private Vector3 _to;
    private float _length;
    private bool _landed;

    protected override void Build()
    {
        _colour = Options.ColorOr(Default);
        if (Options.Duration == 0f) Length = 0.8f;
        _to = Options.Target ?? At + Root.transform.forward * 10f;
        var line = _to - At;
        _length = Mathf.Max(0.1f, line.magnitude);
        _beam = new GameObject("ray").transform;
        _beam.SetParent(Root.transform, false);
        _beam.rotation = Quaternion.FromToRotation(Vector3.up, line.normalized);
        _core = Own(Materials.Instance(Textures.Beam, glow: true));
        _glow = Own(Materials.Instance(Textures.Beam, glow: true));
        float w = Options.Scale;
        foreach (var (mesh, mat) in new[]
        {
            (Own(Meshes.Tube(0.05f * w, 1f, 10, 1, Color.white, Color.white, 1f, 2f)), _core),
            (Own(Meshes.Tube(0.16f * w, 1f, 14, 1, new Color(1f, 1f, 1f, 0.45f), new Color(1f, 1f, 1f, 0.45f), 2f, 3f)), _glow),
        })
        {
            var go = new GameObject("tube");
            go.transform.SetParent(_beam, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        AddLight(_colour, 3f * w, 1.2f, perPixel: false);
        Sound(SoundEffect.LightbeamShotEffect);
        Apply();
    }

    public override bool Tick()
    {
        Apply();
        return base.Tick();
    }

    private void Apply()
    {
        float reach = Mathf.Clamp01(Age / Reach);
        float fade = Mathf.Clamp01((Length - Age) / 0.4f);
        float thin = Mathf.Lerp(0.3f, 1f, fade);
        _beam.localScale = new Vector3(thin, _length * reach, thin);
        var c = _colour;
        c.a = fade;
        Materials.SetColor(_core, new Color(Mathf.Lerp(c.r, 1f, 0.6f), Mathf.Lerp(c.g, 1f, 0.6f), Mathf.Lerp(c.b, 1f, 0.6f), fade));
        c.a = 0.7f * fade;
        Materials.SetColor(_glow, c);
        _core.mainTextureOffset = new Vector2(0f, -Age * 3f);
        _glow.mainTextureOffset = new Vector2(0f, -Age * 2f);
        if (!_landed && reach >= 1f)
        {
            _landed = true;
            Sound(SoundEffect.LightbeamShotImpact, _to);
            Fx.Show("shockwave", _to, Sub(new FxOptions { Color = _colour, Scale = 0.3f * Options.Scale, Duration = 0.5f }));
        }
    }
}

// A small diamond over what it follows, drawn through walls and terrain (Heimdall's sight: who's near, behind cover).
// It sits just over the top of the followed thing's renderers, spins slowly and pulses. Holds until stopped when
// Duration is negative.
internal sealed class Seen : Effect
{
    private static readonly Color Default = new(1f, 0.55f, 0.35f, 1f);
    private static Mesh _diamond;
    private static Shader _through;
    private static bool _looked;
    private Transform _gem;
    private Material _mat;
    private Color _colour;

    protected override void Build()
    {
        _colour = Options.ColorOr(Default);
        if (Options.Duration == 0f) Length = 3f;
        _mat = Own(Through());
        float over = 2.2f;
        if (Options.Follow != null)
        {
            // Just over the top of what it follows (a big creature's diamond sits higher), found once.
            var renderers = Options.Follow.GetComponentsInChildren<Renderer>();
            float top = float.MinValue;
            foreach (var r in renderers) if (r.enabled && r is MeshRenderer or SkinnedMeshRenderer) top = Mathf.Max(top, r.bounds.max.y);
            if (top > float.MinValue) over = Mathf.Clamp(top - Options.Follow.position.y, 0.3f, 8f) + 0.35f;
        }
        _gem = Child("seen", Diamond(), _mat, new Vector3(0f, over, 0f)).transform;
        _gem.localScale = Vector3.one * Options.Scale;
        Apply();
    }

    public override bool Tick()
    {
        Apply();
        return base.Tick();
    }

    private void Apply()
    {
        float fade = Envelope(0.2f, 0.3f);
        _gem.localRotation = Quaternion.Euler(0f, Age * 90f, 0f);
        var c = _colour;
        c.a *= fade * (0.75f + 0.25f * Mathf.Sin(Age * 4f));
        Materials.SetColor(_mat, c);
    }

    // The built-in colour shader with its depth test off and drawn last, so walls don't hide it; the alpha shader when
    // the build lacks it (then walls do).
    internal static Material Through()
    {
        if (!_looked)
        {
            _looked = true;
            _through = Shader.Find("Hidden/Internal-Colored");
            if (_through == null) Core.Log.Msg("No Hidden/Internal-Colored shader in this build: seen marks hide behind walls.");
        }
        if (_through == null) return Materials.Instance(Textures.Ring, glow: true);
        var m = new Material(_through) { hideFlags = HideFlags.DontSave, renderQueue = 4000 };
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
        m.SetInt("_ZWrite", 0);
        m.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
        return m;
    }

    // An octahedron 0.18 m wide and 0.3 m tall, shared by every seen mark.
    private static Mesh Diamond()
    {
        if (_diamond != null) return _diamond;
        const float w = 0.09f, h = 0.15f;
        var v = new[] { new Vector3(0, h, 0), new Vector3(w, 0, 0), new Vector3(0, 0, w), new Vector3(-w, 0, 0), new Vector3(0, 0, -w), new Vector3(0, -h, 0) };
        _diamond = new Mesh
        {
            name = "Runeworks diamond", hideFlags = HideFlags.DontUnloadUnusedAsset, vertices = v,
            triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 4, 3, 0, 1, 4, 5, 1, 2, 5, 2, 3, 5, 3, 4, 5, 4, 1 },
        };
        _diamond.RecalculateNormals();
        return _diamond;
    }
}

// A trail behind what it follows: the way it went, as a line along the ground fading toward its oldest end (Ullr's
// hunt). Points are added as it moves, at most every 0.25 s and 0.3 m apart, up to the last 160. Holds until stopped
// when Duration is negative.
internal sealed class Trail : Effect
{
    private static readonly Color Default = new(0.7f, 0.9f, 1f, 1f);
    private const int MostPoints = 160;
    private readonly System.Collections.Generic.List<Vector3> _points = new();
    private LineRenderer _line;
    private Material _mat;
    private Color _colour;
    private float _nextPoint;

    protected override void Build()
    {
        _colour = Options.ColorOr(Default);
        if (Options.Duration == 0f) Length = 30f;
        _mat = Own(Materials.Instance(Textures.Ring, glow: true));
        _line = Root.AddComponent<LineRenderer>();
        _line.useWorldSpace = true;
        _line.sharedMaterial = _mat;
        _line.widthMultiplier = 0.12f * Options.Scale;
        _line.numCapVertices = 2;
        _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _line.receiveShadows = false;
        _points.Add(At + Vector3.up * 0.1f);
        Apply();
    }

    public override bool Tick()
    {
        if (Time.time >= _nextPoint)
        {
            _nextPoint = Time.time + 0.25f;
            var p = At + Vector3.up * 0.1f;
            if ((p - _points[_points.Count - 1]).sqrMagnitude >= 0.09f)
            {
                _points.Add(p);
                if (_points.Count > MostPoints) _points.RemoveAt(0);
            }
        }
        Apply();
        return base.Tick();
    }

    private void Apply()
    {
        float fade = Envelope(0.3f, 1f);
        _line.positionCount = _points.Count;
        for (int i = 0; i < _points.Count; i++) _line.SetPosition(i, _points[i]);
        var head = _colour;
        head.a *= fade;
        _line.startColor = new Color(head.r, head.g, head.b, 0f);
        _line.endColor = head;
        Materials.SetColor(_mat, Color.white);
    }
}

// A destination beacon, for whoever shows it in their own game: a light pillar and the place's name (Pattern) over it,
// seen through walls and terrain. Strength 0.5 or more lights it: wider and brighter. However far, it's drawn within
// DrawWithin (nearer and smaller, the same in view) so the view distance doesn't cut it off, and the name keeps a
// readable size. 8 s unless told otherwise. Far beacons want a long Duration and Fx.Stop, not a negative one: held
// effects are only drawn near the player.
internal sealed class Beacon : Effect
{
    private const float Height = 40f, Radius = 0.5f, DrawWithin = 300f, NameAngle = 0.025f, NameMeters = 0.75f;
    private static readonly Color Default = new(0.45f, 0.95f, 1f, 1f);
    private static Font _font;
    private static bool _fontLooked;
    private Transform _pillar, _name;
    private Material _mat;
    private TextMesh _text;
    private Color _colour;
    private bool _lit;

    protected override void Build()
    {
        _colour = Options.ColorOr(Default);
        _lit = Options.Strength >= 0.5f;
        if (Options.Duration == 0f) Length = 8f;
        _mat = Own(Seen.Through());
        var tube = Own(Meshes.Tube(Radius, Height, 16, 4, Color.white, new Color(1f, 1f, 1f, 0f), 1f, 1f));
        _pillar = Child("pillar", tube, _mat).transform;
        if (!string.IsNullOrEmpty(Options.Pattern) && Font() is { } font)
        {
            var go = new GameObject("name");
            go.transform.SetParent(Root.transform, false);
            _text = go.AddComponent<TextMesh>();
            _text.font = font;
            _text.text = Options.Pattern;
            _text.fontSize = 64;
            // A glyph line NameMeters tall at scale 1.
            _text.characterSize = NameMeters * 10f / 64f;
            _text.anchor = TextAnchor.LowerCenter;
            _text.alignment = TextAlignment.Center;
            // The font's own material draws on top of everything (the built-in text shader doesn't test depth).
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = font.material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            _name = go.transform;
        }
        if (_lit) Sound(SoundEffect.PopUI);
        Apply();
    }

    public override bool Tick()
    {
        Apply();
        return base.Tick();
    }

    private void Apply()
    {
        float fade = Envelope(0.15f, 0.3f);
        float shown = 1f, near = DrawWithin;
        if (Eye.Now is { } eye)
        {
            var to = At - eye.position;
            float d = to.magnitude;
            shown = d > DrawWithin ? DrawWithin / d : 1f;
            near = Mathf.Min(d, DrawWithin);
            Root.transform.position = eye.position + to * shown;
            Root.transform.localScale = Vector3.one * shown;
            if (_name != null)
            {
                // The quad reads right from its -Z side: point +Z away from the viewer, level.
                var away = Vector3.ProjectOnPlane(_name.position - eye.position, Vector3.up);
                if (away.sqrMagnitude > 0.0001f) _name.rotation = Quaternion.LookRotation(away, Vector3.up);
            }
        }
        // Wide enough to see far off (wider lit), the name the same size in view: both in world metres where it's drawn.
        float width = Mathf.Max(1f, near * 0.004f / Radius) * (_lit ? 2f : 1f) / shown;
        _pillar.localScale = new Vector3(width, 1f, width);
        float pulse = _lit ? 0.85f + 0.15f * Mathf.Sin(Age * 5f) : 1f;
        var c = _colour;
        c.a *= fade * (_lit ? 0.9f : 0.5f) * pulse;
        Materials.SetColor(_mat, c);
        if (_name == null) return;
        float tall = Mathf.Max(NameMeters, near * NameAngle);
        _name.localScale = Vector3.one * (tall / NameMeters / shown);
        _name.localPosition = new Vector3(0f, Mathf.Min(8f / shown, Height * 0.5f), 0f);
        _text.color = new Color(1f, 1f, 1f, fade * (_lit ? 1f : 0.7f));
    }

    // The game's built-in font (its name changed in later Unity versions), or the system's Arial.
    private static Font Font()
    {
        if (_fontLooked) return _font;
        _fontLooked = true;
        foreach (var name in new[] { "Arial.ttf", "LegacyRuntime.ttf" })
        {
            try { _font = Resources.GetBuiltinResource<Font>(name); }
            catch (System.Exception) { _font = null; }
            if (_font != null) return _font;
        }
        _font = UnityEngine.Font.CreateDynamicFontFromOSFont("Arial", 64);
        if (_font == null) Core.Log.Msg("No font for beacon names: beacons show without them.");
        return _font;
    }
}

// A taut glowing line from what it follows (FollowEntity) to another entity, whose id is the Pattern (a player: their
// chest), pulsing along its length: something dragged on a line (Harpoon, Woodsman's Call). 6 s unless told otherwise;
// it ends early if either end is gone.
internal sealed class Tether : Effect
{
    private static readonly Color Default = new(0.75f, 0.95f, 1f, 1f);
    private Transform _line;
    private Material _mat;
    private Color _colour;
    private System.Func<Vector3?> _other;
    private bool _gone;

    protected override void Build()
    {
        _colour = Options.ColorOr(Default);
        if (Options.Duration == 0f) Length = 6f;
        if (uint.TryParse(Options.Pattern, out uint id)) _other = Chest(id);
        _line = new GameObject("tether").transform;
        _line.SetParent(Root.transform, false);
        _mat = Own(Materials.Instance(Textures.Beam, glow: true));
        var go = Child("line", Own(Meshes.Tube(0.03f * Options.Scale, 1f, 8, 1, Color.white, Color.white, 1f, 4f)), _mat);
        go.transform.SetParent(_line, false);
        Apply();
    }

    public override bool Tick()
    {
        Apply();
        return !_gone && base.Tick();
    }

    private void Apply()
    {
        var to = _other?.Invoke();
        if (to == null)
        {
            _gone = true;
            _line.gameObject.SetActive(false);
            return;
        }
        var from = Root.transform.position;
        var way = to.Value - from;
        float length = way.magnitude;
        _line.gameObject.SetActive(length > 0.05f);
        if (length <= 0.05f) return;
        _line.rotation = Quaternion.FromToRotation(Vector3.up, way / length);
        _line.localScale = new Vector3(1f, length, 1f);
        var c = _colour;
        c.a *= Envelope(0.15f, 0.3f) * (0.7f + 0.3f * Mathf.Sin(Age * 12f));
        Materials.SetColor(_mat, c);
    }

    // Where the far end is: a player's chest, or the entity itself.
    private static System.Func<Vector3?> Chest(uint id)
    {
        var at = Fx.FollowEntity(id);
        PlayerController body = null;
        bool looked = false;
        return () =>
        {
            if (!looked)
            {
                looked = true;
                body = NetworkSceneManager.Current?.GetEntity(id)?.GetComponentInChildren<PlayerController>();
            }
            if (body != null && body.Head != null) return body.Head.position + Vector3.down * 0.45f;
            return at();
        };
    }
}
