using UnityEngine;

namespace Runeworks;

// The sky darkens for whoever is within Reach of the spot: a dark shell round their camera, past what's near, drawn
// over the sky and far land, fading in and out. Colour tints it (default a storm's blue-grey); Strength 0-1 is how
// dark (default 0.5). 3 s unless told otherwise. Nothing on a build without the plain colour shader.
internal sealed class SkyDim : Effect
{
    private const float Reach = 80f, Shell = 300f;
    private static readonly Color Default = new(0.05f, 0.06f, 0.1f, 1f);
    private static Mesh _sphere;
    private Transform _shell;
    private Material _mat;
    private Color _colour;
    private float _dark;

    protected override void Build()
    {
        if (Options.Duration == 0f) Length = 3f;
        _colour = Options.ColorOr(Default);
        _dark = Options.Strength > 0f ? Mathf.Clamp01(Options.Strength) : 0.5f;
        var shader = Shader.Find("Hidden/Internal-Colored");
        if (shader == null) return;
        _mat = Own(new Material(shader) { hideFlags = HideFlags.DontSave, renderQueue = 2501 });
        _mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        _mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        _mat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
        _mat.SetInt("_ZWrite", 0);
        _mat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.LessEqual);
        _shell = Child("sky dim", Sphere(), _mat).transform;
        _shell.SetParent(null, true);
        Apply();
    }

    public override bool Tick()
    {
        Apply();
        return base.Tick();
    }

    public override void End()
    {
        if (_shell != null) Object.Destroy(_shell.gameObject);
        base.End();
    }

    private void Apply()
    {
        if (_shell == null) return;
        var eye = Eye.Now;
        bool near = eye != null && (eye.position - At).sqrMagnitude < Reach * Reach;
        _shell.gameObject.SetActive(near);
        if (!near) return;
        _shell.position = eye.position;
        var cam = Camera.main;
        _shell.localScale = Vector3.one * (cam != null ? Mathf.Min(Shell, cam.farClipPlane * 0.8f) : Shell);
        var c = _colour;
        c.a = _dark * Mathf.SmoothStep(0f, 1f, Envelope(0.6f, 0.8f));
        _mat.color = c;
    }

    // A unit sphere, 16 round and 8 up, shared.
    private static Mesh Sphere()
    {
        if (_sphere != null) return _sphere;
        const int round = 16, up = 8;
        var v = new Vector3[(round + 1) * (up + 1)];
        for (int j = 0; j <= up; j++)
        for (int i = 0; i <= round; i++)
        {
            float lat = Mathf.PI * j / up, lon = 2f * Mathf.PI * i / round;
            v[j * (round + 1) + i] = new Vector3(Mathf.Sin(lat) * Mathf.Cos(lon), Mathf.Cos(lat), Mathf.Sin(lat) * Mathf.Sin(lon));
        }
        var t = new int[round * up * 6];
        int k = 0;
        for (int j = 0; j < up; j++)
        for (int i = 0; i < round; i++)
        {
            int a = j * (round + 1) + i, b = a + round + 1;
            t[k++] = a; t[k++] = b; t[k++] = a + 1;
            t[k++] = a + 1; t[k++] = b; t[k++] = b + 1;
        }
        _sphere = new Mesh { name = "Runeworks sky", vertices = v, triangles = t, hideFlags = HideFlags.DontSave };
        _sphere.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
        return _sphere;
    }
}
