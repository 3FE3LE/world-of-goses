using System.Linq;
using WorldofGoses.Domain;
using WorldofGoses.Persistence;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// Supplies are survival capacity, never a trip length. Being away eats the city's
/// own ration, and the squadron turns back when what is left would no longer feed
/// the walk home — the one turnaround that is a judgement rather than a limit.
/// </summary>
/// <remarks>
/// Measured on the current routes the judgement never fires: a Fallen Wood sortie fills
/// its bag about 15,900 px out having eaten 0.154 of the single ration it carries, and
/// that ration would fund roughly 184,000 px. The mechanism is therefore covered here
/// directly as well as through a live route, so it is known to work before the day roads
/// are long enough for it to matter.
/// </remarks>
public sealed class ExpeditionSupplyTests
{
    /// <summary>
    /// Every step outward is paid for twice — once to take it, once to undo it — and
    /// that is what makes depth a decision.
    /// </summary>
    [Fact]
    public void TheReturnHasToBeAffordableBeforeTheStepIsTaken()
    {
        int memberCount = 1;
        double oneRationOfWalking =
            GameClock.TicksPerInGameDay * CityTravel.WalkPixelsPerTick / memberCount;

        // Standing a third of a ration's walk out, holding a whole ration: fine.
        Assert.True(ExpeditionSupplyRules.CanStillReturn(
            suppliesRemaining: 1.0,
            positionX: oneRationOfWalking / 3,
            memberCount));

        // Standing a whole ration's walk out, holding a whole ration: not fine, and
        // not by a hair — the walk home alone would eat everything, margin included.
        Assert.False(ExpeditionSupplyRules.CanStillReturn(
            suppliesRemaining: 1.0,
            positionX: oneRationOfWalking,
            memberCount));
    }

    /// <summary>Two mouths eat twice as fast, so two mouths cannot go as deep.</summary>
    [Fact]
    public void MoreMembersMeansLessDepthForTheSameFood()
    {
        // Far enough out that one mouth walks home with food to spare and two do not: 0.46
        // of a ration's walk costs 0.46 for one and 0.92 for two, and the margin the default
        // posture keeps is what tips the second over its single ration. The posture is named
        // rather than assumed, because it is what decides how big that margin is.
        double positionX = 0.46 * GameClock.TicksPerInGameDay * CityTravel.WalkPixelsPerTick;
        const ExpeditionRetreatPosture posture = ExpeditionRetreatPosture.ContinueAfterSetback;

        Assert.True(ExpeditionSupplyRules.CanStillReturn(1.0, positionX, 1, posture));
        Assert.False(ExpeditionSupplyRules.CanStillReturn(1.0, positionX, 2, posture));
    }

    /// <summary>
    /// A party too far out for its food turns around for that reason and no other,
    /// and the reason is what makes the return legible rather than a generic failure.
    /// </summary>
    [Fact]
    public void APartyTooFarOutForItsFoodTurnsBackForFood()
    {
        Expedition expedition = OutboundWithOneRation(
            positionX: 2 * GameClock.TicksPerInGameDay * CityTravel.WalkPixelsPerTick);

        Assert.False(expedition.CanStillReturnFed);
        Assert.True(expedition.ReachObjectiveAndBeginReturn(
            currentTick: 10,
            objectiveDistancePx: 1_000,
            ExpeditionTurnaroundReason.SuppliesLow));

        Assert.Equal(ExpeditionTurnaroundReason.SuppliesLow, expedition.TurnaroundReason);
        // It turned around where it stood. Clamping it to the objective would have
        // moved it outward for free, which is the last thing a hungry party needs.
        Assert.Equal(expedition.PositionX, expedition.TurnaroundPositionX);
        Assert.True(expedition.PositionX > 1_000);
    }

    /// <summary>
    /// A route carrying no supply is not answering the question at all: the authored
    /// trail departs with none by contract and must never be turned back for it.
    /// </summary>
    [Fact]
    public void ARouteWithNoSupplyIsNeverTurnedBackForFood()
    {
        (CityWorld world, ExpeditionId expeditionId) =
            Combat.ExpeditionCombatSessionIntegrationTests.StartSpiritTrail();
        Expedition expedition = world.Expeditions[expeditionId];
        Assert.Equal(0, expedition.SupplyAmount);

        TestHelpers.AdvanceUntilExpeditionSettles(world, expeditionId);

        Assert.True(expedition.CanStillReturnFed);
        Assert.Equal(ExpeditionTurnaroundReason.ObjectiveMet, expedition.TurnaroundReason);
    }

    /// <summary>
    /// Being away is what costs food — walking, fighting or waiting — so the count is
    /// member-ticks and it survives a save exactly, without a floating-point tail.
    /// </summary>
    [Fact]
    public void RationsAreCountedInMemberTicksAndRoundTripExactly()
    {
        (CityWorld world, ExpeditionId expeditionId) =
            Combat.ExpeditionCombatSessionIntegrationTests.StartSpiritTrail();
        for (int i = 0; i < 25; i++) world.AdvanceWorldTick();
        Expedition expedition = world.Expeditions[expeditionId];

        Assert.Equal(25 * expedition.MemberIds.Count, expedition.MemberTicksAway);
        Assert.Equal(
            expedition.MemberTicksAway / (double)GameClock.TicksPerInGameDay,
            expedition.SuppliesConsumed);

        CityWorld restored = WorldPersistence.FromSave(
            WorldPersistence.DeserializeFromJson(
                WorldPersistence.SerializeToJson(WorldPersistence.Capture(world))));

        Assert.Equal(
            expedition.MemberTicksAway,
            restored.Expeditions[expeditionId].MemberTicksAway);
    }

    /// <summary>
    /// And a batched offline catch-up eats exactly what a live session eats. An
    /// earlier version accumulated rations as a double and the two disagreed in the
    /// sixteenth decimal, which is still a divergence.
    /// </summary>
    [Fact]
    public void AnOfflineCatchUpEatsExactlyWhatALiveSessionEats()
    {
        (CityWorld live, ExpeditionId expeditionId) =
            Combat.ExpeditionCombatSessionIntegrationTests.StartSpiritTrail();
        CityWorld offline = WorldPersistence.FromSave(WorldPersistence.Capture(live));

        for (int i = 0; i < 90; i++) live.AdvanceWorldTick();
        WorldTimeAdvance.Advance(offline, 90);

        Assert.Equal(
            live.Expeditions[expeditionId].MemberTicksAway,
            offline.Expeditions[expeditionId].MemberTicksAway);
    }

    /// <summary>
    /// On today's routes the thing that ends a sortie is the objective: it fills its bag
    /// long before the food runs low. Asserted rather than assumed, so the day the food
    /// starts to matter, it is visible.
    /// </summary>
    [Fact]
    public void OnTodaysRoutesTheObjectiveIsMetLongBeforeTheFoodRunsOut()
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

        TestHelpers.AdvanceUntilExpeditionSettles(world, expedition.Id);

        Assert.NotEqual(ExpeditionTurnaroundReason.SuppliesLow, expedition.TurnaroundReason);
        Assert.True(
            expedition.SuppliesConsumed < 0.2 * expedition.SupplyAmount,
            $"The sortie ate {expedition.SuppliesConsumed:F3} of {expedition.SupplyAmount} rations: "
                + "supplies have started to bite, so the balance note in "
                + "docs/systems/expeditions.md is out of date.");
    }

    private static Expedition OutboundWithOneRation(double positionX) => new(
        new ExpeditionId(1),
        "Route",
        [new CitizenId(1)],
        startTick: 0,
        estimatedArrivalTick: 100,
        ExpeditionSupplyRequirement.Required(ResourceType.Food, 1),
        ExpeditionReward.Supplies(ResourceType.Wood, 4),
        reservationId: new ResourceReservationId(1),
        positionX: positionX);

    /// <summary>
    /// The posture is the policy and the squadron applies it, so a cautious party turns for
    /// home before a bold one standing in the same place with the same food.
    /// </summary>
    [Fact]
    public void ACautiousPartyTurnsBackSoonerThanABoldOne()
    {
        // Same position, same supplies, same size: the only difference is the orders.
        const double supplies = 0.5;
        const int members = 1;
        double positionX = 0.28 * GameClock.TicksPerInGameDay * CityTravel.WalkPixelsPerTick;

        bool boldPressesOn = ExpeditionSupplyRules.CanStillReturn(
            supplies,
            positionX,
            members,
            ExpeditionRetreatPosture.ContinueAfterSetback);
        bool cautiousTurns = !ExpeditionSupplyRules.CanStillReturn(
            supplies,
            positionX,
            members,
            ExpeditionRetreatPosture.RetreatAfterSetback);

        Assert.True(boldPressesOn, "a bold party keeps the thinner cushion and goes on.");
        Assert.True(cautiousTurns, "a cautious party keeps the fatter one and turns.");
    }

    [Fact]
    public void BothMarginsAreTheBaseOneScaledAndNeitherIsZero()
    {
        // The relationship is the statement, so the two values must stay tied to the base
        // rather than drifting into a pair of unrelated magnitudes.
        double bold = ExpeditionSupplyRules.ReturnMarginFor(
            ExpeditionRetreatPosture.ContinueAfterSetback);
        double cautious = ExpeditionSupplyRules.ReturnMarginFor(
            ExpeditionRetreatPosture.RetreatAfterSetback);

        Assert.Equal(ExpeditionSupplyRules.ReturnMarginRations / 2, bold);
        Assert.Equal(ExpeditionSupplyRules.ReturnMarginRations * 2, cautious);
        // Zero would not be caution, it would be arithmetic: turning at the exact moment
        // the last mouthful covers the last step.
        Assert.True(bold > 0);
    }
}
