#nullable enable
using System;
using Godot;
using WorldofGoses.Domain;

namespace WorldofGoses.Ui;

/// <summary>Reusable at-a-glance expedition card; planning remains in ExpeditionPanel.</summary>
[GlobalClass]
public partial class ExpeditionCompactCard : PanelContainer
{
    public event Action<ExpeditionId>? DetailsRequested;
    public event Action<ExpeditionId>? CancelRequested;

    private readonly ExpeditionRailSnapshot.Item _item;
    public IconButton DetailsButton { get; }
    public IconButton? CancelButton { get; }

    public ExpeditionCompactCard(ExpeditionRailSnapshot.Item item, int currentTick)
    {
        _item = item;
        string localizedDisplayName = UiText.Get(item.DisplayName);
        ThemeTypeVariation = "HudCard";
        MouseFilter = MouseFilterEnum.Stop;

        var content = new VBoxContainer { MouseFilter = MouseFilterEnum.Pass };
        content.AddThemeConstantOverride("separation", Tokens.SpacingTight);
        AddChild(content);

        // Identity row: leading glyph (resource or backpack fallback) +
        // destination name as the action surface. The card stays click-
        // through to the planning panel; the action button is the only
        // interactive cell, so the rest of the card is informational.
        var identity = new HBoxContainer { MouseFilter = MouseFilterEnum.Pass };
        identity.AddThemeConstantOverride("separation", Tokens.SpacingTight);
        content.AddChild(identity);

        var iconCell = new MarginContainer
        {
            CustomMinimumSize = new Vector2(Tokens.IconInline, Tokens.HudRowHeight),
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        iconCell.AddThemeConstantOverride("margin_top", 1);
        identity.AddChild(iconCell);
        iconCell.AddChild(ExpeditionIcon.Leading(item));

        DetailsButton = new IconButton
        {
            ButtonText = localizedDisplayName,
            ShowLabel = true,
            ThemeTypeVariation = "HudButton",
            TooltipText = UiText.Format(
                "ui.expedition_rail.members_tooltip",
                item.MemberCount,
                item.MemberNames.Count == 0
                    ? UiText.Get("ui.expedition_rail.members_unknown")
                    : string.Join(", ", item.MemberNames)),
            FocusMode = FocusModeEnum.All,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ClipText = true,
        };
        DetailsButton.Pressed += OnDetailsPressed;
        identity.AddChild(DetailsButton);

        HBoxContainer facts = BuildFactsRow(item, currentTick);
        content.AddChild(facts);

        content.AddChild(new HudStateBadge(
            HudStateBadge.IconFor(item.Phase),
            PhaseText(item.Phase)));
        // "Walking home" is not the whole fact. Coming back with what you were sent for
        // and coming back because the food would not have lasted another jornada are
        // different outcomes, and the phase reads identically for both. The planning
        // panel said so already; the rail card, which is where a player watches a
        // journey, did not — and `TurnedOnSupplies` sat on the snapshot with nobody
        // reading it.
        if (item.TurnedOnSupplies)
        {
            content.AddChild(new Label
            {
                Text = UiText.Get("ui.expedition.active_turned_on_supplies"),
                ThemeTypeVariation = "HudCaption",
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
            });
        }
        content.AddChild(new HudProgressBar(item.Progress(currentTick), showPercent: true));

        if (item.CanCancel)
        {
            CancelButton = new IconButton
            {
                IconPath = IconPaths.Close,
                ButtonText = UiText.Get("ui.expedition_rail.cancel"),
                ShowLabel = true,
                ThemeTypeVariation = "HudButtonDanger",
                TooltipText = UiText.Get("ui.expedition_rail.cancel_tooltip"),
                FocusMode = FocusModeEnum.All,
                SizeFlagsHorizontal = SizeFlags.ShrinkEnd,
            };
            CancelButton.Pressed += OnCancelPressed;
            content.AddChild(CancelButton);
        }
    }

    public override void _ExitTree()
    {
        DetailsButton.Pressed -= OnDetailsPressed;
        if (CancelButton is not null) CancelButton.Pressed -= OnCancelPressed;
    }

    private void OnDetailsPressed() => DetailsRequested?.Invoke(_item.Id);
    private void OnCancelPressed() => CancelRequested?.Invoke(_item.Id);

    public static string PhaseText(ExpeditionPhase phase) => UiText.Get(phase switch
    {
        ExpeditionPhase.Outbound => "ui.expedition_rail.phase.outbound",
        ExpeditionPhase.Encounter => "ui.expedition_rail.phase.encounter",
        ExpeditionPhase.Objective => "ui.expedition_rail.phase.objective",
        ExpeditionPhase.Returning => "ui.expedition_rail.phase.returning",
        ExpeditionPhase.Retreating => "ui.expedition_rail.phase.retreating",
        _ => "ui.expedition_rail.phase.resolved",
    });
    /// <summary>
    /// The row of facts about an expedition in flight, in the order the player can use
    /// them: what they chose, where the party is, what it is living on, and last — marked
    /// as an estimate — when it is due.
    /// </summary>
    /// <remarks>
    /// Shared with the planning panel on purpose. The panel used to render its own prose
    /// version of the same expedition, which meant two places could disagree about one
    /// party; built from one call and one snapshot item, they cannot.
    /// </remarks>
    public static HBoxContainer BuildFactsRow(ExpeditionRailSnapshot.Item item, int currentTick)
    {
        var facts = new HBoxContainer { MouseFilter = MouseFilterEnum.Pass };
        facts.AddThemeConstantOverride("separation", Tokens.SpacingComfortable);
        // What the player decided comes first. A gathering party is out for an
        // amount, so "3 of 8" is the fact that matters; a route walking to a place
        // has only its depth to report. The estimated hour is last and marked as an
        // estimate, because it is the one number here that promises nothing.
        if (item.IsGathering && item.ObjectiveResource is ResourceType objectiveResource)
        {
            facts.AddChild(StatChip.HudIconValue(
                objectiveResource,
                UiText.Format(
                    "ui.expedition_rail.objective_progress",
                    item.CollectedAmount,
                    item.ObjectiveAmount)));
        }

        // `Expand` stands in for distance-from-home until the icon set has something
        // that actually means "out there". Adding an asset for one chip is not worth a
        // new file in art/, and a wrong-but-honest glyph beats a fake compass.
        StatChip depth = StatChip.HudIconValue(
            IconPaths.Expand,
            UiText.Format("ui.expedition_rail.depth", item.DepthMetres));
        depth.TooltipText = UiText.Get("ui.expedition_rail.depth_tooltip");
        facts.AddChild(depth);

        if (item.ProvisionResource is ResourceType provisionResource)
            facts.AddChild(StatChip.HudIconValue(provisionResource, item.RationsRemaining.ToString()));

        // The tilde is the whole point: this is an estimate that moves with the
        // road, not the hour the party is due. Nothing waits for it — an
        // expedition arrives when it runs out of distance — so a bare duration
        // here would read as a schedule the domain never promised.
        StatChip estimatedReturn = StatChip.HudIconValue(
            IconPaths.Clock,
            UiText.Format(
                "ui.expedition_rail.estimated_remaining",
                SimulationTimeText.FormatDurationLocalized(
                    item.EstimatedRemainingTicks(currentTick))));
        estimatedReturn.TooltipText = UiText.Get("ui.expedition_rail.estimated_remaining_tooltip");
        facts.AddChild(estimatedReturn);
        return facts;
    }

}
