using Microsoft.Xna.Framework;
using PylonMatch.Common.Scoreboard;
using System;
using Terraria;
using Terraria.Enums;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace PvPAdventure.Common.Statistics.UI;

[Autoload(Side = ModSide.Client)]
public class AdventureScoreboardHeader : ModSystem
{
    public override void Load() => ScoreboardTeamHeader.DrawExtra = DrawTeamExtra;
    public override void Unload() => ScoreboardTeamHeader.DrawExtra = null;

    private static void DrawTeamExtra(Rectangle corner, Team team)
    {
        ModContent.GetInstance<PointsManager>().Points.TryGetValue(team, out int points);
        string label = points == 1 ? "1 point" : $"{points} points";
        var font = FontAssets.MouseText.Value;
        float scale = Math.Min(1.38f, (corner.Width - 4f) / font.MeasureString(label).X);

        // Align the visible glyphs at the fitted scale, excluding the font's line spacing.
        float top = float.MaxValue, bottom = float.MinValue;
        foreach (char c in label)
        {
            if (c == ' ') continue;
            var glyph = font.SpriteCharacters.TryGetValue(c, out var sprite) ? sprite : font.DefaultCharacterData;
            top = Math.Min(top, glyph.Padding.Y);
            bottom = Math.Max(bottom, glyph.Padding.Y + glyph.Glyph.Height);
        }

        Vector2 position = new(corner.Center.X, corner.Center.Y - (top + bottom) * .5f * scale);
        Utils.DrawBorderString(Main.spriteBatch, label, position, Color.White, scale, .5f);
    }
}
