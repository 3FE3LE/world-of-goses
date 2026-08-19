using System.Collections.Generic;
using System.Linq;
using WorldofGoses.Domain;
using WorldofGoses.Persistence;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// Locks the EG-0 measurement contract
/// (the opening measurement contract). These numbers
/// exist to decide whether the EG-A0 balance hypothesis survives contact with
/// a real run, so a measurement that silently drifts is worse than no
/// measurement at all: it would be used to approve numbers it never actually
/// observed.
/// </summary>
public sealed class EarlyGameMetricsTests
{
    private readonly Xunit.Abstractions.ITestOutputHelper _output;

    public EarlyGameMetricsTests(Xunit.Abstractions.ITestOutputHelper output) =>
        _output = output;

    [Fact]
    public void Gathering_CountsTowardGatheredNotConsumed()
    {
        CityWorld world = TestHelpers.NewHeroWorld();
        world.SeedStartingForests();

        world.GatherWood(new BuildingId(100), 2);

        Assert.Equal(2, world.Metrics.Gathered[ResourceType.Wood]);
        Assert.False(world.Metrics.Consumed.ContainsKey(ResourceType.Wood));
    }

    [Fact]
    public void Spending_CountsTowardConsumed()
    {
        CityWorld world = TestHelpers.NewHeroWorld();
        world.SeedStartingForests();
        world.GatherWood(new BuildingId(100), 4);

        Assert.True(world.Resources.TryConsume(ResourceType.Wood, 3));

        Assert.Equal(4, world.Metrics.Gathered[ResourceType.Wood]);
        Assert.Equal(3, world.Metrics.Consumed[ResourceType.Wood]);
    }

    [Fact]
    public void Reload_DoesNotBookRestoredStockAsFreshlyGathered()
    {
        // The regression that matters most. Restoring re-deposits every stored
        // resource through the same ledger gathering uses, so without an
        // explicit suspension a reload would count the player's whole
        // stockpile as newly gathered — and any future playtest of EG-1+
        // that asks for several relaunches would compound that error every
        // single time.
        CityWorld world = TestHelpers.NewHeroWorld();
        world.SeedStartingForests();
        world.GatherWood(new BuildingId(100), 6);
        int gatheredBefore = world.Metrics.Gathered[ResourceType.Wood];

        WorldSave save = WorldPersistence.Capture(world);
        CityWorld reloaded = WorldPersistence.FromSave(
            WorldPersistence.DeserializeFromJson(
                WorldPersistence.SerializeToJson(save)));

        Assert.Equal(gatheredBefore, reloaded.Metrics.Gathered[ResourceType.Wood]);

        // And the observer must be live again afterwards, or every
        // post-reload session would silently measure nothing.
        reloaded.GatherWood(new BuildingId(100), 2);
        Assert.Equal(
            gatheredBefore + 2,
            reloaded.Metrics.Gathered[ResourceType.Wood]);
    }

    [Fact]
    public void Roundtrip_PreservesEveryMeasuredQuantity()
    {
        var metrics = new EarlyGameMetrics();
        metrics.RecordGathered(ResourceType.Wood, 11);
        metrics.RecordConsumed(ResourceType.Food, 4);
        metrics.RecordFirstShelterCompleted(1234);
        metrics.RecordExpeditionDispatched(2000);
        metrics.RecordExpeditionAbsence(600, 2);
        metrics.SampleDawn(foodStock: 8, residentCount: 2, idleCitizenCount: 1);

        var restored = new EarlyGameMetrics();
        WorldPersistence.RestoreEarlyGameMetrics(
            restored,
            WorldPersistence.CaptureEarlyGameMetrics(metrics));

        Assert.Equal(1234, restored.FirstShelterCompletedAtTick);
        Assert.Equal(2000, restored.FirstExpeditionDispatchedAtTick);
        Assert.Equal(1, restored.ExpeditionsDispatched);
        Assert.Equal(1200, restored.ExpeditionAbsenceTicks);
        Assert.Equal(1, restored.DawnSamples);
        Assert.Equal(1, restored.IdleCitizenDays);
        Assert.Equal(2, restored.ObservedCitizenDays);
        Assert.Equal(40, restored.MinFoodHorizonTenths);
        Assert.Equal(11, restored.Gathered[ResourceType.Wood]);
        Assert.Equal(4, restored.Consumed[ResourceType.Food]);
    }

    [Fact]
    public void MigrateV19ToV20_StartsEmptyRatherThanInventingHistory()
    {
        CityWorld world = TestHelpers.NewHeroWorld();
        WorldSave save = WorldPersistence.Capture(world);
        save.Version = 19;
        save.EarlyGameMetrics = null;

        WorldSave migrated = WorldPersistence.MigrateV19ToV20(save);

        Assert.Equal(20, migrated.Version);
        Assert.NotNull(migrated.EarlyGameMetrics);
        // Zero samples is what marks a city whose opening was never measured.
        // Back-filling plausible numbers here would corrupt the dataset EG-0
        // exists to collect.
        Assert.Equal(0, migrated.EarlyGameMetrics!.DawnSamples);
        Assert.Null(migrated.EarlyGameMetrics.FirstShelterCompletedAtTick);
        Assert.Empty(migrated.EarlyGameMetrics.Gathered);
        // Roll forward through every subsequent migration so the assertion
        // is about the migration chain, not about which schema Validate
        // currently happens to accept. As of EG-1 the next hop is V21.
        WorldSave current = WorldPersistence.MigrateToCurrent(migrated);
        Assert.Equal(WorldSave.CurrentVersion, current.Version);
        WorldPersistence.Validate(current);
    }

    [Fact]
    public void FirstShelter_IsNotOverwrittenByALaterOne()
    {
        var metrics = new EarlyGameMetrics();

        metrics.RecordFirstShelterCompleted(500);
        metrics.RecordFirstShelterCompleted(90_000);

        Assert.Equal(500, metrics.FirstShelterCompletedAtTick);
    }

    [Fact]
    public void ExpeditionAbsence_ScalesWithTeamSize()
    {
        // A two-person sortie removes twice the labour a solo trip does; the
        // opportunity cost EG-0 reports has to reflect that.
        var solo = new EarlyGameMetrics();
        var pair = new EarlyGameMetrics();

        solo.RecordExpeditionAbsence(600, 1);
        pair.RecordExpeditionAbsence(600, 2);

        Assert.Equal(600, solo.ExpeditionAbsenceTicks);
        Assert.Equal(1200, pair.ExpeditionAbsenceTicks);
    }

    [Fact]
    public void FoodHorizon_TracksTheWorstMomentNotTheLatest()
    {
        var metrics = new EarlyGameMetrics();

        metrics.SampleDawn(foodStock: 10, residentCount: 1, idleCitizenCount: 0);
        metrics.SampleDawn(foodStock: 2, residentCount: 1, idleCitizenCount: 0);
        metrics.SampleDawn(foodStock: 9, residentCount: 1, idleCitizenCount: 0);

        // The tightest moment is what says whether the opening was ever
        // genuinely at risk; the final value would hide it entirely.
        Assert.Equal(20, metrics.MinFoodHorizonTenths);
        Assert.Equal(3, metrics.DawnSamples);
    }

    [Fact]
    public void FoodHorizon_IgnoresAnEmptyCityInsteadOfReportingStarvation()
    {
        var metrics = new EarlyGameMetrics();

        metrics.SampleDawn(foodStock: 0, residentCount: 0, idleCitizenCount: 0);

        Assert.Null(metrics.MinFoodHorizonTenths);
        Assert.Equal(1, metrics.DawnSamples);
    }

    [Fact]
    public void FoodHorizonAtFirstShelter_SnapshotsTheDawnAfterCompletion()
    {
        var metrics = new EarlyGameMetrics();

        // Before any shelter exists there is nothing to snapshot.
        metrics.SampleDawn(foodStock: 20, residentCount: 1, idleCitizenCount: 0);
        Assert.Null(metrics.FoodHorizonTenthsAtFirstShelter);

        metrics.RecordFirstShelterCompleted(3600);
        metrics.SampleDawn(foodStock: 5, residentCount: 1, idleCitizenCount: 0);
        metrics.SampleDawn(foodStock: 1, residentCount: 1, idleCitizenCount: 0);

        // The first dawn after completion, not the latest one.
        Assert.Equal(50, metrics.FoodHorizonTenthsAtFirstShelter);
    }

    [Fact]
    public void Report_NeverShowsZeroesAsIfTheyWereObservations()
    {
        // Rendering an unsampled city as "0.0 days of Food" would read as a
        // measured starving city and could justify a balance change nobody
        // ever observed.
        string report = EarlyGameMetricsReport.Format(new EarlyGameMetrics());

        Assert.Contains("No dawn has been sampled yet", report);
        Assert.DoesNotContain("Tightest moment", report);
    }

    [Fact]
    public void Report_TellsAYoungRunApartFromAnUnmeasurableOne()
    {
        // Both produce zero samples, and reading one as the other wastes a
        // whole measurement run: a young city just needs more play, a migrated
        // one will never fill in and has to be replaced by a clean slot.
        string young = EarlyGameMetricsReport.Format(
            new EarlyGameMetrics(),
            currentTick: GameClock.WorkdayStartTick - 364);
        // Past 08:00 of day one and still unsampled, which is the ordinary state of a
        // fresh city: the authored first night holds the calendar, so daybreak has not
        // happened yet. This used to be reported as a migrated city, and the advice
        // was to throw the run away.
        string heldByTheNight = EarlyGameMetricsReport.Format(
            new EarlyGameMetrics(),
            currentTick: GameClock.WorkdayStartTick + 291);
        string migrated = EarlyGameMetricsReport.Format(
            new EarlyGameMetrics(),
            currentTick: GameClock.TicksPerInGameDay * 30);

        Assert.Contains("has not reached a sampled dawn", young);
        Assert.Contains("Keep playing", young);
        Assert.DoesNotContain("clean slot", young);

        Assert.Contains("has not reached a sampled dawn", heldByTheNight);
        Assert.DoesNotContain("clean slot", heldByTheNight);

        Assert.Contains("was migrated", migrated);
        Assert.Contains("clean slot", migrated);
    }

    [Fact]
    public void Report_StatesTheRawNumbersBehindEveryRatio()
    {
        var metrics = new EarlyGameMetrics();
        metrics.RecordFirstShelterCompleted(GameClock.TicksPerInGameDay * 2);
        metrics.RecordGathered(ResourceType.Wood, 14);
        metrics.SampleDawn(foodStock: 5, residentCount: 2, idleCitizenCount: 1);

        string report = EarlyGameMetricsReport.Format(metrics);

        Assert.Contains("2.0 in-game days", report);   // time to first shelter
        Assert.Contains("2.5", report);                 // 5 Food / 2 residents
        Assert.Contains("50.0%", report);               // 1 idle of 2 observed
        Assert.Contains("Wood", report);
    }

    [Fact]
    public void Restore_ToleratesResourceNamesThisBuildNoLongerKnows()
    {
        // A measurement is never worth failing a load over: an unknown
        // resource row is skipped, the city still opens.
        var save = new EarlyGameMetricsSave
        {
            DawnSamples = 2,
            Gathered = new Dictionary<string, int>
            {
                ["Wood"] = 5,
                ["Unobtainium"] = 99,
            },
        };
        var metrics = new EarlyGameMetrics();

        WorldPersistence.RestoreEarlyGameMetrics(metrics, save);

        Assert.Equal(5, metrics.Gathered[ResourceType.Wood]);
        Assert.Single(metrics.Gathered);
        Assert.Equal(2, metrics.DawnSamples);
    }

    /// <summary>
    /// Walks a city through as many sorties as it can find somewhere to go, then
    /// writes the loop report to the test output. This is the calibration artifact:
    /// the numbers that a balance decision has to be argued against, produced by the
    /// same code path the game uses rather than by hand.
    /// </summary>
    [Fact]
    public void WritesTheLoopReportForCalibration()
    {
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();
        int rounds = 0;
        while (rounds++ < 12)
        {
            // Keep the store out of the way: this measures the road, not headroom. A
            // full Cache refuses the next dispatch, and that would end the sample
            // after one sortie for a reason that has nothing to do with the road.
            foreach (ResourceType stored in new[]
            {
                ResourceType.Food,
                ResourceType.Wood,
                ResourceType.Branches,
                ResourceType.WildFood,
                ResourceType.PlantFiber,
                ResourceType.SmallStone,
            })
            {
                world.Resources.TryConsume(stored, world.Resources.Total(stored));
            }
            world.Resources.DepositToCityInventory(ResourceType.Food, 2);
            world.Resources.DepositToCityInventory(ResourceType.Branches, 2);
            ResourceOpportunity? opportunity = world.ResourceOpportunities.Values
                .FirstOrDefault(candidate =>
                    candidate.State == ResourceOpportunityState.Available
                    && candidate.Kind != ResourceOpportunityKind.SpiritTrailSearch);
            if (opportunity is null) break;
            while (!world.Hero!.CanJoinExpedition) world.AdvanceWorldTick();
            ExpeditionStartResult started = world.StartResourceExpedition(
                opportunity.Id,
                new[] { world.Hero!.Id },
                ExpeditionRetreatPosture.ContinueAfterSetback);
            if (!started.IsSuccess) break;
            TestHelpers.AdvanceUntilExpeditionSettles(
                world,
                started.ExpeditionId!.Value,
                safetyTicks: 40000);
        }

        string report = EarlyGameMetricsReport.Format(world.Metrics, world.CurrentTick);
        _output.WriteLine(report);

        Assert.Contains("The expedition loop", report);
        Assert.True(world.Metrics.SortiesMeasured > 0);
    }

    [Fact]
    public void ARealSortieBooksItsDepthReasonAndHaul()
    {
        // The measurement has to come from a sortie the player could dispatch, not
        // from a hand-built number: that is the whole point of instrumenting it.
        CityWorld world = Combat.CombatExpeditionSliceTests.NewArmedFounderWorld();
        ExpeditionId id = Combat.CombatExpeditionSliceTests.DispatchSpiritTrail(world);

        TestHelpers.AdvanceUntilExpeditionSettles(world, id, safetyTicks: 40000);

        Assert.Equal(1, world.Metrics.SortiesMeasured);
        // The authored trail walks to a waypoint and turns there, so it turns on its
        // objective. A turn on supplies would mean the ration bound first.
        Assert.Equal(1, world.Metrics.SortiesTurnedOnObjective);
        Assert.Equal(0, world.Metrics.SortiesTurnedOnSupplies);
        Assert.True(
            world.Metrics.DepthReachedPxTotal > 0,
            "a sortie that walked has a depth to book.");
        // Its own opportunity is spent on return, and nothing brings it back.
        Assert.Equal(1, world.Metrics.OpportunitiesExhausted);
    }

    [Fact]
    public void WalkingFurtherBooksTheSourcesItOpens()
    {
        // The one number that says whether the loop renews itself. Measured over
        // several sorties, because a discovery is a roll and one outing may hold none.
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();
        int rounds = 0;
        while (rounds++ < 5)
        {
            world.Resources.DepositToCityInventory(ResourceType.Food, 2);
            world.Resources.DepositToCityInventory(ResourceType.Branches, 2);
            ResourceOpportunity? opportunity = world.ResourceOpportunities.Values
                .FirstOrDefault(candidate =>
                    candidate.State == ResourceOpportunityState.Available
                    && candidate.Kind != ResourceOpportunityKind.SpiritTrailSearch);
            if (opportunity is null) break;
            while (!world.Hero!.CanJoinExpedition) world.AdvanceWorldTick();
            ExpeditionStartResult started = world.StartResourceExpedition(
                opportunity.Id,
                new[] { world.Hero!.Id },
                ExpeditionRetreatPosture.ContinueAfterSetback);
            if (!started.IsSuccess) break;
            TestHelpers.AdvanceUntilExpeditionSettles(
                world,
                started.ExpeditionId!.Value,
                safetyTicks: 40000);
        }

        Assert.True(world.Metrics.SortiesMeasured > 0);
        Assert.True(
            world.Metrics.OpportunitiesDiscovered > 0,
            "five sorties should have opened at least one source; if this fails the "
            + "loop is back to running twice per city.");
        Assert.True(world.Metrics.OpportunitiesExhausted > 0);
        Assert.True(world.Metrics.CollectedTotal > 0);
        // Delivered can trail what was picked up — that gap is carrying capacity —
        // but it can never exceed it.
        Assert.True(world.Metrics.DeliveredTotal <= world.Metrics.CollectedTotal);
    }

    [Fact]
    public void TheLoopMeasurementSurvivesASaveAndAReload()
    {
        var metrics = new EarlyGameMetrics();
        metrics.RecordSortie(
            depthReachedPx: 15_900.7,
            ExpeditionTurnaroundReason.SuppliesLow,
            collected: 8,
            delivered: 6);
        metrics.RecordOpportunityDiscovered();
        metrics.RecordOpportunityExhausted();
        metrics.RecordOpportunityExhausted();

        var restored = new EarlyGameMetrics();
        WorldPersistence.RestoreEarlyGameMetrics(
            restored,
            WorldPersistence.CaptureEarlyGameMetrics(metrics));

        Assert.Equal(1, restored.SortiesMeasured);
        Assert.Equal(1, restored.SortiesTurnedOnSupplies);
        Assert.Equal(0, restored.SortiesTurnedOnObjective);
        // Whole pixels: a fraction of a pixel is not a place.
        Assert.Equal(15_900, restored.DepthReachedPxTotal);
        Assert.Equal(8, restored.CollectedTotal);
        Assert.Equal(6, restored.DeliveredTotal);
        Assert.Equal(1, restored.OpportunitiesDiscovered);
        Assert.Equal(2, restored.OpportunitiesExhausted);
    }

    [Fact]
    public void Report_SaysWhenSortiesWentUnmeasuredInsteadOfLettingTwoNumbersDisagree()
    {
        // A migrated city has dispatches it never watched finish. Left unexplained,
        // the reader finds two numbers that contradict each other and distrusts both.
        var metrics = new EarlyGameMetrics();
        metrics.RecordExpeditionDispatched(tick: 10);
        metrics.RecordExpeditionDispatched(tick: 20);
        metrics.RecordSortie(
            depthReachedPx: 1000,
            ExpeditionTurnaroundReason.ObjectiveMet,
            collected: 4,
            delivered: 4);
        metrics.SampleDawn(foodStock: 5, residentCount: 1, idleCitizenCount: 0);

        string report = EarlyGameMetricsReport.Format(metrics);

        Assert.Contains("Sorties measured", report);
        Assert.Contains("are unmeasured", report);
        Assert.Contains("Turned on supplies", report);
        Assert.Contains("Mean depth reached", report);
        Assert.Contains("Mean rations per sortie", report);
        Assert.Contains("Net sources", report);
        // Every ratio states the raw numbers it came from.
        Assert.Contains("of 1000 over 1", report);
    }
}
