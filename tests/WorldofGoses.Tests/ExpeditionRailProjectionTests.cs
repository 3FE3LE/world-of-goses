using System.Linq;
using WorldofGoses;
using WorldofGoses.Domain;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// What the rail projects is what the player decided: the amount a party was sent
/// for and how far out it is. Time is the last thing shown and the only thing shown
/// as an estimate, because it is the only one that promises nothing (DEC-0025).
/// </summary>
public sealed class ExpeditionRailProjectionTests
{
    /// <summary>
    /// Progress is the objective, not the clock. Elapsed-over-estimated time made a
    /// delayed expedition look finished — it reached 100 % while the party was still
    /// standing in a fight.
    /// </summary>
    [Fact]
    public void ProgressOfAGatheringSortieIsTheAmountNotTheTime()
    {
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();
        world.Resources.DepositToCityInventory(ResourceType.Food, 1);
        ResourceOpportunity wood = world.ResourceOpportunities.Values.First(
            opportunity => opportunity.Kind == ResourceOpportunityKind.FallenWoodSearch);
        ExpeditionStartResult started = world.StartResourceExpedition(
            wood.Id,
            new[] { world.Hero!.Id },
            ExpeditionRetreatPosture.ContinueAfterSetback);
        Expedition expedition = world.Expeditions[started.ExpeditionId!.Value];

        ExpeditionRailSnapshot.Item AtNow() =>
            ExpeditionRailSnapshot.From(world).ActiveExpeditions.Single();

        Assert.True(AtNow().IsGathering);
        Assert.Equal(0d, AtNow().Progress(world.CurrentTick));

        while (expedition.CollectedAmount == 0 && expedition.Status == ExpeditionStatus.Active)
        {
            world.AdvanceWorldTick();
        }

        ExpeditionRailSnapshot.Item item = AtNow();
        Assert.Equal(
            expedition.CollectedAmount / (double)expedition.Objective.Amount,
            item.Progress(world.CurrentTick));
        Assert.Equal(expedition.CollectedAmount, item.CollectedAmount);
        Assert.Equal(expedition.Objective.Amount, item.ObjectiveAmount);
        Assert.Equal(ResourceType.Wood, item.ObjectiveResource);
    }

    /// <summary>
    /// Depth is projected in the route's own scale and grows while the party heads
    /// out, so "further than last time" is something the player can actually read.
    /// </summary>
    [Fact]
    public void DepthGrowsOnTheWayOutAndFallsOnTheWayHome()
    {
        (CityWorld world, ExpeditionId expeditionId) =
            Combat.ExpeditionCombatSessionIntegrationTests.StartSpiritTrail();
        Expedition expedition = world.Expeditions[expeditionId];

        int Depth() => ExpeditionRailSnapshot.From(world).ActiveExpeditions.Single().DepthMetres;

        Assert.Equal(0, Depth());
        for (int i = 0; i < 10; i++) world.AdvanceWorldTick();
        int outbound = Depth();
        Assert.True(outbound > 0);

        while (!expedition.HasTurnedAround && expedition.Status == ExpeditionStatus.Active)
        {
            world.AdvanceWorldTick();
        }
        int atTurn = Depth();
        Assert.True(atTurn > outbound);

        for (int i = 0; i < 10; i++) world.AdvanceWorldTick();
        Assert.True(Depth() < atTurn);
    }

    /// <summary>
    /// A waypoint route has no amount to report, so its progress is the journey: out
    /// to the objective is the first half, the walk home is the second.
    /// </summary>
    [Fact]
    public void ProgressOfAWaypointRouteIsTheJourneyItself()
    {
        (CityWorld world, ExpeditionId expeditionId) =
            Combat.ExpeditionCombatSessionIntegrationTests.StartSpiritTrail();
        Expedition expedition = world.Expeditions[expeditionId];

        double Progress() =>
            ExpeditionRailSnapshot.From(world).ActiveExpeditions.Single().Progress(world.CurrentTick);

        Assert.False(ExpeditionRailSnapshot.From(world).ActiveExpeditions.Single().IsGathering);
        Assert.Equal(0d, Progress());

        while (!expedition.HasTurnedAround && expedition.Status == ExpeditionStatus.Active)
        {
            world.AdvanceWorldTick();
        }
        Assert.Equal(0.5d, Progress(), 2);

        while (expedition.Status == ExpeditionStatus.Active) world.AdvanceWorldTick();
        // Resolved expeditions leave the rail, so the last reading before it lands is
        // the one worth checking: it was most of the way home.
        Assert.Equal(0, expedition.PositionX);
    }
}
