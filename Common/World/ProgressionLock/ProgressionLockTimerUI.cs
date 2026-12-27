using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using PylonMatch.Common.Game;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;

namespace PvPAdventure.Common.ProgressionLock;

/// <summary>
/// Draws the boss head with a lock on the shared timer panel while the lock timer runs: the boss that will be locked if the timer ends before it is slain.
/// </summary>
public static class ProgressionLockTimerUI
{
    public static void Draw(Rectangle panel, float opacity)
    {
        if (!ProgressionLockSystem.IsStage(ProgressionLockSystem.LockTimer))
            return;

        int boss = ProgressionLockSystem.CurrentTarget switch
        {
            ProgressionLockSystem.LockTarget.WallOfFlesh => NPCID.WallofFlesh,
            ProgressionLockSystem.LockTarget.Plantera => NPCID.Plantera,
            _ => -1
        };
        if (boss < 0)
            return;

        const int iconSize = 34;
        Vector2 center = panel.Center.ToVector2();

        if (TryGetBossHead(boss, out Texture2D head))
        {
            float scale = iconSize / (float)System.Math.Max(head.Width, head.Height);
            Main.spriteBatch.Draw(head, center, null, Color.White * (.5f * opacity), 0f,
                head.Size() / 2f, scale, SpriteEffects.None, 0f);
        }

        DrawLock(center + new Vector2(iconSize * .3f, iconSize * .3f), 1.2f, opacity);
    }

    public static string GetTooltip()
    {
        string stage = GameSession.Instance.StageId;
        if (stage == ProgressionLockSystem.EndTimer)
            return "The game ends when this timer ends, unless a Lunatic Cultist is alive: then it goes into overtime";

        if (stage == ProgressionLockSystem.OvertimeTimer)
            return "Overtime: the game ends when the Lunatic Cultist is defeated";

        if (stage != ProgressionLockSystem.LockTimer)
            return null;

        return ProgressionLockSystem.CurrentTarget switch
        {
            ProgressionLockSystem.LockTarget.WallOfFlesh =>
                "When this timer ends, the world locks in pre-hardmode and the game's end timer starts",
            ProgressionLockSystem.LockTarget.Plantera =>
                "When this timer ends, Plantera is locked and the game's end timer starts. If Plantera is defeated first, the time left is added to the end timer.",
            _ => "When this timer ends, the game's end timer starts"
        };
    }

    private static bool TryGetBossHead(int npcType, out Texture2D texture)
    {
        texture = null;
        int index = NPCID.Sets.BossHeadTextures[npcType];
        if (index < 0 || index >= TextureAssets.NpcHeadBoss.Length)
            return false;

        texture = TextureAssets.NpcHeadBoss[index].Value;
        return texture != null;
    }

    /// <summary>
    /// A small padlock built from rectangles.
    /// TODO: swap this for the vanilla hotbar lock texture once its asset path is confirmed.
    /// </summary>
    private static void DrawLock(Vector2 center, float scale, float opacity)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Color outline = Color.Black * (.9f * opacity);
        Color body = new Color(240, 200, 80) * opacity;

        int u = System.Math.Max(1, (int)System.Math.Round(scale));
        int cx = (int)center.X;
        int cy = (int)center.Y;

        // Shackle (outline, then the gold ring with a hole)
        Main.spriteBatch.Draw(pixel, new Rectangle(cx - 4 * u, cy - 8 * u, 8 * u, 7 * u), outline);
        Main.spriteBatch.Draw(pixel, new Rectangle(cx - 3 * u, cy - 7 * u, 6 * u, 6 * u), body);
        Main.spriteBatch.Draw(pixel, new Rectangle(cx - 1 * u, cy - 5 * u, 2 * u, 4 * u), outline);

        // Body
        Main.spriteBatch.Draw(pixel, new Rectangle(cx - 6 * u, cy - 3 * u, 12 * u, 9 * u), outline);
        Main.spriteBatch.Draw(pixel, new Rectangle(cx - 5 * u, cy - 2 * u, 10 * u, 7 * u), body);

        // Keyhole
        Main.spriteBatch.Draw(pixel, new Rectangle(cx - 1 * u, cy - 1 * u, 2 * u, 3 * u), outline);
    }
}