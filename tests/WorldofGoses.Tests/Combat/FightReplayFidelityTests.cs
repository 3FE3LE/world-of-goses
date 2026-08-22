using System.Linq;
using WorldofGoses.Domain;
using WorldofGoses.Domain.Combat;
using WorldofGoses.Persistence;
using Xunit;
using Xunit.Abstractions;

namespace WorldofGoses.Tests.Combat;

/// <summary>
/// A fight interrupted by a save and rebuilt from it has to be the same fight. #91's own
/// words: same combat plus same inputs, same result.
/// </summary>
/// <remarks>
/// The session is not serialized. It is rebuilt by replaying the deterministic engine over
/// the persisted step count, which means the combatants are composed again from the citizens
/// — so anything about a citizen that changes while the fight is running changes the fight
/// that gets rebuilt. This is where that is measured rather than assumed.
/// </remarks>
public sealed class FightReplayFidelityTests
{
    private readonly ITestOutputHelper _output;

    public FightReplayFidelityTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void AFightRebuiltFromASaveIsTheSameFight()
    {
        CityWorld world = TestHelpers.NewHeroWorld();
        world.SeedStartingForests();
        world.GatherWood(new BuildingId(100), 2);
        ExpeditionStartResult started = world.StartExpedition(
            ExpeditionRequest.Reconnaissance(world.Hero!.Id));
        Assert.True(started.IsSuccess);
        ExpeditionId expeditionId = started.ExpeditionId!.Value;

        // Into the fight, and a few steps in: a session at step zero would round-trip
        // trivially, and the interesting state is one with history behind it.
        int safety = 4000;
        while (world.GetCombatSessionSnapshot(expeditionId) is null && safety-- > 0)
        {
            world.AdvanceWorldTick();
        }
        Assert.True(safety > 0, "the party never reached its encounter");
        for (int step = 0; step < 3; step++) world.AdvanceWorldTick();

        CombatSessionSnapshot before = world.GetCombatSessionSnapshot(expeditionId)!;
        Assert.True(before.Active, "the fight was over before the save could interrupt it");

        CityWorld reloaded = WorldPersistence.FromSave(
            WorldPersistence.DeserializeFromJson(
                WorldPersistence.SerializeToJson(WorldPersistence.Capture(world))));
        CombatSessionSnapshot after = reloaded.GetCombatSessionSnapshot(expeditionId)!;

        _output.WriteLine($"step {before.Step} → {after.Step}");
        foreach (var pair in before.Party.Zip(after.Party))
        {
            _output.WriteLine(
                $"  {pair.First.DisplayName}: health {pair.First.CurrentHealth:0.###}/"
                + $"{pair.First.MaxHealth:0.###} → {pair.Second.CurrentHealth:0.###}/"
                + $"{pair.Second.MaxHealth:0.###}");
        }
        foreach (var pair in before.Enemies.Zip(after.Enemies))
        {
            _output.WriteLine(
                $"  {pair.First.DisplayName}: health {pair.First.CurrentHealth:0.###} → "
                + $"{pair.Second.CurrentHealth:0.###}");
        }

        Assert.Equal(before.Step, after.Step);
        Assert.Equal(before.Party, after.Party);
        Assert.Equal(before.Enemies, after.Enemies);
        Assert.Equal(
            before.Log.Select(entry => $"{entry.Step}:{entry.Kind}:{entry.ActorId}:{entry.TargetId}"),
            after.Log.Select(entry => $"{entry.Step}:{entry.Kind}:{entry.ActorId}:{entry.TargetId}"));
    }

    /// <summary>
    /// And the whole journey has to take the same time whether or not it was interrupted.
    /// A fight rebuilt slightly differently ends on a different tick, and the road is
    /// charged for exactly the ticks the fight took — so a divergence here is a journey
    /// that comes home late.
    /// </summary>
    [Fact]
    public void AJourneyInterruptedBySavesTakesTheSameTimeAsOneThatWasNot()
    {
        CityWorld seed = TestHelpers.NewHeroWorld();
        seed.SeedStartingForests();
        seed.GatherWood(new BuildingId(100), 2);
        ExpeditionStartResult started = seed.StartExpedition(
            ExpeditionRequest.Reconnaissance(seed.Hero!.Id));
        Assert.True(started.IsSuccess);
        ExpeditionId expeditionId = started.ExpeditionId!.Value;

        CityWorld uninterrupted = RoundTrip(seed);
        CityWorld interrupted = RoundTrip(seed);
        TestHelpers.AdvanceUntilExpeditionSettles(uninterrupted, expeditionId, stepped: true);

        while (interrupted.Expeditions[expeditionId].Status == ExpeditionStatus.Active)
        {
            for (int tick = 0; tick < 5; tick++) interrupted.AdvanceWorldTick();
            interrupted = RoundTrip(interrupted);
        }

        // The tick the party came home, not the tick the loop noticed. A loop that advances
        // in blocks can only notice the arrival at the end of a block, so comparing world
        // clocks measures the block size and not what the reloads cost.
        Assert.Equal(ReturnedAtTick(uninterrupted, expeditionId), ReturnedAtTick(interrupted, expeditionId));
        Assert.Equal(
            uninterrupted.Expeditions[expeditionId].EncounterOutcome,
            interrupted.Expeditions[expeditionId].EncounterOutcome);
        Assert.Equal(
            uninterrupted.Expeditions[expeditionId].TimeEvents.Select(e => $"{e.Kind}:{e.Ticks}@{e.AtTick}"),
            interrupted.Expeditions[expeditionId].TimeEvents.Select(e => $"{e.Kind}:{e.Ticks}@{e.AtTick}"));
    }

    private static int ReturnedAtTick(CityWorld world, ExpeditionId expeditionId) =>
        world.Log.Events
            .Where(evt => evt.Kind == WorldEventKind.ExpeditionReturned
                && evt.Subject.EntityId == expeditionId.Value)
            .Select(evt => evt.Tick)
            .Single();

    private static CityWorld RoundTrip(CityWorld world) =>
        WorldPersistence.FromSave(
            WorldPersistence.DeserializeFromJson(
                WorldPersistence.SerializeToJson(WorldPersistence.Capture(world))));
}
