#nullable enable
using Godot;
using WorldofGoses.Domain;
using WorldofGoses.Ui;

namespace WorldofGoses;

/// <summary>
/// The return summary (#59): what happened on an expedition the player did not
/// control, read once it is home.
/// </summary>
/// <remarks>
/// <para>
/// An expedition is configured and then resolves itself, so the only thing a player can
/// do with it is understand it afterwards — and until now there was nowhere to. The
/// chronicle said a party returned with five of something; it never said the road took
/// half a day longer than projected because two fights held it up, or that the reason it
/// came home at all was the food.
/// </para>
/// <para>
/// Nothing here is computed and nothing is inferred. The times, the delta and the list
/// of what moved it come from <see cref="ExpeditionSummarySnapshot"/>, which reads the
/// record the domain wrote while the party walked. A summary that reconstructed the
/// journey from its final state would be a story about the outcome rather than an
/// account of the road.
/// </para>
/// </remarks>
[GlobalClass]
public partial class ExpeditionSummaryPanel : Control
{
    private static readonly Vector2 PreferredSize = new(560, 480);
    private const float ViewportInset = 32f;

    [Export] public NodePath ControllerPath { get; set; } = "../../../../CityWorldController";
    [Export] public NodePath ModalHostPath { get; set; } = "../ModalHost";
    [Export] public NodePath TitlePath { get; set; } = "Surface/Margin/Layout/Title";
    [Export] public NodePath OutcomePath { get; set; } = "Surface/Margin/Layout/Outcome";
    [Export] public NodePath FactsPath { get; set; } = "Surface/Margin/Layout/Facts";
    [Export] public NodePath RoadHeaderPath { get; set; } =
        "Surface/Margin/Layout/BodyScroll/Body/RoadHeader";
    [Export] public NodePath RoadPath { get; set; } = "Surface/Margin/Layout/BodyScroll/Body/Road";
    [Export] public NodePath PartyHeaderPath { get; set; } =
        "Surface/Margin/Layout/BodyScroll/Body/PartyHeader";
    [Export] public NodePath PartyPath { get; set; } = "Surface/Margin/Layout/BodyScroll/Body/Party";
    [Export] public NodePath CloseButtonPath { get; set; } = "Surface/Margin/Layout/CloseButton";

    private CityWorldController _controller = null!;
    private ModalHost _modalHost = null!;
    private Label _title = null!;
    private Label _outcome = null!;
    private MarginContainer _facts = null!;
    private Label _roadHeader = null!;
    private VBoxContainer _road = null!;
    private Label _partyHeader = null!;
    private VBoxContainer _party = null!;
    private Button _closeButton = null!;

    /// <summary>
    /// The sortie already reported. A summary is shown once: it is an account of a
    /// return, not a state the panel keeps re-announcing every time the world ticks.
    /// </summary>
    private ExpeditionId? _reportedId;

    public ExpeditionId? PresentedExpeditionId { get; private set; }

    public override void _Ready()
    {
        OverlayLayers.Apply(this, OverlayLayers.Modal);

        _controller = GetNode<CityWorldController>(ControllerPath);
        _modalHost = GetNode<ModalHost>(ModalHostPath);
        _title = GetNode<Label>(TitlePath);
        _outcome = GetNode<Label>(OutcomePath);
        _facts = GetNode<MarginContainer>(FactsPath);
        _roadHeader = GetNode<Label>(RoadHeaderPath);
        _road = GetNode<VBoxContainer>(RoadPath);
        _partyHeader = GetNode<Label>(PartyHeaderPath);
        _party = GetNode<VBoxContainer>(PartyPath);
        _closeButton = GetNode<Button>(CloseButtonPath);

        _roadHeader.Text = UiText.Get("ui.expedition_summary.road");
        _partyHeader.Text = UiText.Get("ui.expedition_summary.party");
        _closeButton.Text = UiText.Get("ui.expedition_summary.close");
        _closeButton.Pressed += OnClosePressed;
        _controller.ExpeditionStateChanged += OnExpeditionStateChanged;

        // Whatever the world already remembers happened before this panel existed, so it
        // is history rather than news: adopt it silently instead of opening a modal over
        // a city the player has just loaded.
        _reportedId = _controller.GetLatestExpeditionSummary()?.Id;
    }

    public override void _ExitTree()
    {
        _closeButton.Pressed -= OnClosePressed;
        _controller.ExpeditionStateChanged -= OnExpeditionStateChanged;
    }

    private void OnExpeditionStateChanged(int expeditionId)
    {
        _ = expeditionId;
        // The authored first night holds the calendar and the screen. Its trail resolves
        // inside that window, and a modal landing on top of the narration would talk
        // over the one part of the game that is written rather than rolled.
        if (_controller.IsFirstNightActive()) return;
        ExpeditionSummarySnapshot? summary = _controller.GetLatestExpeditionSummary();
        if (summary is null || summary.Id == _reportedId) return;
        _reportedId = summary.Id;
        Present(summary);
    }

    /// <summary>Fills the surface from one finished sortie and opens it.</summary>
    public void Present(ExpeditionSummarySnapshot summary)
    {
        System.ArgumentNullException.ThrowIfNull(summary);
        PresentedExpeditionId = summary.Id;
        _title.Text = summary.DisplayName;
        _outcome.Text = OutcomeText(summary);

        foreach (Node child in _facts.GetChildren()) child.QueueFree();
        _facts.AddChild(BuildFactsRow(summary));

        foreach (Node child in _road.GetChildren()) child.QueueFree();
        foreach (Label line in BuildRoadLines(summary)) _road.AddChild(line);

        foreach (Node child in _party.GetChildren()) child.QueueFree();
        foreach (ExpeditionSummarySnapshot.MemberItem member in summary.Members)
        {
            _party.AddChild(new Label
            {
                Text = MemberText(member),
                ThemeTypeVariation = "HudBody",
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
            });
        }

        ResizeToViewport();
        _modalHost.Open(this);
        _closeButton.GrabFocus();
    }

    /// <summary>
    /// Why the party is home. The turn reason first, because it is the difference
    /// between an errand finished and an errand abandoned, and it is the one thing no
    /// surface said until now.
    /// </summary>
    private static string OutcomeText(ExpeditionSummarySnapshot summary) =>
        summary.TurnaroundReason switch
        {
            ExpeditionTurnaroundReason.SuppliesLow =>
                UiText.Get("ui.expedition_summary.turned_on_supplies"),
            ExpeditionTurnaroundReason.ObjectiveMet when summary.FellShort =>
                UiText.Get("ui.expedition_summary.came_home_short"),
            ExpeditionTurnaroundReason.ObjectiveMet =>
                UiText.Get("ui.expedition_summary.objective_met"),
            _ => UiText.Get("ui.expedition_summary.came_home"),
        };

    private static HBoxContainer BuildFactsRow(ExpeditionSummarySnapshot summary)
    {
        var facts = new HBoxContainer { MouseFilter = MouseFilterEnum.Pass };
        facts.AddThemeConstantOverride("separation", Tokens.SpacingComfortable);
        if (summary.Resource is ResourceType resource)
        {
            facts.AddChild(StatChip.HudIconValue(
                resource,
                UiText.Format(
                    "ui.expedition_summary.haul",
                    summary.Delivered,
                    summary.Collected)));
        }
        facts.AddChild(StatChip.HudIconValue(
            IconPaths.Expand,
            UiText.Format("ui.expedition_summary.walked", summary.WalkedMetres)));
        facts.AddChild(StatChip.HudIconValue(
            IconPaths.Clock,
            SimulationTimeText.FormatDurationLocalized(summary.ElapsedTicks)));
        if (summary.RationsEaten > 0)
        {
            facts.AddChild(StatChip.HudIconValue(
                ResourceType.Food,
                summary.RationsEaten.ToString(System.Globalization.CultureInfo.CurrentCulture)));
        }
        return facts;
    }

    /// <summary>
    /// The account the issue asks for: what it was projected to take, each thing that
    /// moved it in the order it happened, and what it took. The events are the record
    /// the road wrote — a journey nothing interrupted shows none, which is a fact and
    /// not a gap.
    /// </summary>
    private static System.Collections.Generic.List<Label> BuildRoadLines(
        ExpeditionSummarySnapshot summary)
    {
        var lines = new System.Collections.Generic.List<Label>
        {
            RoadLine(UiText.Format(
                "ui.expedition_summary.estimated",
                SimulationTimeText.FormatDurationLocalized(summary.EstimatedTicks))),
        };
        foreach (ExpeditionTimeEvent moved in summary.Road)
        {
            lines.Add(RoadLine(UiText.Format(
                "ui.expedition_summary.moved_by",
                UiText.Get(moved.Kind switch
                {
                    ExpeditionTimeEventKind.Encounter => "ui.expedition_summary.event.encounter",
                    ExpeditionTimeEventKind.ForcedMarch =>
                        "ui.expedition_summary.event.forced_march",
                    _ => "ui.expedition_summary.event.clear_road",
                }),
                Signed(moved.Ticks))));
        }
        // The rest of the delta, named. Without it the list showed sixteen minutes of
        // encounters against a ninety-two minute delay and left the reader to notice
        // that it did not add up.
        if (summary.SearchTicks != 0)
        {
            lines.Add(RoadLine(UiText.Format(
                "ui.expedition_summary.moved_by",
                UiText.Get("ui.expedition_summary.event.search"),
                Signed(summary.SearchTicks))));
        }
        lines.Add(RoadLine(UiText.Format(
            "ui.expedition_summary.final",
            SimulationTimeText.FormatDurationLocalized(summary.ElapsedTicks),
            Signed(summary.DeltaTicks))));
        return lines;
    }

    /// <summary>
    /// A duration with its sign kept. The shared formatter clamps at zero, which is
    /// right for "time remaining" and wrong here: a road that came in early is a fact
    /// worth reading, and an unsigned delta would read as a delay.
    /// </summary>
    private static string Signed(int ticks)
    {
        string magnitude = SimulationTimeText.FormatDurationLocalized(System.Math.Abs(ticks));
        return ticks < 0 ? $"-{magnitude}" : $"+{magnitude}";
    }

    private static Label RoadLine(string text) => new()
    {
        Text = text,
        ThemeTypeVariation = "HudBody",
        AutowrapMode = TextServer.AutowrapMode.WordSmart,
    };

    private static string MemberText(ExpeditionSummarySnapshot.MemberItem member) =>
        member.IsWounded
            ? UiText.Format(
                "ui.expedition_summary.member_wounded",
                member.DisplayName,
                member.HealthPercent)
            : UiText.Format(
                "ui.expedition_summary.member_unhurt",
                member.DisplayName,
                member.HealthPercent);

    private void ResizeToViewport()
    {
        Vector2 viewport = GetViewportRect().Size;
        var size = new Vector2(
            Mathf.Min(PreferredSize.X, Mathf.Max(320f, viewport.X - ViewportInset)),
            Mathf.Min(PreferredSize.Y, Mathf.Max(240f, viewport.Y - ViewportInset)));
        CustomMinimumSize = size;
        Size = size;
        Position = ((viewport - size) / 2f).Floor();
    }

    private void OnClosePressed()
    {
        PresentedExpeditionId = null;
        _modalHost.Close();
    }
}
