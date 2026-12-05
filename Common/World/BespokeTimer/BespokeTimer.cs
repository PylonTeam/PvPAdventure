using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ErkySSC.Common.AdminPermissions;
using PylonMatch.Common.Game;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PvPAdventure.Common.BespokeTimer;

public class BespokeTimerSettings : ModSystem
{
    public const byte PacketId = 201;
    public const int WofSpawnIndex = 0;
    public const int WofLockIndex = 1;
    public const int MechLockIndex = 2;
    public const int PlanteraLockIndex = 3;
    public const int EndOfGameIndex = 4;
    public const int Count = 5;

    private const int Minute = 60 * 60;

    private static readonly int[] Defaults =
    [
        (35 * 60 + 15) * 60, // Wall of Flesh spawns (start of night 2)
        25 * Minute,         // Wall of Flesh lock / mechanical boss spawn
        50 * Minute,         // Mechanical bosses lock / Plantera spawn
        25 * Minute,         // Plantera lock / Golem spawn
        45 * Minute          // End of game
    ];

    private static readonly int[] Ticks = (int[])Defaults.Clone();

    public static int WofSpawn => Ticks[WofSpawnIndex];
    public static int WofLock => Ticks[WofLockIndex];
    public static int MechLock => Ticks[MechLockIndex];
    public static int PlanteraLock => Ticks[PlanteraLockIndex];
    public static int EndOfGame => Ticks[EndOfGameIndex];

    public static int GetTicks(int index) => Ticks[index];
    public static float GetSeconds(int index) => Ticks[index] / 60f;

    public static void SetLocal(int index, int seconds)
    {
        if (index >= 0 && index < Count)
            Ticks[index] = ClampTicks(seconds * 60);
    }

    public static void Request(int index, int ticks)
    {
        ticks = ClampTicks(ticks);

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            ModPacket packet = ModContent.GetInstance<BespokeTimerSettings>().Mod.GetPacket();
            packet.Write(PacketId);
            packet.Write((byte)index);
            packet.Write(ticks);
            packet.Send();
            return;
        }

        Apply(index, ticks);
    }

    public static void HandlePacket(BinaryReader reader, int whoAmI)
    {
        int index = reader.ReadByte();
        int ticks = reader.ReadInt32();

        if (Main.netMode != NetmodeID.Server || !IsAdmin(whoAmI))
            return;

        Apply(index, ticks);
    }

    private static bool IsAdmin(int whoAmI) =>
        whoAmI >= 0 && whoAmI < Main.maxPlayers && AdminPermissionSystem.IsAdmin(Main.player[whoAmI]);

    private static void Apply(int index, int ticks)
    {
        if (index < 0 || index >= Count)
            return;

        if (GameSession.Instance.IsRunning)
            return;

        Ticks[index] = ClampTicks(ticks);

        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
    }

    private static int ClampTicks(int ticks) => Math.Clamp(ticks, 60, GameSession.MaxDurationTicks);

    public override void OnWorldUnload() => Array.Copy(Defaults, Ticks, Count);

    public override void SaveWorldData(TagCompound tag) => tag["bespokeTimers"] = (int[])Ticks.Clone();

    public override void LoadWorldData(TagCompound tag)
    {
        if (!tag.ContainsKey("bespokeTimers"))
            return;

        int[] saved = tag.GetIntArray("bespokeTimers");
        for (int i = 0; i < Count && i < saved.Length; i++)
            Ticks[i] = ClampTicks(saved[i]);
    }

    public override void NetSend(BinaryWriter writer)
    {
        for (int i = 0; i < Count; i++)
            writer.Write(Ticks[i]);
    }

    public override void NetReceive(BinaryReader reader)
    {
        for (int i = 0; i < Count; i++)
            Ticks[i] = ClampTicks(reader.ReadInt32());
    }
}

public static class BespokeTimerOptions
{
    public static IReadOnlyList<GameOption> Options =>
    [
        new GameOption("PvP Adventure : Timers", ""),
        Timer(BespokeTimerSettings.WofSpawnIndex, "Wall of Flesh spawn",
            "Time until the Wall of Flesh spawns", ItemID.GuideVoodooDoll),
        Timer(BespokeTimerSettings.WofLockIndex, "Wall of Flesh lock",
            "Time to defeat the Wall of Flesh before it locks. Leftover time becomes the mechanical boss spawn timer.",
            ItemID.GuideVoodooDoll),
        Timer(BespokeTimerSettings.MechLockIndex, "Mechanical bosses lock",
            "Time to defeat all three mechanical bosses before they lock. Leftover time becomes the Plantera spawn timer.",
            ItemID.MechanicalWorm),
        Timer(BespokeTimerSettings.PlanteraLockIndex, "Plantera lock",
            "Time to defeat Plantera before it locks. Leftover time becomes the Golem spawn timer.",
            ItemID.TempleKey),
        Timer(BespokeTimerSettings.EndOfGameIndex, "End of game",
            "Time left once the final boss has spawned or a boss has locked", ItemID.Stopwatch),
    ];

    private static GameOption Timer(int index, string name, string tooltip, int icon) =>
        GameOption.Slider(name, tooltip,
            1, GameSession.MaxDurationTicks / 60, 1,
            () => BespokeTimerSettings.GetSeconds(index),
            value => BespokeTimerSettings.SetLocal(index, (int)value),
            Value: () => GameTimerUISystem.FormatTime(BespokeTimerSettings.GetTicks(index)),
            isDisabled: () => GameSession.Instance.IsRunning) with
        {
            SliderButtonIncrement = 60,
            Icon = TextureAssets.Item[icon],
            SliderInputParser = ParseTime,
            SliderInputFormatter = value => GameTimerUISystem.FormatTime((int)value * 60),
            SliderCommitted = value => BespokeTimerSettings.Request(index, (int)value * 60)
        };

    private static float? ParseTime(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        string[] parts = text.Trim().Split(':');
        if (parts.Length > 3)
            return null;

        double total = 0;
        foreach (string part in parts)
        {
            if (!double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) || number < 0)
                return null;

            total = total * 60 + number;
        }

        if (parts.Length == 1)
            total *= 60;

        return (float)total;
    }
}