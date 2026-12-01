using System.Linq;
using WorldofGoses.Domain;
using WorldofGoses.Persistence;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// What someone leaves behind when they walk out through the gate (#92): a gather
/// is called off and its work lost, a worksite keeps their place and waits for
/// them. Neither may move while they are away.
/// </summary>
public sealed class DepartureLeavesWorkTests
{
    [Fact]
    public void LeavingOnAnExpeditionCallsOffTheGatherAndTheChronicleSaysSo()
    {
        CityWorld world = NewForestWorld();
        NaturalResourcePatch forest = FirstBranches(world);
        Citizen hero = world.Hero!;
        int storedBefore = world.Resources.Total(ResourceType.Branches);
        Assert.True(world.TryStartGathering(forest.Id, unitId: 0, amount: 2).IsSuccess);
        world.AdvanceWorldTick();

        ExpeditionStartResult started = world.StartExpedition(
            ExpeditionRequest.Reconnaissance(hero.Id));

        Assert.True(started.IsSuccess, started.Outcome.ToString());
        Assert.Empty(world.GatheringTasks);
        WorldEvent abandoned = Assert.Single(
            world.Log.Events,
            evt => evt.Kind == WorldEventKind.GatheringAbandoned);
        Assert.Equal(hero.Name, abandoned.SubjectName);
        Assert.Equal((int)ResourceType.Branches, abandoned.Amount);
        Assert.True(WorldEventRetention.IsSignificant(WorldEventKind.GatheringAbandoned));

        TestHelpers.AdvanceUntilExpeditionSettles(world, started.ExpeditionId!.Value, stepped: true);

        // Nothing was credited behind their back and the tree was never touched.
        Assert.Equal(storedBefore, world.Resources.Total(ResourceType.Branches));
        Assert.Equal(NaturalResourceRegrowth.UnitCapacity, FirstBranches(world).UnitReserves[0]);
        Assert.NotEqual(CitizenCommitmentKind.Gathering, hero.Commitment.Kind);
    }

    [Fact]
    public void AGatherWithNobodyDoingItDoesNotAdvance()
    {
        CityWorld world = NewForestWorld();
        NaturalResourcePatch forest = FirstBranches(world);
        Assert.True(world.TryStartGathering(forest.Id, unitId: 0, amount: 2).IsSuccess);
        // Whatever path took the gatherer away, the task is left without anybody on it.
        world.Hero!.RestoreCommitment(CitizenCommitment.None);

        for (int tick = 0; tick < GatheringRules.RequiredWorkFor(2) + 2; tick++)
        {
            world.AdvanceWorldTick();
        }

        Assert.Empty(world.GatheringTasks);
        Assert.Equal(0, world.Resources.Total(ResourceType.Branches));
        Assert.Equal(NaturalResourceRegrowth.UnitCapacity, FirstBranches(world).UnitReserves[0]);
    }

    [Fact]
    public void AWorksitePausesWhileItsBuilderIsAwayAndResumesWhenTheyComeBack()
    {
        CityWorld world = TestHelpers.NewConstructionWorld();
        ConstructionProject project = world.Projects.Values.Single();
        Citizen hero = world.Hero!;
        Assert.Equal(CitizenCommitmentKind.Construction, hero.Commitment.Kind);
        // Fed, so that the only thing that can keep them from the worksite is the road.
        world.Resources.DepositToCityInventory(ResourceType.Food, 50);

        ExpeditionStartResult started = world.StartExpedition(
            ExpeditionRequest.Reconnaissance(hero.Id));
        Assert.True(started.IsSuccess, started.Outcome.ToString());
        int progressAtDeparture = project.Progress;

        TestHelpers.AdvanceUntilExpeditionSettles(world, started.ExpeditionId!.Value, stepped: true);

        // Paused, not cancelled: no work happened, and their place is kept.
        Assert.Equal(progressAtDeparture, project.Progress);
        Assert.Contains(hero.Id, project.AssignedCitizenIds);
        Assert.Equal(CitizenCommitmentKind.Construction, hero.Commitment.Kind);
        Assert.Equal(project.Id, hero.CurrentAssignment);
        Assert.DoesNotContain(world.Log.Events, evt => evt.Kind == WorldEventKind.GatheringAbandoned);

        for (int tick = 0; tick < 4000 && project.Progress == progressAtDeparture; tick++)
        {
            world.AdvanceWorldTick();
        }
        Assert.True(project.Progress > progressAtDeparture, $"never resumed: {hero.Commitment} {hero.CurrentLocation} {hero.VitalStatus} {hero.CurrentStamina} stop={project.StopCause} tick={world.CurrentTick} resume={hero.ResumeWorkNotBeforeTick} prog={project.Progress}/{project.RequiredWork}");
    }

    [Fact]
    public void AWalkUnderWayEndsAtTheGateInsteadOfArrivingMidExpedition()
    {
        CityWorld world = TestHelpers.NewConstructionWorld();
        Citizen hero = world.Hero!;
        hero.SetLocation(CitizenLocation.AtHome);
        hero.BeginTravelToAssignment(world.CurrentTick, travelTicks: 4);

        ExpeditionStartResult started = world.StartExpedition(
            ExpeditionRequest.Reconnaissance(hero.Id));
        Assert.True(started.IsSuccess, started.Outcome.ToString());
        Assert.Null(hero.TransitStartedAtTick);
        Assert.Null(hero.TravelArrivalTick);

        for (int tick = 0; tick < CityTravel.MaximumTravelTicks * 2; tick++)
        {
            world.AdvanceWorldTick();
        }

        Assert.Equal(ExpeditionStatus.Active, world.Expeditions[started.ExpeditionId!.Value].Status);
        Assert.Equal(CitizenCommitmentKind.Expedition, hero.Commitment.Kind);
        Assert.Equal(CitizenLocation.InTransit, hero.CurrentLocation);
    }

    [Fact]
    public void AWorksiteThatFinishesWhileItsBuilderIsAwayLeavesThemOnTheRoad()
    {
        CityWorld world = TestHelpers.NewConstructionWorld(extraCitizens: 1);
        ConstructionProject project = world.Projects.Values.Single();
        Citizen hero = world.Hero!;
        var stayer = new CitizenId(100);
        Assert.True(world.TryAssignToProject(project.Id, stayer).IsSuccess);
        TestHelpers.PlaceAtAssignment(world, stayer);
        ExpeditionStartResult started = world.StartExpedition(
            ExpeditionRequest.Reconnaissance(hero.Id));
        Assert.True(started.IsSuccess, started.Outcome.ToString());
        ExpeditionId expeditionId = started.ExpeditionId!.Value;

        for (int tick = 0; tick < 4000 && world.Projects.ContainsKey(project.Id); tick++)
        {
            world.AdvanceWorldTick();
        }

        Assert.False(world.Projects.ContainsKey(project.Id), "the stayer never finished the worksite");
        Assert.Equal(ExpeditionStatus.Active, world.Expeditions[expeditionId].Status);
        // The order is gone with the worksite; the journey on the road is untouched.
        Assert.Null(hero.WorkOrder);
        Assert.Equal(CitizenCommitmentKind.Expedition, hero.Commitment.Kind);
        Assert.Equal(CitizenLocation.InTransit, hero.CurrentLocation);
        Assert.Null(hero.TransitStartedAtTick);

        TestHelpers.AdvanceUntilExpeditionSettles(world, expeditionId, stepped: true);

        Assert.Equal(CitizenCommitmentKind.None, hero.Commitment.Kind);
        Assert.Equal(CitizenLocation.AtHome, hero.CurrentLocation);
    }

    [Fact]
    public void OfflineCatchUpReachesTheSameWorksiteAsTheLiveSession()
    {
        CityWorld live = TestHelpers.NewConstructionWorld(extraCitizens: 1);
        ConstructionProject liveProject = live.Projects.Values.Single();
        var stayer = new CitizenId(100);
        Assert.True(live.TryAssignToProject(liveProject.Id, stayer).IsSuccess);
        TestHelpers.PlaceAtAssignment(live, stayer);
        Assert.True(live.StartExpedition(ExpeditionRequest.Reconnaissance(live.Hero!.Id)).IsSuccess);
        CityWorld offline = WorldPersistence.FromSave(WorldPersistence.Capture(live));
        const int ticks = 300;

        for (int tick = 0; tick < ticks; tick++) live.AdvanceWorldTick();
        WorldTimeAdvance.Advance(offline, ticks);

        Assert.Equal(live.CurrentTick, offline.CurrentTick);
        Assert.Equal(
            live.GetProject(liveProject.Id)?.Progress,
            offline.GetProject(liveProject.Id)?.Progress);
        Assert.Equal(live.Hero!.Commitment, offline.Hero!.Commitment);
        Assert.Equal(live.Hero.CurrentLocation, offline.Hero.CurrentLocation);
        Assert.Equal(
            live.GetProject(liveProject.Id)?.AssignedCitizenIds.ToArray(),
            offline.GetProject(liveProject.Id)?.AssignedCitizenIds.ToArray());
    }

    [Fact]
    public void DawnDoesNotSendSomeoneOnTheRoadHome()
    {
        CityWorld world = TestHelpers.NewConstructionWorld();
        Citizen hero = world.Hero!;
        Assert.True(world.StartExpedition(ExpeditionRequest.Reconnaissance(hero.Id)).IsSuccess);

        world.MobiliseForDay();

        // At home they would eat the city's food and sleep in its beds while walking
        // the road, and the per-tick path would disagree with the batched one.
        Assert.Equal(CitizenLocation.InTransit, hero.CurrentLocation);
        Assert.Equal(CitizenCommitmentKind.Expedition, hero.Commitment.Kind);
    }

    [Fact]
    public void TakingSomeoneOffAWorksiteWhileTheyAreAwayLeavesThemOnTheRoad()
    {
        CityWorld world = TestHelpers.NewConstructionWorld();
        ConstructionProject project = world.Projects.Values.Single();
        Citizen hero = world.Hero!;
        Assert.True(world.StartExpedition(ExpeditionRequest.Reconnaissance(hero.Id)).IsSuccess);

        Assert.True(world.TryUnassignFromProject(project.Id, hero.Id).IsSuccess);

        Assert.DoesNotContain(hero.Id, project.AssignedCitizenIds);
        Assert.Null(hero.WorkOrder);
        Assert.Equal(CitizenLocation.InTransit, hero.CurrentLocation);
        Assert.Equal(CitizenCommitmentKind.Expedition, hero.Commitment.Kind);
    }

    private static CityWorld NewForestWorld()
    {
        CityWorld world = TestHelpers.ConcludeFirstNight(TestHelpers.NewHeroWorld());
        world.SeedStartingOpportunities();
        return world;
    }

    private static NaturalResourcePatch FirstBranches(CityWorld world) =>
        world.NaturalResourcePatches.Values.First(
            patch => patch.ResourceType == ResourceType.Branches);
}
