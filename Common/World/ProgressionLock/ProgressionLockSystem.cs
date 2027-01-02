using System;
using System.IO;
using Microsoft.Xna.Framework;
using PvPAdventure.Common.Game;
using PylonMatch.Common.Game;
using PylonMatch.Common.Pause;
using Terraria;
using Terraria.Chat;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace PvPAdventure.Common.ProgressionLock;

/// <summary>
/// Progression Lock System
/// </summary>
public class ProgressionLockSystem : ModSystem
{
    public const string LockTimer = "lock_timer";
    public const string EndTimer = "end_timer";
    public const string OvertimeTimer = "overtime";

    public enum LockTarget { None, WallOfFlesh, Plantera }
    public static bool WallOfFleshLocked { get; private set; }
    public static bool PlanteraLocked { get; private set; }
    public static int OvertimeTicks { get; private set; }

    private static GameEvent _owner;

    public static bool IsProgressionStage(string stageId) => stageId is LockTimer or EndTimer or OvertimeTimer;

    public static bool IsOvertime => IsStage(OvertimeTimer);

    public static string OvertimeText =>
        IsOvertime ? "-" + GameTimerUISystem.FormatTime(OvertimeTicks / 60 * 60) : null;

    public static bool IsActive => GameSession.Instance is { IsRunning: true, SelectedEvent: GameManager } session
        && IsProgressionStage(session.StageId);

    public static bool IsStage(string stageId) => IsActive && GameSession.Instance.StageId == stageId;
    public static LockTarget CurrentTarget =>
        !Main.hardMode ? LockTarget.WallOfFlesh
        : !NPC.downedPlantBoss ? LockTarget.Plantera
        : LockTarget.None;

    internal static int LockBoss => !IsStage(LockTimer) ? 0 : CurrentTarget switch
    {
        LockTarget.WallOfFlesh => NPCID.WallofFlesh,
        LockTarget.Plantera => NPCID.Plantera,
        _ => 0
    };

    public static void Begin(GameEvent owner)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        _owner = owner;
        WallOfFleshLocked = false;
        PlanteraLocked = false;
        OvertimeTicks = 0;
        Enter(LockTimer, "Progression locks", ProgressionLockSettings.LockTimer);
    }

    public static void Tick(GameEvent owner)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (!IsStage(LockTimer) || !NPC.downedPlantBoss)
            return;

        // Plantera fell before the lock timer ran out: whatever is left of it goes onto the end timer.
        _owner = owner;
        int endTicks = Math.Min(GameSession.MaxDurationTicks,
            ProgressionLockSettings.EndOfGame + Math.Max(0, GameSession.Instance.RemainingTicks));
        int endMinutes = (int)Math.Round(endTicks / 3600.0);

        BroadcastMessage($"Plantera has been defeated. The game ends in {endMinutes} minutes.", new Color(255, 102, 255));
        Enter(EndTimer, "Game ends", endTicks);
    }
    public static bool HandleExpiry(GameEvent owner)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return true;

        string stage = GameSession.Instance.StageId;

        // The end timer ends the game, unless a Lunatic Cultist is still alive: then it turns into overtime.
        if (stage == EndTimer)
        {
            if (!NPC.AnyNPCs(NPCID.CultistBoss))
                return false;

            _owner = owner;
            OvertimeTicks = 0;
            BroadcastMessage("Overtime! The game ends when the Lunatic Cultist is defeated.", new Color(255, 70, 70));
            Enter(OvertimeTimer, "Overtime", -1);
            return true;
        }

        if (stage != LockTimer)
            return false;

        _owner = owner;
        LockCurrentStage();
        Enter(EndTimer, "Game ends", ProgressionLockSettings.EndOfGame);
        return true;
    }

    // Overtime
    public override void PostUpdateEverything()
    {
        if (!IsOvertime)
            return;

        GameSession session = GameSession.Instance;
        bool held = session.ClockPaused || session.ClockSuspended || ModContent.GetInstance<PauseManager>().IsPaused;

        if (!held)
            OvertimeTicks++;

        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        // The game ends once the Cultist is gone.
        if (!NPC.AnyNPCs(NPCID.CultistBoss))
        {
            _owner?.End();
            return;
        }

        if (!held && Main.netMode == NetmodeID.Server && OvertimeTicks % 60 == 0)
            NetMessage.SendData(MessageID.WorldData);
    }

    private static void Enter(string stageId, string label, int ticks)
    {
        if (_owner == null)
            return;

        GameSession.Instance.SetStage(_owner, stageId, label, ticks, playing: true);
    }

    private static void LockCurrentStage()
    {
        int endMinutes = (int)Math.Round(ProgressionLockSettings.EndOfGame / 3600.0);
        string ending = $"The game ends in {endMinutes} minutes.";

        switch (CurrentTarget)
        {
            case LockTarget.WallOfFlesh:
                WallOfFleshLocked = true;
                BroadcastMessage($"Time's up. The world is locked in pre-hardmode. {ending}", new Color(255, 102, 255));
                break;

            case LockTarget.Plantera:
                PlanteraLocked = true;
                BroadcastMessage($"Time's up. Plantera is locked and the world can no longer advance past it. {ending}",
                    new Color(255, 102, 255));
                break;

            default:
                BroadcastMessage($"Time's up. {ending}", new Color(255, 102, 255));
                break;
        }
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
        WallOfFleshLocked = false;
        PlanteraLocked = false;
        OvertimeTicks = 0;
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(WallOfFleshLocked);
        writer.Write(PlanteraLocked);
        writer.Write(OvertimeTicks);
    }

    public override void NetReceive(BinaryReader reader)
    {
        WallOfFleshLocked = reader.ReadBoolean();
        PlanteraLocked = reader.ReadBoolean();
        OvertimeTicks = reader.ReadInt32();
    }
}
