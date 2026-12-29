using Microsoft.Xna.Framework;
using Pylon.Common.ServerStatus;
using PvPAdventure.Common.Travel.Portals;
using PvPAdventure.Content.Portals;
using Terraria.ModLoader;

namespace PvPAdventure.Core.Compat;

/// <summary>Adds every team's portals to the website's live map.</summary>
internal sealed class PylonLiveMap : ModSystem
{
    public override void Load() => LiveMap.Collect += AddPortals;
    public override void Unload() => LiveMap.Collect -= AddPortals;

    private static void AddPortals(LiveMap map)
    {
        foreach (PortalNPC portal in PortalSystem.ActivePortals())
            map.Marker("portal", portal.WorldPosition, portal.NPC.GivenName, portal.OwnerTeam);
        if (SpawnboxPortal.TryGetAnchor(out Vector2 bottom))
            map.Marker("portal", bottom, "Spawnbox portal");
    }
}
