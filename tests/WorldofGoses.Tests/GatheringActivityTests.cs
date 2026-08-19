using System.Linq;
using WorldofGoses.Domain;
using WorldofGoses.Persistence;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// Gathering is an activity with a duration, not a moment. It used to be resolved by
/// the view on the tick the sprite arrived, with the amount written at the call site,
/// so building and gathering read as different kinds of thing and the walk got blamed
/// for a cost the activity was not paying.
/// </summary>
public sealed class GatheringActivityTests
{
    [Fact]
    public void AnOrderStartsWorkAndDeliversNothingYet()
    {
        CityWorld world = NewForestWorld();
        int patchId = FirstForest(world).Id;
        int storedBefore = world.Resources.Total(ResourceType.Branches);

        GatheringStartResult started = world.TryStartGathering(patchId, unitId: 0, amount: 2);

        Assert.True(started.IsSuccess, started.Outcome.ToString());
        GatheringTask task = Assert.Single(world.GatheringTasks);
        Assert.Equal(0, task.Progress);
        Assert.Equal(GatheringRules.RequiredWorkFor(2), task.RequiredWork);
        // Nothing has been taken and nothing has been credited: the resource leaves the
        // ground when the work is done, not when the order is given.
        Assert.Equal(storedBefore, world.Resources.Total(ResourceType.Branches));
        Assert.Equal(NaturalResourceRegrowth.UnitCapacity, FirstForest(world).UnitReserves[0]);
    }

    [Fact]
    public void TheStoreIsCreditedOnlyWhenTheWorkIsDone()
    {
        CityWorld world = NewForestWorld();
        int patchId = FirstForest(world).Id;
        Assert.True(world.TryStartGathering(patchId, unitId: 0, amount: 2).IsSuccess);
        int required = GatheringRules.RequiredWorkFor(2);

        for (int tick = 0; tick < required - 1; tick++) world.AdvanceWorldTick();
        Assert.Equal(0, world.Resources.Total(ResourceType.Branches));
        Assert.NotEmpty(world.GatheringTasks);

        world.AdvanceWorldTick();

        Assert.Empty(world.GatheringTasks);
        Assert.Equal(2, world.Resources.Total(ResourceType.Branches));
        Assert.Equal(0, FirstForest(world).UnitReserves[0]);
    }

    [Fact]
    public void TheCommitmentIsExclusiveWhileTheyWork()
    {
        CityWorld world = NewForestWorld();
        int patchId = FirstForest(world).Id;

        Assert.True(world.TryStartGathering(patchId, unitId: 0, amount: 2).IsSuccess);

        // A citizen does one thing at a time, and gathering goes through the same
        // exclusive commitment as everything else rather than living in the gap.
        Assert.Equal(CitizenCommitmentKind.Gathering, world.Hero!.Commitment.Kind);
        Assert.Equal(patchId, world.Hero.Commitment.EntityId);
        Assert.Equal(
            GatheringStartOutcome.CitizenCommitted,
            world.TryStartGathering(patchId, unitId: 1, amount: 1).Outcome);
    }

    [Fact]
    public void FinishingTheWorkGivesThemBackToTheCity()
    {
        CityWorld world = NewForestWorld();
        int patchId = FirstForest(world).Id;
        Assert.True(world.TryStartGathering(patchId, unitId: 0, amount: 1).IsSuccess);

        AdvanceUntilIdle(world);

        Assert.True(world.Hero!.Commitment.IsAvailable);
    }

    [Fact]
    public void CallingItOffReleasesThemAndLosesTheWork()
    {
        CityWorld world = NewForestWorld();
        int patchId = FirstForest(world).Id;
        Assert.True(world.TryStartGathering(patchId, unitId: 0, amount: 2).IsSuccess);
        world.AdvanceWorldTick();

        Assert.True(world.TryCancelGathering(world.Hero!.Id));

        Assert.Empty(world.GatheringTasks);
        Assert.True(world.Hero.Commitment.IsAvailable);
        // Nothing was taken, so nothing was banked: half a gather is not half a resource.
        Assert.Equal(0, world.Resources.Total(ResourceType.Branches));
        Assert.Equal(NaturalResourceRegrowth.UnitCapacity, FirstForest(world).UnitReserves[0]);
    }

    [Fact]
    public void AnOrderForAnEmptyUnitIsRefusedWithoutCommittingAnyone()
    {
        CityWorld world = NewForestWorld();
        NaturalResourcePatch forest = FirstForest(world);
        world.GatherFromPatch(forest.Id, unitId: 0, amount: NaturalResourceRegrowth.UnitCapacity);

        GatheringStartResult refused = world.TryStartGathering(forest.Id, unitId: 0, amount: 1);

        Assert.False(refused.IsSuccess);
        Assert.True(world.Hero!.Commitment.IsAvailable);
        Assert.Empty(world.GatheringTasks);
    }

    [Fact]
    public void AnOrderBeyondOneVisitIsRefused()
    {
        CityWorld world = NewForestWorld();
        int patchId = FirstForest(world).Id;

        Assert.Equal(
            GatheringStartOutcome.AmountRefused,
            world.TryStartGathering(
                patchId,
                unitId: 0,
                amount: GatheringRules.MaximumAmountPerOrder + 1).Outcome);
        Assert.Equal(
            GatheringStartOutcome.AmountRefused,
            world.TryStartGathering(patchId, unitId: 0, amount: 0).Outcome);
    }

    [Fact]
    public void ClosingTheGameHalfwayThroughDoesNotLoseTheGather()
    {
        CityWorld world = NewForestWorld();
        int patchId = FirstForest(world).Id;
        Assert.True(world.TryStartGathering(patchId, unitId: 0, amount: 2).IsSuccess);
        world.AdvanceWorldTick();
        world.AdvanceWorldTick();
        int progressBefore = world.GatheringTasks.Single().Progress;

        CityWorld reloaded = WorldPersistence.FromSave(
            WorldPersistence.DeserializeFromJson(
                WorldPersistence.SerializeToJson(WorldPersistence.Capture(world))));

        GatheringTask restored = Assert.Single(reloaded.GatheringTasks);
        Assert.Equal(progressBefore, restored.Progress);
        Assert.Equal(patchId, restored.PatchId);
        Assert.Equal(2, restored.TargetAmount);
        // And the person is still busy: a restored task whose citizen was free would let
        // the city hand them a second job.
        Assert.Equal(CitizenCommitmentKind.Gathering, reloaded.Hero!.Commitment.Kind);
    }

    [Fact]
    public void ABatchedCatchUpFinishesWhatALiveSessionWouldHave()
    {
        CityWorld source = NewForestWorld();
        int patchId = FirstForest(source).Id;
        Assert.True(source.TryStartGathering(patchId, unitId: 0, amount: 2).IsSuccess);
        WorldSave save = WorldPersistence.Capture(source);
        CityWorld live = WorldPersistence.FromSave(save);
        CityWorld offline = WorldPersistence.FromSave(save);
        int span = GatheringRules.RequiredWorkFor(2) + 5;

        for (int tick = 0; tick < span; tick++) live.AdvanceWorldTick();
        WorldTimeAdvance.Advance(offline, span);

        Assert.Equal(
            live.Resources.Total(ResourceType.Branches),
            offline.Resources.Total(ResourceType.Branches));
        Assert.Equal(
            live.NaturalResourcePatches[patchId].UnitReserves,
            offline.NaturalResourcePatches[patchId].UnitReserves);
        Assert.Empty(offline.GatheringTasks);
    }

    [Fact]
    public void TheCityCountsGatheringAsWork()
    {
        CityWorld world = NewForestWorld();
        int patchId = FirstForest(world).Id;
        Assert.True(world.TryStartGathering(patchId, unitId: 0, amount: 2).IsSuccess);

        CitizenRoutineSnapshot? routine = world.GetCitizenRoutine(world.Hero!.Id);

        // Leaving them off the count made gathering look free next to a workshop shift.
        Assert.NotNull(routine);
        Assert.Equal(CitizenRoutineActivity.Gathering, routine!.Activity);
    }

    /// <summary>
    /// A world with ground resources seeded. Branches rather than wood on purpose: wood
    /// needs an axe, and this file is about the activity, not about the tool gate.
    /// </summary>
    private static CityWorld NewForestWorld()
    {
        CityWorld world = TestHelpers.NewHeroWorld();
        world.SeedStartingOpportunities();
        return world;
    }

    private static NaturalResourcePatch FirstForest(CityWorld world) =>
        world.NaturalResourcePatches.Values.First(
            patch => patch.ResourceType == ResourceType.Branches);

    private static void AdvanceUntilIdle(CityWorld world)
    {
        int safety = GatheringRules.RequiredWorkFor(GatheringRules.MaximumAmountPerOrder) + 10;
        while (safety-- > 0 && world.GatheringTasks.Count > 0) world.AdvanceWorldTick();
    }
}
