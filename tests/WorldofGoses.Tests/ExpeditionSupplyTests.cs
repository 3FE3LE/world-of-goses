using System.Linq;
using WorldofGoses.Domain;
using WorldofGoses.Persistence;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// Food is a need that arrives with the jornada, not a toll on the road. A party
/// eats one ration per member at every daybreak it is still away, whatever it spent
/// the day doing, and it eats nothing at all if it is home before the day turns
/// over. What is left was never taken out of the store.
/// </summary>
/// <remarks>
/// The unit is the city's own boundary — the same crossing that feeds every
/// resident — so there is one appetite and one clock, and only the larder differs.
/// The rules that used to charge a fraction of a ration per member-tick made a
/// ration into a distance meter, and no posture ever changed how far anyone dared
/// go because the arithmetic never came close to biting.
/// </remarks>
public sealed class ExpeditionSupplyTests
{
    /// <summary>
    /// The judgement is in time, because time is what food is charged in: a party
    /// presses on while it could still be home before the first jornada it cannot
    /// feed.
    /// </summary>
    [Fact]
    public void TheWalkHomeHasToFitBeforeTheJornadaTurnsOver()
    {
        // Dispatched at daybreak with empty packs: it owns the jornada it already ate
        // at home, so the deadline is the next daybreak and the reach is half of what
        // is left of the day, minus the cushion its orders keep.
        int dispatch = GameClock.WorkdayStartTick;
        double reachable = Reachable(
            GameClock.TicksPerInGameDay,
            ExpeditionRetreatPosture.ContinueAfterSetback);

        Assert.True(CanStillReturnAtWalkingPace(dispatch, reachable - CityTravel.WalkPixelsPerTick));
        Assert.False(CanStillReturnAtWalkingPace(dispatch, reachable + CityTravel.WalkPixelsPerTick));
    }

    /// <summary>
    /// Two mouths cost two rations per jornada, so the same food buys one party half
    /// the jornadas — and half the jornadas is a nearer deadline, not a slower walk.
    /// </summary>
    [Fact]
    public void MoreMembersBuyFewerJornadasFromTheSameFood()
    {
        Assert.Equal(2, ExpeditionSupplyRules.PayableJornadas(rationsRemaining: 2, memberCount: 1));
        Assert.Equal(1, ExpeditionSupplyRules.PayableJornadas(rationsRemaining: 2, memberCount: 2));

        // Far enough out that two jornadas of slack are enough and one is not. The
        // position and the tick move together, because a party that is further out is
        // also later in the day.
        double positionX = 400_000;
        int tick = GameClock.WorkdayStartTick + CityTravel.WalkTicksFor(positionX);

        Assert.True(ExpeditionSupplyRules.CanStillReturn(tick, positionX, 2, memberCount: 1));
        Assert.False(ExpeditionSupplyRules.CanStillReturn(tick, positionX, 2, memberCount: 2));
    }

    /// <summary>
    /// A party too far out for the food it carries turns around for that reason and
    /// no other, and the reason is what makes the return legible.
    /// </summary>
    [Fact]
    public void APartyTooFarOutForItsFoodTurnsBackForFood()
    {
        Expedition expedition = OutboundWithOneRation(positionX: 400_000);

        Assert.False(expedition.CanStillReturnFed(GameClock.WorkdayStartTick + 3_000));
        Assert.True(expedition.ReachObjectiveAndBeginReturn(
            currentTick: 3_000,
            objectiveDistancePx: 1_000,
            ExpeditionTurnaroundReason.SuppliesLow));

        Assert.Equal(ExpeditionTurnaroundReason.SuppliesLow, expedition.TurnaroundReason);
        // It turned around where it stood. Clamping it to the objective would have
        // moved it outward for free, which is the last thing a hungry party needs.
        Assert.Equal(expedition.PositionX, expedition.TurnaroundPositionX);
    }

    /// <summary>
    /// The authored route is not answering the question at all: it carries no
    /// provisions by contract (DEC-0022) and its beat happens at a fixed place, so
    /// turning it back for food would break the story it exists to tell.
    /// </summary>
    [Fact]
    public void TheAuthoredRouteIsNeverTurnedBackForFood()
    {
        (CityWorld world, ExpeditionId expeditionId) =
            Combat.ExpeditionCombatSessionIntegrationTests.StartSpiritTrail();
        Expedition expedition = world.Expeditions[expeditionId];
        Assert.Equal(0, expedition.RationsCarried);

        TestHelpers.AdvanceUntilExpeditionSettles(world, expeditionId);

        Assert.True(expedition.CanStillReturnFed(world.CurrentTick));
        Assert.Equal(ExpeditionTurnaroundReason.ObjectiveMet, expedition.TurnaroundReason);
    }

    /// <summary>
    /// A sortie that is home before the day turns over eats nothing, and the food it
    /// shouldered is still on the shelf: it was held, never spent.
    /// </summary>
    [Fact]
    public void ASortieHomeInsideItsJornadaEatsNothingAndTheStoreKeepsIt()
    {
        CityWorld world = WorldWithFood(4);
        int foodBefore = world.Resources.Total(ResourceType.Food);
        Expedition expedition = DispatchWoodSortie(world);

        // Three jornadas per member is what one person can shoulder, so a fuller
        // store does not send more out; the rest stays on the shelf.
        Assert.Equal(ExpeditionSupplyRules.RationsToCarry(1), expedition.RationsCarried);
        Assert.Equal(
            foodBefore - expedition.RationsCarried,
            world.Resources.Available(ResourceType.Food));

        TestHelpers.AdvanceUntilExpeditionSettles(world, expedition.Id);

        Assert.Equal(0, expedition.RationsEaten);
        Assert.Equal(foodBefore, world.Resources.Total(ResourceType.Food));
        Assert.Equal(foodBefore, world.Resources.Available(ResourceType.Food));
    }

    /// <summary>
    /// A party still away at daybreak eats one ration per member, out of its own
    /// packs — and the city does not charge for that mouth a second time. One eater,
    /// one meal, one jornada; only the larder differs.
    /// </summary>
    [Fact]
    public void CrossingDaybreakEatsOneRationPerMemberAndTheCityDoesNotChargeItTwice()
    {
        CityWorld world = WorldWithFood(4);
        AdvanceToDayTick(world, GameClock.WorkdayStartTick - 40);
        int foodBefore = world.Resources.Total(ResourceType.Food);
        Expedition expedition = DispatchWoodSortie(world);

        while (GameClock.TickWithinDay(world.CurrentTick) != GameClock.WorkdayStartTick)
        {
            world.AdvanceWorldTick();
        }

        Assert.Equal(expedition.MemberIds.Count, expedition.RationsEaten);
        Assert.Equal(foodBefore - expedition.MemberIds.Count, world.Resources.Total(ResourceType.Food));
    }

    /// <summary>
    /// Turning back to save a ration is not a guarantee of saving it. Being away is
    /// what costs, so a party the road delayed past daybreak eats on the way home —
    /// which is the case the squadron's cushion exists to make unlikely rather than
    /// impossible.
    /// </summary>
    [Fact]
    public void APartyDelayedPastDaybreakEatsOnTheWayHome()
    {
        CityWorld world = WorldWithFood(4);
        AdvanceToDayTick(world, GameClock.WorkdayStartTick - 30);
        Expedition expedition = DispatchWoodSortie(world);
        for (int i = 0; i < 25; i++) world.AdvanceWorldTick();

        // Turned for home with its objective met, which is a party trying not to spend
        // another ration — and it is far enough out that the walk back does not fit in
        // what is left of the jornada. Whether it manages is not up to the turn: being
        // away is what costs.
        Assert.False(expedition.HasTurnedAround);
        Assert.True(expedition.ReachObjectiveAndBeginReturn(
            world.CurrentTick,
            expedition.PositionX,
            ExpeditionTurnaroundReason.ObjectiveMet));
        Assert.Equal(0, expedition.RationsEaten);

        while (GameClock.TickWithinDay(world.CurrentTick) != GameClock.WorkdayStartTick)
        {
            world.AdvanceWorldTick();
        }

        Assert.Equal(ExpeditionPhase.Returning, expedition.Phase);
        Assert.Equal(ExpeditionTurnaroundReason.ObjectiveMet, expedition.TurnaroundReason);
        Assert.Equal(expedition.MemberIds.Count, expedition.RationsEaten);
    }

    /// <summary>
    /// A journey longer than one jornada eats one ration per member at each daybreak,
    /// and the judgement turns it for home <em>before</em> it reaches a daybreak it
    /// cannot pay — so the last ration is the cushion that walks it back rather than the
    /// meal it starved for. Reaching a jornada unfed is left for the unforeseen.
    /// </summary>
    [Fact]
    public void AMultiJornadaJourneyEatsPerDaybreakAndTurnsBeforeItCannotPay()
    {
        CityWorld world = WorldWithFood(8);
        // A source out past what three jornadas of food can fund. Added directly
        // because the road opens sources at the depth it happens to reach, and this test
        // is about the jornada that cannot be paid rather than about finding one.
        var id = new ResourceOpportunityId(90);
        world._resourceOpportunities.Add(
            id,
            new ResourceOpportunity(
                id,
                ResourceOpportunityKind.FallenWoodSearch,
                distancePx: 500_000));

        while (!world.Hero!.CanJoinExpedition) world.AdvanceWorldTick();
        ExpeditionStartResult started = world.StartResourceExpedition(
            id,
            new[] { world.Hero!.Id },
            ExpeditionRetreatPosture.ContinueAfterSetback);
        Assert.True(started.IsSuccess, started.Outcome.ToString());
        Expedition expedition = world.Expeditions[started.ExpeditionId!.Value];
        Assert.Equal(ExpeditionSupplyRules.RationsToCarry(1), expedition.RationsCarried);

        for (int tick = 0; tick < 40_000; tick++)
        {
            if (expedition.HasTurnedAround) break;
            world.AdvanceWorldTick();
        }

        Assert.Equal(ExpeditionTurnaroundReason.SuppliesLow, expedition.TurnaroundReason);
        // It was away across daybreaks and it ate for each of them.
        Assert.True(
            expedition.RationsEaten >= 2,
            $"a journey of several jornadas ate {expedition.RationsEaten} rations.");
        // And it kept the last one: the turn happens before the jornada it could not
        // feed, which is the whole point of asking the question in time.
        Assert.True(expedition.RationsRemaining >= 1);
        Assert.DoesNotContain(
            world.Log.Events,
            evt => evt.Kind == WorldEventKind.ExpeditionRationShortfall);
        // The store is down by exactly the meals taken — no more, and nothing charged
        // twice: the only citizen this city has is the one out on the road.
        Assert.Equal(8 - expedition.RationsEaten, world.Resources.Total(ResourceType.Food));

        TestHelpers.AdvanceUntilExpeditionSettles(world, expedition.Id, safetyTicks: 40_000);

        // Home, and what it never ate was never spent.
        Assert.Equal(8 - expedition.RationsEaten, world.Resources.Total(ResourceType.Food));
        Assert.Equal(
            8 - expedition.RationsEaten,
            world.Resources.Available(ResourceType.Food));
    }

    /// <summary>
    /// An empty store is not a refusal. Whether someone can walk out of the gate is a
    /// fact about them; what the empty store decides is how long they can stay out.
    /// </summary>
    [Fact]
    public void AnEmptyStoreStillDispatchesAndTheRiskAppearsOnTheRoad()
    {
        CityWorld world = WorldWithFood(0);
        Expedition expedition = DispatchWoodSortie(world);

        Assert.Equal(0, expedition.RationsCarried);
        Assert.True(expedition.Provisions.IsNone);
        Assert.Equal(
            ExpeditionSupplyRules.JornadaBoundaryAfter(world.CurrentTick, 1),
            ExpeditionSupplyRules.MustBeHomeByTick(world.CurrentTick, 0, expedition.MemberIds.Count));
    }

    /// <summary>
    /// Being away is what costs person-time — walking, fighting or waiting — so the
    /// count is member-ticks and it survives a save exactly, without a floating-point
    /// tail. It is what the road cost the city, and no longer what the party ate.
    /// </summary>
    [Fact]
    public void PersonTimeIsCountedInMemberTicksAndRoundTripsExactly()
    {
        (CityWorld world, ExpeditionId expeditionId) =
            Combat.ExpeditionCombatSessionIntegrationTests.StartSpiritTrail();
        for (int i = 0; i < 25; i++) world.AdvanceWorldTick();
        Expedition expedition = world.Expeditions[expeditionId];

        Assert.Equal(25 * expedition.MemberIds.Count, expedition.MemberTicksAway);

        CityWorld restored = WorldPersistence.FromSave(
            WorldPersistence.DeserializeFromJson(
                WorldPersistence.SerializeToJson(WorldPersistence.Capture(world))));

        Assert.Equal(
            expedition.MemberTicksAway,
            restored.Expeditions[expeditionId].MemberTicksAway);
    }

    /// <summary>Meals survive a save, because a save cannot un-eat one.</summary>
    [Fact]
    public void RationsEatenSurviveASaveAndAReload()
    {
        CityWorld world = WorldWithFood(4);
        AdvanceToDayTick(world, GameClock.WorkdayStartTick - 40);
        Expedition expedition = DispatchWoodSortie(world);
        while (GameClock.TickWithinDay(world.CurrentTick) != GameClock.WorkdayStartTick)
        {
            world.AdvanceWorldTick();
        }
        Assert.True(expedition.RationsEaten > 0);

        CityWorld restored = WorldPersistence.FromSave(
            WorldPersistence.DeserializeFromJson(
                WorldPersistence.SerializeToJson(WorldPersistence.Capture(world))));

        Expedition reloaded = restored.Expeditions[expedition.Id];
        Assert.Equal(expedition.RationsEaten, reloaded.RationsEaten);
        Assert.Equal(expedition.RationsCarried, reloaded.RationsCarried);
        Assert.Equal(expedition.RationsRemaining, reloaded.RationsRemaining);
    }

    /// <summary>
    /// And a batched offline catch-up eats exactly what a live session eats. It needs
    /// no rule of its own: a batch never crosses the jornada boundary, so every meal
    /// is charged by a stepped tick whether anyone was watching or not.
    /// </summary>
    [Fact]
    public void AnOfflineCatchUpEatsExactlyWhatALiveSessionEats()
    {
        CityWorld live = WorldWithFood(4);
        AdvanceToDayTick(live, GameClock.WorkdayStartTick - 40);
        Expedition expedition = DispatchWoodSortie(live);
        CityWorld offline = WorldPersistence.FromSave(WorldPersistence.Capture(live));

        for (int i = 0; i < 120; i++) live.AdvanceWorldTick();
        WorldTimeAdvance.Advance(offline, 120);

        Assert.Equal(
            live.Expeditions[expedition.Id].RationsEaten,
            offline.Expeditions[expedition.Id].RationsEaten);
        Assert.Equal(
            live.Resources.Total(ResourceType.Food),
            offline.Resources.Total(ResourceType.Food));
    }

    /// <summary>
    /// The posture is the policy and the squadron applies it, so a cautious party
    /// turns for home before a bold one standing in the same place at the same hour
    /// with the same food.
    /// </summary>
    [Fact]
    public void ACautiousPartyTurnsBackSoonerThanABoldOne()
    {
        // Same position, same hour, same food, same size: the only difference is the
        // orders. Between the two reaches by construction, so one holds and one does
        // not.
        double bold = Reachable(
            GameClock.TicksPerInGameDay,
            ExpeditionRetreatPosture.ContinueAfterSetback);
        double cautious = Reachable(
            GameClock.TicksPerInGameDay,
            ExpeditionRetreatPosture.RetreatAfterSetback);
        double positionX = (bold + cautious) / 2;
        int tick = GameClock.WorkdayStartTick + CityTravel.WalkTicksFor(positionX);

        Assert.True(
            ExpeditionSupplyRules.CanStillReturn(
                tick,
                positionX,
                0,
                1,
                ExpeditionRetreatPosture.ContinueAfterSetback),
            "a bold party keeps the thinner cushion and goes on.");
        Assert.False(
            ExpeditionSupplyRules.CanStillReturn(
                tick,
                positionX,
                0,
                1,
                ExpeditionRetreatPosture.RetreatAfterSetback),
            "a cautious party keeps the fatter one and turns.");
    }

    [Fact]
    public void BothMarginsAreTheBaseOneScaledAndNeitherIsZero()
    {
        // The relationship is the statement, so the two values must stay tied to the
        // base rather than drifting into a pair of unrelated magnitudes.
        double bold = ExpeditionSupplyRules.ReturnMarginFor(
            ExpeditionRetreatPosture.ContinueAfterSetback);
        double cautious = ExpeditionSupplyRules.ReturnMarginFor(
            ExpeditionRetreatPosture.RetreatAfterSetback);

        Assert.Equal(ExpeditionSupplyRules.ReturnMarginJornadas / 2, bold);
        Assert.Equal(ExpeditionSupplyRules.ReturnMarginJornadas * 2, cautious);
        // Zero would not be caution, it would be arithmetic: walking through the gate
        // on the exact tick the day turns over.
        Assert.True(bold > 0);
        Assert.True(
            ExpeditionSupplyRules.ReturnMarginTicks(
                ExpeditionRetreatPosture.ContinueAfterSetback) > 0);
    }

    /// <summary>
    /// How far out a party can be, in pixels, given how much of the day is left to
    /// walk home in and the cushion its orders keep.
    /// </summary>
    private static double Reachable(int ticksUntilDeadline, ExpeditionRetreatPosture posture) =>
        (ticksUntilDeadline - ExpeditionSupplyRules.ReturnMarginTicks(posture))
            / 2.0 * CityTravel.WalkPixelsPerTick;

    /// <summary>
    /// Asks the judgement about a party that walked from the city at walking pace, so
    /// the hour and the distance agree — the position alone is not a state.
    /// </summary>
    private static bool CanStillReturnAtWalkingPace(int dispatchTick, double positionX) =>
        ExpeditionSupplyRules.CanStillReturn(
            dispatchTick + CityTravel.WalkTicksFor(positionX),
            positionX,
            rationsRemaining: 0,
            memberCount: 1);

    private static CityWorld WorldWithFood(int rations)
    {
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();
        // The authored night holds the calendar, and the calendar is the subject here.
        TestHelpers.ConcludeFirstNight(world);
        world.Resources.TryConsume(ResourceType.Food, world.Resources.Total(ResourceType.Food));
        if (rations > 0) world.Resources.DepositToCityInventory(ResourceType.Food, rations);
        return world;
    }

    private static Expedition DispatchWoodSortie(CityWorld world)
    {
        ResourceOpportunity wood = world.ResourceOpportunities.Values.First(
            opportunity => opportunity.Kind == ResourceOpportunityKind.FallenWoodSearch);
        while (!world.Hero!.CanJoinExpedition) world.AdvanceWorldTick();
        ExpeditionStartResult started = world.StartResourceExpedition(
            wood.Id,
            new[] { world.Hero!.Id },
            ExpeditionRetreatPosture.ContinueAfterSetback);
        Assert.True(started.IsSuccess, started.Outcome.ToString());
        return world.Expeditions[started.ExpeditionId!.Value];
    }

    private static void AdvanceToDayTick(CityWorld world, int dayTick)
    {
        while (GameClock.TickWithinDay(world.CurrentTick) != dayTick)
        {
            world.AdvanceWorldTick();
        }
    }

    private static Expedition OutboundWithOneRation(double positionX) => new(
        new ExpeditionId(1),
        "Route",
        [new CitizenId(1)],
        startTick: 0,
        estimatedArrivalTick: 100,
        ExpeditionProvisions.Carried(ResourceType.Food, 1),
        ExpeditionReward.Supplies(ResourceType.Wood, 4),
        reservationId: new ResourceReservationId(1),
        positionX: positionX,
        objective: ExpeditionObjective.Gather(ResourceType.Wood, 4));
}
