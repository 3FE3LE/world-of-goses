#nullable enable
using System.Collections.Generic;
using System.Text;
using Godot;
using WorldofGoses.Ui;
using WorldofGoses.Domain;
using WorldofGoses.Domain.Combat;
using WorldofGoses.Presentation;

namespace WorldofGoses;

/// <summary>
/// Developer-facing view of the city's own expeditions. It reads the world and
/// prints the domain's telemetry; it dispatches nothing, resolves nothing and
/// computes no combat value.
///
/// <para>
/// It used to run a second expedition model of its own — two encounters, a route
/// choice and a result the real game never saw — which meant the numbers a reviewer
/// read here were produced by an orchestration no player could reach. A balance
/// panel observes (issue #61). Dispatch belongs to <c>ExpeditionPanel</c>.
/// </para>
///
/// <para>
/// Placeholder presentation on purpose: legibility of states, health, techniques
/// and the physical/elemental split matters here, final art does not. The panel is
/// built in code so the slice needs no new .tscn.
/// </para>
/// </summary>
[GlobalClass]
public partial class CombatDebugPanel : Control
{
    private RichTextLabel _output = null!;
    private Button _refresh = null!;
    private Button _close = null!;
    private CityWorldController? _controller;

    [Export] public NodePath ControllerPath { get; set; } = "../../../CityWorldController";

    public override void _Ready()
    {
        _controller = GetNodeOrNull<CityWorldController>(ControllerPath);
        Visible = false;
        SetAnchorsPreset(LayoutPreset.FullRect);
        // The panel may be hosted under a non-Control parent in debug flows, where
        // anchors alone would collapse it to its content size.
        CustomMinimumSize = new Vector2(900, 620);
        MouseFilter = MouseFilterEnum.Stop;

        var surface = new PanelContainer();
        surface.SetAnchorsPreset(LayoutPreset.FullRect);
        surface.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.04f, 0.05f, 0.09f, 0.98f),
            BorderColor = new Color(0.88f, 0.7f, 0.25f),
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
        });
        AddChild(surface);
        var margin = new MarginContainer();
        foreach (string side in new[] { "left", "top", "right", "bottom" })
        {
            margin.AddThemeConstantOverride($"margin_{side}", 16);
        }
        surface.AddChild(margin);

        var layout = new VBoxContainer();
        layout.AddThemeConstantOverride("separation", Tokens.SpacingBase);
        margin.AddChild(layout);

        var title = new Label
        {
            Text = "Expedition telemetry — debug",
            ThemeTypeVariation = "ScreenTitle",
        };
        layout.AddChild(title);

        var controls = new HBoxContainer();
        controls.AddThemeConstantOverride("separation", Tokens.SpacingBase);
        layout.AddChild(controls);

        _refresh = new Button { Text = "Refresh", ThemeTypeVariation = "ButtonPrimary" };
        _refresh.Pressed += Refresh;
        controls.AddChild(_refresh);

        _close = new Button { Text = "Close", ThemeTypeVariation = "ButtonText" };
        _close.Pressed += () => Visible = false;
        controls.AddChild(_close);

        _output = new RichTextLabel
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ScrollActive = true,
            SelectionEnabled = true,
        };
        layout.AddChild(_output);
    }

    /// <summary>Opens the panel on the world's current state.</summary>
    public void Open()
    {
        Visible = true;
        Refresh();
    }

    /// <summary>Drives the same path the Refresh button does, for a capture.</summary>
    /// <summary>A12: <c>internal</c> and gated on the harness.</summary>
    internal void RunForVisualRegression()
    {
        if (!WorldofGoses.Testing.VisualRegressionHarness.IsActive) return;
        Refresh();
    }

    private void Refresh()
    {
        if (_controller is null)
        {
            _output.Text = "No CityWorldController resolved.";
            return;
        }
        _output.Text = Describe(_controller.GetFixtureWorld());
    }

    /// <summary>
    /// The whole expedition picture in one text: what is out there now, and what the
    /// last few sorties turned out to be.
    /// </summary>
    internal static string Describe(CityWorld world)
    {
        var text = new StringBuilder();
        var active = new List<Expedition>();
        foreach (Expedition expedition in world.Expeditions.Values)
        {
            if (expedition.Status == ExpeditionStatus.Active) active.Add(expedition);
        }

        text.Append("ACTIVE EXPEDITIONS  ").Append(active.Count).Append('\n');
        if (active.Count == 0)
        {
            text.Append("  none. Dispatch one from the expedition panel and come back.\n");
        }
        foreach (Expedition expedition in active)
        {
            text.Append("  ").Append(expedition.DisplayName)
                .Append("  id=").Append(expedition.Id.Value)
                .Append("  phase=").Append(expedition.Phase)
                .Append('\n');
            text.Append("    positionX         ")
                .Append(expedition.PositionX.ToString("0.#")).Append('\n');
            text.Append("    objective         ").Append(expedition.Objective.Kind)
                .Append("  ").Append(expedition.CollectedAmount)
                .Append(" of ").Append(expedition.Objective.Amount).Append('\n');
            text.Append("    rationsRemaining  ")
                .Append(expedition.RationsRemaining)
                .Append(" of ").Append(expedition.RationsCarried).Append('\n');
            text.Append("    turnedBack        ")
                .Append(expedition.HasTurnedAround
                    ? expedition.TurnaroundReason.ToString()
                    : "not yet")
                .Append('\n');
            if (world.GetCombatSessionSnapshot(expedition.Id) is CombatSessionSnapshot snapshot)
            {
                text.Append("    encounter         step ").Append(snapshot.Step)
                    .Append("  ").Append(snapshot.Outcome).Append('\n');
            }
        }

        text.Append('\n').Append("RECENT RESULTS  ")
            .Append(world.RecentExpeditionResults.Count).Append('\n');
        foreach (ExpeditionResult result in world.RecentExpeditionResults)
        {
            text.Append(CombatTelemetryText.Describe(result));
            if (result.CombatLog.Count == 0) continue;
            text.Append("  === encounter log ===\n");
            text.Append(CombatTelemetryText.DescribeEncounter(result.CombatLog));
        }
        return text.ToString();
    }
}
