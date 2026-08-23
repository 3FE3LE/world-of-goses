using System.Linq;
using WorldofGoses.Domain;
using WorldofGoses.Domain.Combat;
using Xunit;
using Xunit.Abstractions;

namespace WorldofGoses.Tests.Combat;

/// <summary>
/// One combat model, whatever the road. The three facts #91 turns on: an ordinary sortie's
/// meeting is fought by the same engine as the authored one, a fight's length is the fight's
/// own, and a multi-day catch-up still batches around the fights it has to run.
/// </summary>
public sealed class UnifiedCombatResolutionTests
{
    private readonly ITestOutputHelper _output;

    public UnifiedCombatResolutionTests(ITestOutputHelper output) => _output = output;

    /// <summary>
    /// A gathering sortie meets something and fights it with the model. Before #91 this
    /// route was charged a flat twenty ticks and never touched the model at all.
    /// </summary>
    [Fact]
    public void AGatheringSortieFightsWithTheSameModelAsTheAuthoredRoute()
    {
        // Sorties until one of them actually meets something: the road is diced, so an
        // errand that walks home empty-handed and unbothered is a normal outcome and not
        // the one this test is about.
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();
        (ExpeditionId expeditionId, CombatSessionSnapshot? fight) = DispatchUntilSomethingIsMet(world);

        Assert.NotNull(fight);
        Assert.Equal(ExpeditionPhase.Encounter, world.Expeditions[expeditionId].Phase);
        Assert.NotEqual(
            ResourceOpportunityKind.SpiritTrailSearch,
            world.Expeditions[expeditionId].ResourceOpportunityKind);
        // The party and its enemies are real combatants, not a score: the same shape the
        // authored encounter has always had.
        Assert.NotEmpty(fight!.Party);
        Assert.NotEmpty(fight.Enemies);
        Assert.All(fight.Party, member => Assert.NotNull(member.CitizenId));
    }

    /// <summary>
    /// The length of a fight, explained one step at a time: the road is charged the number
    /// of steps the engine took, and nothing else decides it.
    /// </summary>
    [Fact]
    public void AFightsLengthIsTheNumberOfStepsItTook()
    {
        CityWorld world = TestHelpers.NewHeroWorld();
        world.SeedStartingForests();
        world.GatherWood(new BuildingId(100), 2);
        ExpeditionStartResult started = world.StartExpedition(
            ExpeditionRequest.Reconnaissance(world.Hero!.Id));
        Assert.True(started.IsSuccess);
        ExpeditionId expeditionId = started.ExpeditionId!.Value;

        int safety = 4000;
        while (world.GetCombatSessionSnapshot(expeditionId) is null && safety-- > 0)
        {
            world.AdvanceWorldTick();
        }
        Assert.True(safety > 0, "the party never reached its encounter");
        int startedFightingAt = world.CurrentTick;

        // One world tick, one combat step, and every step is a line of the fight's own log.
        int steps = 0;
        int loggedBefore = 0;
        while (world.Expeditions[expeditionId].EncounterOutcome is null)
        {
            world.AdvanceWorldTick();
            steps++;
            CombatSessionSnapshot snapshot = world.GetCombatSessionSnapshot(expeditionId)!;
            _output.WriteLine(
                $"tick {world.CurrentTick} · step {snapshot.Step} · "
                + $"{snapshot.Log.Count - loggedBefore} new log entries · "
                + $"enemies left {snapshot.EnemyCount}");
            loggedBefore = snapshot.Log.Count;
            Assert.Equal(steps, snapshot.Step);
        }

        Expedition expedition = world.Expeditions[expeditionId];
        CombatSessionSnapshot resolved = world.GetCombatSessionSnapshot(expeditionId)!;
        ExpeditionTimeEvent charge = Assert.Single(
            expedition.TimeEvents,
            entry => entry.Kind == ExpeditionTimeEventKind.Encounter);

        _output.WriteLine(
            $"The fight ran {resolved.Step} steps, the party stood still for "
            + $"{world.CurrentTick - startedFightingAt} ticks, and the road was charged "
            + $"{charge.Ticks}.");

        // The three numbers are one number. That is the whole claim: no constant sits
        // between the fight and what it costs the journey.
        Assert.Equal(resolved.Step, steps);
        Assert.Equal(steps, world.CurrentTick - startedFightingAt);
        Assert.Equal(steps, charge.Ticks);
        Assert.NotEqual(CombatOutcome.InProgress, resolved.Outcome);
    }

    /// <summary>
    /// A catch-up over several days, with a party out on the road meeting things, still
    /// batches: the fights are advanced for real inside the batches instead of forcing the
    /// whole world onto stepped ticks.
    /// </summary>
    /// <remarks>
    /// Measured, not asserted at a fixed number — the share depends on how many fights the
    /// road happens to roll. The floor is deliberately low enough to be about the shape
    /// (most of a week is batched) rather than about today's dice.
    /// </remarks>
    [Fact]
    public void AMultiDayCatchUpWithFightsOnTheRoadStillBatches()
    {
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();
        (ExpeditionId expeditionId, _) = DispatchUntilSomethingIsMet(world);

        int days = 3;
        WorldTimeAdvance.Result advance =
            WorldTimeAdvance.Advance(world, days * GameClock.TicksPerInGameDay);
        int total = advance.BatchedTicks + advance.SteppedTicks;
        Expedition expedition = world.Expeditions[expeditionId];
        int fights = expedition.TimeEvents.Count(e => e.Kind == ExpeditionTimeEventKind.Encounter);
        _output.WriteLine(
            $"{days} days with a party on the road: {advance.BatchedTicks} batched, "
            + $"{advance.SteppedTicks} stepped ({advance.BatchedTicks / (double)total:P1} batched), "
            + $"{fights} fights fought inside the catch-up.");

        Assert.Equal(days * GameClock.TicksPerInGameDay, total);
        Assert.True(fights > 0, "the catch-up never had a fight to advance");
        Assert.True(
            advance.BatchedTicks > total * 0.5,
            $"a multi-day catch-up fell back to stepped ticks: {advance.SteppedTicks} of {total}.");
    }

    /// <summary>
    /// Dispatches material sorties until one walks into something, and answers with that
    /// expedition and the fight it is standing in.
    /// </summary>
    private static (ExpeditionId ExpeditionId, CombatSessionSnapshot? Fight)
        DispatchUntilSomethingIsMet(CityWorld world)
    {
        for (int attempt = 0; attempt < 12; attempt++)
        {
            FightDurationProbe.RestockForOneDispatch(world);
            ResourceOpportunity? opportunity = FightDurationProbe.FirstMaterialOpportunity(world);
            Assert.NotNull(opportunity);
            while (!world.Hero!.CanJoinExpedition) world.AdvanceWorldTick();
            ExpeditionStartResult started = world.StartResourceExpedition(
                opportunity!.Id,
                new[] { world.Hero!.Id },
                ExpeditionRetreatPosture.ContinueAfterSetback);
            Assert.True(started.IsSuccess, started.Outcome.ToString());
            ExpeditionId expeditionId = started.ExpeditionId!.Value;

            int safety = 40000;
            while (safety-- > 0)
            {
                if (world.Expeditions[expeditionId].Status != ExpeditionStatus.Active) break;
                world.AdvanceWorldTick();
                if (world.GetCombatSessionSnapshot(expeditionId) is not CombatSessionSnapshot fight)
                {
                    continue;
                }
                return (expeditionId, fight);
            }
        }
        Assert.Fail("twelve sorties in a row met nothing at all; the encounter roll changed shape");
        return default;
    }
}
