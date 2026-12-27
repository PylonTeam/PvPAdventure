using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace PvPAdventure.Common.RacePeriod;

/// <summary>
/// Tracks custom Spirit Animal animation while RacePeriod is active.
/// </summary>
public sealed class RacePeriodVisuals : ModPlayer
{
    private enum SpriteAnimationState : byte
    {
        None,
        Standing,
        Running,
        Airborne,
        PoweredAirborne
    }

    private SpriteAnimationState spriteAnimationState;
    private RacePeriodSpriteSheet lastSpriteSheet;
    private bool hasLastSpriteSheet;
    private int spriteFrame;
    private float spriteFrameCounter;
    private RacePeriodTrail wake = new();
    private int trailMountType = -1;
    private RacePeriodSpriteSheet? trailSpriteSheet;

    public override ModPlayer Clone(Player newEntity)
    {
        RacePeriodVisuals clone = (RacePeriodVisuals)base.Clone(newEntity);
        // Character previews and copied players must never share or display live movement history.
        clone.wake = new RacePeriodTrail();
        clone.trailMountType = -1;
        clone.trailSpriteSheet = null;
        return clone;
    }

    internal bool TryGetCustomDraw(out RacePeriodSpriteSheet spriteSheet, out int frame)
    {
        if (Player.TryGetModPlayer(out RacePeriodPlayer race) && race.IsRacing &&
            race.TryGetSpriteSheet(out spriteSheet))
        {
            frame = spriteFrame;
            return true;
        }

        spriteSheet = default;
        frame = 0;
        return false;
    }

    public override void PostUpdate()
    {
        if (!Player.active || Player.dead || !Player.TryGetModPlayer(out RacePeriodPlayer race) || !race.IsRacing)
        {
            ResetTrail();
            ResetSpriteAnimation();
            return;
        }

        bool hasCustom = race.TryGetSpriteSheet(out RacePeriodSpriteSheet spriteSheet);
        UpdateTrail(hasCustom ? spriteSheet : null);
        SpawnSparkle();
        if (!hasCustom)
        {
            ResetSpriteAnimation();
            return;
        }

        SpriteAnimationState state;
        RacePeriodAnimationRange animation;
        if (Player.velocity.Y != 0f)
        {
            bool powered = race.UsingPoweredAirAnimation;
            state = powered ? SpriteAnimationState.PoweredAirborne : SpriteAnimationState.Airborne;
            animation = powered ? spriteSheet.PoweredAirborne : spriteSheet.Airborne;
        }
        else if (Math.Abs(Player.velocity.X) > 0.05f)
        {
            state = SpriteAnimationState.Running;
            animation = spriteSheet.Running;
        }
        else
        {
            state = SpriteAnimationState.Standing;
            animation = spriteSheet.Standing;
        }

        if (!hasLastSpriteSheet || lastSpriteSheet != spriteSheet || spriteAnimationState != state)
        {
            hasLastSpriteSheet = true;
            lastSpriteSheet = spriteSheet;
            spriteAnimationState = state;
            spriteFrame = animation.StartFrame;
            spriteFrameCounter = 0f;
            return;
        }

        spriteFrameCounter += animation.ScaleWithHorizontalSpeed
            ? Math.Abs(Player.velocity.X)
            : 1f;

        while (spriteFrameCounter > animation.FrameDelay)
        {
            spriteFrameCounter -= animation.FrameDelay;
            spriteFrame++;
            if (spriteFrame >= animation.StartFrame + animation.FrameCount)
                spriteFrame = animation.StartFrame;
        }
    }

    private void UpdateTrail(RacePeriodSpriteSheet? spriteSheet)
    {
        if (Main.dedServ)
            return;

        RacePeriodTrailSettings settings = RacePeriodRules.TrailSettings;
        if (!settings.IsRacePeriodTrailEnabled)
        {
            ResetTrail();
            return;
        }

        if (trailMountType != Player.mount.Type || trailSpriteSheet != spriteSheet)
        {
            ResetTrail();
            trailMountType = Player.mount.Type;
            trailSpriteSheet = spriteSheet;
        }

        Vector2 feet = Player.gravDir < 0f ? Player.Top : Player.Bottom;
        int heading = Player.velocity.X > 0f ? 1 : Player.velocity.X < 0f ? -1 : Player.direction;
        Vector2 anchor = feet + new Vector2(-14f * heading, Player.gfxOffY - 16f * Player.gravDir);
        wake.Record(Main.GameUpdateCount, Player.position, anchor, Player.velocity.Y != 0f, settings);
    }

    private void SpawnSparkle()
    {
        if (Main.dedServ || Main.gameMenu || Player.ghost || Player.invis || Main.rand.Next(12) != 0)
            return;

        Color team = Player.team > 0 && Player.team < Main.teamColor.Length
            ? Main.teamColor[Player.team] : Color.White;
        Vector2 position = Player.Center + Main.rand.NextVector2Circular(18f, 20f);
        Vector2 velocity = Player.velocity * 0.12f + new Vector2(Main.rand.NextFloat(-0.25f, 0.25f), -0.4f);
        Dust sparkle = Dust.NewDustPerfect(position, DustID.FireworksRGB, velocity, 80,
            Color.Lerp(team, Color.White, 0.3f), Main.rand.NextFloat(0.55f, 0.85f));
        sparkle.noGravity = true;
        sparkle.noLight = true;
    }

    internal void TriggerPoweredJumpTrail() => wake.TriggerPoweredJump(Main.GameUpdateCount);

    internal void DrawTrail(ref PlayerDrawSet drawInfo, int start)
    {
        RacePeriodTrailSettings settings = RacePeriodRules.TrailSettings;
        if (!settings.IsRacePeriodTrailEnabled || start >= drawInfo.DrawDataCache.Count)
            return;

        Color team = Player.team >= 0 && Player.team < Main.teamColor.Length
            ? Main.teamColor[Player.team] : Color.White;
        Color lighting = Lighting.GetColor(Player.Center.ToTileCoordinates());
        float breath = RacePeriodPulse.GetWave(Player);
        wake.Draw(ref drawInfo, start, Main.GameUpdateCount, team, settings, lighting, breath);
    }

    private void ResetTrail()
    {
        wake.Reset();
        trailMountType = -1;
        trailSpriteSheet = null;
    }

    private void ResetSpriteAnimation()
    {
        spriteAnimationState = SpriteAnimationState.None;
        hasLastSpriteSheet = false;
        spriteFrame = 0;
        spriteFrameCounter = 0f;
    }
}

/// <summary>
/// Draws only the active Spirit Animal. Custom sheets are drawn directly; animals without one use
/// all four slots of Terraria's Mount.Draw. The rider stays completely hidden in both paths.
/// </summary>
internal sealed class RacePeriodMountLayer : PlayerDrawLayer
{
    private const int HorseHoofInset = 2;

    // Do not use AfterParent(MountBack): RacePeriod deliberately hides MountBack, and tModLoader
    // propagates a parent's hidden state to every BeforeParent/AfterParent child. Between gives the
    // replacement animal an independent slot while keeping it near the normal mount position.
    public override Position GetDefaultPosition() =>
        new Between(PlayerDrawLayers.MountBack, PlayerDrawLayers.Carpet);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) =>
        drawInfo.shadow == 0f && !drawInfo.headOnlyRender &&
        drawInfo.drawPlayer.TryGetModPlayer(out RacePeriodPlayer race) && race.IsRacing;

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        int start = drawInfo.DrawDataCache.Count;
        DrawAnimal(ref drawInfo);
        for (int i = start; i < drawInfo.DrawDataCache.Count; i++)
        {
            DrawData part = drawInfo.DrawDataCache[i];
            part.shader = RacePeriodGhostShader.BodyShader;
            drawInfo.DrawDataCache[i] = part;
        }

        int bodyCount = drawInfo.DrawDataCache.Count - start;
        if (drawInfo.drawPlayer.TryGetModPlayer(out RacePeriodVisuals visuals))
            visuals.DrawTrail(ref drawInfo, start);

        int bodyStart = drawInfo.DrawDataCache.Count - bodyCount;
        AppendShimmer(ref drawInfo, bodyStart, bodyCount);

        // Send only the finished animal silhouette to the shared glow pass.
        RacePeriodGhostShader.AppendGlow(ref drawInfo, start);
    }

    private static void AppendShimmer(ref PlayerDrawSet drawInfo, int start, int count)
    {
        if (count == 0)
            return;

        Player player = drawInfo.drawPlayer;
        Color team = player.team > 0 && player.team < Main.teamColor.Length
            ? Main.teamColor[player.team] : Color.White;
        float wave = RacePeriodPulse.GetWave(player);
        float radius = MathHelper.Lerp(1.5f, 4f, wave);
        float opacity = MathHelper.Lerp(0.08f, 0.15f, wave);
        List<DrawData> shimmer = new(count * 6);
        for (int i = 0; i < count; i++)
        {
            DrawData source = drawInfo.DrawDataCache[start + i];
            if (source.texture is null || source.useDestinationRectangle || source.color.A == 0)
                continue;

            Texture2D mask = RacePeriodTrailTextures.Mask(source.texture);
            if (mask is null)
                continue;

            for (int j = 0; j < 6; j++)
            {
                float angle = MathHelper.TwoPi * j / 6f;
                DrawData copy = source;
                copy.texture = mask;
                copy.position += new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
                copy.color = Color.Lerp(team, Color.White, 0.2f) * (opacity * source.color.A / 255f);
                copy.shader = 0;
                shimmer.Add(copy);
            }
        }

        drawInfo.DrawDataCache.InsertRange(start, shimmer);
    }

    private static void DrawAnimal(ref PlayerDrawSet drawInfo)
    {
        if (drawInfo.drawPlayer.TryGetModPlayer(out RacePeriodVisuals visuals) &&
            visuals.TryGetCustomDraw(out RacePeriodSpriteSheet spriteSheet, out int frame))
        {
            Texture2D body = RacePeriodAnimalTextures.GetBody(spriteSheet.BodyTexture.Value, spriteSheet.ForegroundTexture?.Value);
            if (DrawCustomSheet(ref drawInfo, spriteSheet, body, frame))
                return;
        }

        Player player = drawInfo.drawPlayer;
        Mount mount = player.mount;
        int start = drawInfo.DrawDataCache.Count;

        // Mount.Draw anchors at half the rider's height. Reconstruct the native mounted center
        // from the same feet after RacePeriod has removed the height boost from collision.
        int mountedHeight = Player.defaultHeight + mount.HeightBoost;
        int currentFeetOffset = player.height - player.height / 2;
        int mountedFeetOffset = mountedHeight - mountedHeight / 2;
        // The native horse sheets inset resting hooves two pixels into the floor.
        int hoofInset = mount.Type is MountID.PaintedHorse or MountID.MajesticHorse or MountID.DarkHorse ? HorseHoofInset : 0;
        Vector2 mountPosition = drawInfo.Position - new Vector2(0f, mountedFeetOffset - currentFeetOffset + hoofInset);
        for (int drawType = 0; drawType < 4; drawType++)
        {
            mount.Draw(drawInfo.DrawDataCache, drawType, player, mountPosition,
                drawInfo.colorMount, drawInfo.playerEffect, drawInfo.shadow);
        }

        if (mount.Type == MountID.Wolf)
            RacePeriodAnimalTextures.CombineWolfLayers(drawInfo.DrawDataCache, start);
    }

    private static bool DrawCustomSheet(
        ref PlayerDrawSet drawInfo,
        RacePeriodSpriteSheet spriteSheet,
        Texture2D texture,
        int frame)
    {
        if (texture is null || texture.IsDisposed || texture.Height % spriteSheet.TotalFrames != 0)
            return false;

        int frameHeight = texture.Height / spriteSheet.TotalFrames;
        int sourceHeight = frameHeight - spriteSheet.FrameCropBottom;
        if (frameHeight <= 0 || sourceHeight <= 0 || frame < 0 || frame >= spriteSheet.TotalFrames)
            return false;

        Rectangle source = new(0, frame * frameHeight, texture.Width, sourceHeight);
        Player player = drawInfo.drawPlayer;
        float xOffset = player.direction <= 0 ? -spriteSheet.DrawOffset.X : spriteSheet.DrawOffset.X;
        // The physical mount can change Player.height (Bunny raises it from 42 to 62). Anchor from
        // the player's grounded bottom using the artwork's intended player height, otherwise every
        // custom sheet is lifted by half of the physics mount's height boost.
        Vector2 position = new(
            (int)(drawInfo.Position.X - Main.screenPosition.X + player.width / 2f + xOffset),
            (int)(drawInfo.Position.Y - Main.screenPosition.Y + player.mount.PlayerOffset +
                  player.height - spriteSheet.AnchorPlayerHeight / 2f + spriteSheet.DrawOffset.Y));
        Vector2 origin = new(texture.Width / 2f, frameHeight / 2f);

        DrawData data = new(texture, position, source, drawInfo.colorMount, 0f, origin,
            spriteSheet.Scale, drawInfo.playerEffect)
        {
            shader = Mount.currentShader
        };
        drawInfo.DrawDataCache.Add(data);
        return true;
    }
}
