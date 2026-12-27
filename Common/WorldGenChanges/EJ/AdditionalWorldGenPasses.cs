using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using Terraria;
using Terraria.GameContent.Biomes;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace PvPAdventure.Common.WorldGenChanges.EJ;

public class AdditionalWorldGenPasses : ModSystem
{
    public override void ModifyWorldGenTasks(List<GenPass> tasks, ref double totalWeight)
    {
        AddExtraMahoganyTrees(tasks);
        AddForTheWorthyOreVeins(tasks);
        RemoveWorldGenTiles(tasks);
    }

    private void RemoveWorldGenTiles(List<GenPass> tasks)
    {
        int finalCleanupIndex = tasks.FindIndex(genpass => genpass.Name.Equals("Final Cleanup"));
        int insertIndex = finalCleanupIndex == -1 ? tasks.Count : finalCleanupIndex;

        var tileTypesToRemove = new HashSet<int>
        {
            TileID.Loom,
            TileID.Kegs,
            TileID.Anvils,
        };

        tasks.Insert(insertIndex, new PassLegacy("Remove Worldgen Tiles", delegate (GenerationProgress progress, GameConfiguration passConfig)
        {
            progress.Message = "Removing unwanted tiles...";

            for (int x = 0; x < Main.maxTilesX; x++)
            {
                progress.Set((double)x / Main.maxTilesX);
                for (int y = 0; y < Main.maxTilesY; y++)
                {
                    Tile tile = Main.tile[x, y];
                    if (tile.HasTile && tileTypesToRemove.Contains(tile.TileType))
                    {
                        tile.HasTile = false;
                        tile.TileType = 0;
                    }
                }
            }
        }));
    }

    private void AddExtraMahoganyTrees(List<GenPass> tasks)
    {
        int jungleTreesIndex = tasks.FindIndex(genpass => genpass.Name.Equals("Jungle Trees"));
        if (jungleTreesIndex == -1) return;

        tasks.Insert(jungleTreesIndex + 1, new PassLegacy("Extra Rich Mahogany Trees", delegate (GenerationProgress progress, GameConfiguration passConfig)
        {
            progress.Message = "Planting extra mahogany trees...";
            try
            {
                var mahoganyTreeBiome = new MahoganyTreeBiome();
                int extraTrees = WorldGen.genRand.Next(40, 80);
                int treesPlaced = 0;
                int attempts = 0;

                while (treesPlaced < extraTrees && attempts < 10000)
                {
                    int x = WorldGen.genRand.Next(200, Main.maxTilesX - 200);
                    int y = WorldGen.genRand.Next((int)Main.worldSurface + 100, (int)Main.rockLayer + 100);
                    Point point = new(x, y);

                    if (IsJungleArea(point.X, point.Y) && mahoganyTreeBiome.Place(point, GenVars.structures))
                    {
                        treesPlaced++;
                        attempts = 0;
                    }
                    attempts++;
                }
                ModContent.GetInstance<PvPAdventure>().Logger.Info($"Placed {treesPlaced} extra mahogany trees");
            }
            catch (Exception ex)
            {
                ModContent.GetInstance<PvPAdventure>().Logger.Info($"Mahogany tree generation failed: {ex.Message}");
            }
        }));
    }

    private bool IsJungleArea(int x, int y)
    {
        int jungleTiles = 0;
        int totalTiles = 0;

        for (int checkX = x - 10; checkX <= x + 10; checkX += 2)
        {
            for (int checkY = y - 10; checkY <= y + 10; checkY += 2)
            {
                if (!WorldGen.InWorld(checkX, checkY))
                    continue;

                Tile tile = Framing.GetTileSafely(checkX, checkY);
                if (tile.HasTile && (tile.TileType == TileID.JungleGrass || tile.TileType == TileID.Mud))
                    jungleTiles++;
                totalTiles++;
            }
        }

        return totalTiles > 0 && jungleTiles * 100 / totalTiles >= 25;
    }

    private void AddForTheWorthyOreVeins(List<GenPass> tasks)
    {
        int shiniesIndex = tasks.FindIndex(genpass => genpass.Name.Equals("Shinies"));
        if (shiniesIndex == -1) return;

        tasks.Insert(shiniesIndex + 1, new PassLegacy("Extra For The Worthy Ore Veins", delegate (GenerationProgress progress, GameConfiguration passConfig)
        {
            progress.Message = "Enriching ore deposits...";

            ushort evilOreType = WorldGen.crimson ? TileID.Crimtane : TileID.Demonite;
            ushort richOreType = DetectRichOreType();
            int minY = (int)Main.rockLayer;
            int maxY = Main.UnderworldLayer - 50;

            double sizeScale = Main.maxTilesX / 4200.0;

            int richVeinCount = Math.Max(6, (int)(sizeScale * 100));
            int richVeinsPlaced = AddOreVeins(richOreType, richVeinCount, 7, 16, 20, 30, minY, maxY);
            int evilVeinCount = Math.Max(3, (int)(sizeScale * 45));
            int evilVeinsPlaced = AddOreVeins(evilOreType, evilVeinCount, 4, 7, 10, 20, minY, maxY);

            ModContent.GetInstance<PvPAdventure>().Logger.Info($"Added {richVeinsPlaced} extra gold/platinum veins and {evilVeinsPlaced} extra evil-ore veins");
        }));
    }

    private ushort DetectRichOreType()
    {
        const int step = 15;
        for (int x = 0; x < Main.maxTilesX; x += step)
        {
            for (int y = (int)Main.worldSurface; y < Main.maxTilesY; y += step)
            {
                if (!WorldGen.InWorld(x, y)) continue;

                Tile tile = Main.tile[x, y];
                if (!tile.HasTile) continue;

                if (tile.TileType == TileID.Gold) return TileID.Gold;
                if (tile.TileType == TileID.Platinum) return TileID.Platinum;
            }
        }
        return TileID.Gold;
    }

    private int AddOreVeins(ushort tileType, int veinCount, int minStrength, int maxStrength, int minSteps, int maxSteps, int minY, int maxY)
    {
        int placed = 0;
        int attempts = 0;
        int maxAttempts = veinCount * 50;

        while (placed < veinCount && attempts < maxAttempts)
        {
            int x = WorldGen.genRand.Next(100, Main.maxTilesX - 100);
            int y = WorldGen.genRand.Next(minY, maxY);

            if (WorldGen.InWorld(x, y))
            {
                double strength = WorldGen.genRand.Next(minStrength, maxStrength + 1);
                int steps = WorldGen.genRand.Next(minSteps, maxSteps + 1);
                WorldGen.OreRunner(x, y, strength, steps, tileType);
                placed++;
            }
            attempts++;
        }

        return placed;
    }
}
