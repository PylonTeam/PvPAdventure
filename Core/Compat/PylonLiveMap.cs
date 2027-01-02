using Microsoft.Xna.Framework;
using Pylon.Common.ServerStatus;
using PylonMatch.Common.Game;
using PvPAdventure.Common.Game;
using PvPAdventure.Common.ProgressionLock;
using PvPAdventure.Common.Statistics;
using PvPAdventure.Common.Travel.Portals;
using PvPAdventure.Content.Portals;
using System.Linq;
using Terraria.ID;
using Terraria.ModLoader;

namespace PvPAdventure.Core.Compat;

/// <summary>Adds portals and the active Adventure scoreline to the website's live map.</summary>
internal sealed class PylonLiveMap : ModSystem
{
    public override void Load()
    {
        LiveMap.Collect += AddPortals;
        // Keep portal markers available on older Pylon builds without HUD support.
        if (typeof(LiveMap).GetMethod(nameof(LiveMap.SetAdventureHud)) != null)
            LiveMap.Collect += AddHud;
    }

    public override void Unload()
    {
        LiveMap.Collect -= AddPortals;
        LiveMap.Collect -= AddHud;
    }

    [NoJIT]
    private static void AddHud(LiveMap map)
    {
        if (GameSession.Instance is not { IsPlaying: true, SelectedEvent: GameManager }) return;

        var points = ModContent.GetInstance<PointsManager>();
        var bosses = PointsManager.DisplayedBosses();
        // A modded NPC's numeric type can change when a different set of mods loads.
        var modBosses = bosses.Where(id => id >= NPCID.Count).ToDictionary(id => id, id => NPCLoader.GetNPC(id).FullName);
        var scores = PointsManager.ScoringTeams().OrderBy(team => team).Select(team =>
            ((int)team, points.Points[team], bosses.Where(id => BossScoreboard.Completed(points.DownedNpcs[team], id))));
        map.SetAdventureHud(scores, bosses, modBosses, ProgressionLockSystem.LockBoss,
            ProgressionLockSystem.IsOvertime ? ProgressionLockSystem.OvertimeTicks / 60 : null);
    }

    private static void AddPortals(LiveMap map)
    {
        foreach (PortalNPC portal in PortalSystem.ActivePortals())
            map.Marker("portal", portal.WorldPosition, portal.NPC.GivenName, portal.OwnerTeam);
        if (SpawnboxPortal.TryGetAnchor(out Vector2 bottom))
            map.Marker("portal", bottom, "Spawnbox portal");
    }
}
