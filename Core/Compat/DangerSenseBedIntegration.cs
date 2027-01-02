using Microsoft.Xna.Framework;
using PvPAdventure.Common.Travel.Beds;
using PvPFramework.Common.Visualization;
using Terraria.Enums;
using Terraria.ModLoader;

namespace PvPAdventure.Core.Compat;

[Autoload(Side = ModSide.Client)]
internal sealed class DangerSenseBedIntegration : ModSystem
{
    public override void PostSetupContent() => DangerSenseBeds.ResolveBedTeam = BedTeam;

    public override void Unload() => DangerSenseBeds.ResolveBedTeam = static _ => null;

    private static Team? BedTeam(Point tile) =>
        TeamBedSystem.TryGetBedOriginFromTile(tile.X, tile.Y, out Point origin) &&
        ModContent.GetInstance<TeamBedSystem>().TryGetTeam(origin, out Team team) ? team : null;
}
