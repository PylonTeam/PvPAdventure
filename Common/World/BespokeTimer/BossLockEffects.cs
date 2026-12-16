using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
namespace PvPAdventure.Common.BespokeTimer;

/// <summary>
/// What a "locked" boss does once its lock timer has run out without it being defeated. Mostly just giving points and not dropping its loot normally
/// </summary>
public class BossLockEffects : ModSystem
{
    private static bool _suppressWorldEffects;

    private static bool _mech1, _mech2, _mech3, _mechAny;

    public static bool IsLockableBoss(int npcType) =>
        npcType is NPCID.WallofFlesh or NPCID.TheDestroyer or NPCID.Retinazer
            or NPCID.Spazmatism or NPCID.SkeletronPrime or NPCID.Plantera;

    public static bool IsNpcLocked(int npcType) => npcType switch
    {
        NPCID.WallofFlesh => BespokeProgression.WallOfFleshLocked,
        NPCID.TheDestroyer or NPCID.Retinazer or NPCID.Spazmatism or NPCID.SkeletronPrime
            => BespokeProgression.MechBossesLocked,
        NPCID.Plantera => BespokeProgression.PlanteraLocked,
        _ => false
    };

    public static void OnBossLocked(int boss)
    {
        if (boss != 1)
            return;

        _mech1 = NPC.downedMechBoss1;
        _mech2 = NPC.downedMechBoss2;
        _mech3 = NPC.downedMechBoss3;
        _mechAny = NPC.downedMechBossAny;
    }
    public static void GateDropsBehindLock(NPC npc, NPCLoot npcLoot)
    {
        if (npc.type is NPCID.TheDestroyer or NPCID.Retinazer or NPCID.Spazmatism or NPCID.SkeletronPrime)
            return;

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

    public override void OnWorldUnload()
    {
        _suppressWorldEffects = false;
        _mech1 = _mech2 = _mech3 = _mechAny = false;
    }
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
            if (message.Contains("jungle grows restless") || message.Contains("echoing from the dungeon"))
                return;
        }

        orig(text, color, excludedPlayer);
    }
    public override void PostUpdateEverything()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        bool changed = false;

        if (BespokeProgression.WallOfFleshLocked && Main.hardMode)
        {
            Main.hardMode = false;
            changed = true;
        }

        if (BespokeProgression.PlanteraLocked && NPC.downedPlantBoss)
        {
            NPC.downedPlantBoss = false;
            changed = true;
        }

        if (BespokeProgression.MechBossesLocked)
        {
            changed |= Restore(ref NPC.downedMechBoss1, _mech1);
            changed |= Restore(ref NPC.downedMechBoss2, _mech2);
            changed |= Restore(ref NPC.downedMechBoss3, _mech3);
            changed |= Restore(ref NPC.downedMechBossAny, _mechAny);
        }

        if (changed && Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
    }

    private static bool Restore(ref bool flag, bool value)
    {
        if (flag == value)
            return false;

        flag = value;
        return true;
    }
}
public class ChlorophyteLock : GlobalTile
{
    private static bool Locked(int type) =>
        type == TileID.Chlorophyte && BespokeProgression.MechBossesLocked;

    public override bool CanKillTile(int i, int j, int type, ref bool blockDamaged) =>
        !Locked(type);

    public override bool CanReplace(int i, int j, int type, int tileTypeBeingPlaced) =>
        !Locked(type);

    public override bool CanExplode(int i, int j, int type) =>
        !Locked(type);
}