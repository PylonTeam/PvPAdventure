using ErkySSC.Common.AdminTools;
using Microsoft.Xna.Framework;
using PvPAdventure.Common.Game.GameReporters;
using PvPAdventure.Common.Fishing;
using PvPAdventure.Common.ProgressionLock;
using PvPAdventure.Common.Statistics;
using PvPAdventure.Common.Statistics.UI;
using PvPAdventure.Common.Travel.Portals;
using PvPAdventure.Core.Compat;
using PvPAdventure.Core.Config;
using PylonMatch.Common.Game;
using System;
using System.Collections.Generic;
using Terraria;
using Terraria.Enums;
using Terraria.Localization;
using Terraria.ModLoader;
namespace PvPAdventure.Common.Game;

/// <summary>Adventure's event adapter. Framework owns lifecycle, clock, lobby staging and admin controls.</summary>
public sealed class GameManager : GameEvent, IGameCountdownPresentation
{
    private static AdventureMatchReportingSystem Reporting => ModContent.GetInstance<AdventureMatchReportingSystem>();
    public override string Id => "pvpa";
    public override string DisplayName => "PvP Adventure";
    public override string ManagerTooltip => Language.GetTextValue("Mods.PvPAdventure.GameManager.InfoTooltip");
    public override int Priority => 100;
    public override string StartingRegionKey => AdventureRegionSystem.RegionKey;
    public override bool ManagesStartingRegion => true;
    public override bool ManagesLobbyStaging => false;
    public override bool UsesStartSettings => false;
    public override bool UsesStartCountdownInput => true;
    public override IReadOnlyList<GameOption> ManagerOptions =>
        [.. ProgressionLockOptions.Options, .. TeamPointsSettings.Options];

    // The local manager also creates texture icons and uses a client-only score request.
    // On the server, commit through the same authoritative timer and points handlers.
    public override IReadOnlyList<GameServerSetting> ServerSettings
    {
        get
        {
            GameServerSetting Timer(string id, string label, int index) =>
                new(id, label, (int)ProgressionLockSettings.GetSeconds(index), !Session.IsRunning,
                    seconds => ProgressionLockSettings.Request(index, seconds * 60));
            List<GameServerSetting> settings =
            [
                Timer("lock", "Lock timer", ProgressionLockSettings.LockTimerIndex),
                Timer("finish", "End of game", ProgressionLockSettings.EndOfGameIndex)
            ];
            PointsManager points = ModContent.GetInstance<PointsManager>();
            foreach (Team team in Enum.GetValues<Team>())
                if (team != Team.None)
                    settings.Add(new($"team_{(int)team}", $"{team} team", points.Points.GetValueOrDefault(team),
                        true, score => points.SetTeamPoints(team, score)));
            return settings;
        }
    }

    public override Rectangle GetTimerHoverBounds(Rectangle panel) => Scoreline.GetHoverBounds(panel);
    public Phase CurrentPhase => !IsSelected ? Phase.Inactive : Session.IsPlaying ? Phase.Playing : Phase.Waiting;
    public enum Phase { Waiting, Playing, Inactive }
    internal string CurrentMatchToken => Reporting.CurrentMatchToken;

    // Lock timer / end timer
    public override void DrawTimerDecoration(Rectangle panel, float opacity) =>
        ProgressionLockTimerUI.Draw(panel, opacity);

    public override string TimerTooltip => ProgressionLockTimerUI.GetTooltip() ?? base.TimerTooltip;

    // Overtime
    public override string TimerText => ProgressionLockSystem.OvertimeText ?? base.TimerText;
    public override Color TimerTextColor => ProgressionLockSystem.IsOvertime ? new Color(255, 70, 70) : base.TimerTextColor;

    public override void OnClockExpired()
    {
        if (!ProgressionLockSystem.HandleExpiry(this))
            base.OnClockExpired();
    }

    public GameCountdownPresentation GetCountdownPresentation()
    {
        Rectangle area = AdventureRegionSystem.WorldArea;
        Vector2? portalTop = area.IsEmpty
            ? null
            : area.Center.ToVector2() - Vector2.UnitY * SpawnboxPortal.WorldHeight;
        float scale = MathHelper.Clamp(Math.Min(area.Width / 800f, area.Height / 480f), .5f, 1f);
        bool participatingTeams = ModContent.GetInstance<ClientConfig>().CountdownPalette == AdventurePaletteMode.ParticipatingTeams;
        return new(portalTop, scale, participatingTeams, AdventureRegionSystem.Contains(Main.LocalPlayer),
            WorldGap: SpawnboxPortal.WorldHeight * .5f);
    }

    public override void OnSelected()
    {
        base.OnSelected();
        AdventureWorldRules.EnterLobby();
    }

    protected override void OnStarted()
    {
        Reporting.Begin();
        AdventureWorldRules.SetTimeFrozen(false);
        AnglerQuestSystem.BeginMatch();
        ProgressionLockSystem.Begin(this);
    }

    protected override void OnEnded()
    {
        AnglerQuestSystem.EndMatch();
        Reporting.Complete();
        AdventureWorldRules.EnterLobby();
    }

    public override void Tick()
    {
        Reporting.Tick();
        ProgressionLockSystem.Tick(this);
    }

    public override void OnDeselected()
    {
        AnglerQuestSystem.EndMatch();
        Reporting.Abort();
        AdventureWorldRules.SetTimeFrozen(false);
        base.OnDeselected();
    }
}
