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
    [Export] public NodePath ObjectiveButtonsPath { get; set; } =
        "Surface/Margin/Layout/ObjectiveRow/ObjectiveButtons";
    [Export] public NodePath AmountRowPath { get; set; } =
        "Surface/Margin/Layout/ObjectiveRow/AmountRow";
    [Export] public NodePath AmountMinusButtonPath { get; set; } =
        "Surface/Margin/Layout/ObjectiveRow/AmountRow/MinusButton";
    [Export] public NodePath AmountValuePath { get; set; } =
        "Surface/Margin/Layout/ObjectiveRow/AmountRow/AmountValue";
    [Export] public NodePath AmountPlusButtonPath { get; set; } =
        "Surface/Margin/Layout/ObjectiveRow/AmountRow/PlusButton";
    [Export] public NodePath SupplyLinePath { get; set; } =
        "Surface/Margin/Layout/SupplyLine";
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
    private HBoxContainer _objectiveButtons = null!;
    private HBoxContainer _amountRow = null!;
    private Button _amountMinusButton = null!;
    private Label _amountValue = null!;
    private Button _amountPlusButton = null!;
    private Label _supplyLine = null!;

    /// <summary>
    /// One button per errand, keyed by what it asks for. Built at runtime because the
    /// list grows by walking: a source found on the road must become askable without a
    /// designer placing a node for it.
    /// </summary>
    private readonly Dictionary<ResourceType, Button> _errandButtons = new();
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
    /// <summary>What the player asked the party to bring, once the story stops writing it.</summary>
    private ResourceType? _selectedResource;

    /// <summary>How much of it. Clamped to what one sortie can bring home.</summary>
    private int _requestedAmount = 1;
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
        _objectiveButtons = GetNode<HBoxContainer>(ObjectiveButtonsPath);
        _amountRow = GetNode<HBoxContainer>(AmountRowPath);
        _amountMinusButton = GetNode<Button>(AmountMinusButtonPath);
        _amountValue = GetNode<Label>(AmountValuePath);
        _amountPlusButton = GetNode<Button>(AmountPlusButtonPath);
        _supplyLine = GetNode<Label>(SupplyLinePath);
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
        // "Policies", not "retreat posture": the posture is one policy among the ones
        // this surface will hold, and the header names the block rather than its first row.
        _retreatHeader.Text = UiText.Get("ui.expedition.policies_label");
        _objectiveHeader.Text = UiText.Get("ui.expedition.objective_label");
        // The scene shipped this one as the literal "Team", which is also its own msgid,
        // so it rendered in English next to three translated headers and nothing failed:
        // a missing translation for a literal key looks exactly like a key that is fine.
        // The same trap as the prospect button the issue already caught.
        _teamHeader.Text = UiText.Get("ui.expedition.team_label");
        _continuePostureButton.TooltipText = UiText.Get("ui.expedition.posture_hint");
        _retreatPostureButton.TooltipText = UiText.Get("ui.expedition.posture_hint");
        // Through UiText, not as a scene literal: an English literal that is also its
        // own msgid renders in English and nothing fails, which is the trap the team
        // header comment above records.
        _dispatchButton.Text = UiText.Get("ui.expedition.explore");
        _cancelButton.Text = UiText.Get("ui.expedition.cancel_dispatch");
        _cancelButton.TooltipText = UiText.Get("ui.expedition.cancel_dispatch_hint");

        _dispatchButton.Pressed += OnDispatchPressed;
        _amountMinusButton.Pressed += () => StepAmount(-1);
        _amountPlusButton.Pressed += () => StepAmount(1);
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
        ExpeditionStartResult result;
        if (snapshot.Story is ExpeditionPlanningSnapshot.StoryObjective story)
        {
            // The story wrote this one. Same dispatch, same panel, same walk: a
            // separate button for it would make two systems out of one.
            result = _controller.StartResourceExpedition(
                story.Id,
                _selectedMemberIds.ToArray(),
                SelectedRetreatPosture());
        }
        else if (_selectedResource is ResourceType resource)
        {
            result = _controller.StartExploration(
                _selectedMemberIds.ToArray(),
                resource,
                _requestedAmount,
                SelectedRetreatPosture());
        }
        else
        {
            return;
        }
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
            ExpeditionStartOutcome.NoKnownSource =>
                UiText.Get("ui.expedition.no_known_source"),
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
        _objectiveButtons.Visible = showTeamPicker;
        _objectiveSummary.Visible = showTeamPicker;
        if (showTeamPicker) RefreshObjectives(planning);
        _squadStrip.Visible = showTeamPicker;
        if (showTeamPicker) RefreshSquadStrip(panelState);
        if (showTeamPicker) PopulateTeamList(panelState);

        // A party already out no longer stops another leaving: the city can hold as many
        // journeys as it has people to send (#84). What still stops a dispatch is having
        // nobody selected who can go, or having no objective for them to walk.
        bool canChooseTeam = _selectedMemberIds.Count > 0;
        bool canDispatch = canChooseTeam && CanDispatchObjective(planning);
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

    private void SelectErrand(ResourceType resource)
    {
        _selectedResource = resource;
        // The amount survives the change of errand, clamped to what this one can hold.
        // Asking again for what was asked last time is the common case.
        RefreshObjectives(_controller.GetExpeditionPlanningSnapshot());
    }

    private void StepAmount(int delta)
    {
        _requestedAmount += delta;
        RefreshObjectives(_controller.GetExpeditionPlanningSnapshot());
    }

    private ExpeditionPlanningSnapshot.ErrandOption? SelectedErrand(
        ExpeditionPlanningSnapshot snapshot) =>
        snapshot.Errands.FirstOrDefault(item => item.Resource == _selectedResource);

    /// <summary>
    /// Whether there is an objective to walk at all. A story beat is walkable the moment
    /// it is offered; an ordinary errand needs a resource the city can still reach and an
    /// amount one sortie can bring home.
    /// </summary>
    private bool CanDispatchObjective(ExpeditionPlanningSnapshot snapshot)
    {
        if (snapshot.Story is not null) return true;
        if (!snapshot.ResourceSortiesUnlocked) return false;
        return SelectedErrand(snapshot) is { CanDispatch: true } errand
            && _requestedAmount >= 1
            && _requestedAmount <= errand.MaxAmount;
    }

    /// <summary>
    /// The objective surface. One dispatch, two authors: while the story owns the next
    /// journey the objective is read rather than written, and afterwards the player
    /// writes what the party goes for and how much of it.
    /// </summary>
    private void RefreshObjectives(ExpeditionPlanningSnapshot snapshot)
    {
        bool authored = snapshot.Story is not null;
        _amountRow.Visible = !authored;
        _objectiveButtons.Visible = !authored;
        if (authored)
        {
            // Nothing to configure, and the panel says so instead of showing a stepper
            // that cannot move.
            ClearErrandButtons();
            _objectiveHeader.Text = UiText.Get("ui.expedition.objective_story");
            _objectiveSummary.Text = UiText.Get("ui.expedition.spirit_trail_summary");
            // Nothing here: the summary above already says the trail carries none, and
            // two lines saying it is one line too many.
            _supplyLine.Text = string.Empty;
            return;
        }

        _objectiveHeader.Text = UiText.Get("ui.expedition.objective_label");
        ExpeditionPlanningSnapshot.ErrandOption? selected = SelectedErrand(snapshot);
        if (selected is null || !selected.CanDispatch)
        {
            selected = snapshot.Errands.FirstOrDefault(item => item.CanDispatch)
                ?? snapshot.Errands.FirstOrDefault();
            _selectedResource = selected?.Resource;
        }
        RebuildErrandButtons(snapshot);

        int ceiling = selected?.MaxAmount ?? 0;
        _requestedAmount = ceiling >= 1 ? Mathf.Clamp(_requestedAmount, 1, ceiling) : 0;
        _amountValue.Text = _requestedAmount >= 1 ? $"{_requestedAmount}" : "-";
        _amountMinusButton.Disabled = _requestedAmount <= 1;
        _amountPlusButton.Disabled = _requestedAmount >= ceiling;
        _amountPlusButton.TooltipText = _requestedAmount >= ceiling && ceiling >= 1
            ? UiText.Get("ui.expedition.amount_at_ceiling")
            : string.Empty;

        if (selected is null)
        {
            _objectiveSummary.Text = UiText.Get("ui.expedition.opportunity_unavailable");
            _supplyLine.Text = string.Empty;
            return;
        }
        if (!selected.AccessUnlocked)
        {
            _objectiveSummary.Text = UiText.Get("ui.expedition.resource_unlock_hint");
            _supplyLine.Text = string.Empty;
            return;
        }
        if (selected.AllSourcesExhausted)
        {
            _objectiveSummary.Text = UiText.Get("ui.expedition.opportunity_depleted");
            _supplyLine.Text = string.Empty;
            return;
        }
        // No duration and no cost clause. The party arrives when it finishes walking, and
        // setting out costs the store nothing: it shoulders what food there is and brings
        // home what it did not eat. A source out in the country says so, because that is
        // the decision -- the road up to it holds nothing for this errand, and everything
        // past the near country is more dangerous and more worth walking.
        _objectiveSummary.Text = selected.DistanceMetres > 0
            ? UiText.Format(
                "ui.expedition.objective_summary_distant",
                _requestedAmount,
                ResourceTypeLocalizer.Label(selected.Resource),
                selected.MaxAmount,
                selected.DistanceMetres)
            : UiText.Format(
                "ui.expedition.objective_summary",
                _requestedAmount,
                ResourceTypeLocalizer.Label(selected.Resource),
                selected.MaxAmount);
        _supplyLine.Text = UiText.Format(
            "ui.expedition.supply_shouldered",
            ExpeditionSupplyRules.RationsToCarry(
                System.Math.Max(1, _selectedMemberIds.Count)));
    }

    private void ClearErrandButtons()
    {
        foreach (Button button in _errandButtons.Values) button.QueueFree();
        _errandButtons.Clear();
    }

    /// <summary>
    /// One button per errand the city knows of, built from the snapshot rather than
    /// placed in the scene: what the city knows grows by walking, so a source found on
    /// the road has to become askable without a designer adding a button for it.
    /// </summary>
    private void RebuildErrandButtons(ExpeditionPlanningSnapshot snapshot)
    {
        var present = new HashSet<ResourceType>();
        foreach (ExpeditionPlanningSnapshot.ErrandOption errand in snapshot.Errands)
        {
            present.Add(errand.Resource);
            if (!_errandButtons.TryGetValue(errand.Resource, out Button? button))
            {
                button = new Button
                {
                    ToggleMode = true,
                    CustomMinimumSize = new Vector2(0, 36),
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                };
                ResourceType chosen = errand.Resource;
                button.Pressed += () => SelectErrand(chosen);
                _objectiveButtons.AddChild(button);
                _errandButtons[errand.Resource] = button;
            }
            bool selected = errand.Resource == _selectedResource;
            button.Text =
                $"[{(selected ? "X" : " ")}] {ResourceTypeLocalizer.Label(errand.Resource)}";
            button.ThemeTypeVariation = selected ? "HudButtonSelected" : "HudButton";
            button.ButtonPressed = selected;
            button.Disabled = !errand.CanDispatch;
            button.TooltipText = !errand.AccessUnlocked
                ? UiText.Get("ui.expedition.resource_unlock_hint")
                : errand.AllSourcesExhausted
                    ? UiText.Get("ui.expedition.opportunity_depleted")
                    : errand.MaxAmount < 1
                        ? UiText.Get("ui.expedition.return_capacity_missing")
                        : string.Empty;
        }
        foreach (ResourceType stale in _errandButtons.Keys
            .Where(key => !present.Contains(key))
            .ToList())
        {
            _errandButtons[stale].QueueFree();
            _errandButtons.Remove(stale);
        }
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

    /// <summary>
    /// One row per citizen the city could send. Nobody is filtered out for who they are:
    /// DEC-0038 settles that fitness for the road is derived from capabilities, statistics,
    /// equipment and current condition, and never granted by hand.
    /// </summary>
    /// <remarks>
    /// This loop used to open with <c>if (!member.IsHero)</c> and hand a non-hero an
    /// "incorporate as hero" button instead of a row. <c>CityWorld</c> had already stopped
    /// asking for the role at dispatch — membership is availability, not identity — so the
    /// privilege survived in the one surface where the player actually dispatches, and this
    /// panel's own hint still told them to pick "incorporated heroes". Until the aptitude
    /// evaluation exists, the standard applied here is the lowest one: whoever is available
    /// is a candidate, and why someone is not is said by
    /// <see cref="DescribeExpeditionEligibility"/>.
    /// </remarks>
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
            CitizenAvailabilityReason.Gathering => UiText.Get("ui.assignment.reason_gathering"),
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
