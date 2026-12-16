using Microsoft.Xna.Framework;
using PylonMatch.Common.Game;
using System;
using System.Collections.Generic;
using System.IO;
using Terraria;
using Terraria.Chat;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace PvPAdventure.Common.BespokeTimer;

/// <summary>
/// Timer-driven boss progression
/// A "lock" timer for a boss turns into the next boss's "spawn" timer (keeping its remaining time) when that boss is defeated.
/// If a lock timer runs out first, that boss is flagged as locked and the End of Game timer starts.
/// If players spawn a boss before its spawn timer ends, the unused time is added to its lock timer.
/// </summary>
public class BespokeProgression : ModSystem
{
    public const string WofSpawn = "wof_spawn";
    public const string WofLock = "wof_lock";
    public const string MechSpawn = "mech_spawn";
    public const string MechLock = "mech_lock";
    public const string PlanteraSpawn = "plantera_spawn";
    public const string PlanteraLock = "plantera_lock";
    public const string GolemSpawn = "golem_spawn";
    public const string EndTimer = "end_timer";

    public const int EndIndex = 7;

    private static readonly string[] StageIds =
        [WofSpawn, WofLock, MechSpawn, MechLock, PlanteraSpawn, PlanteraLock, GolemSpawn, EndTimer];

    private static readonly string[] StageLabels =
    [
        "Wall of Flesh spawns", "Wall of Flesh lock",
        "Mechanical boss spawns", "Mechanical bosses lock",
        "Plantera spawns", "Plantera lock",
        "Golem spawns", "Game ends"
    ];

    private const int Minute = 60 * 60;

    private static int WofSpawnTicks => BespokeTimerSettings.WofSpawn;
    
    private static int[] LockTicks =>
        [BespokeTimerSettings.WofLock, BespokeTimerSettings.MechLock, BespokeTimerSettings.PlanteraLock, BespokeTimerSettings.EndOfGame];

    public static bool WallOfFleshLocked { get; private set; }
    public static bool MechBossesLocked { get; private set; }
    public static bool PlanteraLocked { get; private set; }

    private static GameEvent _owner;
    private static int _pollCounter;

    public static int StageIndex(string stageId) => Array.IndexOf(StageIds, stageId);
    public static bool IsProgressionStage(string stageId) => StageIndex(stageId) >= 0;
    public static bool IsStage(string stageId) => GameSession.Instance.StageId == stageId;

    public static void Begin(GameEvent owner)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        _owner = owner;
        _pollCounter = 0;
        WallOfFleshLocked = false;
        MechBossesLocked = false;
        PlanteraLocked = false;
        Enter(0, WofSpawnTicks);
    }

    public static void Tick(GameEvent owner)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (!IsProgressionStage(GameSession.Instance.StageId))
            return;

        _owner = owner;

        // Cheap enough, but there's no need to scan NPCs every single tick.
        if (++_pollCounter % 6 != 0)
            return;

        ResolveEarlyProgress();
    }
    
    public static bool HandleExpiry(GameEvent owner)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return true;

        int stage = StageIndex(GameSession.Instance.StageId);
        if (stage < 0 || stage == EndIndex)
            return false; 

        _owner = owner;
        int boss = stage / 2;

        if (stage % 2 == 0)
        {
            SpawnBoss(boss);
            Enter(stage + 1, LockTicks[boss]);
            return true;
        }

        // Lock timer ran out.
        if (IsDefeated(boss))
        {
            Enter(stage + 1, 0);
            return true;
        }

        LockBoss(boss);
        Enter(EndIndex, LockTicks[3]);
        return true;
    }

    private static void Enter(int stageIndex, int ticks)
    {
        if (_owner == null)
            return;

        GameSession.Instance.SetStage(_owner, StageIds[stageIndex], StageLabels[stageIndex], ticks, playing: true);
    }
    private static void ResolveEarlyProgress()
    {
        GameSession session = GameSession.Instance;
        int start = StageIndex(session.StageId);
        if (start < 0 || session.RemainingTicks < 0)
            return;

        int stage = start;
        int remaining = session.RemainingTicks;

        while (true)
        {
            int boss = stage / 2;

            if (stage % 2 == 0)
            {
                if (!HasSpawned(boss) && !IsDefeated(boss))
                    break;

                remaining += LockTicks[boss]; 
                stage++;
            }
            else if (stage < EndIndex && IsDefeated(boss))
            {
                stage++; 
            }
            else
            {
                break;
            }
        }

        if (stage != start)
            Enter(stage, remaining);
    }

    private static bool HasSpawned(int boss) => boss switch
    {
        0 => NPC.AnyNPCs(NPCID.WallofFlesh),
        1 => NPC.AnyNPCs(NPCID.TheDestroyer) || NPC.AnyNPCs(NPCID.Retinazer)
             || NPC.AnyNPCs(NPCID.Spazmatism) || NPC.AnyNPCs(NPCID.SkeletronPrime),
        2 => NPC.AnyNPCs(NPCID.Plantera),
        3 => NPC.AnyNPCs(NPCID.Golem),
        _ => false
    };

    private static bool IsDefeated(int boss) => boss switch
    {
        0 => Main.hardMode,
        1 => NPC.downedMechBoss1 && NPC.downedMechBoss2 && NPC.downedMechBoss3,
        2 => NPC.downedPlantBoss,
        3 => NPC.downedGolemBoss,
        _ => false
    };

    private static void LockBoss(int boss)
    {
        string name;
        switch (boss)
        {
            case 0:
                WallOfFleshLocked = true;
                name = "The Wall of Flesh";
                break;
            case 1:
                MechBossesLocked = true;
                name = "The mechanical bosses";
                break;
            case 2:
                PlanteraLocked = true;
                name = "Plantera";
                break;
            default:
                return;
        }

        BossLockEffects.OnBossLocked(boss);

        BroadcastMessage($"{name} wasn't defeated in time. The game will end in {LockTicks[3] / Minute} minutes.",
            new Color(255, 102, 255));
    }

    private static void SpawnBoss(int boss)
    {
        switch (boss)
        {
            case 0: SpawnWallOfFlesh(); break;
            case 1: ModContent.GetInstance<MechBossSpawnSystem>().SpawnRandomUndefeatedMechBoss(); break;
            case 2: SpawnPlantera(); break;
            case 3: SpawnGolem(); break;
        }
    }

    private static void SpawnWallOfFlesh()
    {
        if (Main.hardMode || NPC.AnyNPCs(NPCID.WallofFlesh))
            return;

        bool dungeonOnLeft = Main.dungeonX < Main.maxTilesX / 2;
        int xTile = dungeonOnLeft ? Main.maxTilesX - 100 : 100;
        int yTile = Main.UnderworldLayer + (Main.maxTilesY - Main.UnderworldLayer) / 2;

        NPC.NewNPC(new EntitySource_WorldEvent(), xTile * 16, yTile * 16, NPCID.WallofFlesh);

        BroadcastMessage("The Wall Of Flesh has awoken (woke) but it is also bespoke (bespoke)",
            new Color(255, 102, 255));
    }

    private static void SpawnPlantera()
    {
        if (NPC.downedPlantBoss || NPC.AnyNPCs(NPCID.Plantera))
            return;

        int spawnX, spawnY;

        var bulbs = new List<Point>();
        for (int tx = 0; tx < Main.maxTilesX; tx++)
        {
            for (int ty = 0; ty < Main.maxTilesY; ty++)
            {
                Tile tile = Main.tile[tx, ty];
                if (tile.HasTile && tile.TileType == TileID.PlanteraBulb)
                    bulbs.Add(new Point(tx, ty));
            }
        }

        if (bulbs.Count > 0)
        {
            Point chosen = bulbs[Main.rand.Next(bulbs.Count)];
            spawnX = chosen.X * 16;
            spawnY = chosen.Y * 16;
        }
        else
        {
            Point jungleSpot = FindUndergroundJungleSpot();

            if (jungleSpot == Point.Zero)
            {
                NPC.downedPlantBoss = true;
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.WorldData);
                BroadcastMessage("Bespoke Plantera!!!", new Color(255, 102, 255));
                return;
            }

            spawnX = jungleSpot.X * 16;
            spawnY = jungleSpot.Y * 16;
        }

        NPC.NewNPC(new EntitySource_WorldEvent(), spawnX, spawnY, NPCID.Plantera);

        BroadcastMessage("Holy fuck... look at your map... its bespoke Plantera...",
            new Color(255, 102, 255));
    }

    private static Point FindUndergroundJungleSpot()
    {
        int xStart = Main.maxTilesX / 4;
        int xEnd = Main.maxTilesX * 3 / 4;
        int yStart = (int)Main.worldSurface + 80;
        int yEnd = Main.UnderworldLayer;

        for (int tx = xStart; tx < xEnd; tx++)
        {
            for (int ty = yStart; ty < yEnd; ty++)
            {
                Tile tile = Main.tile[tx, ty];
                if (tile.HasTile && tile.TileType == TileID.JungleGrass)
                    return new Point(tx, ty);
            }
        }

        return Point.Zero;
    }

    private static void SpawnGolem()
    {
        if (NPC.downedGolemBoss || NPC.AnyNPCs(NPCID.Golem))
            return;

        Point altarPos = Point.Zero;
        bool found = false;

        for (int tx = 0; tx < Main.maxTilesX && !found; tx++)
        {
            for (int ty = 0; ty < Main.maxTilesY && !found; ty++)
            {
                Tile tile = Main.tile[tx, ty];
                if (tile.HasTile && tile.TileType == TileID.LihzahrdAltar)
                {
                    altarPos = new Point(tx, ty);
                    found = true;
                }
            }
        }

        if (!found)
        {
            NPC.downedGolemBoss = true;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.WorldData);
            return;
        }

        NPC.NewNPC(new EntitySource_WorldEvent(), altarPos.X * 16, (altarPos.Y - 4) * 16, NPCID.Golem);

        BroadcastMessage("The Bespoke Golem has arrived!", new Color(255, 102, 255));
    }

    private static void BroadcastMessage(string text, Color colour)
    {
        if (Main.netMode == NetmodeID.Server)
            ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral(text), colour);
        else
            Main.NewText(text, colour.R, colour.G, colour.B);
    }

    public override void OnWorldUnload()
    {
        _owner = null;
        _pollCounter = 0;
        WallOfFleshLocked = false;
        MechBossesLocked = false;
        PlanteraLocked = false;
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(WallOfFleshLocked);
        writer.Write(MechBossesLocked);
        writer.Write(PlanteraLocked);
    }

    public override void NetReceive(BinaryReader reader)
    {
        WallOfFleshLocked = reader.ReadBoolean();
        MechBossesLocked = reader.ReadBoolean();
        PlanteraLocked = reader.ReadBoolean();
    }
}