using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace PvPAdventure.Common.Game;

internal readonly record struct CountdownPortalFrame(
    Vector2 Center, float Scale, int Second, float Phase, float Opacity, float Age, int ReleaseAge,
    CountdownClashTeams Teams);

internal sealed class CountdownEffects : IDisposable
{
    internal const int ImpactTick = 18;
    internal const int CrossDustTick = 22;
    internal const int ReleaseDuration = 72;
    private const int SwordEntryTick = 4;
    private const int SwordSettleDuration = 6;
    private const int SwordHoldDuration = 3;
    private const int FadeTick = ImpactTick + SwordSettleDuration + SwordHoldDuration;
    private const int StarCrestDelayTicks = 3;
    private const float LastDigitFadeDuration = 8f / 60f;
    private const float GoLabelOffset = 32f;
    internal const float BottomReach = GoLabelOffset + 16f;
    private const int GlowSize = 48;
    private const float GateWidth = 108f;
    private const float GateHeight = 110f;
    private const float ArtPixel = 2f;
    private static readonly Color Violet = new(130, 73, 224);
    private static readonly Color Lilac = new(222, 183, 255);
    private static readonly Color Ivory = new(247, 229, 255);
    private static readonly Color GoColor = new(229, 207, 255);
    private static readonly Color ImpactColor = new(162, 87, 255);
    private static readonly Color DigitOutline = new(20, 12, 32);
    private static readonly Color LeftFallback = new(151, 88, 242);

    private readonly CountdownClash clash = new();
    private Effect gateEffect;
    private Texture2D circleGlow;
    private Texture2D lineGlow;

    internal void Draw(in CountdownPortalFrame frame, string goLabel)
    {
        bool releasing = frame.ReleaseAge >= 0;
        float ticks = Math.Max(0, frame.ReleaseAge);
        float opacity = frame.Opacity * (1f - MathHelper.SmoothStep(0f, 1f, (ticks - 2f) / 16f));
        float foregroundOpacity = releasing ? 0f : opacity * DigitAndStarFade(frame.Second, frame.Phase);

        if (opacity > .001f)
        {
            float handoff = releasing ? 1f : frame.Second == 1
                ? MathHelper.SmoothStep(0f, 1f, (frame.Phase - .78f) / .22f)
                : 0f;
            Vector2 gateSize = RoundToArtGrid(new Vector2(GateWidth, GateHeight) * frame.Scale);
            Vector2 gateCenter = SnapWorldArtPosition(frame.Center - gateSize * .5f) + gateSize * .5f;
            if (foregroundOpacity > 0f)
                DrawOrbit(frame, foregroundOpacity, front: false);
            DrawTeamGate(frame, gateCenter, gateSize, opacity, handoff);
            if (foregroundOpacity > 0f)
            {
                DrawCountdownMotes(frame, foregroundOpacity);
                DrawDigit(frame, foregroundOpacity);
                DrawOrbit(frame, foregroundOpacity, front: true);
            }
        }

        if (!releasing) return;

        if (ticks is > SwordEntryTick and < 19f)
            DrawHandoff(frame, ticks);
        DrawRelease(frame, ticks, goLabel);
    }

    internal static Vector2 OrbitPoint(Vector2 center, float scale, float phase) =>
        OrbitPointAtAngle(OrbitCenter(center, scale), OrbitRadius(scale), OrbitAngle(phase));

    internal static Vector2 ImpactPoint(Vector2 center, float scale) =>
        center - Vector2.UnitY * (20f * scale);

    internal static float StarLight(float phase) =>
        MathHelper.SmoothStep(0f, 1f, (MathF.Sin(OrbitAngle(phase)) - .72f) / .28f);

    internal static float DigitAndStarFade(int second, float phase) => second == 1
        ? MathHelper.SmoothStep(0f, 1f, (1f - phase) / LastDigitFadeDuration)
        : 1f;

    private static float OrbitAngle(float phase)
    {
        // The star reaches the front as the digit changes, then crests three ticks later.
        float rotation = (phase - StarCrestDelayTicks / 60f) * MathHelper.TwoPi;
        return MathHelper.PiOver2 + rotation - .40f * MathF.Sin(rotation);
    }

    private static Vector2 OrbitCenter(Vector2 center, float scale) => center + Vector2.UnitY * (14f * scale);

    private static Vector2 OrbitRadius(float scale) => new Vector2(33f, 9f) * scale;

    private static Vector2 OrbitPointAtAngle(Vector2 center, Vector2 radius, float angle) =>
        center + angle.ToRotationVector2() * radius;

    private static float StarVisibility(float depth) =>
        MathHelper.SmoothStep(.008f, 1f, (depth + .10f) / 1.10f);

    private static Color PortalTint(CountdownClashTeams teams) =>
        teams.HasViewerTint ? teams.Left.ColorAlongBlade(0f) : Violet;

    private void DrawOrbit(in CountdownPortalFrame frame, float opacity, bool front)
    {
        const int segments = 24;
        const float step = MathHelper.Pi / segments;
        float start = front ? 0f : MathHelper.Pi;
        float glint = OrbitAngle(frame.Phase);
        Color aura = PortalTint(frame.Teams);
        Color trail = Color.Lerp(Lilac, aura, .38f);
        Vector2 center = OrbitCenter(frame.Center, frame.Scale);
        Vector2 radius = OrbitRadius(frame.Scale);
        Vector2 last = OrbitPointAtAngle(center, radius, start);

        for (int i = 1; i <= segments; i++)
        {
            float angle = start + i * step;
            float midpoint = angle - step * .5f;
            float gap = MathHelper.WrapAngle(midpoint - glint);
            float streak = MathHelper.SmoothStep(0f, 1f, 1f + gap / 1.28f)
                * (1f - MathHelper.SmoothStep(0f, 1f, gap / .10f));
            float depth = StarVisibility(MathF.Sin(midpoint));
            Vector2 next = OrbitPointAtAngle(center, radius, angle);
            DrawLine(last, next, (3.5f + 4.2f * streak) * frame.Scale,
                Glow(aura, opacity * depth * (.12f + .52f * streak)));
            DrawLine(last, next, (1.45f + 1.2f * streak) * frame.Scale,
                Glow(trail, opacity * depth * (.13f + .65f * streak)));
            last = next;
        }

        for (int i = 1; i <= 4; i++)
        {
            float angle = glint - .16f * i;
            float depth = MathF.Sin(angle);
            if ((depth >= 0f) != front) continue;

            DrawArtPixel(OrbitPointAtAngle(center, radius, angle),
                Glow(trail, opacity * StarVisibility(depth) * (.68f - .12f * i)));
        }

        float starDepth = MathF.Sin(glint);
        if ((starDepth >= 0f) != front) return;

        float starOpacity = opacity * StarVisibility(starDepth);
        float crest = StarLight(frame.Phase);
        Vector2 head = OrbitPointAtAngle(center, radius, glint);
        DrawBloom(head, (11f + 19f * crest) * frame.Scale, Glow(aura, starOpacity * (.34f + .82f * crest)));
        DrawSparkle(head, Glow(Ivory, starOpacity * (.73f + .27f * crest)), .25f + .75f * crest);
    }

    private static void DrawCountdownMotes(in CountdownPortalFrame frame, float opacity)
    {
        const float duration = .32f;
        if (frame.Phase >= duration) return;

        float progress = frame.Phase / duration;
        float intensity = opacity * (1f - progress) * (1f - progress);
        Vector2 origin = OrbitPoint(frame.Center, frame.Scale, 0f);
        for (int i = 0; i < 6; i++)
        {
            Vector2 direction = (i * 2.4f).ToRotationVector2();
            float reach = (4f + (12f + i) * progress) * frame.Scale;
            DrawArtPixel(origin + direction * reach, Glow(i % 2 == 0 ? Lilac : Ivory, intensity * .62f));
        }
    }

    private static void DrawDigit(in CountdownPortalFrame frame, float opacity)
    {
        var font = FontAssets.DeathText.Value;
        string digit = frame.Second.ToString();
        Vector2 size = font.MeasureString(digit);
        float scale = Math.Min(29f * frame.Scale / font.MeasureString("8").X, 39f * frame.Scale / size.X);
        scale *= MathHelper.SmoothStep(1.12f, 1f, frame.Phase / .15f);
        DrawOutlinedText(digit, frame.Center, DigitOrigin(font, digit), scale, 1.85f * frame.Scale,
            Color.White * opacity, DigitOutline * (.96f * opacity));
    }

    private static Vector2 DigitOrigin(DynamicSpriteFont font, string digit)
    {
        Vector2 min = new(float.PositiveInfinity);
        Vector2 max = new(float.NegativeInfinity);
        float penX = 0f;
        for (int i = 0; i < digit.Length; i++)
        {
            if (!font.SpriteCharacters.TryGetValue(digit[i], out var glyph))
                glyph = font.DefaultCharacterData;

            // Match the font renderer's placement so the drawn glyph stays centered as it grows.
            penX += i == 0 ? Math.Max(0f, glyph.Kerning.X) : font.CharacterSpacing + glyph.Kerning.X;
            Vector2 corner = new(penX + glyph.Padding.X, glyph.Padding.Y);
            min = Vector2.Min(min, corner);
            max = Vector2.Max(max, corner + new Vector2(glyph.Glyph.Width, glyph.Glyph.Height));
            penX += glyph.Kerning.Y + glyph.Kerning.Z;
        }

        return (min + max) * .5f;
    }

    private void DrawTeamGate(in CountdownPortalFrame frame, Vector2 center, Vector2 gateSize, float opacity, float handoff)
    {
        gateEffect ??= ModContent.Request<Effect>("PvPAdventure/Assets/Countdown/ReturnGateTeamColor",
            AssetRequestMode.ImmediateLoad).Value;
        EffectParameterCollection parameters = gateEffect.Parameters;
        parameters["uTime"].SetValue(frame.Age);
        parameters["uHandoff"].SetValue(handoff);
        parameters["uShine"].SetValue(frame.ReleaseAge < 0
            ? StarLight(frame.Phase) * DigitAndStarFade(frame.Second, frame.Phase)
            : 0f);
        parameters["uTeamStrength"].SetValue(frame.Teams.HasViewerTint ? 1f : 0f);
        parameters["uLeftHilt"].SetValue(BladeColor(frame.Teams.Left, LeftFallback, 0f).ToVector3());
        parameters["uLeftMiddle"].SetValue(BladeColor(frame.Teams.Left, LeftFallback, .5f).ToVector3());
        parameters["uLeftTip"].SetValue(BladeColor(frame.Teams.Left, LeftFallback, 1f).ToVector3());
        parameters["uRightHilt"].SetValue(BladeColor(frame.Teams.Right, GoColor, 0f).ToVector3());
        parameters["uRightMiddle"].SetValue(BladeColor(frame.Teams.Right, GoColor, .5f).ToVector3());
        parameters["uRightTip"].SetValue(BladeColor(frame.Teams.Right, GoColor, 1f).ToVector3());

        SpriteBatch batch = Main.spriteBatch;
        Matrix zoom = Main.GameViewMatrix.ZoomMatrix;
        Texture2D quad = TextureAssets.MagicPixel.Value;
        Vector2 size = quad.Size();
        Vector2 scale = gateSize / size;
        batch.End();
        batch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp, null, null, gateEffect, zoom);
        try
        {
            batch.Draw(quad, center, null, Color.White * opacity,
                0f, size * .5f, scale, SpriteEffects.None, 0f);
        }
        finally
        {
            batch.End();
            batch.Begin(SpriteSortMode.Deferred, null, null, null, null, null, zoom);
        }
    }

    private static Color BladeColor(CountdownBladeTeams blade, Color fallback, float distance) =>
        blade.Hilt == 0 ? fallback : blade.ColorAlongBlade(distance);

    private void DrawHandoff(in CountdownPortalFrame frame, float ticks)
    {
        float travel = MathHelper.SmoothStep(0f, 1f, ticks / 14f);
        float fade = MathHelper.SmoothStep(0f, 1f, (ticks - SwordEntryTick) / 5f)
            * (1f - MathHelper.SmoothStep(0f, 1f, (ticks - 8f) / 11f));
        float separation = MathHelper.Lerp(13f, SwordOffset(ticks), travel) * frame.Scale;
        Vector2 center = frame.Center + Vector2.UnitY * (MathHelper.Lerp(2f, -8f, travel) * frame.Scale);
        float tintShift = .65f * travel;
        // Sample the palette at its shader breakpoints for the same color as the receding gate.
        Color left = Color.Lerp(BladeColor(frame.Teams.Left, LeftFallback, .5f),
            BladeColor(frame.Teams.Left, LeftFallback, 1f), tintShift);
        Color right = Color.Lerp(BladeColor(frame.Teams.Right, GoColor, .5f),
            BladeColor(frame.Teams.Right, GoColor, 1f), tintShift);
        DrawHandoffSpark(center - Vector2.UnitX * separation, frame.Scale, left, fade);
        DrawHandoffSpark(center + Vector2.UnitX * separation, frame.Scale, right, fade);
    }

    private void DrawHandoffSpark(Vector2 center, float scale, Color color, float fade)
    {
        DrawBloom(center, 21f * scale, Glow(color, .54f * fade));
        DrawSparkle(center, Glow(Color.Lerp(color, Ivory, .43f), .67f * fade), .28f);
    }

    private void DrawRelease(in CountdownPortalFrame frame, float ticks, string label)
    {
        float exit = MathHelper.SmoothStep(0f, 1f, (ticks - FadeTick) / (ReleaseDuration - FadeTick));
        float opacity = 1f - exit;
        float scale = frame.Scale;
        float flash = ticks >= ImpactTick
            ? 1f - MathHelper.SmoothStep(0f, 1f, (ticks - ImpactTick) / (.16f * ReleaseDuration))
            : 0f;
        Vector2 hit = ImpactPoint(frame.Center, scale);

        if (flash > 0f)
        {
            Color impact = Color.Lerp(ImpactColor, PortalTint(frame.Teams), .62f);
            DrawBloom(hit, 73f * scale, Glow(impact, .33f * flash));
            DrawBloom(hit, 36f * scale, Glow(GoColor, .20f * flash));
        }

        DrawSwords(frame, scale, ticks, opacity);

        if (flash > 0f)
            DrawSparkle(hit, Glow(Color.Cornsilk, .76f * flash), flash);

        float labelOpacity = opacity * MathHelper.SmoothStep(0f, 1f, (ticks - 8f) / 6f);
        if (labelOpacity > 0f)
            DrawGo(frame.Center, scale, label, labelOpacity, flash);
    }

    private void DrawSwords(in CountdownPortalFrame frame, float scale, float ticks, float opacity)
    {
        if (ticks <= SwordEntryTick || opacity <= 0f) return;

        float reveal = MathHelper.SmoothStep(0f, 1f, (ticks - SwordEntryTick) / 11f);
        float trail = .19f * SwordApproach(ticks)
            * (1f - MathHelper.SmoothStep(0f, 1f, (ticks - ImpactTick) / 4f));
        SpriteBatch batch = Main.spriteBatch;
        Matrix zoom = Main.GameViewMatrix.ZoomMatrix;
        batch.End();
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, null, null, zoom);
        try
        {
            if (trail > .012f)
                DrawSwordsAt(frame, scale, ticks - 2f, opacity * reveal * trail);
            DrawSwordsAt(frame, scale, ticks, opacity * reveal);
        }
        finally
        {
            batch.End();
            batch.Begin(SpriteSortMode.Deferred, null, null, null, null, null, zoom);
        }
    }

    private void DrawSwordsAt(in CountdownPortalFrame frame, float scale, float ticks, float opacity)
    {
        float approach = SwordApproach(ticks);
        Vector2 center = frame.Center + Vector2.UnitY * (MathHelper.Lerp(4f, 0f, approach) * scale);
        clash.DrawPair(center, SwordOffset(ticks) * scale, opacity, frame.Teams);
    }

    private static float SwordApproach(float ticks)
    {
        float amount = MathHelper.Clamp((ticks - SwordEntryTick) / (ImpactTick - SwordEntryTick), 0f, 1f);
        return amount * amount;
    }

    private static float SwordSettle(float ticks) =>
        MathHelper.SmoothStep(0f, 1f, (ticks - ImpactTick) / SwordSettleDuration);

    private static float SwordOffset(float ticks) =>
        MathHelper.Lerp(56f, 18f, SwordApproach(ticks)) * (1f - SwordSettle(ticks));

    private static void DrawGo(Vector2 center, float scale, string label, float opacity, float flash)
    {
        var font = FontAssets.DeathText.Value;
        Vector2 size = font.MeasureString(label);
        center += Vector2.UnitY * (GoLabelOffset * scale);
        float glyphScale = 63f * scale / Math.Max(size.X, 1f);
        Color outline = Color.Black * (.98f * opacity);
        Color fill = Color.Lerp(GoColor, Color.White, .70f * flash) * opacity;
        DrawOutlinedText(label, center, size * .5f, glyphScale, 2.45f * scale, fill, outline);
    }

    private static void DrawOutlinedText(string label, Vector2 center, Vector2 origin,
        float scale, float stroke, Color fill, Color outline)
    {
        var font = FontAssets.DeathText.Value;
        SpriteBatch batch = Main.spriteBatch;
        for (int i = 0; i < 8; i++)
        {
            Vector2 offset = (i * MathHelper.PiOver4).ToRotationVector2() * stroke;
            batch.DrawString(font, label, center + offset, outline, 0f, origin, scale, SpriteEffects.None, 0f);
        }
        batch.DrawString(font, label, center, fill, 0f, origin, scale, SpriteEffects.None, 0f);
    }

    private static Color Glow(Color color, float opacity) => new Color(color.R, color.G, color.B, (byte)0) * opacity;

    private static Vector2 RoundToArtGrid(Vector2 position) =>
        new Vector2(MathF.Round(position.X / ArtPixel), MathF.Round(position.Y / ArtPixel)) * ArtPixel;

    private static Vector2 SnapWorldArtPosition(Vector2 screenPosition) =>
        RoundToArtGrid(screenPosition + Main.screenPosition) - Main.screenPosition;

    private static void DrawArtPixel(Vector2 center, Color color) =>
        DrawArtCell(SnapWorldArtPosition(center - new Vector2(ArtPixel * .5f)), color);

    private static void DrawArtCell(Vector2 corner, Color color) =>
        Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, corner, new Rectangle(0, 0, 1, 1),
            color, 0f, Vector2.Zero, ArtPixel, SpriteEffects.None, 0f);

    private static void DrawSparkle(Vector2 center, Color color, float tips)
    {
        Vector2 corner = SnapWorldArtPosition(center - new Vector2(ArtPixel * .5f));
        Vector2 across = Vector2.UnitX * ArtPixel;
        Vector2 down = Vector2.UnitY * ArtPixel;
        DrawArtCell(corner, color);
        DrawArtCell(corner - down, color * .76f);
        DrawArtCell(corner + down, color * .64f);
        DrawArtCell(corner - across, color * .54f);
        DrawArtCell(corner + across, color * .54f);
        DrawArtCell(corner - down * 2f, color * (.48f * tips));
        DrawArtCell(corner + down * 2f, color * (.31f * tips));
        DrawArtCell(corner - across * 2f, color * (.23f * tips));
        DrawArtCell(corner + across * 2f, color * (.23f * tips));
    }

    private void DrawLine(Vector2 from, Vector2 to, float width, Color color)
    {
        lineGlow ??= CreateGlowMask(1, GlowSize);
        Vector2 travel = to - from;
        Main.spriteBatch.Draw(lineGlow, from, null, color, travel.ToRotation(), new Vector2(0f, GlowSize * .5f),
            new Vector2(travel.Length() + .5f, width / GlowSize), SpriteEffects.None, 0f);
    }

    private void DrawBloom(Vector2 center, float diameter, Color color)
    {
        circleGlow ??= CreateGlowMask(GlowSize, GlowSize);
        Main.spriteBatch.Draw(circleGlow, center, null, color, 0f, new Vector2(GlowSize * .5f),
            diameter / GlowSize, SpriteEffects.None, 0f);
    }

    private static Texture2D CreateGlowMask(int width, int height)
    {
        Color[] pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            Vector2 position = new((x + .5f) / width * 2f - 1f, (y + .5f) / height * 2f - 1f);
            float fade = Math.Max(0f, 1f - position.LengthSquared());
            pixels[y * width + x] = Color.White * (fade * fade * fade);
        }

        Texture2D texture = new(Main.instance.GraphicsDevice, width, height);
        texture.SetData(pixels);
        return texture;
    }

    public void Dispose()
    {
        circleGlow?.Dispose();
        lineGlow?.Dispose();
        clash.Dispose();
    }
}
