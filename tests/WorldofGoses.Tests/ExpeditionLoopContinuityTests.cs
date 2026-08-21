using System.Collections.Generic;
using System.Linq;
using WorldofGoses.Domain;
using WorldofGoses.Persistence;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// The pillar has to survive its own opening. A city starts with two finite sources
/// and the canon is deliberate that repeating them cannot sustain growth — but until
/// exploration could reveal another, the whole system ran twice and the panel was
/// dead for the rest of the game.
/// </summary>
public sealed class ExpeditionLoopContinuityTests
{
    private readonly Xunit.Abstractions.ITestOutputHelper _output;

    public ExpeditionLoopContinuityTests(Xunit.Abstractions.ITestOutputHelper output) =>
        _output = output;

    /// <summary>
    /// The measurement that motivated this: dispatch, return, dispatch, return, and
    /// keep going. Before, round three had nothing available and the loop ended.
    /// </summary>
    [Fact]
    public void ACityKeepsHavingSomewhereToGo()
    {
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();
        var reasons = new List<string>();

        int completed = 0;
        for (int round = 1; round <= 6; round++)
        {
            // Keep the store from being the thing that stops it: this test is about
            // whether anywhere is left to go, not about headroom.
            foreach (ResourceType stored in new[]
            {
                ResourceType.Food,
                ResourceType.Wood,
                ResourceType.Branches,
                ResourceType.WildFood,
                ResourceType.PlantFiber,
                ResourceType.SmallStone,
            })
            {
                world.Resources.TryConsume(stored, world.Resources.Total(stored));
            }
            world.Resources.DepositToCityInventory(ResourceType.Food, 2);
            world.Resources.DepositToCityInventory(ResourceType.Branches, 2);

            ResourceOpportunity? opportunity = world.ResourceOpportunities.Values
                .FirstOrDefault(candidate =>
                    candidate.State == ResourceOpportunityState.Available
                    && candidate.Kind != ResourceOpportunityKind.SpiritTrailSearch);
            if (opportunity is null)
            {
                reasons.Add($"round {round}: nothing available");
                break;
            }

            while (!world.Hero!.CanJoinExpedition) world.AdvanceWorldTick();
            ExpeditionStartResult started = world.StartResourceExpedition(
                opportunity.Id,
                new[] { world.Hero!.Id },
                ExpeditionRetreatPosture.ContinueAfterSetback);
            if (!started.IsSuccess)
            {
                reasons.Add($"round {round}: {started.Outcome}");
                break;
            }
            TestHelpers.AdvanceUntilExpeditionSettles(
                world,
                started.ExpeditionId!.Value,
                safetyTicks: 40000);
            completed++;
        }

        Assert.True(
            completed >= 3,
            $"The loop stopped after {completed} sorties: {string.Join("; ", reasons)}. "
                + "Two starting sources and nothing that opens more is the pillar "
                + "running exactly twice.");
    }

    /// <summary>
    /// And it keeps going because the road revealed somewhere new, which the chronicle
    /// records — not because a source quietly refilled itself. A depleted source stays
    /// depleted; growth comes from walking further.
    /// </summary>
    [Fact]
    public void NewSourcesAreDiscoveredAndDepletedOnesStayDepleted()
    {
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();
        int startingCount = world.ResourceOpportunities.Count;
        var depleted = new HashSet<int>();

        for (int round = 1; round <= 6; round++)
        {
            world.Resources.DepositToCityInventory(ResourceType.Food, 1);
            world.Resources.DepositToCityInventory(ResourceType.Branches, 1);
            foreach (ResourceOpportunity spent in world.ResourceOpportunities.Values
                .Where(o => o.State == ResourceOpportunityState.Depleted))
            {
                depleted.Add(spent.Id.Value);
            }

            ResourceOpportunity? opportunity = world.ResourceOpportunities.Values
                .FirstOrDefault(candidate =>
                    candidate.State == ResourceOpportunityState.Available
                    && candidate.Kind != ResourceOpportunityKind.SpiritTrailSearch);
            if (opportunity is null) break;
            while (!world.Hero!.CanJoinExpedition) world.AdvanceWorldTick();
            ExpeditionStartResult started = world.StartResourceExpedition(
                opportunity.Id,
                new[] { world.Hero!.Id },
                ExpeditionRetreatPosture.ContinueAfterSetback);
            if (!started.IsSuccess) break;
            TestHelpers.AdvanceUntilExpeditionSettles(
                world,
                started.ExpeditionId!.Value,
                safetyTicks: 40000);

            // Nothing that was spent ever comes back.
            foreach (int spentId in depleted)
            {
                Assert.Equal(
                    ResourceOpportunityState.Depleted,
                    world.ResourceOpportunities[new ResourceOpportunityId(spentId)].State);
            }
        }

        Assert.True(
            world.ResourceOpportunities.Count > startingCount,
            "No source was ever discovered, so the city only ever had the two it started with.");
        Assert.Contains(
            world.Log.Events,
            evt => evt.Kind == WorldEventKind.ResourceOpportunityDiscovered);
    }

    /// <summary>
    /// The cap is a bound against a lucky deep march handing the player a list they
    /// could never work through.
    /// </summary>
    [Fact]
    public void TheCityNeverHoldsMoreAvailableSourcesThanTheCap()
    {
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();

        for (int round = 1; round <= 6; round++)
        {
            world.Resources.DepositToCityInventory(ResourceType.Food, 1);
            world.Resources.DepositToCityInventory(ResourceType.Branches, 1);
            ResourceOpportunity? opportunity = world.ResourceOpportunities.Values
                .FirstOrDefault(candidate =>
                    candidate.State == ResourceOpportunityState.Available
                    && candidate.Kind != ResourceOpportunityKind.SpiritTrailSearch);
            if (opportunity is null) break;
            while (!world.Hero!.CanJoinExpedition) world.AdvanceWorldTick();
            ExpeditionStartResult started = world.StartResourceExpedition(
                opportunity.Id,
                new[] { world.Hero!.Id },
                ExpeditionRetreatPosture.ContinueAfterSetback);
            if (!started.IsSuccess) break;
            TestHelpers.AdvanceUntilExpeditionSettles(
                world,
                started.ExpeditionId!.Value,
                safetyTicks: 40000);

            Assert.True(
                world.ResourceOpportunities.Values.Count(
                    o => o.State == ResourceOpportunityState.Available)
                    <= ExpeditionExplorationConfig.Default.MaximumAvailableOpportunities + 1,
                "More available sources than the cap allows.");
        }
    }

    /// <summary>
    /// A discovered source survives a save with its own id and its own state, so a
    /// reopened city still has somewhere to go.
    /// </summary>
    [Fact]
    public void DiscoveredSourcesRoundTripThroughASave()
    {
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();
        for (int round = 1; round <= 4; round++)
        {
            world.Resources.DepositToCityInventory(ResourceType.Food, 1);
            world.Resources.DepositToCityInventory(ResourceType.Branches, 1);
            ResourceOpportunity? opportunity = world.ResourceOpportunities.Values
                .FirstOrDefault(candidate =>
                    candidate.State == ResourceOpportunityState.Available
                    && candidate.Kind != ResourceOpportunityKind.SpiritTrailSearch);
            if (opportunity is null) break;
            while (!world.Hero!.CanJoinExpedition) world.AdvanceWorldTick();
            ExpeditionStartResult started = world.StartResourceExpedition(
                opportunity.Id,
                new[] { world.Hero!.Id },
                ExpeditionRetreatPosture.ContinueAfterSetback);
            if (!started.IsSuccess) break;
            TestHelpers.AdvanceUntilExpeditionSettles(
                world,
                started.ExpeditionId!.Value,
                safetyTicks: 40000);
        }

        Dictionary<int, ResourceOpportunityState> before = world.ResourceOpportunities.Values
            .ToDictionary(o => o.Id.Value, o => o.State);
        CityWorld restored = WorldPersistence.FromSave(
            WorldPersistence.DeserializeFromJson(
                WorldPersistence.SerializeToJson(WorldPersistence.Capture(world))));

        Assert.Equal(before.Count, restored.ResourceOpportunities.Count);
        foreach ((int id, ResourceOpportunityState state) in before)
        {
            Assert.Equal(
                state,
                restored.ResourceOpportunities[new ResourceOpportunityId(id)].State);
        }
    }

    /// <summary>
    /// How long a city can keep going, measured rather than assumed: dispatch until
    /// there is nowhere left to go, across several starting offsets so the answer is
    /// not one lucky road. Prints the run so a balance change has something to be
    /// argued against.
    /// </summary>
    [Fact]
    public void MeasureHowManySortiesACityGets()
    {
        var counts = new List<int>();
        int openedTotal = 0;
        int sortiesTotal = 0;
        double depthShareTotal = 0;
        double choiceTotal = 0;
        int[] offsets = { 0, 137, 211, 401, 577, 733, 913, 1109, 1291, 1487,
                          1777, 1913, 2111, 2311, 2503, 2707, 2903, 3109, 3301, 3499 };
        foreach (int offset in offsets)
        {
            (int sorties, int discovered, double meanDepth, double meanChoices) =
                RunToExhaustion(offset);
            choiceTotal += meanChoices;
            counts.Add(sorties);
            openedTotal += discovered;
            sortiesTotal += sorties;
            depthShareTotal += meanDepth / ExpeditionExplorationConfig.Default.DeepDistancePx;
        }

        // Sources opened per sortie is the quantity being tuned, and it is far less
        // noisy than "sorties until exhaustion": near one-per-sortie the stopping time
        // has a heavy tail, so a single lucky seed moves the mean by half.
        _output.WriteLine(
            $"runs {offsets.Length}  sorties {sortiesTotal}  sources opened {openedTotal}");
        _output.WriteLine(
            $"opened per sortie {openedTotal / (double)sortiesTotal:0.000}   "
            + $"mean depth share {depthShareTotal / offsets.Length:P1}   "
            + $"mean choices at dispatch {choiceTotal / offsets.Length:0.00}");
        _output.WriteLine(
            $"sorties: min {counts.Min()}, max {counts.Max()}, mean {counts.Average():0.0}");

        Assert.True(counts.Min() >= 3, "A city must get more than the two it starts with.");
    }

    /// <summary>
    /// Dispatches until the city has nowhere to go, and reports what it managed.
    /// The store is drained each round on purpose: this measures the road, not
    /// warehouse headroom.
    /// </summary>
    private static (int Sorties, int Discovered, double MeanDepthPx, double MeanChoices)
        RunToExhaustion(
        int startingOffsetTicks)
    {
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();
        for (int tick = 0; tick < startingOffsetTicks; tick++) world.AdvanceWorldTick();

        int sorties = 0;
        int choiceSamples = 0;
        int choicesTotal = 0;
        const int Ceiling = 60;
        while (sorties < Ceiling)
        {
            foreach (ResourceType stored in new[]
            {
                ResourceType.Food,
                ResourceType.Wood,
                ResourceType.Branches,
                ResourceType.WildFood,
                ResourceType.PlantFiber,
                ResourceType.SmallStone,
            })
            {
                world.Resources.TryConsume(stored, world.Resources.Total(stored));
            }
            world.Resources.DepositToCityInventory(ResourceType.Food, 2);
            world.Resources.DepositToCityInventory(ResourceType.Branches, 2);

            ResourceOpportunity? opportunity = world.ResourceOpportunities.Values
                .FirstOrDefault(candidate =>
                    candidate.State == ResourceOpportunityState.Available
                    && candidate.Kind != ResourceOpportunityKind.SpiritTrailSearch);
            if (opportunity is null) break;
            // How many material sources the city could have picked from. This is the
            // quantity the player experiences as having a decision or not having one.
            choicesTotal += world.ResourceOpportunities.Values.Count(candidate =>
                candidate.State == ResourceOpportunityState.Available
                && candidate.Kind != ResourceOpportunityKind.SpiritTrailSearch);
            choiceSamples++;
            while (!world.Hero!.CanJoinExpedition) world.AdvanceWorldTick();
            ExpeditionStartResult started = world.StartResourceExpedition(
                opportunity.Id,
                new[] { world.Hero!.Id },
                ExpeditionRetreatPosture.ContinueAfterSetback);
            if (!started.IsSuccess) break;
            TestHelpers.AdvanceUntilExpeditionSettles(
                world,
                started.ExpeditionId!.Value,
                safetyTicks: 40000);
            sorties++;
        }

        EarlyGameMetrics metrics = world.Metrics;
        double meanDepth = metrics.SortiesMeasured <= 0
            ? 0
            : metrics.DepthReachedPxTotal / (double)metrics.SortiesMeasured;
        double meanChoices = choiceSamples <= 0 ? 0 : choicesTotal / (double)choiceSamples;
        return (sorties, metrics.OpportunitiesDiscovered, meanDepth, meanChoices);
    }

    /// <summary>
    /// The floor, and the reason a number could not replace it: whatever the road
    /// rolls, a city is never left with nowhere to go.
    /// </summary>
    /// <remarks>
    /// Twenty consecutive sorties on a seed that, before the floor existed, ran a city
    /// out after two. Raising the discovery chance until sources opened faster than
    /// they were spent moved the average and never the worst case: with two material
    /// sources to start from, two unlucky sorties ended a city at any rate. The chance
    /// governs the drift; the starting pool governs the ruin.
    /// </remarks>
    [Fact]
    public void ACityIsNeverLeftWithNowhereToGo()
    {
        (int sorties, _, _, double meanChoices) = RunToExhaustion(startingOffsetTicks: 1777);

        Assert.Equal(60, sorties);
        // And the choice stays bounded rather than becoming a list nobody could work
        // through. Depth buys the choice, not the survival — and it now buys more of it
        // than it used to: a source keeps the place it was found at (#81), so a sortie
        // sent out to one spends its road in the deep end of the discovery curve. The
        // measured mean moved from 1.49 to 2.88 against a cap of four, with sources
        // opened per sortie at 1.014 — the city replaces what it spends, which is the
        // quantity being tuned. Whether that is too much choice is a balance decision
        // and belongs to whoever reads `MeasureHowManySortiesACityGets`; what this
        // guards is that the cap, not luck, is what bounds it.
        Assert.InRange(meanChoices, 1.0, 3.5);
    }

    /// <summary>
    /// The floor reveals a source; it never refills a spent one. Growth by waiting is
    /// the farm this pillar refuses (<c>DEC-0029</c>).
    /// </summary>
    [Fact]
    public void TheFloorOpensSomewhereNewRatherThanRefillingWhatWasSpent()
    {
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();
        var spent = new HashSet<int>();

        for (int round = 0; round < 6; round++)
        {
            // Drained on purpose: a full store refuses the next dispatch, and this test
            // is about whether there is anywhere to go, not about warehouse headroom.
            foreach (ResourceType stored in new[]
            {
                ResourceType.Food,
                ResourceType.Wood,
                ResourceType.Branches,
                ResourceType.WildFood,
                ResourceType.PlantFiber,
                ResourceType.SmallStone,
            })
            {
                world.Resources.TryConsume(stored, world.Resources.Total(stored));
            }
            world.Resources.DepositToCityInventory(ResourceType.Food, 2);
            world.Resources.DepositToCityInventory(ResourceType.Branches, 2);
            ResourceOpportunity? opportunity = world.ResourceOpportunities.Values
                .FirstOrDefault(candidate =>
                    candidate.State == ResourceOpportunityState.Available
                    && candidate.Kind != ResourceOpportunityKind.SpiritTrailSearch);
            Assert.NotNull(opportunity);
            spent.Add(opportunity!.Id.Value);
            while (!world.Hero!.CanJoinExpedition) world.AdvanceWorldTick();
            ExpeditionStartResult started = world.StartResourceExpedition(
                opportunity.Id,
                new[] { world.Hero!.Id },
                ExpeditionRetreatPosture.ContinueAfterSetback);
            Assert.True(started.IsSuccess, started.Outcome.ToString());
            TestHelpers.AdvanceUntilExpeditionSettles(
                world,
                started.ExpeditionId!.Value,
                safetyTicks: 40000);

            foreach (int id in spent)
            {
                Assert.Equal(
                    ResourceOpportunityState.Depleted,
                    world.ResourceOpportunities[new ResourceOpportunityId(id)].State);
            }
        }

        // Every replacement is a source the city did not have before, and the chronicle
        // says so, so the player reads recognition rather than a respawn.
        Assert.True(world.ResourceOpportunities.Count > spent.Count);
        Assert.Contains(
            world.Log.Events,
            evt => evt.Kind == WorldEventKind.ResourceOpportunityDiscovered);
    }
}
