using System.Collections.Generic;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace PvPAdventure.Common.WorldGenChanges.EJ;

/// <summary>
/// Reworks chest loot after world generation, with a PRIMARY table and a SECONDARY table per kind of chest
/// </summary>
public class ChestLootRework : ModSystem
{

    private static readonly Rework[] Reworks =
    {
        new Rework
        {
            Name = "Gold Chest",
            Style = 1,
            RemovedFromPrimary = new int[] { ItemID.ShoeSpikes, ItemID.FlareGun },
            PrimaryTable = null,
            FallbackPrimary = new int[] { ItemID.HermesBoots, ItemID.CloudinaBottle, ItemID.MagicMirror, ItemID.BandofRegeneration },
            Companions = new Dictionary<int, int> { { ItemID.FlareGun, ItemID.Flare } }, // Flares come with the Flare Gun
            SecondaryChance = 3,
            SecondaryOptions = new[]
            {
                new[] { Entry(ItemID.ShoeSpikes) },
                new[] { Entry(ItemID.FlareGun), Entry(ItemID.Flare, 25, 49) }
            }
        },
        new Rework
        {
            Name = "Jungle Shrine (Ivy Chest)",
            Style = 10,
            RemovedFromPrimary = new int[] { ItemID.AnkletoftheWind, ItemID.FiberglassFishingPole },
            PrimaryTable = new int[] { ItemID.Boomstick, ItemID.FeralClaws, ItemID.StaffofRegrowth },
            FallbackPrimary = null,
            Companions = null,
            SecondaryChance = 3,
            SecondaryOptions = new[]
            {
                new[] { Entry(ItemID.AnkletoftheWind) },
                new[] { Entry(ItemID.FiberglassFishingPole) }
            }
        }
    };

    private class SecondaryItem
    {
        public int Type;
        public int MinStack = 1;
        public int MaxStack = 1; // inclusive
    }

    private class Rework
    {
        public string Name;

        public int Style;

        public int[] RemovedFromPrimary;

        public int[] PrimaryTable;

        public int[] FallbackPrimary;

        public Dictionary<int, int> Companions;

        public int SecondaryChance;

        public SecondaryItem[][] SecondaryOptions;
    }

    private static SecondaryItem Entry(int type, int minStack = 1, int maxStack = 1)
    {
        return new SecondaryItem { Type = type, MinStack = minStack, MaxStack = maxStack };
    }

    public override void ModifyWorldGenTasks(List<GenPass> tasks, ref double totalWeight)
    {
        tasks.Add(new PassLegacy("Chest Loot Rework", ApplyReworks));
    }

    private void ApplyReworks(GenerationProgress progress, GameConfiguration configuration)
    {
        progress.Message = "Reworking chest loot...";

        foreach (Rework rework in Reworks)
            Apply(rework);
    }

    private void Apply(Rework rework)
    {
        var chests = new List<Chest>();
        for (int i = 0; i < Main.maxChests; i++)
        {
            Chest chest = Main.chest[i];
            if (chest != null && IsChestOfStyle(chest, rework.Style))
                chests.Add(chest);
        }

        var primaryPool = BuildPrimaryPool(rework, chests);

        int primaryReplaced = 0;
        int secondaryAdded = 0;

        foreach (Chest chest in chests)
        {
            var kept = new List<Item>();
            var companionsToRemove = new HashSet<int>();
            bool removedPrimary = false;

            for (int slot = 0; slot < Chest.maxItems; slot++)
            {
                Item item = chest.item[slot];
                if (item.IsAir)
                    continue;

                if (Contains(rework.RemovedFromPrimary, item.type))
                {
                    if (slot == 0)
                        removedPrimary = true;

                    if (rework.Companions != null && rework.Companions.TryGetValue(item.type, out int companion))
                        companionsToRemove.Add(companion);

                    continue;
                }

                kept.Add(item);
            }

            if (companionsToRemove.Count > 0)
                kept.RemoveAll(item => companionsToRemove.Contains(item.type));

            if (removedPrimary && primaryPool.Count > 0)
            {
                kept.Insert(0, CreateItem(primaryPool[WorldGen.genRand.Next(primaryPool.Count)], 1));
                primaryReplaced++;
            }

            if (rework.SecondaryOptions != null
                && rework.SecondaryOptions.Length > 0
                && WorldGen.genRand.NextBool(rework.SecondaryChance)
                && AddSecondary(kept, rework.SecondaryOptions[WorldGen.genRand.Next(rework.SecondaryOptions.Length)]))
            {
                secondaryAdded++;
            }

            for (int slot = 0; slot < Chest.maxItems; slot++)
                chest.item[slot] = slot < kept.Count ? kept[slot] : new Item();
        }

        Mod.Logger.Info($"{rework.Name}: {chests.Count} chests reworked, {primaryReplaced} primary items replaced, "
            + $"{secondaryAdded} secondary items added");
    }

    private static List<int> BuildPrimaryPool(Rework rework, List<Chest> chests)
    {
        var pool = new List<int>();

        if (rework.PrimaryTable != null)
        {
            pool.AddRange(rework.PrimaryTable);
            return pool;
        }
        foreach (Chest chest in chests)
        {
            int first = chest.item[0].type;
            if (first != ItemID.None && !Contains(rework.RemovedFromPrimary, first))
                pool.Add(first);
        }

        if (pool.Count == 0 && rework.FallbackPrimary != null)
            pool.AddRange(rework.FallbackPrimary);

        return pool;
    }

    private static bool AddSecondary(List<Item> items, SecondaryItem[] option)
    {
        if (items.Count + option.Length > Chest.maxItems)
            return false;

        foreach (SecondaryItem entry in option)
            items.Add(CreateItem(entry.Type, WorldGen.genRand.Next(entry.MinStack, entry.MaxStack + 1)));

        return true;
    }

    private static Item CreateItem(int type, int stack)
    {
        Item item = new Item();
        item.SetDefaults(type);
        item.stack = stack;
        return item;
    }

    private static bool Contains(int[] types, int type)
    {
        if (types == null)
            return false;

        foreach (int t in types)
        {
            if (t == type)
                return true;
        }

        return false;
    }

    private static bool IsChestOfStyle(Chest chest, int style)
    {
        if (!WorldGen.InWorld(chest.x, chest.y, 5))
            return false;

        Tile tile = Main.tile[chest.x, chest.y];
        return tile.HasTile && tile.TileType == TileID.Containers && tile.TileFrameX / 36 == style;
    }
}