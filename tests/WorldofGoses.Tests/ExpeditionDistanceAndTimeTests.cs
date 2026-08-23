using System.Linq;
using WorldofGoses.Domain;
using WorldofGoses.Persistence;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// Distance and time are independent variables (DEC-0025). The whole journey is
/// displacement the party actually produces: position rises walking out, falls
/// walking home, and the arrival is whatever tick the last pixel falls on. How long
/// a leg takes belongs to the pace it is walked at and to what happens on it — a leg
/// out costing 150 ticks obliges the leg home to nothing, and no expedition carries
/// a duration anyone can hold it to.
/// </summary>
public sealed class ExpeditionDistanceAndTimeTests
{
    /// <summary>
    /// The way out is walked, not interpolated: one tick of walking is one tick of
    /// pace, from the city gate onwards.
    /// </summary>
    [Fact]
    public void TheWayOutIsWalkedAtTheWalkingPace()
    {
        (CityWorld world, ExpeditionId expeditionId) =
            Combat.ExpeditionCombatSessionIntegrationTests.StartSpiritTrail();
        Expedition expedition = world.Expeditions[expeditionId];
        Assert.Equal(0, expedition.PositionX);

        for (int step = 1; step <= 10; step++)
        {
            world.AdvanceWorldTick();
            Assert.Equal(step * CityTravel.WalkPixelsPerTick, expedition.PositionX, 6);
            Assert.Equal(
                expedition.PositionX,
                ExpeditionTiming.TravelPositionX(expedition, world.CurrentTick),
                6);
        }
    }

    /// <summary>
    /// A party standing still fighting does not get closer to anything. The fight
    /// costs time and no distance, which is the whole reason the two are separate
    /// variables.
    /// </summary>
    [Fact]
    public void AFightCostsTimeAndNoDistance()
    {
        (CityWorld world, ExpeditionId expeditionId) =
            Combat.ExpeditionCombatSessionIntegrationTests.StartSpiritTrail();
        Expedition expedition = world.Expeditions[expeditionId];

        while (expedition.Phase == ExpeditionPhase.Outbound) world.AdvanceWorldTick();

        Assert.Equal(ExpeditionPhase.Encounter, expedition.Phase);
        double heldAt = expedition.PositionX;
        Assert.Equal(ExpeditionTiming.EncounterDistancePx(expedition), heldAt, 0);

        int ticksFighting = 0;
        while (expedition.Phase == ExpeditionPhase.Encounter)
        {
            world.AdvanceWorldTick();
            ticksFighting++;
            Assert.Equal(heldAt, expedition.PositionX, 6);
        }

        Assert.True(ticksFighting > 0, "The observable encounter should span world ticks.");
        Assert.Equal(
            ticksFighting,
            expedition.TimeEvents
                .Where(entry => entry.Kind == ExpeditionTimeEventKind.Encounter)
                .Sum(entry => entry.Ticks));
    }

    /// <summary>
    /// The turn hands the way home a distance and nothing else: the party is already
    /// standing at the depth it reached.
    /// </summary>
    [Fact]
    public void ATurnOwesBackTheDepthItReached()
    {
        (CityWorld world, Expedition expedition) = RetreatedExpedition();

        Assert.True(expedition.HasTurnedAround);
        Assert.Equal(expedition.PositionX, expedition.TurnaroundPositionX);
        Assert.True(expedition.PositionX > 0);
        Assert.False(expedition.HasWalkedHome);
        _ = world;
    }

    /// <summary>
    /// The rule stated as an experiment: the same distance, spent at two different
    /// rates, costs two different amounts of time. Nothing about the way out is
    /// consulted by either.
    /// </summary>
    [Fact]
    public void TheSameDistanceHomeCanCostCompletelyDifferentTime()
    {
        Expedition slow = TurnedAroundAt(9600);
        Expedition fast = TurnedAroundAt(9600);

        int slowTicks = 0;
        while (!slow.HasWalkedHome)
        {
            slow.AdvanceWalk(64);
            slowTicks++;
        }

        int fastTicks = 0;
        while (!fast.HasWalkedHome)
        {
            fast.AdvanceWalk(480);
            fastTicks++;
        }

        Assert.Equal(slow.TurnaroundPositionX, fast.TurnaroundPositionX);
        Assert.Equal(150, slowTicks);
        Assert.Equal(20, fastTicks);
    }

    /// <summary>
    /// The party is walking on every tick of the way home. A tick where the position
    /// does not fall is the frozen wait this model removed.
    /// </summary>
    [Fact]
    public void ARetreatingPartyNeverStandsStill()
    {
        (CityWorld world, Expedition expedition) = RetreatedExpedition();

        double previous = expedition.PositionX;
        while (!expedition.HasWalkedHome)
        {
            world.AdvanceWorldTick();
            Assert.True(
                expedition.PositionX < previous,
                $"Tick {world.CurrentTick}: held at {expedition.PositionX} px instead of walking.");
            Assert.Equal(previous - CityTravel.WalkPixelsPerTick, expedition.PositionX, 6);
            previous = expedition.PositionX;
        }

        Assert.Equal(ExpeditionTiming.CityPositionX, previous, 6);
    }

    /// <summary>
    /// And it arrives by running out of distance, not by reaching a tick somebody
    /// wrote down — for a retreat, far short of the length it was dispatched with.
    /// </summary>
    [Fact]
    public void ARetreatResolvesWhenItsDistanceRunsOut()
    {
        (CityWorld world, Expedition expedition) = RetreatedExpedition();
        int dispatchDuration = expedition.DispatchEstimateTick - expedition.StartTick;

        while (expedition.Status == ExpeditionStatus.Active)
        {
            Assert.False(expedition.HasWalkedHome);
            world.AdvanceWorldTick();
        }

        Assert.Equal(ExpeditionStatus.Retreated, expedition.Status);
        Assert.Equal(ExpeditionPhase.Resolved, expedition.Phase);
        Assert.Equal(0, expedition.PositionX);
        Assert.True(
            world.CurrentTick - expedition.StartTick < dispatchDuration,
            "A retreat cannot take as long as the full route it never completed.");
    }

    /// <summary>
    /// The authored route is unchanged where it should be: it walks its declared
    /// length and back, and the only thing that made it longer is what the road
    /// charged.
    /// </summary>
    [Fact]
    public void TheSpiritTrailStillWalksItsDeclaredLength()
    {
        (CityWorld world, ExpeditionId expeditionId) =
            Combat.ExpeditionCombatSessionIntegrationTests.StartSpiritTrail();
        Expedition expedition = world.Expeditions[expeditionId];
        int start = expedition.StartTick;

        TestHelpers.AdvanceUntilExpeditionSettles(world, expeditionId);

        int walked = (int)(ExpeditionTiming.SpiritTrailLengthPx / CityTravel.WalkPixelsPerTick);
        Assert.Equal(
            walked + expedition.EstimateDeltaTicks,
            world.CurrentTick - start);
        Assert.Equal(
            ExpeditionTiming.SpiritTrailObjectivePositionX,
            expedition.TurnaroundPositionX);
    }

    /// <summary>
    /// Position is persisted state, not something recomputed from a clock on load: a
    /// save resumes the same walk from the same pixel.
    /// </summary>
    [Fact]
    public void PositionRoundTripsThroughASave()
    {
        (CityWorld world, Expedition expedition) = RetreatedExpedition();
        world.AdvanceWorldTick();
        world.AdvanceWorldTick();

        CityWorld restored = WorldPersistence.FromSave(
            WorldPersistence.DeserializeFromJson(
                WorldPersistence.SerializeToJson(WorldPersistence.Capture(world))));
        Expedition reloaded = restored.Expeditions[expedition.Id];

        Assert.Equal(expedition.PositionX, reloaded.PositionX);
        Assert.Equal(expedition.HasTurnedAround, reloaded.HasTurnedAround);
        Assert.Equal(expedition.TurnaroundPositionX, reloaded.TurnaroundPositionX);
    }

    /// <summary>
    /// An offline catch-up spends the same pixels a live run does, so it lands where
    /// a live journey would rather than on a clock of its own.
    /// </summary>
    [Fact]
    public void AnOfflineCatchUpSpendsTheSameDistance()
    {
        (CityWorld live, Expedition liveExpedition) = RetreatedExpedition();
        CityWorld offline = WorldPersistence.FromSave(WorldPersistence.Capture(live));
        Expedition offlineExpedition = offline.Expeditions[liveExpedition.Id];

        for (int i = 0; i < 40; i++) live.AdvanceWorldTick();
        WorldTimeAdvance.Advance(offline, 40);

        Assert.Equal(live.CurrentTick, offline.CurrentTick);
        Assert.Equal(liveExpedition.PositionX, offlineExpedition.PositionX);
    }

    /// <summary>
    /// A v37 save stored no position at all, so the migration has to reconstruct the
    /// one the party was already standing at. Writing nothing would put every
    /// expedition in flight back at the city gate.
    /// </summary>
    [Fact]
    public void AV37SaveInFlightKeepsThePositionItWasStandingAt()
    {
        (CityWorld world, ExpeditionId expeditionId) =
            Combat.ExpeditionCombatSessionIntegrationTests.StartSpiritTrail();
        for (int i = 0; i < 40; i++) world.AdvanceWorldTick();
        Expedition live = world.Expeditions[expeditionId];
        double positionBefore = live.PositionX;
        Assert.True(positionBefore > 0);

        WorldSave save = WorldPersistence.Capture(world);
        save.Version = 37;
        foreach (ExpeditionSave stored in save.Expeditions)
        {
            stored.PositionX = 0;
            stored.HasTurnedAround = false;
            stored.TurnaroundPositionX = null;
        }

        CityWorld restored = WorldPersistence.FromSave(WorldPersistence.MigrateToCurrent(save));

        Assert.Equal(positionBefore, restored.Expeditions[expeditionId].PositionX, 0);
    }

    private static Expedition TurnedAroundAt(double positionX)
    {
        var expedition = new Expedition(
            new ExpeditionId(1),
            "Route",
            [new CitizenId(1)],
            startTick: 0,
            estimatedArrivalTick: 100,
            ExpeditionProvisions.None,
            ExpeditionReward.Discovery,
            reservationId: null,
            status: ExpeditionStatus.Active,
            phase: ExpeditionPhase.Returning,
            turnaroundPositionX: positionX,
            positionX: positionX,
            hasTurnedAround: true);
        return expedition;
    }

    private static (CityWorld World, Expedition Expedition) RetreatedExpedition()
    {
        for (int startTick = 0; startTick < 64; startTick++)
        {
            CityWorld world = TestHelpers.NewHeroWorld();
            world.SeedStartingForests();
            world.GatherWood(new BuildingId(100), 2);
            for (int i = 0; i < startTick; i++) world.AdvanceWorldTick();
            Citizen hero = world.Hero!;
            hero.ConsumeStamina(hero.CurrentStamina - 1);
            // A tired party still wins a real fight, so the setback these tests are about needs
            // the lever the fight reads: arriving hurt.
            TestHelpers.LeaveCitizenTooHurtToWin(hero);
            ExpeditionRequest request = ExpeditionRequest.Reconnaissance(
                hero.Id,
                ExpeditionRetreatPosture.RetreatAfterSetback);
            ExpeditionStartResult result = world.StartExpedition(request);
            // Walking to the encounter is not the same as having fought it: the party
            // stands in the fight for as long as it takes, and only then does a
            // setback turn it around.
            TestHelpers.AdvanceUntilEncounterResolves(
                world,
                result.ExpeditionId!.Value,
                stepped: true);
            Expedition expedition = world.Expeditions[result.ExpeditionId!.Value];
            if (expedition.Phase != ExpeditionPhase.Retreating) continue;

            return (world, expedition);
        }
        throw new Xunit.Sdk.XunitException("No deterministic setback vector found.");
    }
}
