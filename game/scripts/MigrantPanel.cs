#nullable enable
using System.Collections.Generic;
using System.Linq;
using Godot;
using WorldofGoses.Domain;
using WorldofGoses.Presentation;
using WorldofGoses.Ui;

namespace WorldofGoses;

/// <summary>
/// Compact city roster plus the current deterministic recruitment action.
/// Selection is presentation-only: assignments remain owned by the existing
/// building and construction panels.
/// </summary>
[GlobalClass]
public partial class MigrantPanel : Control
{
    // Tall enough for the citizen detail block, which since DEC-0013 carries the
    // cube axes and combat nature. ResizeToViewport clamps this down on small
    // viewports, so a taller preference never overflows the screen.
    private static readonly Vector2 PreferredSize = new(600, 620);
    private const float ViewportInset = 32f;

    [Export] public NodePath ControllerPath { get; set; } = "../../../../CityWorldController";
    [Export] public NodePath ModalHostPath { get; set; } = "../ModalHost";
    [Export] public NodePath RecruitButtonPath { get; set; } = "Surface/Margin/Layout/RecruitButton";
    [Export] public NodePath DeclineButtonPath { get; set; } =
        "Surface/Margin/Layout/DeclineButton";
    [Export] public NodePath CloseButtonPath { get; set; } = "Surface/Margin/Layout/CloseButton";
    [Export] public NodePath StatusLabelPath { get; set; } = "Surface/Margin/Layout/StatusLabel";
    [Export] public NodePath CitizenListPath { get; set; } = "Surface/Margin/Layout/BodyScroll/Body/CitizenList/Rows";
    [Export] public NodePath DetailLabelPath { get; set; } = "Surface/Margin/Layout/BodyScroll/Body/DetailLabel";

    private CityWorldController _controller = null!;
    private ModalHost _modalHost = null!;
    private Button _recruitButton = null!;
    private Button _declineButton = null!;
    private Button _closeButton = null!;
    private Label _statusLabel = null!;
    private VBoxContainer _citizenList = null!;
    private Label _detailLabel = null!;
    private readonly Dictionary<CitizenId, Button> _citizenButtons = new();

    public override void _Ready()
    {
        OverlayLayers.Apply(this, OverlayLayers.Modal);

        _controller = GetNode<CityWorldController>(ControllerPath);
        _modalHost = GetNode<ModalHost>(ModalHostPath);
        _recruitButton = GetNode<Button>(RecruitButtonPath);
        _declineButton = GetNode<Button>(DeclineButtonPath);
        _closeButton = GetNode<Button>(CloseButtonPath);
        _statusLabel = GetNode<Label>(StatusLabelPath);
        _citizenList = GetNode<VBoxContainer>(CitizenListPath);
        _detailLabel = GetNode<Label>(DetailLabelPath);

        _recruitButton.Pressed += OnRecruitPressed;
        _declineButton.Pressed += OnDeclinePressed;
        _closeButton.Pressed += OnClosePressed;
        _controller.CitizensChanged += OnCitizensChanged;
        _controller.BuildingStateChanged += OnWorldStateChanged;
        _controller.ProjectStateChanged += OnWorldStateChanged;
        _controller.ExpeditionStateChanged += OnWorldStateChanged;
        _controller.SelectedCitizensChanged += OnSelectedCitizensChanged;
        GetViewport().SizeChanged += ApplyResponsiveBounds;

        Hide();
        CallDeferred(MethodName.ApplyResponsiveBounds);
    }

    public override void _ExitTree()
    {
        if (_controller is not null)
        {
            _controller.CitizensChanged -= OnCitizensChanged;
            _controller.BuildingStateChanged -= OnWorldStateChanged;
            _controller.ProjectStateChanged -= OnWorldStateChanged;
            _controller.ExpeditionStateChanged -= OnWorldStateChanged;
            _controller.SelectedCitizensChanged -= OnSelectedCitizensChanged;
        }
        GetViewport().SizeChanged -= ApplyResponsiveBounds;
    }

    public void Open()
    {
        Show();
        _modalHost.Open(this);
        Refresh();
        (_recruitButton.Disabled ? _closeButton : _recruitButton).GrabFocus();
    }

    /// <summary>A12: <c>internal</c> and gated on the harness.</summary>
    internal void ShowForVisualRegression(bool acceptPendingProspect = true)
    {
        if (!WorldofGoses.Testing.VisualRegressionHarness.IsActive) return;
        RosterSnapshot roster = _controller.GetRosterSnapshot();
        // Accepting on the way in is what the roster captures want, and it is exactly what
        // hid the waiting state: every fixture answered for the player before the panel was
        // ever drawn, so the accept/decline pair had never been seen.
        if (acceptPendingProspect && roster.HeroId.HasValue && roster.CitizenCount < 2)
        {
            _controller.TryAcceptPendingProspect();
        }
        Open();
        // Select the founder so the capture covers the detail block. Without a
        // selection the panel only renders its empty-roster hint, which is what
        // let the DEC-0013 crash in DescribeCitizen ship unseen.
        if (roster.HeroId.HasValue) SelectCitizen(roster.HeroId.Value);
    }

    /// <summary>
    /// Selects the migrant whose cube the <c>DEC-0019</c> capture exists to
    /// show. The world is built by
    /// <c>CityPrototype.ShowMigrantCubeForVisualRegression</c>, which fails
    /// loudly if it cannot produce one.
    ///
    /// There is deliberately no fallback to the founder. The founder's cube is
    /// shaped by the onboarding and a generated citizen's by their id; a
    /// capture that quietly swapped one for the other is what let the first
    /// version of this fixture photograph a bare vertex and read as proof.
    /// </summary>
    /// <summary>A12: <c>internal</c> and gated on the harness.</summary>
    internal void ShowMigrantCubeForVisualRegression(CitizenId migrantId)
    {
        if (!WorldofGoses.Testing.VisualRegressionHarness.IsActive) return;
        Open();
        RosterSnapshot roster = _controller.GetRosterSnapshot();
        RosterSnapshot.RosterEntry? entry = null;
        foreach (var candidate in roster.Entries)
        {
            if (candidate.Id == migrantId)
            {
                entry = candidate;
                break;
            }
        }
        if (entry is null || entry.IsHero)
        {
            GD.PushError(
                $"Migrant cube fixture expected a non-hero citizen {migrantId.Value}; " +
                "refusing to photograph a substitute.");
            return;
        }
        SelectCitizen(entry.Id);
    }

    public void Close()
    {
        _modalHost.Close();
    }

    private void ApplyResponsiveBounds()
    {
        Vector2 parentSize = GetParentOrNull<Control>()?.Size ?? Vector2.Zero;
        if (parentSize.X < 100f || parentSize.Y < 100f)
        {
            parentSize = GetViewportRect().Size;
        }
        Vector2 size = new(
            Mathf.Max(360f, Mathf.Min(PreferredSize.X, parentSize.X - ViewportInset * 2f)),
            Mathf.Max(320f, Mathf.Min(PreferredSize.Y, parentSize.Y - ViewportInset * 2f)));
        CustomMinimumSize = Vector2.Zero;
        SetAnchorsPreset(LayoutPreset.Center);
        OffsetLeft = -Mathf.Round(size.X * 0.5f);
        OffsetTop = -Mathf.Round(size.Y * 0.5f);
        OffsetRight = Mathf.Round(size.X * 0.5f);
        OffsetBottom = Mathf.Round(size.Y * 0.5f);
    }

    private void OnRecruitPressed()
    {
        if (!_controller.GetRosterSnapshot().HeroId.HasValue)
        {
            Notifier.ShowError(UiText.Get("Create a hero first."));
            return;
        }
        CityWorld.MigrantResult result = _controller.TryAcceptPendingProspect();
        if (!result.IsSuccess)
        {
            Notifier.ShowError(UiText.Format("ui.citizens.recruit_failed", result.Outcome));
        }
        Refresh();
    }

    /// <summary>
    /// Says no on the player's behalf. Until this existed the panel could only say yes, so
    /// a person nobody wanted stood in the camp for ever — and because a waiting prospect
    /// blocks the next one, ignoring one froze the city's population for good.
    /// </summary>
    private void OnDeclinePressed()
    {
        if (!_controller.TryDeclinePendingProspect())
        {
            Notifier.ShowError(UiText.Get("ui.citizens.nobody_waiting"));
        }
        Refresh();
    }

    private void OnClosePressed() => Close();

    private void OnCitizensChanged() => Refresh();

    /// <summary>
    /// Somebody was picked or unpicked somewhere else — on the map, most likely. The panel
    /// holds no copy of that choice, so it only has to redraw the rows it highlights.
    /// </summary>
    private void OnSelectedCitizensChanged()
    {
        if (Visible) Refresh();
    }

    private void OnWorldStateChanged(int _) => Refresh();

    private void Refresh()
    {
        foreach (Node child in _citizenList.GetChildren())
        {
            _citizenList.RemoveChild(child);
            child.QueueFree();
        }
        _citizenButtons.Clear();

        RosterSnapshot roster = _controller.GetRosterSnapshot();
        var entriesById = new Dictionary<CitizenId, RosterSnapshot.RosterEntry>();
        foreach (var entry in roster.Entries) entriesById[entry.Id] = entry;

        int migrantCount = 0;
        foreach (RosterSnapshot.RosterEntry entry in roster.Entries)
        {
            if (!entry.IsHero) migrantCount++;
            var button = new Button
            {
                Text = DescribeRosterRow(entry),
                Alignment = HorizontalAlignment.Left,
                CustomMinimumSize = new Vector2(0, 44),
                // The panel holds no idea of its own about who is chosen. It renders the
                // one selection the map also renders and the orders also read, which is
                // why picking somebody here and pointing at a tree out there works at all.
                ThemeTypeVariation = _controller.IsCitizenSelected(entry.Id)
                    ? "HudButtonSelected"
                    : "HudButton",
                TooltipText = UiText.Get("ui.citizens.pick_hint"),
            };
            CitizenId id = entry.Id;
            button.Pressed += () => SelectCitizen(id);
            _citizenList.AddChild(button);
            _citizenButtons[id] = button;
        }

        bool hasHero = roster.HeroId.HasValue;
        // Who is standing there, if anyone. A panel that offered "recruit" with nobody
        // waiting was offering an action against no one.
        string? waiting = _controller.PendingProspectName();
        _declineButton.Visible = waiting is not null;
        _declineButton.Text = UiText.Get("ui.citizens.let_them_move_on");
        _declineButton.TooltipText = UiText.Get("ui.citizens.let_them_move_on_tooltip");
        _recruitButton.Disabled = !hasHero || roster.IsHousingFull || waiting is null;
        _recruitButton.TooltipText = !hasHero
            ? UiText.Get("Create a hero first.")
            : roster.IsHousingFull
                ? UiText.Get("ui.citizens.housing_full")
                : UiText.Get("ui.citizens.recruit_available");
        string counts = UiText.Format(
            "ui.citizens.count_with_housing",
            roster.CitizenCount,
            migrantCount,
            roster.HousingCapacity);
        _statusLabel.Text = waiting is null
            ? counts
            : $"{UiText.Format("ui.citizens.prospect_waiting", waiting)}\n{counts}";
        CitizenId? primary = _controller.ObservedCitizenId;
        RosterSnapshot.RosterEntry? selected = primary.HasValue
            && entriesById.TryGetValue(primary.Value, out var found)
            ? found
            : null;
        _detailLabel.Text = selected is null
            ? UiText.Get("Recruit the first citizen to begin the roster.")
            : DescribeCitizen(selected);
    }

    /// <summary>
    /// A row press picks that person, and a shifted press adds them to the pick instead of
    /// replacing it — the same gesture the map uses, because a party assembled here and a
    /// party assembled out there are one party.
    /// </summary>
    /// <remarks>
    /// The modifier is read from <see cref="Input"/> rather than from the event, because a
    /// <see cref="Button"/> reports that it was pressed and not what was held down while it
    /// happened. Keyboard and gamepad activation therefore always mean "pick only this
    /// one", which is the safe reading of an unmodified press.
    /// </remarks>
    private void SelectCitizen(CitizenId id)
    {
        if (Input.IsKeyPressed(Key.Shift)) _controller.ToggleCitizenSelection(id);
        else _controller.SelectCitizenForObservation(id);
        Refresh();
        CallDeferred(MethodName.FocusSelectedCitizen);
    }

    private void FocusSelectedCitizen()
    {
        if (_controller.ObservedCitizenId is CitizenId primary
            && _citizenButtons.TryGetValue(primary, out Button? button))
        {
            button.GrabFocus();
        }
    }

    private string DescribeRosterRow(RosterSnapshot.RosterEntry citizen)
    {
        string role = UiText.Get(citizen.IsHero ? "Hero" : "Citizen");
        return UiText.Format("ui.citizens.roster_row", citizen.Name, role, DescribeStatus(citizen));
    }

    private string DescribeCitizen(RosterSnapshot.RosterEntry citizen)
    {
        string assignment = citizen.CurrentAssignment.HasValue
            ? ResolveAssignmentName(citizen.CurrentAssignment.Value)
            : UiText.Get("None");
        string description = UiText.Format(
            "ui.citizens.detail",
            citizen.Name,
            DescribeStatus(citizen),
            assignment,
            UiText.Get(ProfileCatalog.Get(citizen.Lineage).DisplayName),
            CitizenNatureText.FormatLocalized(
                citizen.CubeProfile,
                citizen.Lineage,
                citizen.CombatNature),
            citizen.CurrentStamina,
            citizen.MaxStamina);
        if (!OS.IsDebugBuild()) return description;

        CitizenDebugSnapshot? debug = _controller.GetCitizenDebugSnapshot(citizen.Id);
        if (debug is null) return description;
        CitizenRoutineSnapshot routine = debug.Routine;
        return description + "\n\n" + UiText.Format(
            "ui.citizens.debug_context",
            routine.Activity,
            routine.ContextLocation,
            routine.BlockReason,
            debug.AssignedBuildingId?.Value.ToString() ?? "—",
            debug.ShelterId?.Value.ToString() ?? "—",
            FormatOptionalWorldTime(routine.ActivityStartedAtTick),
            FormatOptionalWorldTime(routine.ExpectedCompletionTick),
            FormatOptionalWorldTime(routine.NextTransitionTick),
            System.DateTimeOffset.FromUnixTimeMilliseconds(
                debug.LastSimulationProcessedAtUnixMillis).ToLocalTime().ToString("HH:mm:ss"));
    }

    private static string FormatOptionalWorldTime(int? tick) => tick is int value
        ? SimulationTimeText.FormatLocalized(value)
        : "—";

    private string DescribeStatus(RosterSnapshot.RosterEntry citizen)
    {
        if (citizen.IsOnActiveExpedition)
        {
            return UiText.Get("On expedition");
        }
        if (citizen.CurrentAssignment.HasValue)
        {
            return citizen.CurrentLocation == CitizenLocation.AtWork
                ? UiText.Get("Working")
                : UiText.Get("ui.status.assigned");
        }
        return citizen.CurrentLocation == CitizenLocation.AtHome
            ? UiText.Get("At home")
            : citizen.CurrentLocation.ToString();
    }

    private string ResolveAssignmentName(BuildingId assignmentId)
    {
        RosterSnapshot roster = _controller.GetRosterSnapshot();
        if (roster.BuildingDisplayNames.TryGetValue(assignmentId, out string? buildingName))
        {
            return UiText.Get(buildingName!);
        }
        if (roster.ProjectDisplayNames.TryGetValue(assignmentId, out string? projectName))
        {
            return UiText.Format("ui.citizens.construction_assignment", UiText.Get(projectName!));
        }
        return UiText.Get("Unknown");
    }

}
