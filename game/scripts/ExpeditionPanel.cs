#nullable enable
using System.Collections.Generic;
using System.Linq;
using Godot;
using WorldofGoses.Domain;
using WorldofGoses.Ui;

namespace WorldofGoses;

/// <summary>
/// Expedition preparation panel: the player picks a 1-2 citizen team from
/// the real roster (docs/systems/expeditions.md) before
/// dispatching a reconnaissance or a prospect-seeking expedition. The panel
/// reuses <see cref="ModalHost"/> for scrim/close semantics.
/// </summary>
[GlobalClass]
public partial class ExpeditionPanel : Control
{
    private static readonly Vector2 PreferredSize = new(600, 560);
    private const float ViewportInset = 32f;

    [Export] public NodePath ControllerPath { get; set; } = "../../../../CityWorldController";
    [Export] public NodePath ModalHostPath { get; set; } = "../ModalHost";
    [Export] public NodePath StatusLabelPath { get; set; } = "Surface/Margin/Layout/StatusLabel";
    [Export] public NodePath TitlePath { get; set; } = "Surface/Margin/Layout/Title";
    [Export] public NodePath ActiveBlockPath { get; set; } = "Surface/Margin/Layout/ActiveBlock";
    [Export] public NodePath SquadStripPath { get; set; } = "Surface/Margin/Layout/SquadStrip";
    [Export] public NodePath ActiveNamePath { get; set; } =
        "Surface/Margin/Layout/ActiveBlock/ActiveName";
    [Export] public NodePath ActiveObjectivePath { get; set; } =
        "Surface/Margin/Layout/ActiveBlock/ActiveObjective";
    [Export] public NodePath ActiveFactsPath { get; set; } =
        "Surface/Margin/Layout/ActiveBlock/ActiveFacts";
    [Export] public NodePath ActiveBadgesPath { get; set; } =
        "Surface/Margin/Layout/ActiveBlock/ActiveBadges";
    [Export] public NodePath ActiveProgressPath { get; set; } =
        "Surface/Margin/Layout/ActiveBlock/ActiveProgress";
    [Export] public NodePath ActiveNotePath { get; set; } =
        "Surface/Margin/Layout/ActiveBlock/ActiveNote";
    [Export] public NodePath ObjectiveHeaderPath { get; set; } =
        "Surface/Margin/Layout/ObjectiveHeader";
    [Export] public NodePath FoodObjectiveButtonPath { get; set; } =
        "Surface/Margin/Layout/ObjectiveButtons/FoodButton";
    [Export] public NodePath WoodObjectiveButtonPath { get; set; } =
        "Surface/Margin/Layout/ObjectiveButtons/WoodButton";
    [Export] public NodePath SpiritTrailObjectiveButtonPath { get; set; } =
        "Surface/Margin/Layout/ObjectiveButtons/SpiritButton";
    [Export] public NodePath ObjectiveSummaryPath { get; set; } =
        "Surface/Margin/Layout/ObjectiveSummary";
    [Export] public NodePath TeamHeaderPath { get; set; } = "Surface/Margin/Layout/TeamHeader";
    [Export] public NodePath TeamScrollPath { get; set; } = "Surface/Margin/Layout/TeamScroll";
    [Export] public NodePath TeamListPath { get; set; } = "Surface/Margin/Layout/TeamScroll/TeamList";
    [Export] public NodePath RetreatHeaderPath { get; set; } = "Surface/Margin/Layout/RetreatHeader";
    [Export] public NodePath ContinuePostureButtonPath { get; set; } =
        "Surface/Margin/Layout/RetreatPosture/ContinueButton";
    [Export] public NodePath RetreatPostureButtonPath { get; set; } =
        "Surface/Margin/Layout/RetreatPosture/RetreatButton";
    [Export] public NodePath DispatchButtonPath { get; set; } = "Surface/Margin/Layout/DispatchButton";
    [Export] public NodePath CancelButtonPath { get; set; } = "Surface/Margin/Layout/CancelButton";
    [Export] public NodePath ProspectButtonPath { get; set; } = "Surface/Margin/Layout/ProspectButton";
    [Export] public NodePath CloseButtonPath { get; set; } = "Surface/Margin/Layout/CloseButton";

    private CityWorldController _controller = null!;
    private ModalHost _modalHost = null!;
    private Label _statusLabel = null!;
    private VBoxContainer _activeBlock = null!;
    private ExpeditionSquadStrip _squadStrip = null!;
    private Label _activeName = null!;
    private Label _activeObjective = null!;
    private MarginContainer _activeFacts = null!;
    private HBoxContainer _activeBadges = null!;
    private MarginContainer _activeProgress = null!;
    private Label _activeNote = null!;
    private Label _title = null!;
    private Label _objectiveHeader = null!;
    private Button _foodObjectiveButton = null!;
    private Button _woodObjectiveButton = null!;
    private Button _spiritTrailObjectiveButton = null!;
    private Label _objectiveSummary = null!;
    private Label _teamHeader = null!;
    private Control _teamScroll = null!;
    private VBoxContainer _teamList = null!;
    private Label _retreatHeader = null!;
    private Button _continuePostureButton = null!;
    private Button _retreatPostureButton = null!;
    private Button _dispatchButton = null!;
    private Button _cancelButton = null!;
    private Button _prospectButton = null!;
    private Button _closeButton = null!;

    private readonly List<CitizenId> _selectedMemberIds = new();
    private bool _hasAppliedDefaultSelection;
    private bool _showRecoveryFixture;
    private ExpeditionRetreatPosture _selectedRetreatPosture =
        ExpeditionRetreatPosture.RetreatAfterSetback;
    private ResourceOpportunityId? _selectedOpportunityId;
    // Last dispatch failure shown in the persistent status label so the
    // player does not miss the cause on a 3-second toast. Cleared on
    // the next successful dispatch or panel close.
    private string _lastDispatchFailure = string.Empty;
    private ExpeditionId? _requestedExpeditionId;
    public ExpeditionId? PresentedExpeditionId { get; private set; }

    public override void _Ready()
    {
        OverlayLayers.Apply(this, OverlayLayers.Modal);

        _controller = GetNode<CityWorldController>(ControllerPath);
        _modalHost = GetNode<ModalHost>(ModalHostPath);
        _statusLabel = GetNode<Label>(StatusLabelPath);
        _title = GetNode<Label>(TitlePath);
        _activeBlock = GetNode<VBoxContainer>(ActiveBlockPath);
        _squadStrip = GetNode<ExpeditionSquadStrip>(SquadStripPath);
        foreach (ExpeditionSquadSlot slot in _squadStrip.Slots)
        {
            slot.Selected += OnSquadSlotSelected;
        }
        _activeName = GetNode<Label>(ActiveNamePath);
        _activeObjective = GetNode<Label>(ActiveObjectivePath);
        _activeFacts = GetNode<MarginContainer>(ActiveFactsPath);
        _activeBadges = GetNode<HBoxContainer>(ActiveBadgesPath);
        _activeProgress = GetNode<MarginContainer>(ActiveProgressPath);
        _activeNote = GetNode<Label>(ActiveNotePath);
        _objectiveHeader = GetNode<Label>(ObjectiveHeaderPath);
        _foodObjectiveButton = GetNode<Button>(FoodObjectiveButtonPath);
        _woodObjectiveButton = GetNode<Button>(WoodObjectiveButtonPath);
        _spiritTrailObjectiveButton = GetNode<Button>(SpiritTrailObjectiveButtonPath);
        _objectiveSummary = GetNode<Label>(ObjectiveSummaryPath);
        _teamHeader = GetNode<Label>(TeamHeaderPath);
        _teamScroll = GetNode<Control>(TeamScrollPath);
        _teamList = GetNode<VBoxContainer>(TeamListPath);
        _retreatHeader = GetNode<Label>(RetreatHeaderPath);
        _continuePostureButton = GetNode<Button>(ContinuePostureButtonPath);
        _retreatPostureButton = GetNode<Button>(RetreatPostureButtonPath);
        _dispatchButton = GetNode<Button>(DispatchButtonPath);
        _cancelButton = GetNode<Button>(CancelButtonPath);
        _prospectButton = GetNode<Button>(ProspectButtonPath);
        _closeButton = GetNode<Button>(CloseButtonPath);

        _title.Text = UiText.Get("ui.expedition.title");
        _retreatHeader.Text = UiText.Get("ui.expedition.posture_label");
        _objectiveHeader.Text = UiText.Get("ui.expedition.objective_label");
        // The scene shipped this one as the literal "Team", which is also its own msgid,
        // so it rendered in English next to three translated headers and nothing failed:
        // a missing translation for a literal key looks exactly like a key that is fine.
        // The same trap as the prospect button the issue already caught.
        _teamHeader.Text = UiText.Get("ui.expedition.team_label");
        _continuePostureButton.TooltipText = UiText.Get("ui.expedition.posture_hint");
        _retreatPostureButton.TooltipText = UiText.Get("ui.expedition.posture_hint");
        _cancelButton.Text = UiText.Get("ui.expedition.cancel_dispatch");
        _cancelButton.TooltipText = UiText.Get("ui.expedition.cancel_dispatch_hint");

        _dispatchButton.Pressed += OnDispatchPressed;
        _foodObjectiveButton.Pressed += () => SelectResourceOpportunity(
            ResourceOpportunityKind.NearbyFoodForage);
        _woodObjectiveButton.Pressed += () => SelectResourceOpportunity(
            ResourceOpportunityKind.FallenWoodSearch);
        _spiritTrailObjectiveButton.Pressed += () => SelectResourceOpportunity(
            ResourceOpportunityKind.SpiritTrailSearch);
        _continuePostureButton.Pressed += () => SelectRetreatPosture(
            ExpeditionRetreatPosture.ContinueAfterSetback);
        _retreatPostureButton.Pressed += () => SelectRetreatPosture(
            ExpeditionRetreatPosture.RetreatAfterSetback);
        _cancelButton.Pressed += OnCancelPressed;
        _prospectButton.Pressed += OnProspectPressed;
        _closeButton.Pressed += OnClosePressed;
        _controller.ExpeditionStateChanged += OnExpeditionStateChanged;
        _controller.CitizensChanged += OnCitizensChanged;
        _controller.BuildingStateChanged += OnBuildingStateChanged;
        _controller.WorldTickAdvanced += OnWorldTickAdvanced;
        GetViewport().SizeChanged += ApplyResponsiveBounds;

        Hide();
        RefreshRetreatPostureButtons();
        CallDeferred(MethodName.ApplyResponsiveBounds);
    }

    public override void _ExitTree()
    {
        if (_controller is not null)
        {
            _controller.ExpeditionStateChanged -= OnExpeditionStateChanged;
            _controller.CitizensChanged -= OnCitizensChanged;
            _controller.BuildingStateChanged -= OnBuildingStateChanged;
            _controller.WorldTickAdvanced -= OnWorldTickAdvanced;
        }
        GetViewport().SizeChanged -= ApplyResponsiveBounds;
    }

    public void Open()
    {
        _requestedExpeditionId = null;
        OpenSurface();
    }

    /// <summary>Opens status for the expedition card the player selected.</summary>
    public void Open(ExpeditionId expeditionId)
    {
        _requestedExpeditionId = expeditionId;
        OpenSurface();
    }

    private void OpenSurface()
    {
        Show();
        _modalHost.Open(this);
        Refresh();
        FocusCurrentAction();
    }

    public void Close()
    {
        _modalHost.Close();
    }

    /// <summary>A12: <c>internal</c> and gated on the harness.</summary>
    internal void ShowWoundRecoveryForVisualRegression()
    {
        if (!WorldofGoses.Testing.VisualRegressionHarness.IsActive) return;
        _showRecoveryFixture = true;
        Open();
    }

    private void ApplyResponsiveBounds()
    {
        Vector2 parentSize = GetParentOrNull<Control>()?.Size ?? GetViewportRect().Size;
        Vector2 size = new(
            Mathf.Max(320f, Mathf.Min(PreferredSize.X, parentSize.X - ViewportInset * 2f)),
            Mathf.Max(240f, Mathf.Min(PreferredSize.Y, parentSize.Y - ViewportInset * 2f)));
        if (GetParent() is Container)
        {
            CustomMinimumSize = size;
            return;
        }

        CustomMinimumSize = Vector2.Zero;
        SetAnchorsPreset(LayoutPreset.Center);
        OffsetLeft = -Mathf.Round(size.X * 0.5f);
        OffsetTop = -Mathf.Round(size.Y * 0.5f);
        OffsetRight = Mathf.Round(size.X * 0.5f);
        OffsetBottom = Mathf.Round(size.Y * 0.5f);
    }

    private void OnDispatchPressed()
    {
        if (_selectedMemberIds.Count == 0) return;
        ExpeditionPlanningSnapshot snapshot = _controller.GetExpeditionPlanningSnapshot();
        ExpeditionPlanningSnapshot.OpportunityItem? selected = snapshot.Opportunities
            .FirstOrDefault(item => item.Id == _selectedOpportunityId);
        if (selected is null) return;
        ExpeditionStartResult result = _controller.StartResourceExpedition(
            selected.Id,
            _selectedMemberIds.ToArray(),
            SelectedRetreatPosture());
        if (!result.IsSuccess)
        {
            // The Notifier toast only lives 3 seconds; the most common
            // silent failure (no supplies in the city inventory while
            // buildings are full of produced resources) is easy to miss
            // because the player conflates building stock with city
            // inventory. Surface the reason in the persistent status
            // label so it stays visible until the next attempt.
            _lastDispatchFailure = DescribeDispatchFailure(result);
            Notifier.ShowError(UiText.Format("ui.expedition.dispatch_failed", result.Outcome));
        }
        else
        {
            _lastDispatchFailure = string.Empty;
            _selectedMemberIds.Clear();
            _hasAppliedDefaultSelection = false;
        }
        Refresh();
    }

    private static string DescribeDispatchFailure(ExpeditionStartResult result)
    {
        // The dispatch outcome does not always carry the actionable context, so map
        // the common ones to concrete next steps rather than making the player read
        // an enum name. Short supplies is no longer among them: food stopped being a
        // condition of leaving, so there is no dispatch left to refuse over it.
        return result.Outcome switch
        {
            ExpeditionStartOutcome.MemberUnavailable =>
                UiText.Get("ui.expedition.dispatch_member_unavailable"),
            ExpeditionStartOutcome.TownHallUnavailable =>
                UiText.Get("ui.expedition.town_hall_required"),
            ExpeditionStartOutcome.ResourceSortiesUnavailable =>
                UiText.Get("ui.expedition.resource_unlock_hint"),
            ExpeditionStartOutcome.OpportunityUnavailable =>
                UiText.Get("ui.expedition.opportunity_unavailable"),
            ExpeditionStartOutcome.InsufficientReturnCapacity =>
                UiText.Get("ui.expedition.return_capacity_missing"),
            _ => UiText.Format(
                "ui.expedition.dispatch_failed",
                result.Outcome),
        };
    }

    private void OnCancelPressed()
    {
        ExpeditionId? active = PresentedExpeditionId;
        if (active.HasValue)
        {
            _controller.CancelExpedition(active.Value);
        }
        Refresh();
    }

    private void OnProspectPressed()
    {
        if (_selectedMemberIds.Count == 0) return;
        ExpeditionStartResult result = _controller.StartExpedition(
            ExpeditionRequest.SeekProspect(
                _selectedMemberIds.ToArray(),
                SelectedRetreatPosture()));
        if (!result.IsSuccess)
        {
            Notifier.ShowError(UiText.Format("ui.expedition.dispatch_failed", result.Outcome));
        }
        else
        {
            _selectedMemberIds.Clear();
            _hasAppliedDefaultSelection = false;
        }
        Refresh();
    }

    private void OnClosePressed() => Close();

    private void OnExpeditionStateChanged(int _) => RequestRefresh();

    private void OnCitizensChanged() => RequestRefresh();

    /// <summary>
    /// Building events arrive every tick because the founding-camp production
    /// path raises one per work interval. The panel only cares whether the
    /// available buildings changed (assignable work site count, town hall
    /// existence); drop the rest while hidden.
    /// </summary>
    private void OnBuildingStateChanged(int _) => RequestRefresh();

    /// <summary>
    /// World tick is the cheapest cooldown we have. Coalesce N signals in
    /// one frame into a single ApplySnapshot via a deferred call so the
    /// modal never processes more than once per frame, and short-circuit
    /// while the modal is hidden.
    /// </summary>
    private void OnWorldTickAdvanced(int _) => RequestRefresh();

    private bool _refreshQueued;

    private void RequestRefresh()
    {
        if (!IsInsideTree() || !Visible) return;
        if (_refreshQueued) return;
        _refreshQueued = true;
        CallDeferred(MethodName.ApplyQueuedRefresh);
    }

    private void ApplyQueuedRefresh()
    {
        _refreshQueued = false;
        if (!Visible) return;
        Refresh();
        // A tick may have disabled the focused action button. Re-evaluate
        // the focus chain so keyboard navigation always lands on a
        // usable control.
        FocusCurrentAction();
    }

    private void Refresh()
    {
        ExpeditionPanelState panelState = _controller.GetExpeditionPanelState();
        ExpeditionPlanningSnapshot planning = _controller.GetExpeditionPlanningSnapshot();
        // The party this panel is talking about: the one the player asked to see, or the
        // first still out. The rest are named below it, because the panel is where a
        // sortie is prepared and the rail is where every journey is watched.
        ExpeditionPanelState.ActiveExpeditionItem? active = null;
        foreach (ExpeditionPanelState.ActiveExpeditionItem candidate in panelState.ActiveExpeditions)
        {
            if (_requestedExpeditionId is ExpeditionId wanted && candidate.Id != wanted) continue;
            active = candidate;
            break;
        }
        active ??= panelState.ActiveExpeditions.Count > 0 ? panelState.ActiveExpeditions[0] : null;
        PresentedExpeditionId = active?.Id;

        // Selection only matters while there is no active expedition to
        // prepare a new one against; keep it clean of citizens who became
        // unavailable since the last refresh (e.g. assigned elsewhere by
        // another panel, or an expedition that just returned them home
        // recovering).
        Dictionary<CitizenId, ExpeditionPanelState.ExpeditionMemberItem> memberById = new();
        foreach (ExpeditionPanelState.ExpeditionMemberItem member in panelState.Members)
        {
            memberById[member.Id] = member;
        }
        _selectedMemberIds.RemoveAll(id => !memberById.TryGetValue(id, out var m) || !m.CanJoinExpedition);
        if (!_hasAppliedDefaultSelection && active is null)
        {
            _hasAppliedDefaultSelection = true;
            if (_selectedMemberIds.Count == 0
                && _controller.GetHeroId() is CitizenId heroId
                && memberById.TryGetValue(heroId, out var heroMember)
                && heroMember.CanJoinExpedition)
            {
                _selectedMemberIds.Add(heroId);
            }
        }

        // Always. A party already out used to hide the whole preparation surface, so the
        // city could not even look at a second sortie until the first came home — which
        // once a deep journey lasted jornadas meant the outer half of the game went dark
        // for days (#84). What stops a dispatch now is having nobody who can go.
        const bool showTeamPicker = true;
        _teamHeader.Visible = showTeamPicker;
        _teamScroll.Visible = showTeamPicker;
        _retreatHeader.Visible = showTeamPicker;
        _continuePostureButton.GetParent<Control>().Visible = showTeamPicker;
        _objectiveHeader.Visible = showTeamPicker;
        _foodObjectiveButton.GetParent<Control>().Visible = showTeamPicker;
        _objectiveSummary.Visible = showTeamPicker;
        if (showTeamPicker) RefreshObjectives(planning);
        _squadStrip.Visible = showTeamPicker;
        if (showTeamPicker) RefreshSquadStrip(panelState);
        if (showTeamPicker) PopulateTeamList(panelState);

        ExpeditionPlanningSnapshot.OpportunityItem? selectedOpportunity =
            planning.Opportunities.FirstOrDefault(item => item.Id == _selectedOpportunityId);
        // A party already out no longer stops another leaving: the city can hold as many
        // journeys as it has people to send (#84). What still stops a dispatch is having
        // nobody selected who can go.
        bool canChooseTeam = _selectedMemberIds.Count > 0;
        bool canDispatch = canChooseTeam
            && planning.ResourceSortiesUnlocked
            && selectedOpportunity is { CanDispatch: true };
        _dispatchButton.Disabled = !canDispatch;
        // Without this tooltip the disabled button silently does nothing —
        // the player sees a click with no feedback and assumes the panel
        // is broken. The status label above already tells them about the
        // active expedition; this hint covers the most common silent
        // failure (no eligible member selected).
        _dispatchButton.TooltipText = UiText.Get("ui.expedition.dispatch_no_member_hint");
        _prospectButton.Disabled = !canChooseTeam
            || !panelState.HasTownHall
            || panelState.HasPendingProspect;
        _prospectButton.TooltipText = UiText.Get(!panelState.HasTownHall
            ? "ui.expedition.town_hall_required"
            : panelState.HasPendingProspect
                ? "ui.expedition.prospect_waiting"
                : "ui.expedition.seek_prospect_hint");
        _cancelButton.Visible = active is not null
            && active.Phase == ExpeditionPhase.Outbound
            && panelState.CurrentTick == active.StartTick;
        // The paragraph is gone. It stacked four prose lines of equal weight — schedule,
        // posture, phase, and a sentence about territory the player could do nothing with
        // — and showed none of the model the rail card had been projecting for weeks: no
        // objective, no depth, no supply left, no reason for turning back.
        // Two surfaces now compete for one modal, so which one gets the room is decided
        // by what the player came for. Opening the panel *about* a party — the rail's
        // details button — shows it in full. Opening the panel to prepare shows the
        // preparation surface and says in one line who is already out, because the rail
        // is where journeys are watched. Measured: with both blocks at full height the
        // panel overflowed a 720p viewport at the top and the bottom, and a modal that
        // runs off the screen hides the dispatch button it exists for.
        bool detailed = active is not null && _requestedExpeditionId is not null;
        _activeBlock.Visible = detailed;
        _statusLabel.Visible = true;
        _statusLabel.Text = ComposeStatusText(panelState);
        _statusLabel.TooltipText = string.Empty;
        if (detailed)
        {
            RefreshActiveBlock(active!, panelState.CurrentTick);
        }
    }

    /// <summary>
    /// The status line: who is already out, then whatever the player needs to know about
    /// the dispatch they are preparing.
    /// </summary>
    /// <remarks>
    /// The names go through the catalogue exactly like the active block's title. A
    /// route's display name is a msgid, and printing it raw put "Fallen Wood Search"
    /// under an otherwise Spanish panel — caught in a capture, not in review.
    /// </remarks>
    private string ComposeStatusText(ExpeditionPanelState panelState)
    {
        string hint = _lastDispatchFailure.Length > 0
            ? _lastDispatchFailure
            : UiText.Get("ui.expedition.team_hint");
        if (panelState.ActiveExpeditions.Count == 0) return hint;
        var out_ = new List<string>();
        foreach (ExpeditionPanelState.ActiveExpeditionItem item in panelState.ActiveExpeditions)
        {
            out_.Add(UiText.Get(item.DisplayName));
        }
        return $"{UiText.Format("ui.expedition.also_out", string.Join(", ", out_))}\n{hint}";
    }

    /// <summary>
    /// Draws the expedition in flight in order of what a player needs: which one, what it
    /// went for, where it is and what it is living on, and last — marked as an estimate —
    /// when it is due.
    /// </summary>
    /// <remarks>
    /// The facts row is <see cref="ExpeditionCompactCard.BuildFactsRow"/>, the same call
    /// the rail card makes on the same snapshot item, so the two surfaces cannot disagree
    /// about one party.
    /// </remarks>
    private void RefreshActiveBlock(
        ExpeditionPanelState.ActiveExpeditionItem active,
        int currentTick)
    {
        ExpeditionRailSnapshot.Item detail = active.Detail;
        _activeName.Text = UiText.Get(active.DisplayName);
        _activeName.TooltipText = UiText.Format(
            "ui.expedition_rail.members_tooltip",
            detail.MemberCount,
            detail.MemberNames.Count == 0
                ? UiText.Get("ui.expedition_rail.members_unknown")
                : string.Join(", ", detail.MemberNames));

        // What they were sent for, in the words of the order: an amount of something, or
        // a place. It is the first thing under the name because it is the only line the
        // player themselves wrote.
        _activeObjective.Text = detail.IsGathering
            && detail.ObjectiveResource is ResourceType objectiveResource
                ? UiText.Format(
                    "ui.expedition.active_objective_gather",
                    detail.CollectedAmount,
                    detail.ObjectiveAmount,
                    ResourceTypeLocalizer.Label(objectiveResource))
                : UiText.Get("ui.expedition.active_objective_waypoint");

        foreach (Node child in _activeFacts.GetChildren()) child.QueueFree();
        _activeFacts.AddChild(ExpeditionCompactCard.BuildFactsRow(detail, currentTick));

        foreach (Node child in _activeBadges.GetChildren()) child.QueueFree();
        _activeBadges.AddChild(new HudStateBadge(
            HudStateBadge.IconFor(detail.Phase),
            ExpeditionCompactCard.PhaseText(detail.Phase)));

        foreach (Node child in _activeProgress.GetChildren()) child.QueueFree();
        _activeProgress.AddChild(
            new HudProgressBar(detail.Progress(currentTick), showPercent: true));

        // Two captions, and only when they say something. The posture is what the player
        // configured; the turn reason is the difference between coming home with what you
        // were sent for and coming home because the food would not have lasted.
        string posture = UiText.Format(
            "ui.expedition.active_posture",
            UiText.Get(active.RetreatPosture switch
            {
                ExpeditionRetreatPosture.RetreatAfterSetback => "ui.expedition.posture.retreat",
                _ => "ui.expedition.posture.continue",
            }));
        _activeNote.Text = detail.TurnedOnSupplies
            ? UiText.Get("ui.expedition.active_turned_on_supplies") + "\n" + posture
            : posture;
        _activeNote.TooltipText = UiText.Get("ui.expedition_rail.estimated_remaining_tooltip");
    }

    private void SelectResourceOpportunity(ResourceOpportunityKind kind)
    {
        ExpeditionPlanningSnapshot snapshot = _controller.GetExpeditionPlanningSnapshot();
        ExpeditionPlanningSnapshot.OpportunityItem? selected = snapshot.Opportunities
            .FirstOrDefault(item => item.Kind == kind);
        if (selected is null) return;
        _selectedOpportunityId = selected.Id;
        RefreshObjectives(snapshot);
    }

    private void RefreshObjectives(ExpeditionPlanningSnapshot snapshot)
    {
        if (_selectedOpportunityId is null
            || !snapshot.Opportunities.Any(item =>
                item.Id == _selectedOpportunityId && item.CanDispatch))
        {
            _selectedOpportunityId = snapshot.Opportunities
                .FirstOrDefault(item => item.CanDispatch)?.Id
                ?? snapshot.Opportunities.FirstOrDefault()?.Id;
        }
        ConfigureObjectiveButton(
            _foodObjectiveButton,
            snapshot,
            ResourceOpportunityKind.NearbyFoodForage,
            UiText.Get("ui.expedition.objective.food"));
        ConfigureObjectiveButton(
            _woodObjectiveButton,
            snapshot,
            ResourceOpportunityKind.FallenWoodSearch,
            UiText.Get("ui.expedition.objective.wood"));

        // The spirit trail button starts hidden — the trail is not
        // readable until the dawn has carried the spirit away. Once
        // SpiritDeparted lands in the log, the button surfaces and
        // behaves like any other resource objective.
        bool spiritTrailVisible = snapshot.SpiritTrailUnlocked;
        _spiritTrailObjectiveButton.Visible = spiritTrailVisible;
        if (spiritTrailVisible)
        {
            ConfigureObjectiveButton(
                _spiritTrailObjectiveButton,
                snapshot,
                ResourceOpportunityKind.SpiritTrailSearch,
                UiText.Get("ui.expedition.objective.spirit"));
        }

        ExpeditionPlanningSnapshot.OpportunityItem? selected = snapshot.Opportunities
            .FirstOrDefault(item => item.Id == _selectedOpportunityId);
        if (selected is null)
        {
            _objectiveSummary.Text = UiText.Get("ui.expedition.opportunity_unavailable");
            return;
        }
        if (!selected.AccessUnlocked)
        {
            _objectiveSummary.Text = UiText.Get(
                selected.Kind == ResourceOpportunityKind.SpiritTrailSearch
                    ? "ui.expedition.spirit_trail_locked"
                    : "ui.expedition.resource_unlock_hint");
            return;
        }
        // What the player can actually know before they commit: the amount the party is
        // sent for, what the trip costs the store, and how much of it can come home.
        //
        // It used to read "cuesta X; retorna min/partial/max; capacidad Y", plus a
        // declared duration. Two of those stopped being true: `DEC-0026` deleted the
        // per-outcome return scale — what comes home is what was picked up — and there is
        // no duration to promise before departure, because the party arrives when it
        // finishes walking. Saying nothing about the time is more honest than a number
        // that means nothing; the estimate exists once they are on the road, and the
        // panel shows it there.
        int objectiveAmount = selected.CarryCapacity > 0
            ? System.Math.Min(selected.MaximumReturn, selected.CarryCapacity)
            : selected.MaximumReturn;
        _objectiveSummary.Text = selected.State == ResourceOpportunityState.Depleted
            ? UiText.Get("ui.expedition.opportunity_depleted")
            : selected.Reward.Kind == ExpeditionRewardKind.Discovery
                ? UiText.Get("ui.expedition.spirit_trail_summary")
                // No cost clause any more, because setting out no longer costs the
                // store anything: the party shoulders what food there is and brings
                // back what it did not eat. What it can afford is a question about
                // how long it stays out, and the road is where that is answered.
                //
                // A source out in the country says so, because that is the decision:
                // the road up to it holds nothing for this errand, and everything past
                // the near country is more dangerous and more worth walking. A near
                // source says nothing — there is no distance to warn about.
                : selected.DistanceMetres > 0
                    ? UiText.Format(
                        "ui.expedition.objective_summary_distant",
                        objectiveAmount,
                        ResourceTypeLocalizer.Label(selected.RewardResource!.Value),
                        selected.CarryCapacity,
                        selected.DistanceMetres)
                    : UiText.Format(
                        "ui.expedition.objective_summary",
                        objectiveAmount,
                        ResourceTypeLocalizer.Label(selected.RewardResource!.Value),
                        selected.CarryCapacity);
    }

    private void ConfigureObjectiveButton(
        Button button,
        ExpeditionPlanningSnapshot snapshot,
        ResourceOpportunityKind kind,
        string label)
    {
        // The available one, not merely the first. A city can now hold several sources
        // of the same kind — exploration reveals them — and taking whichever came
        // first left the button showing a depleted source while a fresh one sat behind
        // it, which reads as "there is nothing left" when there is.
        ExpeditionPlanningSnapshot.OpportunityItem? item = snapshot.Opportunities
            .FirstOrDefault(candidate => candidate.Kind == kind && candidate.CanDispatch)
            ?? snapshot.Opportunities.FirstOrDefault(candidate => candidate.Kind == kind);
        bool selected = item is not null && item.Id == _selectedOpportunityId;
        button.Text = $"[{(selected ? "X" : " ")}] {label}";
        button.ThemeTypeVariation = selected ? "HudButtonSelected" : "HudButton";
        button.ButtonPressed = selected;
        button.Disabled = item is not { CanDispatch: true };
        button.TooltipText = item is { AccessUnlocked: false }
            ? UiText.Get(kind == ResourceOpportunityKind.SpiritTrailSearch
                ? "ui.expedition.spirit_trail_locked"
                : "ui.expedition.resource_unlock_hint")
            : item?.State == ResourceOpportunityState.Depleted
                ? UiText.Get("ui.expedition.opportunity_depleted")
                : item is { CanDispatch: false }
                    ? UiText.Get("ui.expedition.return_capacity_missing")
                    : string.Empty;
    }

    private ExpeditionRetreatPosture SelectedRetreatPosture() => _selectedRetreatPosture;

    private void SelectRetreatPosture(ExpeditionRetreatPosture posture)
    {
        _selectedRetreatPosture = posture;
        RefreshRetreatPostureButtons();
    }

    private void RefreshRetreatPostureButtons()
    {
        bool continues = _selectedRetreatPosture
            == ExpeditionRetreatPosture.ContinueAfterSetback;
        ConfigurePostureButton(
            _continuePostureButton,
            continues,
            UiText.Get("ui.expedition.posture.continue"));
        ConfigurePostureButton(
            _retreatPostureButton,
            !continues,
            UiText.Get("ui.expedition.posture.retreat"));
    }

    private static void ConfigurePostureButton(Button button, bool selected, string label)
    {
        button.Text = $"[{(selected ? "X" : " ")}] {label}";
        button.ThemeTypeVariation = selected ? "HudButtonSelected" : "HudButton";
        button.ButtonPressed = selected;
    }

    /// <summary>
    /// Fills the four vanguard slots from the current selection, so the squadron's ceiling
    /// is visible where the player commits to it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The canon asks preparation to show four slots with the ones beyond reach locked, "to
    /// teach the capacity without inventing members". That surface existed —
    /// <see cref="ExpeditionSquadStrip"/>, built and themed — and was consumed only by the
    /// live view, which is to say it appeared once the expedition had already left and the
    /// team could no longer be changed. The dispatch menu showed a scrolling stack of text
    /// buttons instead.
    /// </para>
    /// <para>
    /// The roster below is still the picker: a slot can only clear itself, because choosing
    /// <em>which</em> hero fills an empty one is a question the roster answers by name. What
    /// the strip adds is the ceiling and who is currently going.
    /// </para>
    /// </remarks>
    private void RefreshSquadStrip(ExpeditionPanelState panelState)
    {
        var selected = new List<ExpeditionPanelState.ExpeditionMemberItem>();
        foreach (CitizenId id in _selectedMemberIds)
        {
            foreach (ExpeditionPanelState.ExpeditionMemberItem member in panelState.Members)
            {
                if (member.Id == id) selected.Add(member);
            }
        }

        for (int index = 0; index < VanguardSlots; index++)
        {
            if (index < selected.Count)
            {
                ExpeditionPanelState.ExpeditionMemberItem member = selected[index];
                _squadStrip.ConfigureSlot(
                    index,
                    ExpeditionSquadSlot.SlotState.Active,
                    portrait: null,
                    shortName: member.Name,
                    hpRatio: 1);
                continue;
            }
            // Empty is a slot the player can still fill; locked is the ceiling. Beyond what
            // a request accepts today it is locked rather than empty, because an empty slot
            // that refuses everything is worse than a closed one.
            _squadStrip.ConfigureSlot(
                index,
                index < ExpeditionRequest.MaxTeamSize
                    ? ExpeditionSquadSlot.SlotState.Empty
                    : ExpeditionSquadSlot.SlotState.Locked);
        }
    }

    /// <summary>Clears the member standing in a slot. An empty slot is filled from the roster.</summary>
    private void OnSquadSlotSelected(int slotNumber)
    {
        int index = slotNumber - 1;
        if (index < 0 || index >= _selectedMemberIds.Count) return;
        _selectedMemberIds.RemoveAt(index);
        Refresh();
    }

    /// <summary>How many slots the vanguard surface shows. The canon's ceiling, not today's.</summary>
    private const int VanguardSlots = 4;

    private void PopulateTeamList(ExpeditionPanelState panelState)
    {
        foreach (Node child in _teamList.GetChildren())
        {
            _teamList.RemoveChild(child);
            child.QueueFree();
        }

        bool atCapacity = _selectedMemberIds.Count >= ExpeditionRequest.MaxTeamSize;
        foreach (ExpeditionPanelState.ExpeditionMemberItem member in panelState.Members)
        {
            if (_showRecoveryFixture && !member.IsWounded) continue;

            if (!member.IsHero)
            {
                Button incorporateButton = StandardButtons.TextAction(
                    UiText.Format("ui.expedition.incorporate_hero_action", member.Name),
                    UiText.Get("ui.expedition.incorporate_hero_hint"));
                incorporateButton.Alignment = HorizontalAlignment.Left;
                incorporateButton.CustomMinimumSize = new Vector2(0, 40);
                CitizenId citizenId = member.Id;
                incorporateButton.Pressed += () => OnIncorporateHeroPressed(citizenId);
                _teamList.AddChild(incorporateButton);
                continue;
            }

            if (member.IsWounded && member.WoundSeverity is { } severity)
            {
                Button condition = StandardButtons.TextAction(
                    UiText.Format(
                        "ui.expedition.wounded_member",
                        member.Name,
                        UiText.Get(severity == WoundSeverity.Severe
                            ? "ui.wound.severe"
                            : "ui.wound.moderate"),
                        SimulationTimeText.FormatDurationLocalized(
                            member.WoundRecoveryTicksRemaining)),
                    UiText.Get("ui.expedition.wounded_member_hint"));
                condition.Alignment = HorizontalAlignment.Left;
                condition.CustomMinimumSize = new Vector2(0, 40);
                condition.Disabled = true;
                _teamList.AddChild(condition);
                if (!member.IsInRecoveryCommitment)
                {
                    int foodCost = WoundRules.FoodCostFor(severity);
                    Button treatment = StandardButtons.TextAction(
                        UiText.Format(
                            "ui.expedition.begin_treatment",
                            member.Name,
                            foodCost),
                        UiText.Get("ui.expedition.begin_treatment_hint"));
                    CitizenId woundedId = member.Id;
                    treatment.Pressed += () => OnBeginTreatmentPressed(woundedId);
                    _teamList.AddChild(treatment);
                }
                continue;
            }

            // Whoever is already going is shown in a slot, and a slot is where they are
            // taken out again. Listing them here as well gave the same person two
            // controls that did opposite things.
            if (_selectedMemberIds.Contains(member.Id)) continue;
            Button button = StandardButtons.TextAction(
                member.Name,
                DescribeExpeditionEligibility(panelState, member));
            button.Alignment = HorizontalAlignment.Left;
            button.CustomMinimumSize = new Vector2(0, 40);
            button.Disabled = !member.CanJoinExpedition || atCapacity;
            button.ThemeTypeVariation = "HudButton";
            CitizenId heroId = member.Id;
            button.Pressed += () => OnTeamMemberToggled(heroId, true);
            _teamList.AddChild(button);
        }

        // An empty bordered box is worse than a redundant control: it reads as something
        // that failed to load. When everyone eligible is already in a slot, say so.
        if (_teamList.GetChildCount() == 0)
        {
            var none = new Label
            {
                Text = UiText.Get("ui.expedition.roster_empty"),
                ThemeTypeVariation = "HudCaption",
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
            };
            _teamList.AddChild(none);
        }
    }

    private void OnIncorporateHeroPressed(CitizenId citizenId)
    {
        HeroIncorporationResult result = _controller.TryIncorporateHero(citizenId);
        if (!result.IsSuccess)
        {
            Notifier.ShowError(
                UiText.Format("ui.expedition.incorporation_failed", result.Outcome));
        }
        Refresh();
    }

    private void OnBeginTreatmentPressed(CitizenId citizenId)
    {
        WoundRecoveryResult result = _controller.TryBeginWoundRecovery(citizenId);
        if (!result.IsSuccess)
        {
            Notifier.ShowError(
                UiText.Format("ui.expedition.treatment_failed", result.Outcome));
        }
        Refresh();
    }

    private void OnTeamMemberToggled(CitizenId citizenId, bool pressed)
    {
        if (pressed)
        {
            if (!_selectedMemberIds.Contains(citizenId)
                && _selectedMemberIds.Count < ExpeditionRequest.MaxTeamSize)
            {
                _selectedMemberIds.Add(citizenId);
            }
        }
        else
        {
            _selectedMemberIds.Remove(citizenId);
        }
        Refresh();
    }

    private static string DescribeExpeditionEligibility(
        ExpeditionPanelState panelState,
        ExpeditionPanelState.ExpeditionMemberItem member)
    {
        if (!member.CanJoinExpedition)
        {
            return DescribeUnavailability(panelState, member);
        }
        return member.CommitmentKind is CitizenCommitmentKind.BuildingWork
                or CitizenCommitmentKind.Construction
            ? UiText.Get("ui.expedition.team_member_interrupts_work")
            : UiText.Get("ui.expedition.team_member_hint");
    }

    private static string DescribeUnavailability(
        ExpeditionPanelState panelState,
        ExpeditionPanelState.ExpeditionMemberItem member) =>
        member.AvailabilityReason switch
        {
            CitizenAvailabilityReason.AssignedToBuilding =>
                UiText.Format("ui.assignment.reason_building", ResolveLocationName(panelState, member)),
            CitizenAvailabilityReason.AssignedToConstruction =>
                UiText.Format("ui.assignment.reason_construction", ResolveLocationName(panelState, member)),
            CitizenAvailabilityReason.OnExpedition => UiText.Get("ui.assignment.reason_expedition"),
            CitizenAvailabilityReason.Recovering => UiText.Get("ui.assignment.reason_recovering"),
            CitizenAvailabilityReason.Wounded => UiText.Get("ui.assignment.reason_wounded"),
            _ => UiText.Get("Available"),
        };

    private static string ResolveLocationName(
        ExpeditionPanelState panelState,
        ExpeditionPanelState.ExpeditionMemberItem member)
    {
        if (member.CommitmentTargetId is not BuildingId targetId) return UiText.Get("Unknown");
        if (panelState.BuildingDisplayNames.TryGetValue(targetId, out string? buildingName))
            return buildingName!;
        if (panelState.ProjectDisplayNames.TryGetValue(targetId, out string? projectName))
            return projectName!;
        return UiText.Get("Unknown");
    }

    private void FocusCurrentAction()
    {
        Button target = _cancelButton.Visible && !_cancelButton.Disabled
            ? _cancelButton
            : !_dispatchButton.Disabled
                ? _dispatchButton
                : !_prospectButton.Disabled
                    ? _prospectButton
                    : _closeButton;
        target.GrabFocus();
    }

}
