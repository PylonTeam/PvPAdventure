using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace PvPAdventure.Common.ProgressionLock;

/// <summary>
/// What a "locked" boss does once the lock timer has run out (see <see cref="ProgressionLockSystem"/>).
/// </summary>
public class BossLockEffects : ModSystem
{
    // True only while vanilla runs NPCLoot for a locked boss.
    private static bool _suppressWorldEffects;
    public static bool IsLockableBoss(int npcType) =>
        npcType is NPCID.WallofFlesh or NPCID.Plantera;
    public static bool IsNpcLocked(int npcType) => npcType switch
    {
        NPCID.WallofFlesh => ProgressionLockSystem.IsActive && ProgressionLockSystem.WallOfFleshLocked,
        NPCID.Plantera => ProgressionLockSystem.IsActive && ProgressionLockSystem.PlanteraLocked,
        _ => false
    };

    /// <summary>
    /// Wraps every drop rule of a lockable boss in a condition that is only true while the boss isn't locked.
    /// </summary>
    public static void GateDropsBehindLock(NPC npc, NPCLoot npcLoot)
    {
        var existing = npcLoot.Get().ToList();
        npcLoot.RemoveWhere(_ => true);

        var gate = new LeadingConditionRule(new BossNotLockedCondition(npc.type));
        foreach (IItemDropRule rule in existing)
            gate.OnSuccess(rule);

        npcLoot.Add(gate);
    }

    private sealed class BossNotLockedCondition(int npcType) : IItemDropRuleCondition
    {
        public bool CanDrop(DropAttemptInfo info) => !IsNpcLocked(npcType);
        public bool CanShowItemDropInUI() => true;
        public string GetConditionDescription() => "Unless the boss is locked";
    }

    public override void Load()
    {
        On_NPC.NPCLoot += NpcLootHook;
        On_NPC.SetEventFlagCleared += SetEventFlagClearedHook;
        On_WorldGen.StartHardmode += StartHardmodeHook;
        On_ChatHelper.BroadcastChatMessage += BroadcastChatMessageHook;
    }

    public override void OnWorldUnload() => _suppressWorldEffects = false;
    private static void NpcLootHook(On_NPC.orig_NPCLoot orig, NPC self)
    {
        if (!IsNpcLocked(self.type))
        {
            orig(self);
            return;
        }

        bool previous = _suppressWorldEffects;
        _suppressWorldEffects = true;
        try
        {
            orig(self);
        }
        finally
        {
            _suppressWorldEffects = previous;
        }
    }
    private static void SetEventFlagClearedHook(On_NPC.orig_SetEventFlagCleared orig, ref bool eventFlag, int gameEventId)
    {
        if (_suppressWorldEffects)
            return;

        orig(ref eventFlag, gameEventId);
    }
    private static void StartHardmodeHook(On_WorldGen.orig_StartHardmode orig)
    {
        if (_suppressWorldEffects)
            return;

        orig();
    }
    private static void BroadcastChatMessageHook(On_ChatHelper.orig_BroadcastChatMessage orig, NetworkText text, Color color, int excludedPlayer)
    {
        if (_suppressWorldEffects)
        {
            string message = text?.ToString() ?? "";
            if (message.Contains("echoing from the dungeon"))
                return;
        }

        orig(text, color, excludedPlayer);
    }
    public override void PostUpdateEverything()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !ProgressionLockSystem.IsActive)
            return;

        bool changed = false;

        if (ProgressionLockSystem.WallOfFleshLocked && Main.hardMode)
        {
            Main.hardMode = false;
            changed = true;
        }

        if (ProgressionLockSystem.PlanteraLocked && NPC.downedPlantBoss)
        {
            NPC.downedPlantBoss = false;
            changed = true;
        }

        if (changed && Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
    }
}