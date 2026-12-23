using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.Chat;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace PvPAdventure.Common.ProgressionLock;

/// <summary>
/// After Plantera is defeated, at the next dawn golem will spawn after an announcement
/// </summary>
public class GolemSpawnSystem : ModSystem
{
    private enum Stage
    {
        Waiting,   // Plantera hasn't been defeated yet
        Armed,     // Plantera is down: waiting for the next dawn
        Announced, // The Rumbling was announced: counting down to the spawn
        Done
    }

    private const int SpawnDelayTicks = 60 * 60;

    private Stage _stage = Stage.Waiting;
    private int _countdown;
    private bool _wasDay = true;

    public override void OnWorldLoad() => Reset();

    public override void OnWorldUnload() => Reset();

    private void Reset()
    {
        _stage = Stage.Waiting;
        _countdown = 0;
        _wasDay = true;
    }

    public override void PostUpdateWorld()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        bool dawn = !_wasDay && Main.dayTime;
        _wasDay = Main.dayTime;

        if (!ProgressionLockSystem.IsActive)
        {
            _stage = Stage.Waiting;
            _countdown = 0;
            return;
        }

        switch (_stage)
        {
            case Stage.Waiting:
                if (NPC.downedPlantBoss && !NPC.downedGolemBoss && !NPC.AnyNPCs(NPCID.Golem))
                    _stage = Stage.Armed;
                break;

            case Stage.Armed:
                if (dawn)
                {
                    BroadcastMessage("You hear a rumbling coming from the jungle temple...", new Color(50, 255, 130));
                    _countdown = SpawnDelayTicks;
                    _stage = Stage.Announced;
                }
                break;

            case Stage.Announced:
                if (--_countdown <= 0)
                {
                    SpawnGolem();
                    _stage = Stage.Done;
                }
                break;
        }
    }

    private static void SpawnGolem()
    {
        if (NPC.downedGolemBoss || NPC.AnyNPCs(NPCID.Golem))
            return;

        Point altar = FindLihzahrdAltar();
        if (altar == Point.Zero)
        {
            ModContent.GetInstance<GolemSpawnSystem>().Mod.Logger.Warn("[Golem] No Lihzahrd Altar found, couldn't spawn the Golem.");
            return;
        }

        int x = altar.X * 16 + 8;
        int y = (altar.Y - 4) * 16;

        int index = NPC.NewNPC(new EntitySource_WorldEvent(), x, y, NPCID.Golem);
        if (index >= 0 && index < Main.maxNPCs)
        {
            Main.npc[index].netUpdate = true;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncNPC, number: index);
        }

        BroadcastMessage("The Golem has awoken!", new Color(175, 75, 255));
        SoundEngine.PlaySound(SoundID.Roar, new Vector2(x, y));
    }

    private static Point FindLihzahrdAltar()
    {
        for (int tx = 0; tx < Main.maxTilesX; tx++)
        {
            for (int ty = 0; ty < Main.maxTilesY; ty++)
            {
                Tile tile = Main.tile[tx, ty];
                if (tile.HasTile && tile.TileType == TileID.LihzahrdAltar)
                    return new Point(tx, ty);
            }
        }

        return Point.Zero;
    }

    private static void BroadcastMessage(string text, Color colour)
    {
        if (Main.netMode == NetmodeID.Server)
            ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral(text), colour);
        else
            Main.NewText(text, colour.R, colour.G, colour.B);
    }
}