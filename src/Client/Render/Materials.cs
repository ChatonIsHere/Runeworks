using System.Collections.Generic;
using UnityEngine;

namespace Runeworks;

// The materials effects draw with: built-in shaders only (the game ships no others we can count on). "Sprites/Default"
// is always there and blends by alpha; an additive particle shader, when the game kept one, makes glow brighter where
// things overlap. One material per texture and blend, cached for the session.
internal static class Materials
{
    private static Shader _alpha, _additive;
    private static bool _looked;
    private static readonly Dictionary<(Texture, bool), Material> Cache = new();

    private static void Look()
    {
        if (_looked) return;
        _looked = true;
        _alpha = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Transparent");
        foreach (var name in new[] { "Legacy Shaders/Particles/Additive", "Particles/Additive", "Mobile/Particles/Additive", "Particles/Standard Unlit" })
        {
            _additive = Shader.Find(name);
            if (_additive != null)
            {
                Core.Log.Msg($"Glow uses {name}.");
                break;
            }
        }
        if (_additive == null) Core.Log.Msg("No additive shader in this build: glow blends by alpha (Sprites/Default).");
    }

    public static bool HasAdditive
    {
        get
        {
            Look();
            return _additive != null;
        }
    }

    // A material for this texture; glow: additive when the game has it. Tint with renderer colour or mesh colours.
    public static Material For(Texture texture, bool glow)
    {
        Look();
        bool additive = glow && _additive != null;
        if (Cache.TryGetValue((texture, additive), out var m) && m != null) return m;
        m = new Material(additive ? _additive : _alpha) { hideFlags = HideFlags.DontUnloadUnusedAsset, mainTexture = texture };
        if (additive && m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(0.75f, 0.75f, 0.75f, 0.75f));
        m.renderQueue = 3100;
        Cache[(texture, additive)] = m;
        return m;
    }

    // Alpha-blended and drawn from the front only (Unlit/Transparent culls back faces): a floor seen from above and not
    // from below. Falls back to the two-sided alpha shader when the build lacks it.
    public static Material OneSided(Texture texture)
    {
        Look();
        var shader = Shader.Find("Unlit/Transparent") ?? _alpha;
        return new Material(shader) { hideFlags = HideFlags.DontSave, mainTexture = texture, renderQueue = 3000 };
    }

    // A per-renderer copy, for effects that fade their own colour without touching others.
    public static Material Instance(Texture texture, bool glow) => new(For(texture, glow)) { hideFlags = HideFlags.DontSave };

    // A dark, alpha-blended copy drawn just before the glow: it outlines the shape so it still reads on bright ground
    // in daylight, where glow alone washes out.
    public static Material Shade(Texture texture)
    {
        var m = Instance(texture, glow: false);
        m.renderQueue = 3099;
        return m;
    }

    // The shade's colour for a glow colour: the same hue, much darker, alpha scaled down.
    public static Color ShadeOf(Color c, float alpha) => new(c.r * 0.2f, c.g * 0.2f, c.b * 0.25f, c.a * alpha);

    private static readonly int TintId = Shader.PropertyToID("_TintColor"), ColorId = Shader.PropertyToID("_Color");

    public static void SetColor(Material m, Color c)
    {
        if (m == null) return;
        // The additive shader doubles its tint: 0.75 makes effects half again as bright as their colour, so they read
        // in daylight and at night.
        if (m.HasProperty(TintId)) m.SetColor(TintId, new Color(c.r * 0.75f, c.g * 0.75f, c.b * 0.75f, c.a * 0.75f));
        if (m.HasProperty(ColorId)) m.SetColor(ColorId, c);
    }
}
