using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using PylonMatch.Common.Game;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;

namespace PvPAdventure.Common.BespokeTimer;

/// <summary>
/// Draws the boss head (and a lock for lock timers) on the shared timer panel for the progression timers.
/// Hook it up from the adventure GameEvent's DrawTimerDecoration / TimerTooltip overrides.
/// </summary>
public static class BespokeProgressionTimerUI
{
    private static readonly int[][] BossGroups =
    [
        [NPCID.WallofFlesh],
        [NPCID.TheDestroyer, NPCID.Retinazer, NPCID.SkeletronPrime],
        [NPCID.Plantera],
        [NPCID.Golem],
    ];

    public static void Draw(Rectangle panel, float opacity)
    {
        int stage = BespokeProgression.StageIndex(GameSession.Instance.StageId);
        if (stage < 0 || stage == BespokeProgression.EndIndex)
            return;

        bool isLock = stage % 2 == 1;
        int[] bosses = BossGroups[stage / 2];

        int iconSize = bosses.Length == 1 ? 34 : 24;
        int spacing = iconSize + 4;
        float firstX = panel.Center.X - spacing * (bosses.Length - 1) / 2f;

        for (int i = 0; i < bosses.Length; i++)
        {
            Vector2 center = new(firstX + spacing * i, panel.Center.Y);

            if (TryGetBossHead(bosses[i], out Texture2D head))
            {
                float scale = iconSize / (float)System.Math.Max(head.Width, head.Height);
                Main.spriteBatch.Draw(head, center, null, Color.White * (.5f * opacity), 0f,
                    head.Size() / 2f, scale, SpriteEffects.None, 0f);
            }

            if (isLock)
                DrawLock(center + new Vector2(iconSize * .3f, iconSize * .3f), iconSize >= 30 ? 1.2f : 1f, opacity);
        }
    }

    public static string GetTooltip()
    {
        return GameSession.Instance.StageId switch
        {
            BespokeProgression.WofSpawn => "The Wall of Flesh spawns when this timer ends",
            BespokeProgression.WofLock => "Defeat the Wall of Flesh before this timer ends, or the world locks and the game's end timer starts",
            BespokeProgression.MechSpawn => "A mechanical boss spawns at the dungeon when this timer ends",
            BespokeProgression.MechLock => "Defeat all three mechanical bosses before this timer ends, or the world locks and the game's end timer starts",
            BespokeProgression.PlanteraSpawn => "Plantera spawns when this timer ends",
            BespokeProgression.PlanteraLock => "Defeat Plantera before this timer ends, or the world locks and the game's end timer starts",
            BespokeProgression.GolemSpawn => "Golem spawns when this timer ends",
            BespokeProgression.EndTimer => "The game ends when this timer ends",
            _ => null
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

    // TODO: swap this for a lock texture once it is made (thanks AI)
    private static void DrawLock(Vector2 center, float scale, float opacity)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Color outline = Color.Black * (.9f * opacity);
        Color body = new Color(240, 200, 80) * opacity;

        int u = System.Math.Max(1, (int)System.Math.Round(scale));
        int cx = (int)center.X;
        int cy = (int)center.Y;

        Rectangle shackleOutline = new(cx - 4 * u, cy - 8 * u, 8 * u, 7 * u);
        Main.spriteBatch.Draw(pixel, shackleOutline, outline);
        Main.spriteBatch.Draw(pixel, new Rectangle(cx - 3 * u, cy - 7 * u, 6 * u, 6 * u), body);
        Main.spriteBatch.Draw(pixel, new Rectangle(cx - 1 * u, cy - 5 * u, 2 * u, 4 * u), outline);
        Main.spriteBatch.Draw(pixel, new Rectangle(cx - 6 * u, cy - 3 * u, 12 * u, 9 * u), outline);
        Main.spriteBatch.Draw(pixel, new Rectangle(cx - 5 * u, cy - 2 * u, 10 * u, 7 * u), body);
        Main.spriteBatch.Draw(pixel, new Rectangle(cx - 1 * u, cy - 1 * u, 2 * u, 3 * u), outline);
    }
}