using System.Collections.Generic;
using Alta.Networking;
using UnityEngine;

namespace Runeworks;

// Longer effects made of the templates, timed on the server: start one and it plays itself out; cancel it and it
// fizzles. Main thread only.
public static class Rituals
{
    private sealed class Ritual
    {
        public uint Id;
        public Vector3 Ground;
        public Player Player;
        public uint Item;
        public string Pattern;
        public Color Colour;
        public float Start, Seconds;
        public int Stage;
        public float NextArc;
        // Effects that hold until the ritual ends, and the crackles among them (they stop early, for the hush).
        public readonly List<uint> Holding = new(), Sparks = new();
    }

    private static readonly Dictionary<uint, Ritual> Running = new();
    private static readonly List<Ritual> Scratch = new();
    private static uint _next;

    public static int Count => Running.Count;

    // An attunement over `seconds` (10 by design), scaled from these moments: sparks along the item (0), a rune circle
    // burning into the ground round `ground` in the pattern and colour (0.2), runes rising round the player with a
    // gust (0.4), the crackle growing with arcs between the item and the circle (0.6), a hush with the sky dimming and
    // the circle flaring white (0.8), and at the end a lightning strike onto the item with a shockwave across the ground. `item` is the item's entity id (0: the player's head).
    public static uint Attune(Vector3 ground, Player player, uint item, string pattern, Color colour, float seconds = 10f)
    {
        var r = new Ritual
        {
            Id = ++_next, Ground = ground, Player = player, Item = item, Pattern = pattern ?? "", Colour = colour,
            Start = Time.time, Seconds = Mathf.Max(1f, seconds),
        };
        Running[r.Id] = r;
        Step(r, 0f);
        return r.Id;
    }

    public static bool IsRunning(uint id) => Running.ContainsKey(id);

    // A forging rite taking: lightning down onto the anvil, a flash in the colour, a small shockwave and a rune circle
    // burnt round it. Bigger with `scale` (a legendary's is about 2).
    public static void Forge(Vector3 anvil, Color colour, float scale = 1f)
    {
        Fx.Play("lightning", anvil, new FxOptions { Color = Color.Lerp(colour, Color.white, 0.5f), Scale = scale });
        Fx.Play("arcane-burst", anvil + Vector3.up * 0.2f, new FxOptions { Color = colour, Scale = 0.6f * scale });
        Fx.Play("shockwave", anvil, new FxOptions { Color = colour, Scale = 0.8f * scale, Duration = 0.8f });
        Fx.Play("rune-circle", anvil, new FxOptions { Color = colour, Duration = 2.5f, Scale = 0.5f * scale, Silent = true });
    }

    // A rite that didn't take: a spark and a puff of smoke, no lightning.
    public static void Fizzle(Vector3 at)
    {
        Fx.Play("sparks", at, new FxOptions { Color = new Color(1f, 0.6f, 0.25f), Scale = 0.3f, Duration = 0.3f });
        Fx.Play("smoke-puff", at, new FxOptions { Scale = 0.4f });
    }

    // Breaks it off: the circles collapse with a fizzle.
    public static void Cancel(uint id)
    {
        if (!Running.TryGetValue(id, out var r)) return;
        End(r);
        Fx.Play("smoke-puff", r.Ground, new FxOptions { Scale = 0.8f });
        Fx.Play("sparks", ItemAt(r), new FxOptions { Color = r.Colour, Scale = 0.4f, Duration = 0.4f });
    }

    internal static void Tick()
    {
        if (Running.Count == 0) return;
        Scratch.Clear();
        Scratch.AddRange(Running.Values);
        foreach (var r in Scratch)
        {
            if (r.Player?.PlayerController == null)
            {
                End(r);
                continue;
            }
            Step(r, (Time.time - r.Start) / r.Seconds);
        }
        Scratch.Clear();
    }

    // Plays every stage whose moment has come.
    private static void Step(Ritual r, float t)
    {
        if (t >= Moments[3] && t < Moments[4] && Time.time >= r.NextArc) Arc(r);
        while (r.Stage < Moments.Length && t >= Moments[r.Stage])
        {
            Play(r, r.Stage);
            r.Stage++;
        }
    }

    private static readonly float[] Moments = { 0f, 0.2f, 0.4f, 0.6f, 0.8f, 1f };

    private static void Play(Ritual r, int stage)
    {
        var hold = new FxOptions { Color = r.Colour, Duration = -1f };
        switch (stage)
        {
            case 0:
                r.Sparks.Add(Fx.Play("sparks", ItemAt(r), Follow(r, hold, 0.5f)));
                break;
            case 1:
                r.Holding.Add(Fx.Play("rune-circle", r.Ground, new FxOptions { Color = r.Colour, Duration = -1f, Pattern = r.Pattern, Scale = 1.5f }));
                break;
            case 2:
                r.Holding.Add(Fx.Play("rune-ring", r.Player, new FxOptions { Color = r.Colour, Duration = -1f, Pattern = r.Pattern }));
                Fx.Play("wind-gust", r.Ground, new FxOptions { Scale = 1.2f });
                break;
            case 3:
                r.Sparks.Add(Fx.Play("sparks", ItemAt(r), Follow(r, hold, 1.2f)));
                break;
            case 4:
                // The hush: the crackle stops, the sky dims, and the circle flares white.
                StopSparks(r);
                Fx.Play("sky-dim", r.Ground, new FxOptions { Duration = r.Seconds * 0.2f + 1.5f, Silent = true });
                Fx.Play("rune-circle", r.Ground, new FxOptions { Color = Color.white, Duration = r.Seconds * 0.2f + 0.5f, Pattern = r.Pattern, Scale = 1.55f, Silent = true });
                break;
            case 5:
                var at = ItemAt(r);
                Fx.Play("lightning", at, new FxOptions { Color = Color.Lerp(r.Colour, Color.white, 0.6f), Scale = 1.5f });
                Fx.Play("shockwave", r.Ground, new FxOptions { Color = r.Colour, Scale = 2.5f, Duration = 1.2f });
                Fx.Play("rune-circle", r.Ground, new FxOptions { Color = r.Colour, Duration = 3f, Pattern = r.Pattern, Scale = 1.5f, Silent = true });
                End(r);
                break;
        }
    }

    // A bolt from the item down to a point on the circle's rim.
    private static void Arc(Ritual r)
    {
        r.NextArc = Time.time + Random.Range(0.25f, 0.5f);
        float a = Random.Range(0f, Mathf.PI * 2f);
        var rim = r.Ground + new Vector3(Mathf.Cos(a), 0.05f, Mathf.Sin(a)) * CircleRadius;
        Fx.Play("arc", ItemAt(r), new FxOptions { Target = rim, Color = r.Colour, Duration = 0.3f });
    }

    // The ground circle's radius (a rune-circle is 1.6 m times its Scale, 1.5 here).
    private const float CircleRadius = 2.4f;

    private static FxOptions Follow(Ritual r, FxOptions o, float scale) =>
        new() { Color = o.Color, Duration = o.Duration, Scale = scale, FollowEntity = r.Item };

    private static void StopSparks(Ritual r)
    {
        foreach (uint h in r.Sparks) Fx.Stop(h);
        r.Sparks.Clear();
    }

    private static void End(Ritual r)
    {
        StopSparks(r);
        foreach (uint h in r.Holding) Fx.Stop(h);
        r.Holding.Clear();
        Running.Remove(r.Id);
    }

    private static Vector3 ItemAt(Ritual r)
    {
        if (r.Item != 0 && NetworkSceneManager.Current?.GetEntity(r.Item) is { } e && e != null) return e.transform.position;
        var head = r.Player?.PlayerController?.Head;
        return head != null ? head.position + Vector3.up * 0.4f : r.Ground;
    }
}
