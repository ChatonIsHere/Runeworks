using System;
using System.Linq;
using MelonLoader;

[assembly: MelonInfo(typeof(Runeworks.RuneworksClient), "Runeworks", Runeworks.Core.Version, "ChatonIsHere", "https://github.com/ChatonIsHere/Runeworks")]
[assembly: MelonGame("Alta", "A Township Tale")]

namespace Runeworks;

// The client build: draws what the server's Fx.Play sends, and what client mods ask for with Fx.Show.
public class RuneworksClient : MelonMod
{
    private static bool IsServer { get; } =
        Environment.GetCommandLineArgs().Any(a => string.Equals(a, "/start_server", StringComparison.OrdinalIgnoreCase));

    private static bool _inWorld;
    // The plain textures and single runes, built one a frame from the start (not on first use, mid-game).
    private static readonly System.Collections.Generic.Queue<Func<object>> Warmers = new();
    private static MelonPreferences_Entry<bool> _screenshots;

    // Debug: save pictures of every effect as it plays (UserData/Runeworks/shots).
    internal static bool Screenshots => _screenshots?.Value == true;


    public override void OnInitializeMelon()
    {
        Core.Init(LoggerInstance, HarmonyInstance);
        if (IsServer)
        {
            LoggerInstance.Warning("This is Runeworks' client build, on a server: it does nothing here. Install Runeworks.Server.");
            return;
        }
        _screenshots = MelonPreferences.CreateCategory("Runeworks").CreateEntry("Screenshots", false,
            description: "Debug: save pictures of every effect as it plays, in UserData/Runeworks/shots.");

        FxWire.Start();
        FxWire.Received += Fx.Received;
        Runes.Prewarm();
        foreach (var t in new Func<object>[] { () => Textures.Soft, () => Textures.Spark, () => Textures.Ring, () => Textures.Chunk, () => Textures.Beam })
            Warmers.Enqueue(t);
        Warmers.Enqueue(() => { Scorches.Make(Scorches.KnotName); return null; });
        Warmers.Enqueue(() => { Scorches.Make(Scorches.BifrostName); return null; });
        for (char d = '0'; d <= '9'; d++)
        {
            char digit = d;
            Warmers.Enqueue(() => Textures.Digit(digit));
        }
        for (int i = 0; i < Runes.Count; i++)
        {
            int rune = i;
            Warmers.Enqueue(() => Runes.Single(rune));
            Warmers.Enqueue(() => Scorches.Scorch(Scorches.RuneName(rune)));
        }
        LoggerInstance.Msg($"Runeworks {Core.Version} (client).");
    }

    public override void OnUpdate()
    {
        if (IsServer) return;
        Runes.Warm();
        if (Warmers.Count > 0) Core.Guard("warm texture", () => Warmers.Dequeue()());
        bool inWorld = PlayerController.Current != null;
        if (_inWorld && !inWorld)
        {
            Fx.Clear();
            Lightning.Clear();
        }
        _inWorld = inWorld;
        Fx.Tick();
    }
}
