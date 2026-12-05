using Terraria;
using Terraria.ModLoader;

namespace PvPAdventure.Common.Game.StatTrackers;

/// <summary>
/// Keeps track of PvP damage dealt, damage taken, and weapon damage during a match.
/// </summary>
internal sealed class DamageTracker : ModPlayer
{
    // OnHurt runs for both surviving and lethal hits. PostHurt skips lethal hits.
    public override void OnHurt(Player.HurtInfo info)
    {
        if (!info.PvP || info.DamageSource == null)
            return;

        int attackerSlot = info.DamageSource.SourcePlayerIndex;
        if ((uint)attackerSlot >= Main.maxPlayers)
            return;

        MatchStatsPlayer.RecordServerDamage(Main.player[attackerSlot], Player, info);
    }
}
