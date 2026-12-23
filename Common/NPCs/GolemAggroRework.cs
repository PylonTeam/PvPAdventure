using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PvPAdventure.Common.NPCs;

/// <summary>
/// Golem only targets players behind the natural temple wall, and stays within 50 tiles of its altar.
/// </summary>
internal class GolemAggroRework : GlobalNPC
{
    public const float AggroRange = 175f * 16f;
    private const float AltarRange = 50f * 16f;
    private const int AltarSearchTiles = 100;

    private Vector2 altarCenter;
    private bool hasAltar;

    public override bool InstancePerEntity => true;

    public static bool IsGolemPart(NPC npc) => npc.type is
        NPCID.Golem or NPCID.GolemHead or NPCID.GolemHeadFree or
        NPCID.GolemFistLeft or NPCID.GolemFistRight;

    public override bool AppliesToEntity(NPC npc, bool lateInstantiation) => IsGolemPart(npc);

    public static bool CanAggro(NPC npc, Player player) =>
        player.active && !player.dead &&
        Vector2.DistanceSquared(npc.Center, player.Center) <= AggroRange * AggroRange &&
        IsBehindTempleWall(player);

    public override void OnSpawn(NPC npc, IEntitySource source) =>
        hasAltar = TryFindAltar(npc.Center, out altarCenter);

    public override void SendExtraAI(NPC npc, BitWriter bitWriter, BinaryWriter binaryWriter)
    {
        bitWriter.WriteBit(hasAltar);
        binaryWriter.WriteVector2(altarCenter);
    }

    public override void ReceiveExtraAI(NPC npc, BitReader bitReader, BinaryReader binaryReader)
    {
        hasAltar = bitReader.ReadBit();
        altarCenter = binaryReader.ReadVector2();
    }

    public override bool PreAI(NPC npc)
    {
        Player target = FindTarget(npc);
        if (target != null)
            npc.target = target.whoAmI;

        return true;
    }

    public override void PostAI(NPC npc)
    {
        if (hasAltar)
            KeepNearAltar(npc);
    }

    private static Player FindTarget(NPC npc)
    {
        Player nearest = null;
        float best = float.MaxValue;

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player player = Main.player[i];
            if (!CanAggro(npc, player))
                continue;

            float distance = Vector2.DistanceSquared(npc.Center, player.Center);
            if (distance < best)
            {
                best = distance;
                nearest = player;
            }
        }

        return nearest;
    }

    public override void Load() => On_NPC.TargetClosest += OnTargetClosest;

    private static void OnTargetClosest(On_NPC.orig_TargetClosest orig, NPC self, bool faceTarget)
    {
        orig(self, faceTarget);

        if (!IsGolemPart(self))
            return;

        Player player = FindTarget(self);
        if (player == null)
            return;

        self.target = player.whoAmI;
        self.targetRect = player.Hitbox;

        if (faceTarget)
        {
            self.direction = player.Center.X < self.Center.X ? -1 : 1;
            self.directionY = player.Center.Y < self.Center.Y ? -1 : 1;
        }
    }
    private static bool IsBehindTempleWall(Player player)
    {
        Point tile = player.Center.ToTileCoordinates();
        return Framing.GetTileSafely(tile.X, tile.Y).WallType == WallID.LihzahrdBrickUnsafe;
    }

    private static bool TryFindAltar(Vector2 origin, out Vector2 center)
    {
        Point start = origin.ToTileCoordinates();
        float best = float.MaxValue;
        center = Vector2.Zero;

        for (int x = start.X - AltarSearchTiles; x <= start.X + AltarSearchTiles; x++)
        {
            for (int y = start.Y - AltarSearchTiles; y <= start.Y + AltarSearchTiles; y++)
            {
                if (!WorldGen.InWorld(x, y))
                    continue;

                Tile tile = Main.tile[x, y];
                if (!tile.HasTile || tile.TileType != TileID.LihzahrdAltar || tile.TileFrameX != 0 || tile.TileFrameY != 0)
                    continue;

                Vector2 candidate = new(x * 16f + 24f, y * 16f + 16f);
                float distance = Vector2.DistanceSquared(origin, candidate);

                if (distance < best)
                {
                    best = distance;
                    center = candidate;
                }
            }
        }

        return best < float.MaxValue;
    }
    private void KeepNearAltar(NPC npc)
    {
        Vector2 offset = npc.Center + npc.velocity - altarCenter;

        if (offset.LengthSquared() <= AltarRange * AltarRange)
            return;

        Vector2 limit = altarCenter + Vector2.Normalize(offset) * AltarRange;

        if (Vector2.Distance(npc.Center, altarCenter) > AltarRange)
        {
            npc.Center = limit;
            npc.velocity = Vector2.Zero;
        }
        else
        {
            npc.velocity = limit - npc.Center;
        }

        npc.netUpdate = true;
    }
}