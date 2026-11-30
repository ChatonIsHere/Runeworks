using System.Collections.Generic;
using Alta.Utilities;
using UnityEngine;

namespace Runeworks;

// The game's own sound effects (it plays everything through Wwise; Unity's audio is switched off), at a point. A
// headless game (a rover) has no sound table, so there it's off; anything else going wrong turns it off once.
internal static class Sounds
{
    private static readonly HashSet<SoundEffect> Missing = new();
    private static bool _off;

    public static void At(SoundEffect effect, Vector3 at, GameObject caller)
    {
        if (_off || caller == null) return;
        if (ApplicationManager.IsHeadless)
        {
            _off = true;
            return;
        }
        try
        {
            var audio = SingletonBehaviour<AudioManager>.Instance;
            if (audio == null || audio.IsMuted) return;
            var set = audio.Resolve(null, effect, caller);
            if (set == null)
            {
                if (Missing.Add(effect)) Core.Log.Warning($"The game has no sound for {effect}.");
                return;
            }
            audio.PlaySoundEffectAt(set, at, caller);
        }
        catch (System.Exception e)
        {
            _off = true;
            Core.Log.Warning($"Sounds are off: playing {effect} failed ({e.Message}).");
        }
    }
}
