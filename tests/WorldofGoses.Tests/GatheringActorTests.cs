using System.Linq;
using WorldofGoses.Domain;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// Who does the work is a question the caller may answer. Until DEC-0037 it could not:
/// <c>CityWorld.TryStartGathering</c> resolved the worker as <c>Hero</c> and there was no
/// parameter to say otherwise, so a city with three people still sent the founder to every
/// tree. The founder answering when nobody is named stays — a city of one should not have
/// to nominate its only pair of hands — but it is a convenience now rather than the only
/// possibility.
/// </summary>
public sealed class GatheringActorTests
{
    [Fact]
    public void ANamedCitizenWorksTheTreeAndTheFounderStaysFree()
    {
        CityWorld world = NewForestWorldWithNeighbour(out CitizenId neighbour);
        int patchId = FirstForest(world).Id;

        GatheringStartResult started =
            world.TryStartGathering(patchId, unitId: 0, amount: 2, gatherer: neighbour);

        Assert.True(started.IsSuccess, started.Outcome.ToString());
        GatheringTask task = Assert.Single(world.GatheringTasks);
        Assert.Equal(neighbour, task.CitizenId);
        Assert.NotEqual(world.Hero!.Id, task.CitizenId);
        Assert.Null(world.GatheringTaskFor(world.Hero!.Id));
    }

    /// <summary>
    /// The founder is not required to be idle for someone else to work, which is the whole
    /// point of the city not stopping when he leaves.
    /// </summary>
    [Fact]
    public void TwoCitizensWorkTwoUnitsAtTheSameTime()
    {
        CityWorld world = NewForestWorldWithNeighbour(out CitizenId neighbour);
        int patchId = FirstForest(world).Id;

        Assert.True(
            world.TryStartGathering(patchId, unitId: 0, amount: 1).IsSuccess);
        Assert.True(
            world.TryStartGathering(patchId, unitId: 1, amount: 1, gatherer: neighbour)
                .IsSuccess);

        Assert.Equal(2, world.GatheringTasks.Count);
        Assert.NotNull(world.GatheringTaskFor(world.Hero!.Id));
        Assert.NotNull(world.GatheringTaskFor(neighbour));
    }

    /// <summary>
    /// A name this city does not know is a refusal, never a quiet substitution. Falling
    /// back to the founder here would mean the game acted as somebody the player did not
    /// choose, which is the exact confusion the explicit parameter exists to remove.
    /// </summary>
    [Fact]
    public void AStrangerIsRefusedRatherThanReplacedByTheFounder()
    {
        CityWorld world = NewForestWorldWithNeighbour(out _);
        int patchId = FirstForest(world).Id;

        GatheringStartResult refused = world.TryStartGathering(
            patchId, unitId: 0, amount: 2, gatherer: new CitizenId(4242));

        Assert.Equal(GatheringStartOutcome.CitizenUnavailable, refused.Outcome);
        Assert.Empty(world.GatheringTasks);
    }

    /// <summary>
    /// The convenience a city of one is entitled to: with nobody named, the founder goes.
    /// Every existing caller relies on this, which is why the parameter is optional.
    /// </summary>
    [Fact]
    public void WithNobodyNamedTheFounderGoes()
    {
        CityWorld world = NewForestWorldWithNeighbour(out _);
        int patchId = FirstForest(world).Id;

        Assert.True(world.TryStartGathering(patchId, unitId: 0, amount: 2).IsSuccess);

        GatheringTask task = Assert.Single(world.GatheringTasks);
        Assert.Equal(world.Hero!.Id, task.CitizenId);
    }

    /// <summary>
    /// Availability is asked about the person who would do the work, not about the founder.
    /// The query used to answer for the hero whoever was asked about, so a UI that offered
    /// the action to a second citizen would have been reading the founder's state.
    /// </summary>
    [Fact]
    public void AvailabilityAnswersAboutTheNamedCitizen()
    {
        CityWorld world = NewForestWorldWithNeighbour(out CitizenId neighbour);
        int patchId = FirstForest(world).Id;

        // Commit the neighbour, leave the founder free, then ask about each of them.
        Assert.True(
            world.TryStartGathering(patchId, unitId: 0, amount: 1, gatherer: neighbour)
                .IsSuccess);

        Assert.True(
            world.NaturalResourceGatherAvailability(patchId, unitId: 1).CanGather,
            "the founder is idle, so the founder can still be sent");
        Assert.False(
            world.NaturalResourceGatherAvailability(patchId, unitId: 1, gatherer: neighbour)
                .CanGather,
            "the neighbour is already working and cannot take a second order");
    }

    private static CityWorld NewForestWorldWithNeighbour(out CitizenId neighbour)
    {
        CityWorld world = TestHelpers.NewHeroWorld();
        world.SeedStartingOpportunities();
        Citizen resident = TestHelpers.NewCitizen(701);
        world.RegisterCitizen(resident);
        neighbour = resident.Id;
        return world;
    }

    private static NaturalResourcePatch FirstForest(CityWorld world) =>
        world.NaturalResourcePatches.Values.First(
            patch => patch.ResourceType == ResourceType.Branches);
}
