using System;
using System.Linq;
using System.Reflection;
using Alta.Console;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(Runeworks.RuneworksServer), "Runeworks", Runeworks.Core.Version, "ChatonIsHere", "https://github.com/ChatonIsHere/Runeworks")]
[assembly: MelonGame("Alta", "A Township Tale")]

namespace Runeworks;

// The server build: Fx for other mods, and test commands. It draws nothing itself.
public class RuneworksServer : MelonMod
{
    public static bool IsServer { get; } =
        Environment.GetCommandLineArgs().Any(a => string.Equals(a, "/start_server", StringComparison.OrdinalIgnoreCase));

    public override void OnInitializeMelon()
    {
        Core.Init(LoggerInstance, HarmonyInstance);
        if (!IsServer)
        {
            LoggerInstance.Warning("This is Runeworks' server build, in a client: it does nothing here. Install Runeworks.Client.");
            return;
        }
        FxWire.Start();
        CommandService.CommandCollection.Collect(Assembly.GetExecutingAssembly());
        LoggerInstance.Msg($"Runeworks {Core.Version} (server).");
    }

    public override void OnUpdate()
    {
        if (!IsServer) return;
        Fx.Tick();
        Core.Guard("rituals", Rituals.Tick);
    }
}

[Module("runeworks", "Runeworks: effects for other mods")]
public static class Commands
{
    [ServerOnly]
    [Command("list", "The effect templates and rune designs.")]
    private static string List() =>
        $"Effects: {string.Join(", ", Fx.Templates)}. Rune designs: futhark, heimdall, valknut, star6, star8, compass, spiral, frost. Markers take a number 0-9.";

    [ServerOnly]
    [Command("play", "Play an effect in front of a player (distance m, default 3), for everyone near (design and size optional).")]
    private static string Play(Player player, string effect, string pattern = "", float scale = 1f, float seconds = 0f, float distance = 3f)
    {
        var body = player.PlayerController;
        if (body == null) return $"{player.UserInfo.Username} has no body.";
        var flat = Vector3.ProjectOnPlane(body.Head.forward, Vector3.up).normalized;
        var at = body.PlayerFeetPosition + flat * distance;
        Fx.Play(effect, at, new FxOptions { Pattern = pattern, Scale = scale, Duration = seconds, Yaw = body.Head.eulerAngles.y });
        return $"Played {effect}{(pattern.Length > 0 ? $" ({pattern})" : "")} at {at:F1}.";
    }

    [ServerOnly]
    [Command("playat", "Play an effect at a point (x y z), for everyone near.")]
    private static string PlayAt(float x, float y, float z, string effect, string pattern = "", float scale = 1f, float seconds = 0f)
    {
        var at = new Vector3(x, y, z);
        Fx.Play(effect, at, new FxOptions { Pattern = pattern, Scale = scale, Duration = seconds });
        return $"Played {effect} at {at:F1}.";
    }

    [ServerOnly]
    [Command("follow", "Play an effect that stays with a player (marker, aura, rune-ring...), for everyone near; seconds < 0 holds until stopped.")]
    private static string Follow(Player player, string effect, string pattern = "", float scale = 1f, float seconds = 0f, bool rainbow = false) =>
        $"Playing {effect} on {player.UserInfo.Username} (handle {Fx.Play(effect, player, new FxOptions { Pattern = pattern, Scale = scale, Duration = seconds, Rainbow = rainbow })}).";

    [ServerOnly]
    [Command("ray", "Shoot a ray from one player's head to another's chest.")]
    private static string Ray(Player from, Player to)
    {
        if (from.PlayerController == null || to.PlayerController == null) return "Both need a body.";
        var target = to.PlayerController.PlayerFeetPosition + Vector3.up * 1.2f;
        var head = from.PlayerController.Head.position;
        // From just in front of their face, not inside it.
        Fx.Play("ray", head + (target - head).normalized * 0.7f, new FxOptions { Target = target });
        return "Shot.";
    }

    [ServerOnly]
    [Command("stop", "Stop an effect by its handle.")]
    private static string Stop(uint handle)
    {
        Fx.Stop(handle);
        return $"Stopped {handle}.";
    }

    [ServerOnly]
    [Command("place", "Place an effect that stays where a player stands (saved; shown to everyone near it), under a name.")]
    private static string Place(Player player, string name, string effect, string pattern = "", float scale = 1f, bool rainbow = false)
    {
        if (player.PlayerController == null) return "No body.";
        Fx.Place("console:" + name, effect, player.PlayerController.PlayerFeetPosition, new FxOptions { Pattern = pattern, Scale = scale, Rainbow = rainbow });
        return $"Placed {effect} as {name}.";
    }

    [ServerOnly]
    [Command("unplace", "Remove a placed effect (a key from runeworks placed, or a name placed from the console).")]
    private static string Unplace(string key) =>
        Fx.Unplace(key) || Fx.Unplace("console:" + key) ? $"Removed {key}." : $"Nothing placed as {key}.";

    [ServerOnly]
    [Command("placed", "The placed effects.")]
    private static string Placed()
    {
        var all = Fx.PlacedList().ToList();
        return all.Count == 0 ? "Nothing placed." : string.Join("; ", all.Select(p => $"{p.key}: {p.effect} at {p.at:F0}"));
    }

    [ServerOnly]
    [Command("spot", "Everything Spot can tell about where a player stands: sky, roof, ground, water, area, time.")]
    private static string SpotCheck(Player player)
    {
        var body = player.PlayerController;
        if (body == null) return "No body.";
        var feet = body.PlayerFeetPosition;
        var head = body.Head.position;
        string roof = Spot.Roof(head, out float h) ? $"roof {h:F1} m above the head" : "open sky";
        string ground = float.IsInfinity(Spot.AboveGround(feet)) ? "no ground below" : $"{Spot.AboveGround(feet):F1} m above ground";
        string water = Spot.WaterSurface(feet, out float w) ? (Spot.InWater(head) ? $"underwater ({Spot.Depth(head):F1} m)" : Spot.InWater(feet) ? $"wading ({Spot.Depth(feet):F1} m deep)" : $"water surface {w - feet.y:F1} m from the feet") : "no water";
        string area = Spot.Area(feet, out _);
        return $"{player.UserInfo.Username}: {roof}; covered {Spot.Covered(head)}; {ground}; {water}; area {(area.Length > 0 ? area : "unknown")}; {(Spot.IsNight ? "night" : "day")} ({Spot.TimeOfDay:F2}).";
    }

    [ServerOnly]
    [Command("sky", "Whether a player stands under open sky (what lightning needs).")]
    private static string Sky(Player player) =>
        player.PlayerController == null ? "No body." : (Spot.OpenSky(player.PlayerController.PlayerFeetPosition + Vector3.up * 2.2f) ? "Open sky." : "Something above.");
}
