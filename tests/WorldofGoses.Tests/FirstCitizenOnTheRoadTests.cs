using System.Linq;
using WorldofGoses.Domain;
using WorldofGoses.Persistence;
using Xunit;
using Xunit.Abstractions;

namespace WorldofGoses.Tests;

/// <summary>
/// The second layer of the population contract (DEC-0036): the first neighbour, met at the
/// far end of an ordinary errand, once, and without a Town Hall — because a camp cannot send
/// for people but it can meet one.
/// </summary>
/// <remarks>
/// Until this existed the only door to a second person was the deliberate one, which needs
/// a Town Hall, which needs six Stone, which needs a quarry — measured in
/// <see cref="PopulationReachTests"/>. A city of one had to build an institution before it
/// could stop being a city of one.
/// </remarks>
public sealed class FirstCitizenOnTheRoadTests
{
    private readonly ITestOutputHelper _output;

    public FirstCitizenOnTheRoadTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void AnOrdinaryErrandBringsHomeTheFirstNeighbour()
    {
        CityWorld world = WorldPastItsOpening();
        Assert.Null(world.FirstCitizenMetAtTick);
        Assert.DoesNotContain(
            world.Buildings.Values,
            building => building.Kind == BuildingKind.TownHall);

        int sorties = RunSortiesUntilProspect(world, cap: 10);

        Assert.NotNull(world.PendingProspect);
        Assert.NotNull(world.FirstCitizenMetAtTick);
        _output.WriteLine(
            $"met after {sorties} sorties, on day "
                + $"{GameClock.DayNumber(world.FirstCitizenMetAtTick!.Value)}: "
                + $"{world.PendingProspect!.Name}");

        // It waited for the errands the milestone asks for, and no longer.
        Assert.True(
            sorties > PopulationArrivalRules.SortiesBeforeFirstCitizen,
            $"met on sortie {sorties}, before the milestone was due.");

        // The chronicle says who and from how far, because arriving at a camp in the middle
        // of nowhere has to be explained: what they saw was the fire.
        WorldEvent met = world.Log.Events.Last(
            evt => evt.Kind == WorldEventKind.CitizenMetOnTheRoad);
        Assert.Equal(world.PendingProspect!.Name, met.Subject.DisplayName);
        Assert.True(met.Amount > 0, "someone met on the road was met somewhere.");

        // And the answer is still the player's.
        Assert.Equal(1, world.Citizens.Count);
        Assert.True(world.TryAcceptPendingProspect().IsSuccess);
        Assert.Equal(2, world.Citizens.Count);
    }

    /// <summary>
    /// Once. A directed event that fired twice would be a probabilistic layer with extra
    /// steps, and the layer that hands out people repeatedly is the one this contract
    /// deliberately makes rare.
    /// </summary>
    [Fact]
    public void ItHappensOnceEvenIfTheAnswerWasNo()
    {
        CityWorld world = WorldPastItsOpening();
        RunSortiesUntilProspect(world, cap: 10);
        int metAt = world.FirstCitizenMetAtTick!.Value;

        // Declined: the prospect is gone and the city is still alone.
        Assert.True(world.TryDeclinePendingProspect());
        Assert.Null(world.PendingProspect);
        Assert.Equal(1, world.Citizens.Count);

        RunSorties(world, count: 6);

        Assert.Null(world.PendingProspect);
        Assert.Equal(metAt, world.FirstCitizenMetAtTick);
        Assert.Single(
            world.Log.Events.Where(evt => evt.Kind == WorldEventKind.CitizenMetOnTheRoad));
    }

    /// <summary>
    /// The fire is the reason there is anything to walk towards, so an unlit camp meets
    /// nobody however many errands it runs.
    /// </summary>
    [Fact]
    public void ACampWithNoSignalMeetsNobody()
    {
        Assert.False(PopulationArrivalRules.FirstCitizenIsDue(
            ExpeditionObjectiveKind.Gather,
            sortiesMeasured: 99,
            hasSignalFire: false,
            isFirstNightActive: false,
            alreadyMet: false,
            prospectWaiting: false,
            hasRoomToStay: true));
        // And the authored trail is not an errand: a second beat inside it would talk over
        // the first (DEC-0022).
        Assert.False(PopulationArrivalRules.FirstCitizenIsDue(
            ExpeditionObjectiveKind.ReachWaypoint,
            sortiesMeasured: 99,
            hasSignalFire: true,
            isFirstNightActive: false,
            alreadyMet: false,
            prospectWaiting: false,
            hasRoomToStay: true));
        Assert.True(PopulationArrivalRules.FirstCitizenIsDue(
            ExpeditionObjectiveKind.Gather,
            sortiesMeasured: PopulationArrivalRules.SortiesBeforeFirstCitizen,
            hasSignalFire: true,
            isFirstNightActive: false,
            alreadyMet: false,
            prospectWaiting: false,
            hasRoomToStay: true));
        // And a camp that cannot take anyone in does not meet them either: a neighbour who
        // arrives and cannot be let in is a dead end, not a decision.
        Assert.False(PopulationArrivalRules.FirstCitizenIsDue(
            ExpeditionObjectiveKind.Gather,
            sortiesMeasured: 99,
            hasSignalFire: true,
            isFirstNightActive: false,
            alreadyMet: false,
            prospectWaiting: false,
            hasRoomToStay: false));
    }

    [Fact]
    public void TheMilestoneSurvivesASaveAndAReload()
    {
        CityWorld world = WorldPastItsOpening();
        RunSortiesUntilProspect(world, cap: 10);

        CityWorld restored = WorldPersistence.FromSave(
            WorldPersistence.DeserializeFromJson(
                WorldPersistence.SerializeToJson(WorldPersistence.Capture(world))));

        Assert.Equal(world.FirstCitizenMetAtTick, restored.FirstCitizenMetAtTick);
        Assert.Equal(world.PendingProspect!.Name, restored.PendingProspect!.Name);
    }

    /// <summary>
    /// A city whose authored night is over. The night holds the calendar and the screen, so
    /// nothing else may happen inside it — which is also why the fixture has to leave it
    /// explicitly rather than assume the founding site implies it.
    /// </summary>
    private static CityWorld WorldPastItsOpening() => TestHelpers.FinishFoundingSite(
        TestHelpers.ConcludeFirstNight(
            Eg4ResourceExpeditionTests.NewOpportunityWorldForTests()));

    /// <summary>
    /// Runs ordinary gathering sorties until someone is waiting in the camp, and answers
    /// with how many it took.
    /// </summary>
    private static int RunSortiesUntilProspect(CityWorld world, int cap)
    {
        for (int sortie = 1; sortie <= cap; sortie++)
        {
            if (!RunOneSortie(world)) break;
            if (world.PendingProspect is not null) return sortie;
        }
        Assert.Fail($"no prospect after {cap} sorties.");
        return 0;
    }

    private static void RunSorties(CityWorld world, int count)
    {
        for (int sortie = 0; sortie < count; sortie++)
        {
            if (!RunOneSortie(world)) return;
        }
    }

    private static bool RunOneSortie(CityWorld world)
    {
        // Keep the store out of the way: a full Cache refuses the next dispatch, and this
        // is about the road rather than headroom.
        foreach (ResourceType stored in new[]
        {
            ResourceType.Wood,
            ResourceType.Branches,
            ResourceType.WildFood,
            ResourceType.PlantFiber,
            ResourceType.SmallStone,
        })
        {
            world.Resources.TryConsume(stored, world.Resources.Total(stored));
        }
        // Keep the larder stocked: the founder eats one a day now (DEC-0034) and a camp
        // that runs out stops being able to do anything, which is a different test.
        if (world.Resources.Total(ResourceType.Food) < 6)
        {
            world.Resources.DepositToCityInventory(
                ResourceType.Food,
                6 - world.Resources.Total(ResourceType.Food));
        }
        ResourceOpportunity? source = world.ResourceOpportunities.Values.FirstOrDefault(
            candidate => candidate.State == ResourceOpportunityState.Available
                && candidate.Kind != ResourceOpportunityKind.SpiritTrailSearch);
        if (source is null) return false;
        // Bounded on purpose: an unbounded wait for availability spins for ever the day
        // something stops a founder from ever being available again, and the reason is what
        // a test should say out loud.
        // Long enough to cover a wound: with one founder a setback on the road stops the
        // city for days, which is its own finding and not this test.
        for (int spent = 0; spent < 120_000 && !world.Hero!.CanJoinExpedition; spent++)
        {
            // Restocked inside the wait, not only before it: a wound takes days to heal, the
            // founder eats one ration at every daybreak, and a camp that empties mid-wait
            // never heals anyone. That a single bad sortie can lock a city of one out of its
            // own loop is a real finding and it belongs to the starvation chain, not here.
            if (world.Resources.Total(ResourceType.Food) < 4)
            {
                world.Resources.DepositToCityInventory(ResourceType.Food, 6);
            }
            // Treating a wound is a decision a player makes, not something the city does
            // on its own (`TryBeginWoundRecovery` costs food and a bed), so the fixture
            // makes it — otherwise the founder stays hurt for ever and the loop stops.
            if (world.Hero!.IsWounded
                && world.Hero!.Commitment.Kind != CitizenCommitmentKind.Recovery)
            {
                world.TryBeginWoundRecovery(world.Hero!.Id);
            }
            world.AdvanceWorldTick();
        }
        Assert.True(
            world.Hero!.CanJoinExpedition,
            $"the founder never became available: {world.Hero!.AvailabilityReason}, "
                + $"vitals {world.Hero!.VitalStatus}, food {world.Resources.Total(ResourceType.Food)}");
        ExpeditionStartResult started = world.StartResourceExpedition(
            source.Id,
            new[] { world.Hero!.Id },
            ExpeditionRetreatPosture.ContinueAfterSetback);
        if (!started.IsSuccess) return false;
        TestHelpers.AdvanceUntilExpeditionSettles(
            world,
            started.ExpeditionId!.Value,
            safetyTicks: 40_000);
        return true;
    }
}
