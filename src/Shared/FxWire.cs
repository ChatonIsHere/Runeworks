using System;
using System.Collections.Generic;
using Alta.Networking;
using Alta.Networking.Scripts.Player;
using Alta.Serialization;
using UnityEngine;

namespace Runeworks;

internal struct FxMessage
{
    public string Name;
    public Vector3 Position;
    public float Yaw, Scale, Duration, Delay;
    public uint Color; // RGBA, 0 for the template's own
    public string Pattern;
    public uint Seed;
    public uint Id;       // the server's handle, for Stop; 0 for none
    public uint Follow;   // an entity to stay with (a player's body); 0 for none
    public uint Flags;    // FxFlags
    public Vector3 Target;
}

[Flags]
internal enum FxFlags : uint { Rainbow = 1, Silent = 2, HasTarget = 4, Stop = 8 }

// Server to client: "play this effect here", on each player's own Player entity. Message type 106 is unused by the
// game on Player (Mjolnir has 104, Heimdall 105). Clients never send it; the server refuses any that arrive.
internal static class FxWire
{
    public const EntityMessageType Type = (EntityMessageType)106;

    private static readonly Dictionary<Player, MethodSyncStruct<FxMessage>> Syncs = new();

    public static event Action<FxMessage> Received;

    public static void Start()
    {
        Player.OnPlayerAdded += Added;
        Player.OnPlayerRemoved += p => { if (p != null) Syncs.Remove(p); };
    }

    private static void Added(Player player) => Core.Guard("fx wire add", () =>
    {
        if (player == null) return;
        Syncs[player] = new MethodSyncStruct<FxMessage>(player, Type, (sender, stream, m) => Handle(sender, stream, m));
    });

    public static void SendTo(Player player, FxMessage m)
    {
        if (player == null || !Syncs.TryGetValue(player, out var sync)) return;
        Core.Guard("fx wire send", () => sync.SendToPlayer(player, m));
    }

    public static uint Pack(Color? c)
    {
        if (c is not { } v) return 0;
        Color32 b = v;
        uint packed = (uint)(b.r << 24 | b.g << 16 | b.b << 8 | b.a);
        return packed == 0 ? 1 : packed; // 0 means "none"
    }

    public static Color? Unpack(uint c) =>
        c == 0 ? null : new Color32((byte)(c >> 24), (byte)(c >> 16), (byte)(c >> 8), (byte)c);

    private static void Handle(IPlayer sender, Stream stream, FxMessage m)
    {
        m.Name ??= "";
        m.Pattern ??= "";
        stream.SerializeString(ref m.Name, Stream.StringEncoding.ASCII);
        stream.SerializeVector3(ref m.Position);
        stream.SerializeFloat(ref m.Yaw);
        stream.SerializeFloat(ref m.Scale);
        stream.SerializeFloat(ref m.Duration);
        stream.SerializeFloat(ref m.Delay);
        stream.SerializeUnsignedInt(ref m.Color);
        stream.SerializeString(ref m.Pattern, Stream.StringEncoding.ASCII);
        stream.SerializeUnsignedInt(ref m.Seed);
        stream.SerializeUnsignedInt(ref m.Id);
        stream.SerializeUnsignedInt(ref m.Follow);
        stream.SerializeUnsignedInt(ref m.Flags);
        stream.SerializeVector3(ref m.Target);
        if (!stream.IsReading) return;
        if (NetworkSceneManager.IsServer)
        {
            StreamAuthorityHelper.LogUnauthorizedMessage(sender);
            return;
        }
        var received = Received;
        if (received != null) Core.Guard("fx wire receive", () => received(m));
    }
}
