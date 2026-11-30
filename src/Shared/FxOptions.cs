using System;
using UnityEngine;

namespace Runeworks;

// How an effect looks this time. Every field has a default, so `new FxOptions()` plays the template as designed.
public sealed class FxOptions
{
    // Tint. Null: the template's own colours.
    public Color? Color;
    // Size multiplier (a rune circle's radius, a beam's width, a burst's spread).
    public float Scale = 1f;
    // Seconds it lasts. 0: the template's own length. Negative: until stopped (Fx.Stop), for effects that hold.
    public float Duration;
    // Seconds to wait before it starts, so a mod can line several up ("circle, then beam 0.8 s later").
    public float Delay;
    // Turn about the vertical, degrees (which way a rune circle's runes face, which way wind blows).
    public float Yaw;
    // A design for templates that have several (rune circles: "futhark", "heimdall", "valknut", "star6", "star8",
    // "compass", "spiral", "frost"; a marker's number). Empty: the template's default.
    public string Pattern = "";
    // Seed for the random parts (which runes, how a bolt forks). 0: a new one each time.
    public int Seed;
    // Colours cycling round it, for templates that can (beam, circles, shockwave): Heimdall's Bifrost.
    public bool Rainbow;
    // No sound.
    public bool Silent;
    // The far end, for effects that go somewhere (a ray).
    public Vector3? Target;
#if CLIENT
    // Client only: a transform the effect stays on (a crackle round a hammer head, a cue on a hand).
    public Transform Follow;
    // Client only: how strong (0-1), for effects that grow (a crackle's charge).
    public float Strength;
    // Client only, set from the network: where a followed entity is now (a player's feet).
    internal Func<Vector3?> FollowAt;
    // Client only, set from the network: the followed entity's id (for effects that stick to it, like scorch marks).
    internal uint FollowId;
#endif
#if SERVER
    // Server only: a player the effect stays with (their feet), on every client.
    public Player FollowPlayer;
    // Server only: an entity the effect stays with (an item, say), by its id, when no player is followed.
    public uint FollowEntity;
#endif

    public static readonly FxOptions Default = new();

    public Color ColorOr(Color fallback) => Color ?? fallback;

    internal FxOptions Copy() => (FxOptions)MemberwiseClone();
}
