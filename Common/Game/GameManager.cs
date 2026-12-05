using ErkySSC.Common.AdminTools;
using Microsoft.Xna.Framework;
using PvPAdventure.Common.Game.GameReporters;
using PvPAdventure.Common.Fishing;
using PvPAdventure.Common.Statistics;
using PvPAdventure.Common.Statistics.UI;
using PvPAdventure.Core.Compat;
using PylonMatch.Common.Game;
using System.Collections.Generic;
using Terraria.ModLoader;
using PvPAdventure.Common.BespokeTimer;

namespace PvPAdventure.Common.Game;

public sealed class GameManager : GameEvent
{
    private static AdventureMatchReportingSystem Reporting => ModContent.GetInstance<AdventureMatchReportingSystem>();
    public override string Id => "pvpa";
    public override string DisplayName => "PvP Adventure";
    public override int Priority => 100;
    public override string StartingRegionKey => AdventureRegionSystem.RegionKey;
    public override bool ManagesStartingRegion => true;
    public override bool ManagesLobbyStaging => false;
    public override bool UsesStartSettings => false;
    public override IReadOnlyList<GameOption> ManagerOptions =>
        [.. BespokeTimerOptions.Options, .. TeamPointsSettings.Options];
    public override Rectangle GetTimerHoverBounds(Rectangle panel) => Scoreline.GetHoverBounds(panel);
    public Phase CurrentPhase => !IsSelected ? Phase.Inactive : Session.IsPlaying ? Phase.Playing : Phase.Waiting;
    public enum Phase { Waiting, Playing, Inactive }
    internal string CurrentMatchToken => Reporting.CurrentMatchToken;
    public override void DrawTimerDecoration(Rectangle panel, float opacity) =>
        BespokeProgressionTimerUI.Draw(panel, opacity);

    public override string TimerTooltip => BespokeProgressionTimerUI.GetTooltip() ?? base.TimerTooltip;

    public override void OnClockExpired()
    {
        if (!BespokeProgression.HandleExpiry(this))
            base.OnClockExpired();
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
        BespokeProgression.Begin(this); // starts the Wall of Flesh spawn timer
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
        BespokeProgression.Tick(this);
    }

    public override void OnDeselected()
    {
        AnglerQuestSystem.EndMatch();
        Reporting.Abort();
        AdventureWorldRules.SetTimeFrozen(false);
        base.OnDeselected();
    }
}