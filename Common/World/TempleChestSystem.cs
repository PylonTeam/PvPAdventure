using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ErkySSC.Common.RegionProtection;
using Microsoft.Xna.Framework;
using MonoMod.Cil;
using PvPAdventure.Core.Net;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PvPAdventure.Common.World;

/// <summary>Adventure locks the original Lihzahrd chests without changing their vanilla tiles.</summary>
public sealed class TempleChestSystem : ModSystem
{
    private const int LihzahrdStyle = 16;
    private const string SaveKey = "lockedChests";
    private static readonly HashSet<Point16> Locked = [];
    private bool initialized;

    public override void Load()
    {
        On_Chest.IsLocked_int_int_Tile += IsLocked;
        IL_Player.TileInteractionsUse += KeepKeyWhenOpeningTempleDoor;
    }

    public override void Unload()
    {
        On_Chest.IsLocked_int_int_Tile -= IsLocked;
        IL_Player.TileInteractionsUse -= KeepKeyWhenOpeningTempleDoor;
    }

    public override void ClearWorld()
    {
        Locked.Clear();
        initialized = false;
    }

    public override void PostWorldLoad()
    {
        // Snapshot only once. Chests players place later must stay unlocked across reloads.
        if (initialized)
            return;

        initialized = true;
        var world = Main.ActiveWorldFileData;
        // In older Adventure saves an ordinary chest can be a previously unlocked custom tile.
        if (world.WorldGenModsRecorded && world.TryGetModVersionGeneratedWith(Mod.Name, out var version)
            && version < new Version(1, 6))
            return;

        foreach (Chest chest in Main.chest)
        {
            if (chest == null || !WorldGen.InWorld(chest.x, chest.y, 1))
                continue;

            Tile tile = Main.tile[chest.x, chest.y];
            if (tile.HasTile && tile.TileType == ModContent.TileType<LockedLihzahrdChest>())
            {
                // Legacy saves may predate tModLoader's world generation metadata.
                Locked.Clear();
                return;
            }

            if (IsLihzahrd(tile) && tile.WallType == WallID.LihzahrdBrickUnsafe
                && chest.item.Any(item => item != null && !item.IsAir))
                Locked.Add(new Point16(chest.x, chest.y));
        }
    }

    public override void SaveWorldData(TagCompound tag)
    {
        // During world creation there has not been a gameplay load yet.
        if (initialized)
            tag[SaveKey] = Locked.ToList();
    }

    public override void LoadWorldData(TagCompound tag)
    {
        if (tag.ContainsKey(SaveKey))
        {
            Locked.UnionWith(tag.GetList<Point16>(SaveKey));
            initialized = true;
        }
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write((ushort)Locked.Count);
        foreach (Point16 chest in Locked)
        {
            writer.Write(chest.X);
            writer.Write(chest.Y);
        }
    }

    public override void NetReceive(BinaryReader reader)
    {
        Locked.Clear();
        int count = reader.ReadUInt16();
        for (int i = 0; i < count; i++)
            Locked.Add(new Point16(reader.ReadInt16(), reader.ReadInt16()));
    }

    private static bool IsLihzahrd(Tile tile) =>
        tile.HasTile && tile.TileType == TileID.Containers && tile.TileFrameX / 36 == LihzahrdStyle;

    private static Point16 TopLeft(int x, int y, Tile tile) =>
        new(x - tile.TileFrameX % 36 / 18, y - tile.TileFrameY % 36 / 18);

    private static bool IsLocked(On_Chest.orig_IsLocked_int_int_Tile orig, int x, int y, Tile tile) =>
        orig(x, y, tile) || (IsLihzahrd(tile) && Locked.Contains(TopLeft(x, y, tile)));

    internal static bool IsTempleLock(int x, int y)
    {
        if (!WorldGen.InWorld(x, y, 1))
            return false;

        Tile tile = Main.tile[x, y];
        return tile.HasTile && (tile.TileType == ModContent.TileType<LockedLihzahrdChest>()
            || (IsLihzahrd(tile) && Locked.Contains(TopLeft(x, y, tile))));
    }

    // Vanilla accepts requests to open or change a chest without asking Chest.IsLocked.
    public override bool HijackGetData(ref byte messageType, ref BinaryReader reader, int playerNumber)
    {
        if (Main.netMode != NetmodeID.Server)
            return false;

        if (messageType == MessageID.RequestChestOpen)
            return IsTempleLock(reader.ReadInt16(), reader.ReadInt16());

        if (messageType is MessageID.SyncChestItem or MessageID.SyncPlayerChest)
        {
            int index = reader.ReadInt16();
            return index >= 0 && index < Main.chest.Length && Main.chest[index] is { } chest
                && IsTempleLock(chest.x, chest.y);
        }

        return false;
    }

    internal static void RequestUnlock(int x, int y)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            TryUnlock(Main.LocalPlayer, x, y);
        else if (Main.netMode == NetmodeID.MultiplayerClient)
            Packet(x, y).Send();
    }

    private static ModPacket Packet(int x, int y)
    {
        ModPacket packet = ModContent.GetInstance<PvPAdventure>().GetPacket();
        packet.Write((byte)AdventurePacketIdentifier.TempleChest);
        packet.Write((short)x);
        packet.Write((short)y);
        return packet;
    }

    internal static void HandlePacket(BinaryReader reader, int sender)
    {
        int x = reader.ReadInt16();
        int y = reader.ReadInt16();
        if (Main.netMode == NetmodeID.Server && sender >= 0 && sender < Main.maxPlayers)
            TryUnlock(Main.player[sender], x, y);
        else if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            int slot = reader.ReadInt16();
            if (slot >= 0)
                ApplyKeyCount(Main.LocalPlayer, slot, reader.ReadInt16());
            Locked.Remove(new Point16(x, y));
            PlayUnlock(x, y);
        }
    }

    internal static bool TryUnlock(Player player, int x, int y)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !player.active || player.dead || player.ghost
            || !IsTempleLock(x, y) || !player.IsInTileInteractionRange(x, y, TileReachCheckSettings.Simple))
            return false;

        Point16 chest = TopLeft(x, y, Main.tile[x, y]);
        var regions = RegionSystem.Instance;
        if (!regions.Allows(player, RegionField.CanInteract)
            || !regions.AllowsTiles(new Rectangle(chest.X, chest.Y, 2, 2), RegionField.CanInteract, player)
            || Chest.FindChest(chest.X, chest.Y) < 0 || !ConsumeKey(player, out int slot))
            return false;

        // Legacy locks are represented by the tile itself. Convert them only on unlock.
        if (!Locked.Remove(chest))
            ConvertLegacyChest(chest);

        if (Main.netMode == NetmodeID.Server)
        {
            int recipient = slot >= PlayerItemSlotID.Bank4_0 ? player.whoAmI : -1;
            NetMessage.SendData(MessageID.SyncEquipment, recipient, number: player.whoAmI, number2: slot);
            // Only the owner needs the slot, especially for a key stored in the Void Vault.
            ModPacket notice = Packet(chest.X, chest.Y);
            notice.Write((short)-1);
            notice.Send(ignoreClient: player.whoAmI);

            ModPacket receipt = Packet(chest.X, chest.Y);
            receipt.Write((short)slot);
            receipt.Write((short)KeySlot(player, slot).stack);
            receipt.Send(player.whoAmI);
        }
        else
            PlayUnlock(chest.X, chest.Y);
        return true;
    }

    private static Item KeySlot(Player player, int slot) => slot >= PlayerItemSlotID.Bank4_0
        ? player.bank4.item[slot - PlayerItemSlotID.Bank4_0]
        : player.inventory[slot];

    // A non-SSC client can also receive SyncEquipment while quick stacking. Never spend a second key.
    private static void ApplyKeyCount(Player player, int slot, int remaining)
    {
        Item key = KeySlot(player, slot);
        if (key.type != ItemID.TempleKey || key.stack != remaining + 1)
            return;

        if (remaining == 0)
            key.TurnToAir();
        else
            key.stack = remaining;
    }

    private static bool ConsumeKey(Player player, out int slot)
    {
        slot = player.FindItem(ItemID.TempleKey);
        if (slot >= 0)
            return player.ConsumeItem(ItemID.TempleKey);

        if (!player.useVoidBag())
            return false;

        Item[] vault = player.bank4.item;
        int index = Array.FindIndex(vault, item => item.type == ItemID.TempleKey && item.stack > 0);
        if (index < 0)
            return false;

        slot = PlayerItemSlotID.Bank4_0 + index;
        if (--vault[index].stack == 0)
            vault[index].TurnToAir();
        return true;
    }

    private static void ConvertLegacyChest(Point16 chest)
    {
        for (int dx = 0; dx < 2; dx++)
        for (int dy = 0; dy < 2; dy++)
        {
            Tile tile = Main.tile[chest.X + dx, chest.Y + dy];
            tile.TileType = TileID.Containers;
            tile.TileFrameX = (short)(LihzahrdStyle * 36 + dx * 18);
            tile.TileFrameY = (short)(dy * 18);
        }

        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendTileSquare(-1, chest.X, chest.Y, 2, 2);
    }

    private static void PlayUnlock(int x, int y)
    {
        Vector2 position = new Vector2(x, y) * 16;
        SoundEngine.PlaySound(SoundID.Unlock, position);
        for (int i = 0; i < 16; i++)
            Dust.NewDust(position, 32, 32, DustID.Gold);
    }

    // The temple door requires the key, but only chests consume it.
    private static void KeepKeyWhenOpeningTempleDoor(ILContext il)
    {
        var c = new ILCursor(il);
        c.GotoNext(i => i.MatchCall<WorldGen>("UnlockDoor"));
        c.GotoPrev(i => i.MatchDup());
        c.Index -= 4;
        c.RemoveRange(9);

        c.GotoNext(i => i.MatchCall<WorldGen>("UnlockDoor"));
        c.GotoNext(i => i.MatchCall<WorldGen>("UnlockDoor"));
        c.GotoPrev(i => i.MatchDup());
        c.Index -= 5;
        c.RemoveRange(10);
    }
}

public sealed class TempleChestTiles : GlobalTile
{
    public override void RightClick(int i, int j, int type)
    {
        if (type == TileID.Containers && TempleChestSystem.IsTempleLock(i, j))
            TempleChestSystem.RequestUnlock(i, j);
    }

    public override void MouseOver(int i, int j, int type)
    {
        if (!TempleChestSystem.IsTempleLock(i, j))
            return;

        var player = Main.LocalPlayer;
        player.cursorItemIconID = ItemID.TempleKey;
        player.cursorItemIconEnabled = true;
        player.cursorItemIconText = "";
        player.noThrow = 2;
    }
}
