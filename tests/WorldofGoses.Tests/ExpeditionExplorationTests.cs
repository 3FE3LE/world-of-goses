using System.Collections.Generic;
using System.Linq;
using WorldofGoses.Domain;
using WorldofGoses.Persistence;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// An expedition does not know what it will find. A gathering sortie explores until
/// it has what it was sent for — however far that turns out to be, because there is no
/// distance ceiling — the road decides what that costs, and both danger and reward rise
/// with depth. What it brings home is what it picked up, never a planned amount scaled
/// by how a fight went.
/// </summary>
public sealed class ExpeditionExplorationTests
{
    /// <summary>
    /// The shape the design pins, asserted as a shape rather than as numbers: both
    /// chances rise with depth and neither reaches certainty. The values themselves
    /// are provisional and live in one config on purpose.
    /// </summary>
    [Fact]
    public void DangerAndRewardBothRiseWithDepth()
    {
        var config = ExpeditionExplorationConfig.Default;
        config.Validate();

        RoadSample near = SampleRoad(depthRatio: 0.05, config);
        RoadSample deep = SampleRoad(depthRatio: 0.95, config);

        Assert.True(
            deep.Encounters > near.Encounters,
            $"Deep road met {deep.Encounters} enemies, shallow road {near.Encounters}.");
        Assert.True(
            deep.Finds > near.Finds,
            $"Deep road held {deep.Finds} finds, shallow road {near.Finds}.");
        // And what opens the map is walking: the ground by the gate is ground the city
        // already knows.
        Assert.True(
            deep.Discoveries > near.Discoveries,
            $"Deep road revealed {deep.Discoveries} sources, shallow road {near.Discoveries}.");
        // Never a toll and never a vending machine: most of a road is nothing, at
        // every depth.
        Assert.True(near.ClearRoads > 0);
        Assert.True(deep.ClearRoads > 0);
    }

    /// <summary>
    /// The same road twice. A roll keyed to the expedition and the stretch is what
    /// lets a save be reopened and an offline catch-up be trusted.
    /// </summary>
    [Fact]
    public void TheSameStretchAlwaysHoldsTheSameThing()
    {
        for (int stretch = 0; stretch < 40; stretch++)
        {
            ExpeditionStretchOutcome first = ExpeditionExploration.Roll(
                expeditionSeed: 12345,
                stretchIndex: stretch,
                positionX: stretch * 512);
            ExpeditionStretchOutcome again = ExpeditionExploration.Roll(
                expeditionSeed: 12345,
                stretchIndex: stretch,
                positionX: stretch * 512);

            Assert.Equal(first, again);
        }
    }

    /// <summary>
    /// Two expeditions do not walk the same road. Keying the stream to the
    /// expedition's own seed is what keeps a route from becoming a memorised
    /// sequence.
    /// </summary>
    [Fact]
    public void TwoExpeditionsMeetDifferentRoads()
    {
        List<ExpeditionStretchOutcome> first = Road(seed: 1);
        List<ExpeditionStretchOutcome> second = Road(seed: 2);

        Assert.NotEqual(first, second);
    }

    /// <summary>
    /// A gathering sortie comes home with what it found, capped by what it can
    /// carry — and it turns around the moment it has enough, not on a tick and not at a
    /// ceiling.
    /// </summary>
    [Fact]
    public void AGatheringSortieComesHomeWithWhatItFound()
    {
        (CityWorld world, ExpeditionId expeditionId, ResourceOpportunityKind kind) =
            StartWoodSortie();
        Expedition expedition = world.Expeditions[expeditionId];
        int target = ResourceExpeditionRules.Definition(kind).Reward.Amount;

        Assert.Equal(ExpeditionObjectiveKind.Gather, expedition.Objective.Kind);
        Assert.Equal(ResourceType.Wood, expedition.Objective.Resource);
        Assert.Equal(target, expedition.Objective.Amount);

        TestHelpers.AdvanceUntilExpeditionSettles(world, expeditionId);

        Assert.Equal(ExpeditionStatus.Returned, expedition.Status);
        Assert.True(expedition.CollectedAmount > 0, "The road held nothing at all.");
        Assert.True(
            expedition.ReturnedAmount <= expedition.CarryCapacity,
            "A party cannot carry more than it reserved capacity for.");
        Assert.Equal(
            System.Math.Min(expedition.CollectedAmount, expedition.CarryCapacity),
            expedition.ReturnedAmount);
    }

    /// <summary>
    /// It turns around when it has what it came for, and it turns around
    /// <em>where it stands</em>. There is no distance ceiling to hit instead: a
    /// gathering route has no waypoint, so the only thing that can end its exploring
    /// is the amount — or, if the road were long enough, its own survival.
    /// </summary>
    [Fact]
    public void ItTurnsAroundOnTheAmountAndNotOnAnyCeiling()
    {
        (CityWorld world, ExpeditionId expeditionId, _) = StartWoodSortie();
        Expedition expedition = world.Expeditions[expeditionId];
        Assert.Equal(0, expedition.Objective.WaypointDistancePx);

        while (!expedition.HasTurnedAround && expedition.Status == ExpeditionStatus.Active)
        {
            world.AdvanceWorldTick();
        }

        Assert.Equal(ExpeditionTurnaroundReason.ObjectiveMet, expedition.TurnaroundReason);
        Assert.True(
            expedition.CollectedAmount >= expedition.Objective.Amount,
            $"Turned around holding {expedition.CollectedAmount} of "
                + $"{expedition.Objective.Amount} for no reason.");
        // Standing where it turned, owing that distance back. A clamp to the
        // (nonexistent) waypoint once put it at the city gate the instant its bag
        // filled — a free ride home.
        Assert.Equal(expedition.PositionX, expedition.TurnaroundPositionX);
        Assert.True(expedition.PositionX > 0);
    }

    /// <summary>
    /// The road, the amount collected and the stretches already diced all survive a
    /// save: a reopened journey keeps walking the road it was on instead of a fresh
    /// one.
    /// </summary>
    [Fact]
    public void TheRoadWalkedSoFarRoundTripsThroughASave()
    {
        (CityWorld world, ExpeditionId expeditionId, _) = StartWoodSortie();
        for (int i = 0; i < 30; i++) world.AdvanceWorldTick();
        Expedition before = world.Expeditions[expeditionId];

        CityWorld restored = WorldPersistence.FromSave(
            WorldPersistence.DeserializeFromJson(
                WorldPersistence.SerializeToJson(WorldPersistence.Capture(world))));
        Expedition after = restored.Expeditions[expeditionId];

        Assert.Equal(before.Objective, after.Objective);
        Assert.Equal(before.CollectedAmount, after.CollectedAmount);
        Assert.Equal(before.LastRolledStretchIndex, after.LastRolledStretchIndex);

        int liveTicks = TestHelpers.AdvanceUntilExpeditionSettles(world, expeditionId, stepped: true);
        int restoredTicks = TestHelpers.AdvanceUntilExpeditionSettles(restored, expeditionId);
        Assert.Equal(liveTicks, restoredTicks);
        Assert.Equal(before.CollectedAmount, after.CollectedAmount);
        Assert.Equal(before.ReturnedAmount, after.ReturnedAmount);
    }

    /// <summary>
    /// The authored route is untouched: it still walks to its waypoint, meets its one
    /// authored encounter and does not gather anything on the way.
    /// </summary>
    [Fact]
    public void TheAuthoredTrailStillWalksToItsWaypoint()
    {
        (CityWorld world, ExpeditionId expeditionId) =
            Combat.ExpeditionCombatSessionIntegrationTests.StartSpiritTrail();
        Expedition expedition = world.Expeditions[expeditionId];

        Assert.Equal(ExpeditionObjectiveKind.ReachWaypoint, expedition.Objective.Kind);
        Assert.Equal(
            ExpeditionTiming.SpiritTrailObjectivePositionX,
            expedition.Objective.WaypointDistancePx);

        TestHelpers.AdvanceUntilExpeditionSettles(world, expeditionId);

        Assert.Equal(0, expedition.CollectedAmount);
        Assert.Equal(-1, expedition.LastRolledStretchIndex);
        Assert.Equal(
            ExpeditionTiming.SpiritTrailObjectivePositionX,
            expedition.TurnaroundPositionX);
    }

    private static List<ExpeditionStretchOutcome> Road(int seed) =>
        Enumerable.Range(0, 40)
            .Select(stretch => ExpeditionExploration.Roll(seed, stretch, stretch * 512))
            .ToList();

    private readonly record struct RoadSample(
        int Finds,
        int Encounters,
        int Discoveries,
        int ClearRoads);

    private static RoadSample SampleRoad(double depthRatio, ExpeditionExplorationConfig config)
    {
        double positionX = depthRatio * config.DeepDistancePx;
        int finds = 0;
        int encounters = 0;
        int discoveries = 0;
        int clear = 0;
        for (int seed = 0; seed < 500; seed++)
        {
            switch (ExpeditionExploration.Roll(seed, seed, positionX, config))
            {
                case ExpeditionStretchOutcome.Find: finds++; break;
                case ExpeditionStretchOutcome.Encounter: encounters++; break;
                case ExpeditionStretchOutcome.Discovery: discoveries++; break;
                default: clear++; break;
            }
        }
        return new RoadSample(finds, encounters, discoveries, clear);
    }

    private static (CityWorld World, ExpeditionId ExpeditionId, ResourceOpportunityKind Kind)
        StartWoodSortie()
    {
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();
        world.Resources.DepositToCityInventory(ResourceType.Food, 1);
        ResourceOpportunity wood = world.ResourceOpportunities.Values.First(
            opportunity => opportunity.Kind == ResourceOpportunityKind.FallenWoodSearch);
        ExpeditionStartResult started = world.StartResourceExpedition(
            wood.Id,
            new[] { world.Hero!.Id },
            ExpeditionRetreatPosture.ContinueAfterSetback);
        Assert.True(started.IsSuccess);
        return (world, started.ExpeditionId!.Value, wood.Kind);
    }
}
