#nullable enable
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace WorldofGoses.Domain;

/// <summary>
/// Renders an <see cref="EarlyGameMetrics"/> as plain text so a play session
/// yields EG-A0 validation data instead of only a signature.
///
/// <para>Deliberately not localized and not a UI surface. This is a diagnostic
/// artifact read by whoever is calibrating the early game, in the same spirit
/// as the visual-regression captures: it exists to be read once against
/// the opening calibration pass and thrown away.
/// Putting it in the player-facing UI would mean translating and maintaining a
/// screen full of numbers that mean nothing to a player.</para>
/// </summary>
public static class EarlyGameMetricsReport
{
    /// <summary>
    /// The latest tick a first dawn can still be ahead of the run. The authored first
    /// night holds the calendar, so a city can be well past 08:00 of day one with no
    /// sample taken and nothing wrong with it — which is why the threshold is a whole
    /// day past daybreak rather than daybreak itself. Reading the earlier boundary
    /// told a perfectly good fresh run that it had been migrated.
    /// </summary>
    private const int FirstSampleNotBeforeTick =
        GameClock.TicksPerInGameDay + GameClock.WorkdayStartTick;

    /// <summary>
    /// Formats the measurement. Every derived figure states the raw numbers it
    /// came from, so a surprising ratio can be checked rather than trusted.
    /// </summary>
    /// <param name="currentTick">The world's tick, used only to tell a run
    /// that has not reached its first dawn apart from one that was never
    /// instrumented. Pass -1 when no world is available.</param>
    public static string Format(EarlyGameMetrics metrics, int currentTick = -1)
    {
        var text = new StringBuilder();
        text.AppendLine("EG-0 opening measurement");
        text.AppendLine("========================");

        if (metrics.DawnSamples == 0)
        {
            // Two very different situations produce zero samples, and reading
            // one as the other wastes a measurement run. A young city simply
            // has not reached its first sampled dawn; a migrated city never
            // will, because its opening happened before the instrumentation
            // existed.
            text.AppendLine("No dawn has been sampled yet, which means either:");
            text.AppendLine();
            if (currentTick >= 0 && currentTick < FirstSampleNotBeforeTick)
            {
                text.AppendLine(
                    $"  This run has not reached a sampled dawn yet. Tick is"
                    + $" {currentTick}. The sample lands on the first daybreak the"
                    + " authored first night is no longer holding, so it can be as"
                    + $" late as tick {FirstSampleNotBeforeTick}. Keep playing.");
            }
            else
            {
                text.AppendLine(
                    $"  This run is past the latest dawn a first night can hold"
                    + $" (tick {currentTick}, latest hold at"
                    + $" {FirstSampleNotBeforeTick}) yet nothing was sampled, so"
                    + " this city was migrated from a save written before the"
                    + " instrumentation existed. It will stay empty. Measure a run"
                    + " started from a clean slot instead.");
            }
            // The loop counters are not dawn-bound, so a run with sorties in it has
            // real data even when no dawn landed. Swallowing it here would have made
            // the instrument useless for exactly the measurement it was built for.
            if (metrics.SortiesMeasured > 0)
            {
                text.AppendLine();
                AppendExpeditionLoop(text, metrics);
            }
            return text.ToString();
        }

        text.AppendLine(Line("In-game days observed", metrics.DawnSamples));
        text.AppendLine(Line(
            "Time to first shelter",
            metrics.FirstShelterCompletedAtTick is int shelterTick
                ? $"{shelterTick} ticks ({Days(shelterTick)} in-game days)"
                : "not built yet"));

        text.AppendLine();
        text.AppendLine("Food horizon (days of ration the stock covers)");
        text.AppendLine(Line(
            "  Tightest moment",
            Tenths(metrics.MinFoodHorizonTenths)));
        text.AppendLine(Line(
            "  At the first shelter",
            Tenths(metrics.FoodHorizonTenthsAtFirstShelter)));

        text.AppendLine();
        text.AppendLine("Idle time (sampled at dawn, in citizen-days)");
        text.AppendLine(Line("  Idle", metrics.IdleCitizenDays));
        text.AppendLine(Line("  Observed", metrics.ObservedCitizenDays));
        text.AppendLine(Line("  Share idle", Share(
            metrics.IdleCitizenDays,
            metrics.ObservedCitizenDays)));

        text.AppendLine();
        text.AppendLine("Expeditions");
        text.AppendLine(Line("  Dispatched", metrics.ExpeditionsDispatched));
        text.AppendLine(Line(
            "  First dispatched at",
            metrics.FirstExpeditionDispatchedAtTick is int expeditionTick
                ? $"{expeditionTick} ticks ({Days(expeditionTick)} in-game days)"
                : "never"));
        text.AppendLine(Line(
            "  Absence (opportunity cost)",
            $"{metrics.ExpeditionAbsenceTicks} citizen-ticks"));

        text.AppendLine();
        AppendExpeditionLoop(text, metrics);
        text.AppendLine();
        AppendFlow(text, "Resources gathered", metrics.Gathered);
        text.AppendLine();
        AppendFlow(text, "Resources spent", metrics.Consumed);
        return text.ToString();
    }

    /// <summary>
    /// The expedition-loop block. Extracted because it is the one part of the
    /// measurement that does not depend on a dawn sample, so it has to be reachable
    /// from the branch that reports no dawn at all.
    /// </summary>
    private static void AppendExpeditionLoop(StringBuilder text, EarlyGameMetrics metrics)
    {
        text.AppendLine("The expedition loop (finished sorties only)");
        text.AppendLine(Line("  Sorties measured", metrics.SortiesMeasured));
        if (metrics.SortiesMeasured < metrics.ExpeditionsDispatched)
        {
            // Not a discrepancy to chase. Say so here rather than letting a reader
            // discover two numbers that disagree and distrust both.
            text.AppendLine(
                $"    ({metrics.ExpeditionsDispatched - metrics.SortiesMeasured}"
                + " dispatched sorties are unmeasured: still out, or finished"
                + " before this instrument existed.)");
        }
        text.AppendLine(Line(
            "  Turned on objective",
            $"{metrics.SortiesTurnedOnObjective}"
            + $" ({Share(metrics.SortiesTurnedOnObjective, metrics.SortiesMeasured)})"));
        text.AppendLine(Line(
            "  Turned on supplies",
            $"{metrics.SortiesTurnedOnSupplies}"
            + $" ({Share(metrics.SortiesTurnedOnSupplies, metrics.SortiesMeasured)})"));
        text.AppendLine(Line(
            "  Mean depth reached",
            metrics.SortiesMeasured <= 0
                ? "n/a"
                : $"{metrics.DepthReachedPxTotal / metrics.SortiesMeasured} px"
                    + $" (of {metrics.DepthReachedPxTotal} over"
                    + $" {metrics.SortiesMeasured})"));
        text.AppendLine(Line(
            "  Mean rations per sortie",
            metrics.SortiesMeasured <= 0
                ? "n/a"
                : Rations(metrics.ExpeditionAbsenceTicks, metrics.SortiesMeasured)
                    + $" (of {metrics.ExpeditionAbsenceTicks} citizen-ticks over"
                    + $" {metrics.SortiesMeasured})"));
        text.AppendLine(Line("  Picked up", metrics.CollectedTotal));
        text.AppendLine(Line(
            "  Delivered",
            $"{metrics.DeliveredTotal}"
            + $" ({Share(metrics.DeliveredTotal, metrics.CollectedTotal)} of what"
            + " was picked up)"));
        text.AppendLine(Line("  Sources opened", metrics.OpportunitiesDiscovered));
        text.AppendLine(Line("  Sources spent", metrics.OpportunitiesExhausted));
        // Printed even at zero, and especially when it is not: a road that offers more
        // sources than the city may hold is the bound biting, and a bound that bites in
        // silence is indistinguishable from a discovery rate that never rose.
        text.AppendLine(Line(
            "  Offered, no room",
            $"{metrics.OpportunitiesMissedForRoom}"
                + $" (cap {ExpeditionExplorationConfig.Default.MaximumAvailableOpportunities})"));
        text.AppendLine(Line(
            "  Net sources",
            (metrics.OpportunitiesDiscovered - metrics.OpportunitiesExhausted)
                .ToString(CultureInfo.InvariantCulture)));
    }

    private static void AppendFlow(
        StringBuilder text,
        string title,
        IReadOnlyDictionary<ResourceType, int> flow)
    {
        text.AppendLine(title);
        if (flow.Count == 0)
        {
            text.AppendLine("  (none)");
            return;
        }
        foreach (KeyValuePair<ResourceType, int> entry in flow)
        {
            text.AppendLine(Line($"  {entry.Key}", entry.Value));
        }
    }

    private static string Line(string label, int value) =>
        Line(label, value.ToString(CultureInfo.InvariantCulture));

    private static string Line(string label, string value) =>
        $"{label.PadRight(30)} {value}";

    private static string Days(int ticks) =>
        ((double)ticks / GameClock.TicksPerInGameDay)
            .ToString("0.0", CultureInfo.InvariantCulture);

    private static string Tenths(int? tenths) =>
        tenths is int value
            ? (value / 10.0).ToString("0.0", CultureInfo.InvariantCulture)
            : "not sampled";

    /// <summary>
    /// Citizen-ticks away turned back into rations, because the ration is the unit a
    /// reader can act on. One ration is one person for one in-game day
    /// (<see cref="Upkeep.FoodPerResidentPerDay"/>), which is why dividing
    /// citizen-ticks by a day of ticks gives rations directly.
    /// </summary>
    private static string Rations(int citizenTicks, int sorties) =>
        sorties <= 0
            ? "n/a"
            : (citizenTicks / (double)GameClock.TicksPerInGameDay / sorties)
                .ToString("0.###", CultureInfo.InvariantCulture) + " rations";

    private static string Share(int part, int whole) =>
        whole <= 0
            ? "n/a"
            : (100.0 * part / whole).ToString("0.0", CultureInfo.InvariantCulture) + "%";
}
