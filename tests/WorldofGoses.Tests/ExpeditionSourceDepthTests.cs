using System.Linq;
using WorldofGoses.Domain;
using WorldofGoses.Persistence;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// A source has a place, and a gathering objective demands it (#81). Depth was built
/// into the road and could not be observed: an objective bounded only by an amount
/// ends at about a tenth of the depth axis whatever the axis is, so the deep end of
/// the find, encounter and discovery curves was unreachable in practice.
/// </summary>
/// <remarks>
/// Measured over twenty seeds after this: mean depth per sortie went from 10 % of the
/// axis to 20.3 %, sources opened per sortie from 0.675 to 1.014, and the choices on
/// the dispatch menu from 1.49 to 2.88 against a cap of four. The numbers live in
/// <see cref="ExpeditionLoopContinuityTests.MeasureHowManySortiesACityGets"/> and in
/// <c>ExpeditionDepthCalibrationTests</c>, not in this prose.
/// </remarks>
public sealed class ExpeditionSourceDepthTests
{
    /// <summary>
    /// The rule itself: closer in than the source, a find is not a find of what this
    /// party came for.
    /// </summary>
    [Fact]
    public void ANearFindIsNotAFindOfWhatTheDeepPartyCameFor()
    {
        ExpeditionObjective deep = ExpeditionObjective.Gather(
            ResourceType.Wood,
            4,
            foundBeyondPx: 10_000);

        Assert.False(deep.CountsAsFindAt(0));
        Assert.False(deep.CountsAsFindAt(9_999));
        Assert.True(deep.CountsAsFindAt(10_000));
        Assert.True(deep.CountsAsFindAt(50_000));

        // A near source is the same rule with nothing to walk: the ground by the gate
        // holds it, so every stretch counts.
        Assert.True(ExpeditionObjective.Gather(ResourceType.Wood, 4).CountsAsFindAt(0));
    }

    [Fact]
    public void ASourceCannotBeAtANegativeDistance()
    {
        Assert.Throws<System.ArgumentOutOfRangeException>(
            () => ExpeditionObjective.Gather(ResourceType.Wood, 4, foundBeyondPx: -1));
        Assert.Throws<System.ArgumentOutOfRangeException>(
            () => new ResourceOpportunity(
                new ResourceOpportunityId(1),
                ResourceOpportunityKind.FallenWoodSearch,
                distancePx: -1));
    }

    /// <summary>
    /// The city's own two sources are near country, so the opening is untouched: a
    /// first sortie collects from the first stretch that holds anything.
    /// </summary>
    [Fact]
    public void TheCitysStartingSourcesAreNearCountry()
    {
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();

        Assert.All(
            world.ResourceOpportunities.Values,
            opportunity => Assert.Equal(0, opportunity.DistancePx));
    }

    /// <summary>
    /// A source found by walking keeps the place it was found at, which is what makes
    /// recognition push the frontier outward instead of handing out another errand next
    /// door.
    /// </summary>
    [Fact]
    public void ADiscoveredSourceKeepsThePlaceItWasFoundAt()
    {
        (CityWorld world, ResourceOpportunity discovered) = WorldWithADiscoveredSource();

        Assert.True(
            discovered.DistancePx > 0,
            "a source the road opened is out on the road, not at the gate.");
        // Found on a stretch boundary, because a stretch is the unit the road is diced
        // in: the place is the stretch it was rolled on and not an interpolation.
        Assert.Equal(
            0,
            discovered.DistancePx % ExpeditionExplorationConfig.Default.StretchPx);
    }

    /// <summary>
    /// And a sortie sent to it spends its road getting there: nothing it walks past on
    /// the way in counts, so the rolls that matter happen out where the curves are
    /// steep.
    /// </summary>
    [Fact]
    public void ASortieToADeepSourceCollectsNothingBeforeReachingIt()
    {
        (CityWorld world, ResourceOpportunity discovered) = WorldWithADiscoveredSource();
        double sourceAt = discovered.DistancePx;

        while (!world.Hero!.CanJoinExpedition) world.AdvanceWorldTick();
        ExpeditionStartResult started = world.StartResourceExpedition(
            discovered.Id,
            new[] { world.Hero!.Id },
            ExpeditionRetreatPosture.ContinueAfterSetback);
        Assert.True(started.IsSuccess, started.Outcome.ToString());
        Expedition expedition = world.Expeditions[started.ExpeditionId!.Value];
        Assert.Equal(sourceAt, expedition.Objective.FoundBeyondPx);

        int collectedBeforeArriving = 0;
        for (int tick = 0; tick < 40_000; tick++)
        {
            if (expedition.Status != ExpeditionStatus.Active) break;
            if (expedition.PositionX < sourceAt && !expedition.HasTurnedAround)
            {
                collectedBeforeArriving = expedition.CollectedAmount;
            }
            world.AdvanceWorldTick();
        }

        Assert.Equal(0, collectedBeforeArriving);
        Assert.True(
            (expedition.TurnaroundPositionX ?? expedition.PositionX) >= sourceAt,
            "a party that came home with something must have got out to the source.");
    }

    /// <summary>
    /// The estimate has to know about the walk in, or it promises a deep sortie will be
    /// home about when a near errand would and then slides the whole way there.
    /// </summary>
    [Fact]
    public void TheEstimateCountsTheRoadThatHoldsNothing()
    {
        Expedition near = OutboundFor(ExpeditionObjective.Gather(ResourceType.Wood, 4));
        Expedition deep = OutboundFor(
            ExpeditionObjective.Gather(ResourceType.Wood, 4, foundBeyondPx: 40_000));

        Assert.True(
            ExpeditionTiming.RemainingJourneyPx(deep)
                > ExpeditionTiming.RemainingJourneyPx(near),
            "the same errand at a further source is a longer journey.");
    }

    [Fact]
    public void ThePlaceOfASourceAndOfAnObjectiveSurviveASaveAndAReload()
    {
        (CityWorld world, ResourceOpportunity discovered) = WorldWithADiscoveredSource();
        while (!world.Hero!.CanJoinExpedition) world.AdvanceWorldTick();
        ExpeditionStartResult started = world.StartResourceExpedition(
            discovered.Id,
            new[] { world.Hero!.Id },
            ExpeditionRetreatPosture.ContinueAfterSetback);
        Assert.True(started.IsSuccess, started.Outcome.ToString());

        CityWorld restored = WorldPersistence.FromSave(
            WorldPersistence.DeserializeFromJson(
                WorldPersistence.SerializeToJson(WorldPersistence.Capture(world))));

        Assert.Equal(
            discovered.DistancePx,
            restored.ResourceOpportunities[discovered.Id].DistancePx);
        Assert.Equal(
            discovered.DistancePx,
            restored.Expeditions[started.ExpeditionId!.Value].Objective.FoundBeyondPx);
    }

    /// <summary>
    /// Walks a city until the road opens a source, and hands back that source. Uses the
    /// live loop rather than reaching into the reveal, so what is asserted is what a
    /// player would get.
    /// </summary>
    private static (CityWorld World, ResourceOpportunity Discovered) WorldWithADiscoveredSource()
    {
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();
        var known = world.ResourceOpportunities.Keys.ToHashSet();

        for (int round = 0; round < 12; round++)
        {
            // Keep the store out of the way: this is about the road, not headroom.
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

            ResourceOpportunity? next = world.ResourceOpportunities.Values.FirstOrDefault(
                candidate => candidate.State == ResourceOpportunityState.Available
                    && candidate.Kind != ResourceOpportunityKind.SpiritTrailSearch);
            if (next is null) break;
            while (!world.Hero!.CanJoinExpedition) world.AdvanceWorldTick();
            ExpeditionStartResult started = world.StartResourceExpedition(
                next.Id,
                new[] { world.Hero!.Id },
                ExpeditionRetreatPosture.ContinueAfterSetback);
            if (!started.IsSuccess) break;
            TestHelpers.AdvanceUntilExpeditionSettles(
                world,
                started.ExpeditionId!.Value,
                safetyTicks: 40_000);

            ResourceOpportunity? found = world.ResourceOpportunities.Values.FirstOrDefault(
                candidate => !known.Contains(candidate.Id)
                    && candidate.State == ResourceOpportunityState.Available
                    && candidate.DistancePx > 0);
            if (found is not null) return (world, found);
            foreach (ResourceOpportunityId id in world.ResourceOpportunities.Keys)
            {
                known.Add(id);
            }
        }

        Assert.Fail("The road never opened a source, so there is nothing to measure.");
        return default;
    }

    private static Expedition OutboundFor(ExpeditionObjective objective) => new(
        new ExpeditionId(1),
        "Route",
        [new CitizenId(1)],
        startTick: 0,
        estimatedArrivalTick: 100,
        ExpeditionProvisions.None,
        ExpeditionReward.Supplies(ResourceType.Wood, 4),
        reservationId: null,
        objective: objective);
}
