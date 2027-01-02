using System.Collections.Generic;
using System.Linq;
using Terraria.ID;

namespace PvPAdventure.Common.Statistics;

/// <summary>Use the same encounter columns for the game scoreboard and the spectator feed.</summary>
internal static class BossScoreboard
{
    internal static List<short> Order(IEnumerable<short> configured, int npcCount, bool onlyWorldEvil, bool crimson)
    {
        var bosses = configured.Where(id => id > 0 && id < npcCount).Select(id => id switch
        {
            NPCID.EaterofWorldsBody or NPCID.EaterofWorldsTail => NPCID.EaterofWorldsHead,
            NPCID.Spazmatism => NPCID.Retinazer,
            _ => id
        }).Distinct().ToList();

        // A single explicitly configured evil boss is always shown.
        if (onlyWorldEvil && bosses.Contains(NPCID.EaterofWorldsHead) && bosses.Contains(NPCID.BrainofCthulhu))
            bosses.Remove(crimson ? NPCID.EaterofWorldsHead : NPCID.BrainofCthulhu);
        return bosses;
    }

    // Older saves can contain just the last part defeated by the team.
    internal static bool Completed(ISet<short> downed, short boss) =>
        downed.Contains(boss) ||
        boss == NPCID.EaterofWorldsHead && (downed.Contains(NPCID.EaterofWorldsBody) || downed.Contains(NPCID.EaterofWorldsTail)) ||
        boss == NPCID.Retinazer && downed.Contains(NPCID.Spazmatism);
}
