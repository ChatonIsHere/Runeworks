using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;

namespace Runeworks;

// What server mods call: play an effect for the players near a spot (or for one player), stop one that holds, or
// place one that stays (saved, and shown to everyone who joins). The players' Runeworks clients draw it. Main thread
// only.
public static class Fx
{
    // How far from the spot players get the effect, metres.
    public static float Range = 250f;

    // The templates clients know. A name not here still goes out (a newer client may have it), and an old client
    // that doesn't know it ignores it.
    public static readonly IReadOnlyList<string> Templates = new[]
    {
        "rune-circle", "rune-float", "rune-ring", "rune-halo", "sky-beam", "ray", "lightning", "sparks", "shockwave",
        "fire-burst", "frost-burst", "arcane-burst", "holy-light", "smoke-puff", "water-splash", "poison-cloud",
        "nature-bloom", "earth-shards", "wind-gust", "marker", "aura", "bifrost", "bifrost-scorch", "bifrost-bridge", "earth-crack", "tether", "sky-dim",
    };

    private static uint _next;

    // Plays it for everyone within Range of the spot (of the followed player, with FollowPlayer). The handle stops it.
    public static uint Play(string effect, Vector3 position, FxOptions options = null)
    {
        var m = Message(effect, ref position, options);
        float range2 = Range * Range;
        foreach (var p in Player.AllPlayers.OfType<Player>())
        {
            var body = p?.PlayerController;
            if (body == null || (body.PlayerFeetPosition - position).sqrMagnitude > range2) continue;
            FxWire.SendTo(p, m);
        }
        return m.Id;
    }

    // Stays with a player (their feet), for everyone near them.
    public static uint Play(string effect, Player follow, FxOptions options = null)
    {
        var o = (options ?? FxOptions.Default).Copy();
        o.FollowPlayer = follow;
        return Play(effect, follow?.PlayerController != null ? follow.PlayerController.PlayerFeetPosition : Vector3.zero, o);
    }

    // Only that player sees it.
    public static uint PlayFor(Player player, string effect, Vector3 position, FxOptions options = null)
    {
        var m = Message(effect, ref position, options);
        FxWire.SendTo(player, m);
        return m.Id;
    }

    // Ends an effect (fading out) for everyone who got it.
    public static void Stop(uint handle)
    {
        if (handle == 0) return;
        var m = new FxMessage { Name = "", Pattern = "", Id = handle, Flags = (uint)FxFlags.Stop };
        foreach (var p in Player.AllPlayers.OfType<Player>()) FxWire.SendTo(p, m);
    }

    // Whether lightning could come down onto the point: nothing solid straight above (players and items don't count).
    public static bool HasSky(Vector3 at) => Sky.Open(at);

    private static FxMessage Message(string effect, ref Vector3 position, FxOptions o)
    {
        o ??= FxOptions.Default;
        uint follow = 0;
        if (o.FollowPlayer?.PlayerController is { } body)
        {
            follow = body.Entity != null ? body.Entity.Identifier : 0;
            position = body.PlayerFeetPosition;
        }
        else if (o.FollowEntity != 0) follow = o.FollowEntity;
        var flags = (o.Rainbow ? FxFlags.Rainbow : 0) | (o.Silent ? FxFlags.Silent : 0) | (o.Target != null ? FxFlags.HasTarget : 0);
        return new FxMessage
        {
            Name = effect ?? "", Position = position, Yaw = o.Yaw, Scale = o.Scale, Duration = o.Duration, Delay = o.Delay,
            Color = FxWire.Pack(o.Color), Pattern = o.Pattern ?? "", Seed = (uint)o.Seed, Id = ++_next, Follow = follow,
            Flags = (uint)flags, Target = o.Target ?? Vector3.zero,
        };
    }

    // ---- Placed effects: they stay (until Unplace), survive restarts, and everyone who joins gets them. ----

    private sealed class Placed
    {
        public string Key = "", Effect = "", Pattern = "";
        public float X, Y, Z, Yaw, Scale = 1f;
        public uint Color;
        public int Seed;
        public bool Rainbow;
        [JsonIgnore] public uint Handle;
    }

    private static List<Placed> _placed;
    private static bool _dirty;
    private static readonly HashSet<Player> Given = new();
    private static float _nextCheck;

    private static string File => Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "Runeworks", "placed.json");

    private static List<Placed> All
    {
        get
        {
            if (_placed != null) return _placed;
            _placed = new List<Placed>();
            Core.Guard("load placed", () =>
            {
                if (System.IO.File.Exists(File)) _placed = JsonConvert.DeserializeObject<List<Placed>>(System.IO.File.ReadAllText(File)) ?? new();
            });
            return _placed;
        }
    }

    // Places an effect that holds where it is, under a key of the mod's own ("heimdall:place:farm"); the same key
    // again replaces it. Clients draw it only while they're near it.
    public static void Place(string key, string effect, Vector3 position, FxOptions options = null)
    {
        Unplace(key);
        var o = options ?? FxOptions.Default;
        var p = new Placed
        {
            Key = key, Effect = effect, Pattern = o.Pattern ?? "", X = position.x, Y = position.y, Z = position.z, Yaw = o.Yaw,
            Scale = o.Scale, Color = FxWire.Pack(o.Color), Seed = o.Seed, Rainbow = o.Rainbow,
        };
        All.Add(p);
        Save();
        // Everyone here gets it now (those Tick has already given the rest to, and anyone it hasn't reached yet).
        foreach (var player in Player.AllPlayers.OfType<Player>())
        {
            if (player?.PlayerController == null) continue;
            if (Given.Add(player))
                foreach (var other in All) Send(player, other);
            else Send(player, p);
        }
    }

    public static bool Unplace(string key)
    {
        var gone = All.Where(p => p.Key == key).ToList();
        foreach (var p in gone)
        {
            Stop(p.Handle);
            All.Remove(p);
        }
        if (gone.Count > 0) Save();
        return gone.Count > 0;
    }

    // Keys (with this start), and where each is.
    public static IEnumerable<(string key, string effect, Vector3 at)> PlacedList(string prefix = "") =>
        All.Where(p => p.Key.StartsWith(prefix ?? "", StringComparison.Ordinal)).Select(p => (p.Key, p.Effect, new Vector3(p.X, p.Y, p.Z)));

    // Written from Tick a moment later, so a burst of changes is one write.
    private static void Save() => _dirty = true;

    private static void Write() => Core.Guard("save placed", () =>
    {
        _dirty = false;
        Directory.CreateDirectory(Path.GetDirectoryName(File));
        System.IO.File.WriteAllText(File, JsonConvert.SerializeObject(All, Formatting.Indented));
    });

    private static void Send(Player player, Placed p)
    {
        var at = new Vector3(p.X, p.Y, p.Z);
        var m = Message(p.Effect, ref at, new FxOptions
        {
            Pattern = p.Pattern, Yaw = p.Yaw, Scale = p.Scale, Color = FxWire.Unpack(p.Color), Seed = p.Seed, Rainbow = p.Rainbow,
            Duration = -1f, Silent = true,
        });
        if (p.Handle == 0) p.Handle = m.Id;
        m.Id = p.Handle;
        FxWire.SendTo(player, m);
    }

    // Once a second: players who have a body now get every placed effect (once per visit).
    internal static void Tick()
    {
        if (Time.unscaledTime < _nextCheck) return;
        _nextCheck = Time.unscaledTime + 1f;
        if (_dirty) Write();
        Given.RemoveWhere(p => p == null || p.PlayerController == null);
        if (All.Count == 0) return;
        foreach (var player in Player.AllPlayers.OfType<Player>())
        {
            if (player?.PlayerController == null || !Given.Add(player)) continue;
            foreach (var p in All) Send(player, p);
        }
    }
}
