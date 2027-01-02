using PvPAdventure.Common.Statistics;
using Terraria.ID;

static void Check(bool ok, string description)
{
    if (!ok) throw new InvalidOperationException(description);
}

// Model one modded boss with a dynamic type, some invalid definitions, and both world evils.
const short santa = 702;
short[] order = [-1, NPCID.KingSlime, NPCID.EaterofWorldsBody, NPCID.EaterofWorldsHead,
    NPCID.BrainofCthulhu, 0, NPCID.Spazmatism, NPCID.Retinazer, santa, santa, 703];
var corruption = BossScoreboard.Order(order, 703, true, false);
Check(corruption.SequenceEqual([NPCID.KingSlime, NPCID.EaterofWorldsHead, NPCID.Retinazer, santa]),
    "Keep server order and remove invalid, duplicate, multipart and opposite-world entries.");
Check(BossScoreboard.Order(order, 703, true, true)
    .SequenceEqual([NPCID.KingSlime, NPCID.BrainofCthulhu, NPCID.Retinazer, santa]),
    "Crimson worlds show Brain of Cthulhu.");
Check(BossScoreboard.Order(order, 703, false, false).Count == 5 &&
    BossScoreboard.Order([NPCID.BrainofCthulhu], 703, true, false).Single() == NPCID.BrainofCthulhu,
    "Respect both an explicit single evil and servers that display both.");
Check(BossScoreboard.Order([], 703, true, true).Count == 0, "Allow an empty boss list.");

HashSet<short> red = [NPCID.EaterofWorldsTail, NPCID.Spazmatism, NPCID.BlueSlime];
HashSet<short> blue = [santa];
Check(corruption.Where(id => BossScoreboard.Completed(red, id)).SequenceEqual([NPCID.EaterofWorldsHead, NPCID.Retinazer]) &&
    corruption.Where(id => BossScoreboard.Completed(blue, id)).SequenceEqual([santa]),
    "Normalize saved multipart kills, exclude other NPCs, and keep teams separate.");
Console.WriteLine("PASS Adventure boss order, world evil settings, multipart kills, modded IDs and team completions");
