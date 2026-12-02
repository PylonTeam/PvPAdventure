using Terraria;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;

namespace PvPAdventure.Common.Fishing;

internal sealed class FishingInventoryPlayer : ModPlayer
{
    private const int MouseItemSlot = 58;
    private int castSlot;
    private Item castRod;
    private Item cursorPotion;

    public override void Load()
    {
        On_Player.dropItemCheck += KeepRodSelected;
        On_Player.ItemCheck_Inner += UseCursorPotion;
    }

    public override void Unload()
    {
        On_Player.dropItemCheck -= KeepRodSelected;
        On_Player.ItemCheck_Inner -= UseCursorPotion;
    }

    internal void RecordCast(Item rod)
    {
        if (Player.selectedItem == MouseItemSlot || !ReferenceEquals(Player.HeldItem, rod))
            return;

        castSlot = Player.selectedItem;
        castRod = rod;
    }

    private static void KeepRodSelected(On_Player.orig_dropItemCheck orig, Player player)
    {
        if (player.whoAmI != Main.myPlayer || Main.mouseItem.IsAir)
        {
            orig(player);
            return;
        }

        var fishing = player.GetModPlayer<FishingInventoryPlayer>();
        if (fishing.castRod == null)
        {
            orig(player);
            return;
        }

        if (!fishing.IsCastingRodSelected() || PlayerInput.InBuildingMode || PlayerInput.ShouldFastUseItem)
        {
            fishing.EndCast();
            orig(player);
            return;
        }

        // Let vanilla process the cursor stack, including returning or dropping it.
        orig(player);
        if (player.selectedItem != MouseItemSlot || !fishing.HasBobber())
            return;

        Item cursorItem = Main.mouseItem;
        bool usePotion = player.controlUseItem && player.releaseUseItem && !player.mouseInterface &&
            !Main.blockMouse && IsDrinkablePotion(cursorItem);
        if (usePotion && cursorItem.type is ItemID.RecallPotion or ItemID.TeleportationPotion or ItemID.PotionOfReturn)
        {
            // Return potions can send the selected slot to other clients during the teleport.
            fishing.EndCast();
            return;
        }

        player.selectedItem = fishing.castSlot;
        if (player.controlUseItem)
        {
            if (usePotion)
                fishing.cursorPotion = cursorItem;

            // Require a release even if drinking the last potion empties the cursor.
            player.delayUseItem = true;
        }
        player.controlUseItem = false;
        player.controlUseTile = false;
    }

    private static bool IsDrinkablePotion(Item item) => !item.IsAir && item.consumable && item.hairDye < 0 &&
        item.useStyle is ItemUseStyleID.DrinkLiquid or ItemUseStyleID.DrinkLong or ItemUseStyleID.DrinkOld;

    private static void UseCursorPotion(On_Player.orig_ItemCheck_Inner orig, Player player)
    {
        var fishing = player.GetModPlayer<FishingInventoryPlayer>();
        if (fishing.cursorPotion == null || !ReferenceEquals(Main.mouseItem, fishing.cursorPotion))
        {
            fishing.cursorPotion = null;
            orig(player);
            return;
        }

        // Vanilla handles the potion and cursor stack. The bobber still sees the rod between item updates.
        Item potion = player.inventory[MouseItemSlot];
        int stack = potion.stack;
        player.selectedItem = MouseItemSlot;
        player.controlUseItem = player.itemAnimation == 0;
        try
        {
            orig(player);
        }
        finally
        {
            player.selectedItem = fishing.castSlot;
            player.controlUseItem = false;
            fishing.cursorPotion = player.itemAnimation > 0 ? Main.mouseItem : null;
        }
        if (potion.stack != stack)
            Recipe.FindRecipes();
    }

    public override bool CanUseItem(Item item) =>
        Player.whoAmI != Main.myPlayer || Main.mouseItem.IsAir || !ReferenceEquals(item, castRod);

    public override bool PreItemCheck()
    {
        // Hotbar and radial selection can change the active item after dropItemCheck.
        if (castRod != null && !IsCastingRodSelected())
            EndCast();
        return true;
    }

    public override void PostUpdate()
    {
        if (Player.itemAnimation == 0)
            cursorPotion = null;

        if (castRod != null && !HasBobber())
        {
            castRod = null;
            cursorPotion = null;
        }
    }

    private bool IsCastingRodSelected() => Player.selectedItem == castSlot &&
        ReferenceEquals(Player.inventory[castSlot], castRod) && castRod.fishingPole > 0;

    private bool HasBobber()
    {
        foreach (Projectile projectile in Main.ActiveProjectiles)
            if (projectile.owner == Player.whoAmI && projectile.bobber)
                return true;
        return false;
    }

    private void EndCast()
    {
        castRod = null;
        cursorPotion = null;
        Player.RemoveAllFishingBobbers();
    }
}

internal sealed class FishingInventoryBobber : GlobalProjectile
{
    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        if (projectile.bobber && projectile.owner == Main.myPlayer &&
            source is EntitySource_ItemUse { Entity: Player player, Item.fishingPole: > 0 } itemUse)
        {
            player.GetModPlayer<FishingInventoryPlayer>().RecordCast(itemUse.Item);
        }
    }
}
