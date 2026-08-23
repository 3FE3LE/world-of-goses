using System;
using System.IO;
using System.Linq;
using WorldofGoses.Domain;

namespace WorldofGoses.Tests;

/// <summary>
/// Builders for domain-level tests. Tests should construct
/// buildings and citizens through these helpers so the noise of
/// full constructors stays out of the assertions.
/// </summary>
internal static class TestHelpers
{
    /// <summary>
    /// Walks up from the test output directory to the repository root. Tests
    /// that assert against real source or catalog files need it; two of them
    /// already carried private copies of this walk.
    /// </summary>
    public static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "AGENTS.md"))
                && Directory.Exists(Path.Combine(directory.FullName, "game", "scripts", "Domain")))
            {
                return directory.FullName;
            }
            directory = directory.Parent;
        }
        throw new DirectoryNotFoundException(
            "Could not locate the repository root from the test output directory.");
    }

    public static void AdvanceToNextProductionCycle(CityWorld world)
    {
        do
        {
            world.AdvanceWorldTick();
        }
        while (!CityEconomyRules.IsProductionCycle(world.CurrentTick));
    }

    public static void AdvanceProductionCycles(CityWorld world, int cycleCount)
    {
        for (int cycle = 0; cycle < cycleCount; cycle++)
        {
            AdvanceToNextProductionCycle(world);
        }
    }

    /// <summary>
    /// Steps live ticks until the next dawn (night → day) boundary, where
    /// <see cref="WorldEventKind.DayBegan"/> and the resident food ration fire.
    /// </summary>
    public static void AdvanceToNextDawn(CityWorld world)
    {
        int startTick = world.CurrentTick;
        do
        {
            world.AdvanceWorldTick();
        }
        while (!(GameClock.IsDaytime(world.CurrentTick) && world.CurrentTick > startTick
            && !GameClock.IsDaytime(world.CurrentTick - 1)));
    }

    /// <summary>
    /// Advances the world to the start of the configured workday (08:00).
    /// Idempotent: a world already inside the workday window is left
    /// untouched. Use this when a test needs
    /// <see cref="GameClock.IsDaytime"/> to be true but the underlying
    /// fixture starts at tick 0 (night, post-2026-07-30 workday change).
    /// </summary>
    /// <remarks>
    /// The helper uses reflection to set <see cref="CityWorld.CurrentTick"/>
    /// directly instead of stepping through every tick. Stepping would
    /// fire the dawn boundary at tick 1200 and trigger
    /// <c>ApplyResidentFoodRation</c>, which on a fixture that has not
    /// yet received its test food deposit records a
    /// <see cref="WorldEventKind.FoodRationShortfall"/> event before
    /// the test has a chance to deposit food. The reflection seam
    /// preserves the world state (events, production, mobilisation)
    /// and only jumps the tick.
    /// </remarks>
    public static void AdvanceToWorkday(CityWorld world)
    {
        if (GameClock.IsDaytime(world.CurrentTick)) return;
        int dayStart = world.CurrentTick - GameClock.TickWithinDay(world.CurrentTick);
        int target = dayStart + GameClock.WorkdayStartTick;
        if (target <= world.CurrentTick)
        {
            target += GameClock.TicksPerInGameDay;
        }
        SetCurrentTick(world, target);
    }

    private static void SetCurrentTick(CityWorld world, int tick)
    {
        // The reflection seam is the same shape the test fixtures have
        // always used for offline catch-up; the workday helpers now
        // need it too because stepping would fire side-effects
        // (mobilisation, food ration, day/night events) that the test
        // has not yet set up. Centralised here so a future "fix" to
        // set CurrentTick via a public test-only setter lives in one
        // place.
        var property = typeof(CityWorld).GetProperty(
            nameof(CityWorld.CurrentTick),
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
        // CurrentTick is read-only; use the backing field instead.
        var field = typeof(CityWorld).GetField(
            "_tick",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        field!.SetValue(world, tick);
    }

    /// <summary>
    /// Test-only seam that pins the world's clock at a given tick
    /// without firing mobilisation, food ration, day/night events or
    /// any other stepped-tick side effect. Use this when a test wants
    /// to assert a behaviour at a specific moment of the in-game day
    /// (for example, midnight before the first dawn) without paying
    /// the cost of advancing the world tick-by-tick through every
    /// intervening phase boundary.
    /// </summary>
    public static void SetTick(CityWorld world, int tick) => SetCurrentTick(world, tick);

    public static CitizenProfile NewProfile(LineageId? lineage = null, GenderId? gender = null)
    {
        bool created = CitizenProfile.TryCreate(
            lineage ?? LineageId.Ardhen,
            gender ?? GenderId.Masculine,
            new[] { AptitudeId.Observation, AptitudeId.Empathy, AptitudeId.ManualPrecision },
            new[] { ProfessionFamilyId.Extraction, ProfessionFamilyId.MedicineCare, ProfessionFamilyId.ResearchEducation },
            ElementalAffinityId.Water,
            CombatStyleId.DefensiveSupport,
            new[] { WeaponPreferenceId.Polearm, WeaponPreferenceId.Shield },
            new[] { PersonalityTraitId.Patient, PersonalityTraitId.Protective, PersonalityTraitId.Reflective },
            PoliticalOrientationId.Communitarian,
            SpiritualPostureId.Contemplative,
            out CitizenProfile? profile,
            out string error);
        if (!created) throw new System.InvalidOperationException(error);
        return profile!;
    }

    /// <summary>
    /// A fresh founder world. It deliberately keeps the authored first night
    /// <em>active</em>, because that is what a real new city looks like: the
    /// calendar stays held until the night's milestones are met. Tests that are
    /// about post-opening rules should call <see cref="ConcludeFirstNight"/>.
    /// </summary>
    public static CityWorld NewHeroWorld()
    {
        var world = new CityWorld();
        var result = world.TryCreateHero(new HeroCreationRequest("Aster", NewProfile(), GenderId.Masculine));
        if (!result.IsSuccess) throw new System.InvalidOperationException(result.Outcome.ToString());
        AdvanceToWorkday(world);
        return world;
    }


    /// <summary>
    /// Finishes the founding site: pays for the modules the opening leaves unbuilt and works
    /// them to completion with the founder.
    /// </summary>
    /// <remarks>
    /// Two things depend on this and neither is obvious. A city may hold one construction
    /// project at a time, and the site stays open waiting for its next module, so nothing
    /// else can be authorised until it is done. And the site is the city's first Home: until
    /// it is finished the camp houses nobody, which is why a neighbour met on the road could
    /// not be taken in.
    /// </remarks>
    public static CityWorld FinishFoundingSite(CityWorld world)
    {
        foreach (FoundingSiteModule module in new[]
        {
            FoundingSiteModule.Campfire,
            FoundingSiteModule.Bedroll,
            FoundingSiteModule.Cache,
            FoundingSiteModule.Canopy,
        })
        {
            if (world.HasFoundingSiteModule(module)) continue;
            foreach (RecipeInput input in FoundingSiteRules.InputsFor(module))
            {
                world.Resources.DepositToCityInventory(input.Resource, input.Amount);
            }
            ConstructionProject site = world.Projects.Values.Single(
                project => project.Kind == ConstructionKind.FoundingSite);
            ConstructionAuthorizationResult next =
                world.TryAuthorizeFoundingSiteModule(site.Id, module);
            if (!next.IsSuccess)
            {
                throw new InvalidOperationException(
                    $"Fixture could not authorise {module}: {next.Outcome}.");
            }
            world.TryAssignToProject(site.Id, world.Hero!.Id);
            for (int spent = 0; spent < 200_000 && !world.HasFoundingSiteModule(module); spent++)
            {
                world.AdvanceWorldTick();
            }
            if (!world.HasFoundingSiteModule(module))
            {
                throw new InvalidOperationException($"Fixture never finished {module}.");
            }
        }
        return world;
    }
    /// <summary>
    /// Ends the authored first night so the ordinary calendar runs again. Use it
    /// in any test whose subject is a post-opening rule — dawn rations,
    /// production cycles, expeditions — rather than the night itself.
    /// </summary>
    public static CityWorld ConcludeFirstNight(CityWorld world)
    {
        world.ConcludeFirstNightForFixtures();
        return world;
    }

    /// <summary>
    /// Explicit economic scenario used by production, assignment and
    /// mobilisation tests. It is test data, never the game's initial state.
    /// </summary>
    public static CityWorld NewConstructionWorld(int extraCitizens = 0)
    {
        var world = NewHeroWorld();
        world.SeedStartingForests();
        // Basic Shelter costs Wood × 4 (deposit = 1, remainder = 3).
        // Gather all 4 so the project can complete without stalling
        // mid-life; tests that want a stalled project can call
        // GatherWood themselves.
        world.GatherWood(new BuildingId(100), 4);
        var result = world.TryAuthorizeBasicShelter();
        if (!result.IsSuccess) throw new System.InvalidOperationException(result.Outcome.ToString());
        if (result.ProjectId is BuildingId projectId)
        {
            TestHelpers.PlaceAtAssignment(world, world.Hero!.Id);
        }
        for (int i = 0; i < extraCitizens; i++)
        {
            world.RegisterCitizen(NewCitizen(100 + i));
        }
        AdvanceToWorkday(world);
        // Explicit test data, not the game's initial state: a city already
        // running a construction economy is past its first night, and holding
        // the calendar here would silently disable dawn for most of the suite.
        ConcludeFirstNight(world);
        return world;
    }

    /// <summary>
    /// A world with the Basic Shelter already built (Home registered
    /// as a building) and zero projects. Also registers a placeholder
    /// Farm so Food deposits land somewhere (the Quarry construction
    /// recipe needs Iron + Food). Tests that need a Home but don't
    /// want to share state with the Basic Shelter project use this
    /// helper.
    /// </summary>
    public static CityWorld WorldWithHome()
    {
        var world = NewConstructionWorld();
        // The shelter project is in flight; fast-forward to completion
        // so the world is ready to authorise the next project.
        var projectId = world.Projects.Values.First().Id;
        FastForwardToCompletion(world, projectId);
        // Register a placeholder Farm so Food deposits land.
        var farm = new Building(
            id: new BuildingId(9001),
            displayName: "Test farm (placeholder)",
            kind: BuildingKind.Farm,
            producedResourceType: ResourceType.Food,
            producedCompetencyId: CompetencyId.Farming,
            workerCapacity: 4,
            visualCapacity: 2,
            baseProductionPerWorker: 1,
            storageCapacity: 1000,
            resourceLabel: "Food",
            resourceUnit: "food");
        world.RegisterBuilding(farm);
        AdvanceToWorkday(world);
        return world;
    }

    public static CityWorld NewProductionWorld()
    {
        var world = ConcludeFirstNight(NewHeroWorld());
        var hero = world.Hero!;
        hero.AddExperience(CompetencyId.Mining, 3);

        var quarry = NewBuilding(id: new BuildingId(1));
        var farm = NewBuilding(
            id: new BuildingId(2),
            kind: BuildingKind.Farm,
            producedCompetencyId: CompetencyId.Farming,
            producedResourceType: ResourceType.Food,
            workerCapacity: 4,
            visualCapacity: 2,
            storageCapacity: 30,
            displayName: "Test farm",
            resourceLabel: "Food",
            resourceUnit: "food");
        var home = new Building(
            id: new BuildingId(3),
            displayName: "Test home",
            kind: BuildingKind.Home,
            producedResourceType: ResourceType.Stone,
            producedCompetencyId: CompetencyId.Mining,
            workerCapacity: 5,
            visualCapacity: 5,
            baseProductionPerWorker: 0,
            storageCapacity: 0,
            resourceLabel: "Rest",
            resourceUnit: "rest",
            productionEnabled: false);
        world.RegisterBuilding(quarry);
        world.RegisterBuilding(farm);
        world.RegisterBuilding(home);

        // Operating recipes consume 1 iron per producing tick. Seed
        // enough iron in the Quarry so production tests can run a full
        // scenario without starving; Farm needs iron for the same reason.
        quarry.DepositIron(1000);
        farm.DepositIron(1000);

        var worker = NewCitizen(2, miningExperience: 1);
        var grower = NewCitizen(3, CompetencyId.Farming, experience: 3);
        world.RegisterCitizen(worker);
        world.RegisterCitizen(grower);
        world.RegisterCitizen(NewCitizen(4));
        world.RegisterCitizen(NewCitizen(5));

        hero.GrantRole(RoleId.Miner, world.CurrentTick);
        worker.GrantRole(RoleId.Miner, world.CurrentTick);
        world.TryAssignCitizen(quarry.Id, hero.Id);
        world.TryAssignCitizen(quarry.Id, worker.Id);
        world.TryAssignCitizen(farm.Id, grower.Id);
        hero.SetLocation(CitizenLocation.AtWork);
        worker.SetLocation(CitizenLocation.AtWork);
        grower.SetLocation(CitizenLocation.AtWork);
        return world;
    }

    /// <summary>
    /// Builds a <see cref="Building"/> with sensible defaults
    /// suitable for general tests. Override individual parameters
    /// for specific scenarios. Defaults: Quarry, mining, 6
    /// workers, 3 visible, 20 stock capacity, label "Stone".
    /// </summary>
    public static Building NewBuilding(
        BuildingId? id = null,
        BuildingKind kind = BuildingKind.Quarry,
        CompetencyId? producedCompetencyId = null,
        ResourceType producedResourceType = ResourceType.Stone,
        int workerCapacity = 6,
        int visualCapacity = 3,
        int baseProductionPerWorker = 1,
        int storageCapacity = 20,
        string displayName = "Test quarry",
        string resourceLabel = "Stone",
        string resourceUnit = "stone")
    {
        return new Building(
            id: id ?? new BuildingId(1),
            displayName: displayName,
            kind: kind,
            producedResourceType: producedResourceType,
            producedCompetencyId: producedCompetencyId ?? CompetencyId.Mining,
            workerCapacity: workerCapacity,
            visualCapacity: visualCapacity,
            baseProductionPerWorker: baseProductionPerWorker,
            storageCapacity: storageCapacity,
            resourceLabel: resourceLabel,
            resourceUnit: resourceUnit);
    }

    /// <summary>Creates a citizen with optional mining experience.</summary>
    public static Citizen NewCitizen(int id, int miningExperience = 0)
    {
        var citizen = new Citizen(new CitizenId(id), $"Citizen-{id}", id * 11, NewProfile());
        if (miningExperience > 0) citizen.AddExperience(CompetencyId.Mining, miningExperience);
        return citizen;
    }

    /// <summary>Creates a citizen with experience in a specific competency.</summary>
    public static Citizen NewCitizen(int id, CompetencyId competency, int experience)
    {
        var citizen = new Citizen(new CitizenId(id), $"Citizen-{id}", id * 11, NewProfile());
        if (experience > 0) citizen.AddExperience(competency, experience);
        return citizen;
    }

    /// <summary>
    /// Fast-forwards a project to completion by directly setting
    /// <see cref="ConstructionProject.Progress"/> to <see cref="ConstructionProject.RequiredWork"/>
    /// and triggering the world's completion pass. Returns the
    /// resulting <see cref="Building"/> registered in the world.
    /// </summary>
    public static Building FastForwardToCompletion(CityWorld world, BuildingId projectId)
    {
        var project = world.GetProject(projectId)!;
        // Advance the tick counter so the building is registered on
        // a fresh tick — the completion path emits events with the
        // current tick as their timestamp.
        world.AdvanceWorldTick();
        // Bypass the per-tick contribution loop: set Progress to
        // RequiredWork and call the world's completion hook directly
        // by triggering one more tick (the project draws inputs and
        // grants contributions; we just need Progress >= RequiredWork
        // for CompleteFinishedProjects to fire).
        // Use reflection-free helper: simulate by adding enough work
        // via assignment + many ticks.
        var citizen = world.Hero!;
        if (project.AssignedCount == 0)
        {
            world.TryAssignToProject(projectId, citizen.Id);
        }
        TestHelpers.PlaceAtAssignment(world, citizen.Id);
        int safety = 1000;
        while (project.Progress < project.RequiredWork && safety-- > 0)
        {
            world.AdvanceWorldTick();
        }
        var building = world.GetBuilding(projectId);
        if (building is null)
        {
            throw new System.InvalidOperationException(
                $"Project {projectId.Value} did not complete within the safety budget.");
        }
        return building;
    }

    /// <summary>
    /// Puts an already-assigned citizen at their post without spending world
    /// time. Travel now ends on the clock (<c>DEC-0023</c>), so a test whose
    /// subject is not travel states its starting position outright instead of
    /// ticking thirty times and absorbing thirty ticks of unrelated economy.
    /// </summary>
    public static void PlaceAtAssignment(CityWorld world, CitizenId citizenId) =>
        world.GetCitizen(citizenId)!.SetLocation(CitizenLocation.AtWork);

    /// <summary>
    /// Runs the clock until every journey in flight has come due. Use this when
    /// the arrival itself is what the test is about; use
    /// <see cref="PlaceAtAssignment"/> when it merely needs someone at work.
    /// </summary>
    /// <remarks>
    /// Runs until nobody is in transit rather than for a fixed count. A journey
    /// no longer takes a constant number of ticks — it takes as long as the
    /// distance and the traveller's pace say — so a fixed loop either overshot
    /// a short trip, absorbing unrelated economy, or cut a long one short.
    /// The bound is a runaway guard, not the expected duration.
    /// </remarks>
    public static void SettleTravel(CityWorld world)
    {
        for (int tick = 0; tick < CityTravel.MaximumTravelTicks * 2; tick++)
        {
            bool anyTravelling = false;
            foreach (Citizen citizen in world.Citizens.Values)
            {
                if (citizen.CurrentLocation != CitizenLocation.InTransit) continue;
                anyTravelling = true;
                break;
            }
            if (!anyTravelling) return;
            world.AdvanceWorldTick();
        }
    }

    /// <summary>
    /// Advances until an expedition stops being active, instead of advancing to
    /// the arrival tick it declared when the caller looked.
    /// </summary>
    /// <remarks>
    /// An expedition's return moves now: an encounter charges the road for
    /// however long it took. Reading EstimatedArrivalTick once and advancing that many ticks
    /// stops short by exactly the delay, which is the behaviour these tests
    /// exist to allow rather than to forbid.
    /// </remarks>
    /// <returns>Ticks spent, so a paired offline world can be advanced by the same.</returns>
    public static int AdvanceUntilExpeditionSettles(
        CityWorld world,
        ExpeditionId expeditionId,
        int safetyTicks = 4000,
        bool stepped = false)
    {
        for (int spent = 0; spent < safetyTicks; spent++)
        {
            if (world.Expeditions[expeditionId].Status != ExpeditionStatus.Active) return spent;
            if (stepped) world.AdvanceWorldTick();
            else WorldTimeAdvance.Advance(world, 1);
        }
        throw new InvalidOperationException(
            $"Expedition {expeditionId.Value} still active after {safetyTicks} ticks.");
    }

    /// <summary>
    /// Advances until the expedition's current encounter has a stored outcome.
    /// </summary>
    /// <remarks>
    /// A fight now takes world ticks even when nobody watches it: the party stands
    /// in it, and standing still is what an encounter costs. Walking to the encounter
    /// site therefore no longer means the encounter has happened, and a test that
    /// advanced exactly as far as the site used to find the outcome already stored
    /// because the fight opened and closed inside one tick.
    /// </remarks>
    /// <returns>Ticks spent.</returns>
    /// <summary>
    /// Leaves a citizen too hurt to win a fight, which is what a test needs when it is
    /// about a setback and its consequences.
    /// </summary>
    /// <remarks>
    /// Draining stamina used to be enough, because the outcome came from a dice roll over
    /// team competency and condition. #91 made every encounter a real fight, and a tired
    /// party still beats the road's enemies — so the lever a test has to pull is the one
    /// the fight actually reads. A sliver of health, not zero: a party at zero health is
    /// defeated before the first step, which tests nothing about fighting.
    /// </remarks>
    public static void LeaveCitizenTooHurtToWin(Citizen citizen)
    {
        ArgumentNullException.ThrowIfNull(citizen);
        double current = citizen.CurrentHealthAndCondition.CurrentHealth
            ?? StatisticsBalanceConfig.Default.BaseMaxHealth;
        citizen.SetCurrentHealthAndCondition(new CurrentHealthAndCondition(
            Math.Max(1, current * 0.04),
            StatisticsBalanceConfig.Default));
    }

    public static int AdvanceUntilEncounterResolves(
        CityWorld world,
        ExpeditionId expeditionId,
        int safetyTicks = 4000,
        bool stepped = false)
    {
        for (int spent = 0; spent < safetyTicks; spent++)
        {
            Expedition expedition = world.Expeditions[expeditionId];
            if (expedition.EncounterOutcome.HasValue) return spent;
            if (expedition.Status != ExpeditionStatus.Active) return spent;
            if (stepped) world.AdvanceWorldTick();
            else WorldTimeAdvance.Advance(world, 1);
        }
        throw new InvalidOperationException(
            $"Expedition {expeditionId.Value} had no encounter outcome after {safetyTicks} ticks.");
    }
}
