using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PvPAdventure.Common.NPCs;

/// <summary>
/// Stops bosses despawning when players are far away. With nobody in aggro range, they return to their spawn position.
/// </summary>
internal class BossDespawnRework : GlobalNPC
{
    public override bool InstancePerEntity => true;

    private const float AggroRange = 400f * 16f;
    private const float CultistLeashRange = 300f * 16f;

    // Skeletron gives up when its target is 2000px away on either axis. Stay safely inside that.
    private const float SkeletronVanillaRange = 1800f;
    private const float SkeletronDespawnState = 3f;

    // Vanilla deletes the Wall of Flesh very close to the map edge, so turn well before that.
    private const float WallTurnMargin = 60f * 16f;

    private const double DespawnAtDawnTicks = 600.0;
    private const float ReturnSpeed = 12f;
    private const float ChaseSpeed = 12f;
    private const int ResumeTimeLeft = 3600;

    private Vector2 spawnCenter;
    private bool initialized;
    private bool wasAway;
    private bool golemChildrenSpawned;
    private bool despawningForDawn;

    // Original physics flags, saved while we override them
    private bool overridingPhysics;
    private bool oldNoGravity;
    private bool oldNoTileCollide;

    private static bool IsTracked(NPC npc) =>
        npc.boss || npc.type == NPCID.PlanterasHook || GolemAggroRework.IsGolemPart(npc);

    // Kept alive, but otherwise left to vanilla (they follow their head)
    private static bool IsSkeletronLimb(NPC npc) => npc.type is
        NPCID.SkeletronHand or NPCID.PrimeCannon or NPCID.PrimeSaw or
        NPCID.PrimeVice or NPCID.PrimeLaser;

    private static bool IsSkeletronHead(NPC npc) =>
        npc.type is NPCID.SkeletronHead or NPCID.SkeletronPrime;

    private static bool IsNocturnal(NPC npc) => npc.type is
        NPCID.EyeofCthulhu or NPCID.TheDestroyer or NPCID.SkeletronHead or
        NPCID.Retinazer or NPCID.Spazmatism or NPCID.SkeletronPrime or
        NPCID.HallowBoss;

    private static bool TeleportsHome(NPC npc) => npc.type is
        NPCID.Golem or NPCID.KingSlime or NPCID.Deerclops or NPCID.QueenSlimeBoss;

    public override bool CheckActive(NPC npc) =>
        !IsTracked(npc) && !IsSkeletronLimb(npc);

    public override void OnSpawn(NPC npc, IEntitySource source)
    {
        spawnCenter = npc.Center;
        initialized = true;
    }

    public override void SendExtraAI(NPC npc, BitWriter bitWriter, BinaryWriter binaryWriter)
    {
        if (IsTracked(npc))
            binaryWriter.WriteVector2(spawnCenter);
    }

    public override void ReceiveExtraAI(NPC npc, BitReader bitReader, BinaryReader binaryReader)
    {
        if (!IsTracked(npc))
            return;

        spawnCenter = binaryReader.ReadVector2();
        initialized = true;
    }

    public override bool PreAI(NPC npc)
    {
        if (!IsTracked(npc))
            return true;

        if (!initialized)
        {
            spawnCenter = npc.Center;
            initialized = true;
        }

        if (npc.type == NPCID.WallofFlesh || npc.type == NPCID.WallofFleshEye)
            return WallPreAI(npc);

        if (npc.type == NPCID.CultistBoss)
            return CultistPreAI(npc);

        if (IsNocturnal(npc) && Main.dayTime && Main.time >= DespawnAtDawnTicks)
        {
            DespawnForDawn(npc);
            return false;
        }

        if (npc.type == NPCID.Golem && !golemChildrenSpawned)
            SpawnGolemParts(npc);

        Player player = FindNearestPlayer(npc, LeashRange(npc));

        if (player == null)
        {
            ReturnHome(npc);
            return false;
        }

        RestorePhysics(npc);

        if (IsSkeletronHead(npc))
        {
            npc.target = player.whoAmI;

            // Undo the despawn state if it was already set
            if (npc.ai[1] == SkeletronDespawnState)
            {
                npc.ai[1] = 0f;
                npc.ai[2] = 0f;
                npc.netUpdate = true;
            }

            // Too far for vanilla AI: chase with our own movement so it never sets the state
            Vector2 offset = player.Center - npc.Center;
            if (Math.Abs(offset.X) > SkeletronVanillaRange || Math.Abs(offset.Y) > SkeletronVanillaRange)
            {
                OverridePhysics(npc);
                npc.velocity = offset.SafeNormalize(Vector2.Zero) * ChaseSpeed;
                return false;
            }
        }

        ResumeVanillaAI(npc);
        return true;
    }

    public override void PostAI(NPC npc)
    {
        if (!IsTracked(npc))
            return;

        if (despawningForDawn)
            return;

        // Safety net for vanilla code that deactivates a living boss
        if (!npc.active && npc.life > 0)
        {
            npc.active = true;
            npc.netUpdate = true;
        }

        if (npc.type == NPCID.WallofFlesh)
            npc.localAI[1] = 0f;
    }

    private bool WallPreAI(NPC npc)
    {
        if (npc.type == NPCID.WallofFlesh)
        {
            npc.localAI[1] = 0f;
            TurnAtWorldEdge(npc);
        }

        if (FindNearestPlayer(npc, AggroRange) != null)
        {
            ResumeVanillaAI(npc);
            return true;
        }

        wasAway = true;
        npc.velocity = Vector2.Zero;
        npc.netUpdate = true;
        return false;
    }

    private static void TurnAtWorldEdge(NPC npc)
    {
        bool hitLeft = npc.velocity.X < 0f && npc.Center.X <= WallTurnMargin;
        bool hitRight = npc.velocity.X > 0f && npc.Center.X >= Main.maxTilesX * 16f - WallTurnMargin;

        if (!hitLeft && !hitRight)
            return;

        // Vanilla keeps moving in whichever direction velocity.X points
        npc.velocity.X = -npc.velocity.X;
        npc.direction = npc.spriteDirection = Math.Sign(npc.velocity.X);
        npc.netUpdate = true;
    }

    private bool CultistPreAI(NPC npc)
    {
        var pause = npc.GetGlobalNPC<BossPausePeriod>();

        if (FindNearestPlayer(npc, CultistLeashRange) != null)
        {
            pause.ForceUnpause(npc);
            ResumeVanillaAI(npc);
        }
        else
        {
            wasAway = true;
            pause.ForcePause(npc);
            npc.netUpdate = true;
        }

        return true;
    }

    private void DespawnForDawn(NPC npc)
    {
        // The server decides, then tells clients
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        despawningForDawn = true;
        npc.active = false;

        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
    }

    private void SpawnGolemParts(NPC npc)
    {
        golemChildrenSpawned = true;
        npc.localAI[0] = 1f; // stops vanilla spawning them again
        NPC.golemBoss = npc.whoAmI;

        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        var source = npc.GetSource_FromAI();
        NPC.NewNPC(source, (int)npc.Center.X - 84, (int)npc.Center.Y - 9, NPCID.GolemFistLeft);
        NPC.NewNPC(source, (int)npc.Center.X + 78, (int)npc.Center.Y - 9, NPCID.GolemFistRight);
        NPC.NewNPC(source, (int)npc.Center.X - 3, (int)npc.Center.Y - 57, NPCID.GolemHead);
    }

    private void ReturnHome(NPC npc)
    {
        wasAway = true;
        Vector2 toSpawn = spawnCenter - npc.Center;

        if (TeleportsHome(npc) || toSpawn.LengthSquared() <= ReturnSpeed * ReturnSpeed)
        {
            npc.Center = spawnCenter;
            npc.velocity = Vector2.Zero;
        }
        else
        {
            OverridePhysics(npc);
            npc.velocity = Vector2.Normalize(toSpawn) * ReturnSpeed;
        }

        npc.netUpdate = true;
    }

    private void OverridePhysics(NPC npc)
    {
        if (!overridingPhysics)
        {
            oldNoGravity = npc.noGravity;
            oldNoTileCollide = npc.noTileCollide;
            overridingPhysics = true;
        }

        npc.noGravity = true;
        npc.noTileCollide = true;
    }

    private void RestorePhysics(NPC npc)
    {
        if (!overridingPhysics)
            return;

        npc.noGravity = oldNoGravity;
        npc.noTileCollide = oldNoTileCollide;
        overridingPhysics = false;
    }

    private void ResumeVanillaAI(NPC npc)
    {
        if (!wasAway)
            return;

        wasAway = false;

        for (int i = 0; i < NPC.maxAI; i++)
        {
            if (npc.ai[i] < 0f)
                npc.ai[i] = 0f;
            if (npc.localAI[i] < 0f)
                npc.localAI[i] = 0f;
        }

        npc.timeLeft = ResumeTimeLeft;
        npc.TargetClosest(faceTarget: true);
        npc.netUpdate = true;
    }

    private static float LeashRange(NPC npc) =>
        GolemAggroRework.IsGolemPart(npc) ? GolemAggroRework.AggroRange : AggroRange;

    private static Player FindNearestPlayer(NPC npc, float range)
    {
        Player nearest = null;
        float best = range * range;

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead)
                continue;

            if (GolemAggroRework.IsGolemPart(npc) && !GolemAggroRework.CanAggro(npc, p))
                continue;

            float distance = Vector2.DistanceSquared(npc.Center, p.Center);
            if (distance <= best)
            {
                best = distance;
                nearest = p;
            }
        }

        return nearest;
    }
}