using System.Linq;
using WorldofGoses.Domain;
using WorldofGoses.Persistence;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// One expedition system, as many journeys as the city has people to send (#84). What
/// bounds it is not a city-wide lock: a citizen away is an exclusive commitment, so
/// nobody is in two parties, and a source is reserved by the party sent to it, so two
/// parties cannot work one.
/// </summary>
/// <remarks>
/// The lock it replaces cost nothing while a sortie lasted minutes and everything once a
/// deep one could be out for jornadas (DEC-0034, DEC-0035): while one party walked, the
/// city could not dispatch anyone, so the outer half of the game went dark for days.
/// </remarks>
public sealed class SimultaneousExpeditionTests
{
    [Fact]
    public void TwoPartiesCanBeOutAtOnce()
    {
        (CityWorld world, CitizenId founder, CitizenId second) = CityWithTwoHeroes();
        ResourceOpportunity food = Source(world, ResourceOpportunityKind.NearbyFoodForage);
        ResourceOpportunity wood = Source(world, ResourceOpportunityKind.FallenWoodSearch);

        ExpeditionStartResult first = world.StartResourceExpedition(
            food.Id,
            new[] { founder },
            ExpeditionRetreatPosture.ContinueAfterSetback);
        ExpeditionStartResult next = world.StartResourceExpedition(
            wood.Id,
            new[] { second },
            ExpeditionRetreatPosture.RetreatAfterSetback);

        Assert.True(first.IsSuccess, first.Outcome.ToString());
        Assert.True(next.IsSuccess, next.Outcome.ToString());
        Assert.Equal(
            2,
            world.Expeditions.Values.Count(e => e.Status == ExpeditionStatus.Active));
        Assert.True(world.IsCitizenOnActiveExpedition(founder));
        Assert.True(world.IsCitizenOnActiveExpedition(second));
        // Each party keeps its own orders. A shared posture would have made the second
        // dispatch a copy of the first rather than a decision.
        Assert.Equal(
            ExpeditionRetreatPosture.ContinueAfterSetback,
            world.Expeditions[first.ExpeditionId!.Value].RetreatPosture);
        Assert.Equal(
            ExpeditionRetreatPosture.RetreatAfterSetback,
            world.Expeditions[next.ExpeditionId!.Value].RetreatPosture);
    }

    /// <summary>
    /// The bound is the person, and it always was. Nobody is in two places.
    /// </summary>
    [Fact]
    public void NobodyCanBeInTwoPartiesAtOnce()
    {
        (CityWorld world, CitizenId founder, _) = CityWithTwoHeroes();
        ResourceOpportunity food = Source(world, ResourceOpportunityKind.NearbyFoodForage);
        ResourceOpportunity wood = Source(world, ResourceOpportunityKind.FallenWoodSearch);
        Assert.True(world.StartResourceExpedition(
            food.Id,
            new[] { founder },
            ExpeditionRetreatPosture.ContinueAfterSetback).IsSuccess);

        ExpeditionStartResult again = world.StartResourceExpedition(
            wood.Id,
            new[] { founder },
            ExpeditionRetreatPosture.ContinueAfterSetback);

        Assert.False(again.IsSuccess);
        Assert.Equal(ExpeditionStartOutcome.MemberUnavailable, again.Outcome);
        Assert.Equal(CitizenAvailabilityReason.OnExpedition, again.UnavailableReason);
    }

    /// <summary>And two parties cannot be sent to work the same source.</summary>
    [Fact]
    public void TwoPartiesCannotWorkOneSource()
    {
        (CityWorld world, CitizenId founder, CitizenId second) = CityWithTwoHeroes();
        ResourceOpportunity food = Source(world, ResourceOpportunityKind.NearbyFoodForage);
        Assert.True(world.StartResourceExpedition(
            food.Id,
            new[] { founder },
            ExpeditionRetreatPosture.ContinueAfterSetback).IsSuccess);

        ExpeditionStartResult second2 = world.StartResourceExpedition(
            food.Id,
            new[] { second },
            ExpeditionRetreatPosture.ContinueAfterSetback);

        Assert.False(second2.IsSuccess);
        Assert.Equal(ExpeditionStartOutcome.OpportunityUnavailable, second2.Outcome);
    }

    /// <summary>
    /// Both walk their own road, and a batched offline catch-up walks both exactly as a
    /// live session would. Two journeys in flight is the case a per-expedition boundary
    /// has to survive, since the batch stops at the nearest of them.
    /// </summary>
    [Fact]
    public void BothJourneysAdvanceAndAnOfflineCatchUpMatchesALiveSession()
    {
        (CityWorld live, CitizenId founder, CitizenId second) = CityWithTwoHeroes();
        ResourceOpportunity food = Source(live, ResourceOpportunityKind.NearbyFoodForage);
        ResourceOpportunity wood = Source(live, ResourceOpportunityKind.FallenWoodSearch);
        ExpeditionId a = live.StartResourceExpedition(
            food.Id,
            new[] { founder },
            ExpeditionRetreatPosture.ContinueAfterSetback).ExpeditionId!.Value;
        ExpeditionId b = live.StartResourceExpedition(
            wood.Id,
            new[] { second },
            ExpeditionRetreatPosture.ContinueAfterSetback).ExpeditionId!.Value;
        CityWorld offline = WorldPersistence.FromSave(WorldPersistence.Capture(live));

        for (int tick = 0; tick < 120; tick++) live.AdvanceWorldTick();
        WorldTimeAdvance.Advance(offline, 120);

        Assert.True(live.Expeditions[a].PositionX > 0);
        Assert.True(live.Expeditions[b].PositionX > 0);
        Assert.Equal(live.Expeditions[a].PositionX, offline.Expeditions[a].PositionX);
        Assert.Equal(live.Expeditions[b].PositionX, offline.Expeditions[b].PositionX);
        Assert.Equal(
            live.Expeditions[a].CollectedAmount,
            offline.Expeditions[a].CollectedAmount);
        Assert.Equal(
            live.Expeditions[b].CollectedAmount,
            offline.Expeditions[b].CollectedAmount);
    }

    [Fact]
    public void BothJourneysSurviveASaveAndAReload()
    {
        (CityWorld world, CitizenId founder, CitizenId second) = CityWithTwoHeroes();
        Assert.True(world.StartResourceExpedition(
            Source(world, ResourceOpportunityKind.NearbyFoodForage).Id,
            new[] { founder },
            ExpeditionRetreatPosture.ContinueAfterSetback).IsSuccess);
        Assert.True(world.StartResourceExpedition(
            Source(world, ResourceOpportunityKind.FallenWoodSearch).Id,
            new[] { second },
            ExpeditionRetreatPosture.ContinueAfterSetback).IsSuccess);

        CityWorld restored = WorldPersistence.FromSave(
            WorldPersistence.DeserializeFromJson(
                WorldPersistence.SerializeToJson(WorldPersistence.Capture(world))));

        Assert.Equal(
            2,
            restored.Expeditions.Values.Count(e => e.Status == ExpeditionStatus.Active));
        Assert.True(restored.IsCitizenOnActiveExpedition(founder));
        Assert.True(restored.IsCitizenOnActiveExpedition(second));
    }

    /// <summary>
    /// And the surface says so: the panel projects every party out, not the first one it
    /// found, because reporting one of two is wrong about the other.
    /// </summary>
    [Fact]
    public void ThePanelProjectsEveryPartyOut()
    {
        (CityWorld world, CitizenId founder, CitizenId second) = CityWithTwoHeroes();
        Assert.True(world.StartResourceExpedition(
            Source(world, ResourceOpportunityKind.NearbyFoodForage).Id,
            new[] { founder },
            ExpeditionRetreatPosture.ContinueAfterSetback).IsSuccess);
        Assert.True(world.StartResourceExpedition(
            Source(world, ResourceOpportunityKind.FallenWoodSearch).Id,
            new[] { second },
            ExpeditionRetreatPosture.ContinueAfterSetback).IsSuccess);

        ExpeditionPanelState state = ExpeditionPanelState.From(world);

        Assert.Equal(2, state.ActiveExpeditions.Count);
        Assert.Equal(2, ExpeditionRailSnapshot.From(world).ActiveExpeditions.Count);
    }

    private static ResourceOpportunity Source(CityWorld world, ResourceOpportunityKind kind) =>
        world.ResourceOpportunities.Values.First(
            opportunity => opportunity.Kind == kind
                && opportunity.State == ResourceOpportunityState.Available);

    /// <summary>
    /// A city past its opening with two people who can be sent out. Two is the smallest
    /// number that can prove the lock is gone; the founder alone never could.
    /// </summary>
    private static (CityWorld World, CitizenId Founder, CitizenId Second) CityWithTwoHeroes()
    {
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();
        // Enough for provisions and no more: the Cache also has to have room for what
        // the parties bring home, and filling it refuses the dispatch outright.
        world.Resources.TryConsume(ResourceType.Food, world.Resources.Total(ResourceType.Food));
        world.Resources.DepositToCityInventory(ResourceType.Food, 2);
        CitizenId founder = world.Hero!.Id;
        Citizen recruit = TestHelpers.NewCitizen(id: 42);
        world.RegisterCitizen(recruit);
        Assert.True(world.TryIncorporateHero(recruit.Id).IsSuccess);
        while (!world.Citizens[founder].CanJoinExpedition
            || !world.Citizens[recruit.Id].CanJoinExpedition)
        {
            world.AdvanceWorldTick();
        }
        return (world, founder, recruit.Id);
    }
}
