#nullable enable
using System;
using System.Globalization;
using System.Text;
using WorldofGoses.Domain;
using Xunit;
using Xunit.Abstractions;

namespace WorldofGoses.Tests;

/// <summary>
/// The calibration artifact behind #81: depth is built into the road and is not
/// observed, and the balance decision has to be argued against numbers rather than
/// against intuition. Every figure here comes from the same code the game runs —
/// <see cref="ExpeditionExploration.Roll"/> for what a stretch held and
/// <see cref="ExpeditionSupplyRules"/> for what a party can afford — so the report
/// measures the model instead of describing it.
/// </summary>
/// <remarks>
/// It answers three questions the issue leaves open. How deep can a sortie afford
/// to go at all (the frontier). How deep does today's objective actually pull it
/// (the observation). And what each candidate shape would move (the projection).
/// </remarks>
public sealed class ExpeditionDepthCalibrationTests
{
    private const int SeedCount = 20;
    private const int Members = 1;

    /// <summary>What a party sets out carrying: three jornadas of food per member.</summary>
    private static readonly int SortieRations = ExpeditionSupplyRules.RationsToCarry(Members);

    /// <summary>Dispatched at daybreak, so a full jornada lies ahead.</summary>
    private const int DispatchTick = GameClock.WorkdayStartTick;

    private static readonly ExpeditionExplorationConfig Tuning =
        ExpeditionExplorationConfig.Default;

    private readonly ITestOutputHelper _output;

    public ExpeditionDepthCalibrationTests(ITestOutputHelper output) => _output = output;

    /// <summary>How far out a party walked, and what the road held on the way.</summary>
    private readonly record struct Sortie(
        double DepthPx,
        int Stretches,
        int Collected,
        int Encounters,
        int Discoveries,
        int RationsEaten,
        bool TurnedForSupplies);

    [Fact]
    public void WritesTheDepthCalibrationReport()
    {
        var report = new StringBuilder();
        report.AppendLine("Depth calibration (#81)");
        report.AppendLine("=======================");
        report.AppendLine();
        report.AppendLine(Line("Deep axis", $"{Tuning.DeepDistancePx:N0} px"));
        report.AppendLine(Line("Stretch", $"{Tuning.StretchPx:N0} px"));
        report.AppendLine(Line(
            "Stretches to the deep end",
            $"{Tuning.DeepDistancePx / Tuning.StretchPx:N0}"));
        report.AppendLine(Line(
            "Walk to the deep end",
            $"{CityTravel.WalkTicksFor(Tuning.DeepDistancePx):N0} ticks ("
                + $"{CityTravel.WalkTicksFor(Tuning.DeepDistancePx) / (double)GameClock.TicksPerInGameDay:N2} day)"));
        report.AppendLine();

        report.AppendLine("What one ration can afford (the frontier)");
        report.AppendLine("-----------------------------------------");
        report.AppendLine("The deepest position at which the squadron still judges it can walk");
        report.AppendLine("home fed, by rations carried and by the orders it carries.");
        report.AppendLine();
        report.AppendLine("  rations  posture              deepest      of axis");
        foreach (int rations in new[] { 0, 1, 2, 3, 6 })
        {
            foreach (ExpeditionRetreatPosture posture in new[]
            {
                ExpeditionRetreatPosture.ContinueAfterSetback,
                ExpeditionRetreatPosture.RetreatAfterSetback,
            })
            {
                double frontier = DeepestAffordablePx(rations, posture);
                report.AppendLine(
                    $"  {rations,7}  {posture,-20} {frontier,9:N0} px   "
                        + $"{frontier / Tuning.DeepDistancePx,7:P0}");
            }
        }
        report.AppendLine();

        report.AppendLine("Where today's objective stops the party (the observation)");
        report.AppendLine("---------------------------------------------------------");
        report.AppendLine("A gathering sortie ends the moment it has its amount. The amount is");
        report.AppendLine("min(FullReturn, free store room), so the store decides the depth.");
        report.AppendLine();
        report.AppendLine("  wanted  depth      of axis  stretch  finds  fights  sites  ate    turned for");
        foreach (int wanted in new[] { 1, 2, 4, 7, 8, 16, 32 })
        {
            report.AppendLine(Row(wanted, Sweep(wanted, barrenUntilPx: 0)));
        }
        report.AppendLine();

        report.AppendLine("Shape 2 - the source is out there, and now it is the rule");
        report.AppendLine("------------------------------------------------------------------");
        report.AppendLine("Same seven units, but the source is not found before the given depth -");
        report.AppendLine("which is what a discovered source now records (#81). A row that turns");
        report.AppendLine("for supplies is a depth the provisions carried cannot fund.");
        report.AppendLine();
        report.AppendLine("  beyond  depth      of axis  stretch  finds  fights  sites  ate    turned for");
        foreach (double fraction in new[] { 0.0, 0.10, 0.25, 0.50, 0.75, 1.0 })
        {
            report.AppendLine(Row(fraction, Sweep(7, Tuning.DeepDistancePx * fraction)));
        }
        report.AppendLine();

        report.AppendLine("Shape 1 - one roll per sortie against the depth reached");
        report.AppendLine("-------------------------------------------------------");
        report.AppendLine("The same road, rolled once at the far point instead of once per stretch.");
        report.AppendLine("Sites per sortie is the whole point of the roll, so it is the column to");
        report.AppendLine("read.");
        report.AppendLine();
        report.AppendLine("  wanted  depth      of axis  sites now  sites if rolled once");
        foreach (int wanted in new[] { 2, 7, 8 })
        {
            Sortie[] sample = Sweep(wanted, barrenUntilPx: 0);
            double depth = Average(sample, item => item.DepthPx);
            double perStretch = Average(sample, item => item.Discoveries);
            double once = Chance(
                Tuning.DiscoveryChanceAtCity,
                Tuning.DiscoveryChanceWhenDeep,
                depth);
            report.AppendLine(
                $"  {wanted,6}  {depth,9:N0} px  {depth / Tuning.DeepDistancePx,7:P0}  "
                    + $"{perStretch,9:N3}  {once,20:N3}");
        }

        _output.WriteLine(report.ToString());

        // The report is the artifact, but it must not be able to lie about the two
        // facts the issue rests on: the deep end is unreachable by today's objective,
        // and it is not the food that stops the party.
        Sortie[] today = Sweep(7, barrenUntilPx: 0);
        double observedDepth = Average(today, item => item.DepthPx) / Tuning.DeepDistancePx;
        Assert.InRange(observedDepth, 0, 0.2);
        Assert.All(today, sortie => Assert.False(sortie.TurnedForSupplies));
        Assert.True(
            DeepestAffordablePx(SortieRations, ExpeditionRetreatPosture.ContinueAfterSetback)
                > 4 * Average(today, item => item.DepthPx),
            "One ration should fund far more road than the objective ever asks for.");
    }

    /// <summary>
    /// The deepest position a party carrying <paramref name="rations"/> still judges
    /// it can come home from, asked the way the live loop asks it: walk a stretch,
    /// cross whatever daybreak that reached, then decide.
    /// </summary>
    private static double DeepestAffordablePx(int rations, ExpeditionRetreatPosture posture)
    {
        int tick = DispatchTick;
        int remaining = rations;
        double position = 0;
        while (position < Tuning.DeepDistancePx * 8)
        {
            int nextTick = tick + CityTravel.WalkTicksFor(Tuning.StretchPx);
            remaining -= JornadasCrossed(tick, nextTick)
                * ExpeditionSupplyRules.RationsPerJornada(Members);
            tick = nextTick;
            double next = position + Tuning.StretchPx;
            if (remaining < 0
                || !ExpeditionSupplyRules.CanStillReturn(tick, next, remaining, Members, posture))
            {
                return position;
            }
            position = next;
        }
        return position;
    }

    /// <summary>
    /// How many daybreaks fall in <c>(from, to]</c> — the meals a party owes for
    /// having been away across them.
    /// </summary>
    private static int JornadasCrossed(int from, int to)
    {
        int crossed = 0;
        int boundary = GameClock.NextWorkdayStart(from);
        while (boundary <= to)
        {
            crossed++;
            boundary += GameClock.TicksPerInGameDay;
        }
        return crossed;
    }

    /// <summary>
    /// Walks <see cref="SeedCount"/> sorties down the real road: the same roll, the
    /// same stretch width, the same order the live loop uses — walk, eat, judge,
    /// then dice the stretch it just crossed.
    /// </summary>
    private static Sortie[] Sweep(int unitsWanted, double barrenUntilPx)
    {
        var sorties = new Sortie[SeedCount];
        for (int seed = 0; seed < SeedCount; seed++)
        {
            sorties[seed] = Walk((seed * 7919) + 13, unitsWanted, barrenUntilPx);
        }
        return sorties;
    }

    private static Sortie Walk(int seed, int unitsWanted, double barrenUntilPx)
    {
        int tick = DispatchTick;
        int remaining = SortieRations;
        int eaten = 0;
        int index = 0;
        int collected = 0;
        int encounters = 0;
        int discoveries = 0;
        int stretches = 0;
        while (index < 100_000)
        {
            // Walk, then eat what the crossed daybreaks owe, then judge - the order
            // AdvanceExpeditionPhases uses. The stretch a party turns around on is
            // never rolled, because the turn happens before the road is diced.
            int next = index + 1;
            double position = next * Tuning.StretchPx;
            int nextTick = tick + CityTravel.WalkTicksFor(Tuning.StretchPx);
            int owed = JornadasCrossed(tick, nextTick)
                * ExpeditionSupplyRules.RationsPerJornada(Members);
            tick = nextTick;
            int meal = Math.Min(owed, remaining);
            remaining -= meal;
            eaten += meal;
            if (meal < owed
                || !ExpeditionSupplyRules.CanStillReturn(
                    tick,
                    position,
                    remaining,
                    Members,
                    ExpeditionRetreatPosture.ContinueAfterSetback))
            {
                return new Sortie(
                    index * Tuning.StretchPx,
                    stretches,
                    collected,
                    encounters,
                    discoveries,
                    eaten,
                    TurnedForSupplies: true);
            }

            index = next;
            stretches++;
            switch (ExpeditionExploration.Roll(seed, index, position))
            {
                case ExpeditionStretchOutcome.Encounter:
                    encounters++;
                    // What a fight costs the road, measured from the combat model rather
                    // than read off a constant: #91 removed the flat charge, so the
                    // calibration follows the engine wherever the balance config moves it.
                    tick += FightDurationProbe.MedianFightTicks;
                    break;
                case ExpeditionStretchOutcome.Discovery:
                    discoveries++;
                    break;
                case ExpeditionStretchOutcome.Find when position >= barrenUntilPx:
                    collected++;
                    break;
            }
            if (collected >= unitsWanted)
            {
                return new Sortie(
                    position,
                    stretches,
                    collected,
                    encounters,
                    discoveries,
                    eaten,
                    TurnedForSupplies: false);
            }
        }
        throw new InvalidOperationException("A sortie never ended: the model is wrong.");
    }

    private static string Row(object label, Sortie[] sample)
    {
        string labelText = label switch
        {
            double fraction => fraction.ToString("P0", CultureInfo.InvariantCulture),
            _ => label.ToString() ?? string.Empty,
        };
        double depth = Average(sample, item => item.DepthPx);
        int starved = 0;
        foreach (Sortie sortie in sample)
        {
            if (sortie.TurnedForSupplies) starved++;
        }
        return $"  {labelText,6}  {depth,9:N0} px  {depth / Tuning.DeepDistancePx,7:P0}  "
            + $"{Average(sample, item => item.Stretches),7:N1}  "
            + $"{Average(sample, item => item.Collected),5:N1}  "
            + $"{Average(sample, item => item.Encounters),6:N2}  "
            + $"{Average(sample, item => item.Discoveries),5:N2}  "
            + $"{Average(sample, item => item.RationsEaten),5:N2}  "
            + (starved == 0 ? "objective" : $"supplies ({starved}/{sample.Length})");
    }

    private static double Average(Sortie[] sample, Func<Sortie, double> of)
    {
        double total = 0;
        foreach (Sortie sortie in sample)
        {
            total += of(sortie);
        }
        return sample.Length == 0 ? 0 : total / sample.Length;
    }

    private static double Chance(double atCity, double whenDeep, double positionX) =>
        atCity + ((whenDeep - atCity)
            * Math.Clamp(positionX / Tuning.DeepDistancePx, 0, 1));

    private static string Line(string label, string value) => $"{label,-28}: {value}";
}
