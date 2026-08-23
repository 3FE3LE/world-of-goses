using System.Linq;
using WorldofGoses.Domain;
using WorldofGoses.Persistence;
using Xunit;

namespace WorldofGoses.Tests;

public sealed class Eg4ResourceExpeditionTests
{
    [Fact]
    public void StartingOpportunities_AreFiniteAndRequireCampfireAndCache()
    {
        CityWorld world = NewOpportunityWorld(unlockResourceSorties: false);
        ResourceOpportunity food = Opportunity(world, ResourceOpportunityKind.NearbyFoodForage);

        ExpeditionStartResult result = world.StartResourceExpedition(
            food.Id,
            new[] { world.Hero!.Id },
            ExpeditionRetreatPosture.ContinueAfterSetback);

        Assert.Equal(2, world.ResourceOpportunities.Count);
        Assert.Equal(ResourceOpportunityState.Available, food.State);
        Assert.Equal(ExpeditionStartOutcome.ResourceSortiesUnavailable, result.Outcome);
    }

    [Fact]
    public void Dispatch_HoldsProvisionsOpportunityAndReturnCapacity()
    {
        CityWorld world = NewOpportunityWorld();
        world.Resources.TryConsume(ResourceType.Food, world.Resources.Total(ResourceType.Food));
        world.Resources.DepositToCityInventory(ResourceType.Food, 2);
        ResourceOpportunity food = Opportunity(world, ResourceOpportunityKind.NearbyFoodForage);

        ExpeditionStartResult result = world.StartResourceExpedition(
            food.Id,
            new[] { world.Hero!.Id },
            ExpeditionRetreatPosture.ContinueAfterSetback);

        Assert.True(result.IsSuccess, result.Outcome.ToString());
        Expedition expedition = world.Expeditions[result.ExpeditionId!.Value];
        Assert.Equal(ResourceOpportunityState.Reserved, food.State);
        Assert.Equal(expedition.Id, food.ReservedByExpeditionId);
        Assert.Equal(7, expedition.CarryCapacity);
        Assert.Equal(CitizenCommitmentKind.Expedition, world.Hero.Commitment.Kind);
        // The hold is provisions, not a toll: food the party shouldered on the way
        // out, and it comes home if it is not eaten.
        ResourceReservation held = Assert.Single(world.Resources.Reservations);
        Assert.Equal(ResourceType.Food, held.Resource);
        Assert.Equal(2, expedition.RationsCarried);
    }

    [Fact]
    public void Cancel_ReleasesFiniteOpportunityAndReservedSupply()
    {
        CityWorld world = NewOpportunityWorld();
        world.Resources.DepositToCityInventory(ResourceType.Food, 1);
        ResourceOpportunity wood = Opportunity(world, ResourceOpportunityKind.FallenWoodSearch);
        ExpeditionStartResult result = world.StartResourceExpedition(
            wood.Id,
            new[] { world.Hero!.Id },
            ExpeditionRetreatPosture.ContinueAfterSetback);

        Assert.True(world.CancelExpedition(result.ExpeditionId!.Value));

        Assert.Equal(ResourceOpportunityState.Available, wood.State);
        Assert.Null(wood.ReservedByExpeditionId);
        Assert.Empty(world.Resources.Reservations);
        Assert.Equal(1, world.Resources.Total(ResourceType.Food));
    }

    [Fact]
    public void Completion_ReturnsExactTierAndDepletesOpportunityOnce()
    {
        CityWorld world = NewOpportunityWorld();
        world.Resources.DepositToCityInventory(ResourceType.Branches, 1);
        ResourceOpportunity food = Opportunity(world, ResourceOpportunityKind.NearbyFoodForage);
        ExpeditionStartResult result = world.StartResourceExpedition(
            food.Id,
            new[] { world.Hero!.Id },
            ExpeditionRetreatPosture.ContinueAfterSetback);
        Expedition expedition = world.Expeditions[result.ExpeditionId!.Value];

        TestHelpers.AdvanceUntilExpeditionSettles(world, result.ExpeditionId!.Value);

        Assert.Equal(ExpeditionStatus.Returned, expedition.Status);
        // What came home is what was picked up, capped by the carry (DEC-0026). The
        // encounter outcome no longer scales it, and a lucky short trip may not have
        // met anything at all to have an outcome — which is why this used to read
        // `EncounterOutcome!.Value` and now must not.
        Assert.Equal(
            System.Math.Min(expedition.CollectedAmount, expedition.CarryCapacity),
            expedition.ReturnedAmount);
        Assert.Equal(expedition.ReturnedAmount, world.Resources.Total(ResourceType.Food));
        Assert.Equal(ResourceOpportunityState.Depleted, food.State);
        Assert.False(food.TryReserve(new ExpeditionId(999)));
    }

    /// <summary>
    /// A store with no room at all refuses the dispatch — there is nowhere to put
    /// what the party would bring.
    /// </summary>
    [Fact]
    public void Dispatch_RejectsWhenTheStoreIsFull()
    {
        CityWorld world = NewOpportunityWorld();
        world.Resources.DepositToCityInventory(ResourceType.Food, 12);
        world.Resources.DepositToCityInventory(ResourceType.Branches, 1);
        ResourceOpportunity food = Opportunity(world, ResourceOpportunityKind.NearbyFoodForage);

        ExpeditionStartResult result = world.StartResourceExpedition(
            food.Id,
            new[] { world.Hero!.Id },
            ExpeditionRetreatPosture.ContinueAfterSetback);

        Assert.Equal(ExpeditionStartOutcome.InsufficientReturnCapacity, result.Outcome);
        Assert.Equal(ResourceOpportunityState.Available, food.State);
        Assert.Empty(world.Resources.Reservations);
    }

    /// <summary>
    /// But a store with *some* room does not. The gate used to demand room for the
    /// worst of three planned outcomes, a tier that stopped existing when a sortie
    /// began coming home with what it picked up (DEC-0026) — and a returning sortie
    /// now fills the store to the brim, so the next one was refused with the last
    /// opportunity still available. That is a player with nothing left to do.
    /// </summary>
    [Fact]
    public void ATightStoreStillDispatches_ForWhatItCanHold()
    {
        CityWorld world = NewOpportunityWorld();
        world.Resources.DepositToCityInventory(ResourceType.Food, 1);
        ResourceOpportunity wood = Opportunity(world, ResourceOpportunityKind.FallenWoodSearch);
        int fullReturn = ResourceExpeditionRules.Definition(wood.Kind).FullReturn;
        // Leave exactly two free units, well under the old minimum of four.
        int headroom = 2;
        world.Resources.DepositToCityInventory(
            ResourceType.Branches,
            world.GroundResourceCapacity() - world.FoundingStorageCount() - headroom);
        Assert.Equal(headroom, world.AvailableFoundingStorageCapacity());

        ExpeditionStartResult result = world.StartResourceExpedition(
            wood.Id,
            new[] { world.Hero!.Id },
            ExpeditionRetreatPosture.ContinueAfterSetback);

        Assert.True(result.IsSuccess, result.Outcome.ToString());
        Expedition expedition = world.Expeditions[result.ExpeditionId!.Value];
        Assert.Equal(headroom, expedition.CarryCapacity);
        // And it is sent for what it can carry, not for the route's full amount:
        // with no distance ceiling, a party asked for eight while only two fit would
        // walk outward for six it could never deliver.
        Assert.Equal(headroom, expedition.Objective.Amount);
        Assert.True(expedition.Objective.Amount < fullReturn);

        TestHelpers.AdvanceUntilExpeditionSettles(world, expedition.Id);

        Assert.Equal(ExpeditionStatus.Returned, expedition.Status);
        Assert.Equal(headroom, expedition.ReturnedAmount);
    }

    [Fact]
    public void ReservedOpportunity_RoundTripsAndCompletesIdenticallyOffline()
    {
        CityWorld live = NewOpportunityWorld();
        live.Resources.DepositToCityInventory(ResourceType.Food, 1);
        ResourceOpportunity wood = Opportunity(live, ResourceOpportunityKind.FallenWoodSearch);
        ExpeditionStartResult started = live.StartResourceExpedition(
            wood.Id,
            new[] { live.Hero!.Id },
            ExpeditionRetreatPosture.ContinueAfterSetback);
        CityWorld offline = WorldPersistence.FromSave(WorldPersistence.DeserializeFromJson(
            WorldPersistence.SerializeToJson(WorldPersistence.Capture(live))));

        ResourceOpportunity restored = offline.ResourceOpportunities[wood.Id];
        Assert.Equal(ResourceOpportunityState.Reserved, restored.State);
        Assert.Equal(started.ExpeditionId, restored.ReservedByExpeditionId);

        // Advanced until each settles rather than for a declared length: a sortie's
        // duration is a consequence now — of what it found and what it met — so a
        // fixed tick count would only be asserting the old model's arithmetic. That
        // the two take the *same* number of ticks is the equivalence claim itself.
        int liveTicks = TestHelpers.AdvanceUntilExpeditionSettles(
            live,
            started.ExpeditionId!.Value,
            stepped: true);
        int offlineTicks = TestHelpers.AdvanceUntilExpeditionSettles(
            offline,
            started.ExpeditionId.Value);
        Assert.Equal(liveTicks, offlineTicks);

        Expedition liveExpedition = live.Expeditions[started.ExpeditionId!.Value];
        Expedition offlineExpedition = offline.Expeditions[started.ExpeditionId.Value];
        Assert.Equal(liveExpedition.EncounterOutcome, offlineExpedition.EncounterOutcome);
        Assert.Equal(liveExpedition.ReturnedAmount, offlineExpedition.ReturnedAmount);
        Assert.Equal(ResourceOpportunityState.Depleted, restored.State);
        Assert.Equal(
            live.Resources.Total(ResourceType.Wood),
            offline.Resources.Total(ResourceType.Wood));
    }

    /// <summary>
    /// A city that has unlocked its resource sorties, shared with
    /// <see cref="ExpeditionExplorationTests"/> so the exploration model is exercised
    /// against the same real unlock path rather than a hand-built world.
    /// </summary>
    internal static CityWorld NewOpportunityWorldForTests() => NewOpportunityWorld();


    // -- One action, and the objective is a field of it --------------------------
    // The panel used to offer a table row per button, because the dispatch path
    // validated every field of the request against ResourceExpeditionRules. What the
    // player writes now is the errand; the world still answers where it is walked.

    [Fact]
    public void Exploration_CarriesTheAmountThePlayerWrote_NotTheTablesFigure()
    {
        CityWorld world = NewOpportunityWorld();
        world.Resources.DepositToCityInventory(ResourceType.Food, 2);

        ExpeditionStartResult result = world.StartExploration(
            new[] { world.Hero!.Id },
            ResourceType.Wood,
            amount: 3);

        Assert.True(result.IsSuccess, result.Outcome.ToString());
        Expedition expedition = world.Expeditions[result.ExpeditionId!.Value];
        Assert.Equal(
            8,
            ResourceExpeditionRules
                .Definition(ResourceOpportunityKind.FallenWoodSearch).FullReturn);
        Assert.Equal(ExpeditionObjectiveKind.Gather, expedition.Objective.Kind);
        Assert.Equal(ResourceType.Wood, expedition.Objective.Resource);
        Assert.Equal(3, expedition.Objective.Amount);
    }

    [Fact]
    public void Exploration_ReservesTheSourceTheWorldChose()
    {
        CityWorld world = NewOpportunityWorld();
        world.Resources.DepositToCityInventory(ResourceType.Food, 2);
        ResourceOpportunity wood = Opportunity(world, ResourceOpportunityKind.FallenWoodSearch);

        ExpeditionStartResult result = world.StartExploration(
            new[] { world.Hero!.Id },
            ResourceType.Wood,
            amount: 2);

        Assert.True(result.IsSuccess, result.Outcome.ToString());
        Assert.Equal(ResourceOpportunityState.Reserved, wood.State);
        Assert.Equal(result.ExpeditionId, wood.ReservedByExpeditionId);
    }

    [Fact]
    public void Exploration_RefusesMoreThanTheSourceHolds()
    {
        CityWorld world = NewOpportunityWorld();

        ExpeditionStartResult result = world.StartExploration(
            new[] { world.Hero!.Id },
            ResourceType.Wood,
            amount: 9);

        Assert.Equal(ExpeditionStartOutcome.InvalidRequest, result.Outcome);
        Assert.Equal(
            ResourceOpportunityState.Available,
            Opportunity(world, ResourceOpportunityKind.FallenWoodSearch).State);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Exploration_RefusesAnEmptyErrand(int amount)
    {
        CityWorld world = NewOpportunityWorld();

        Assert.Equal(
            ExpeditionStartOutcome.InvalidRequest,
            world.StartExploration(new[] { world.Hero!.Id }, ResourceType.Wood, amount).Outcome);
    }

    [Fact]
    public void Exploration_SaysSoWhenTheCityKnowsNoSource_InsteadOfSendingAnyone()
    {
        CityWorld world = NewOpportunityWorld();

        ExpeditionStartResult result = world.StartExploration(
            new[] { world.Hero!.Id },
            ResourceType.Stone,
            amount: 1);

        Assert.Equal(ExpeditionStartOutcome.NoKnownSource, result.Outcome);
        Assert.Empty(world.Expeditions);
        Assert.Equal(CitizenCommitmentKind.None, world.Hero!.Commitment.Kind);
    }

    [Fact]
    public void Exploration_DoesNotOfferASourceAlreadyBeingWorked()
    {
        CityWorld world = NewOpportunityWorld();
        world.Resources.DepositToCityInventory(ResourceType.Food, 2);
        ExpeditionStartResult first = world.StartExploration(
            new[] { world.Hero!.Id },
            ResourceType.Wood,
            amount: 1);
        Assert.True(first.IsSuccess, first.Outcome.ToString());

        // A different answer from "no": the city knows where wood is, but that wood is
        // taken. Nothing else has been found yet, and finding more is what walking is for.
        Assert.Equal(
            ExpeditionStartOutcome.NoKnownSource,
            world.StartExploration(new[] { world.Hero!.Id }, ResourceType.Wood, 1).Outcome);
    }

    [Fact]
    public void Exploration_StillRequiresCampfireAndCache()
    {
        CityWorld world = NewOpportunityWorld(unlockResourceSorties: false);

        Assert.Equal(
            ExpeditionStartOutcome.ResourceSortiesUnavailable,
            world.StartExploration(new[] { world.Hero!.Id }, ResourceType.Wood, 1).Outcome);
    }

    [Fact]
    public void Errands_ListOneOptionPerResourceTheCityKnowsASourceOf()
    {
        CityWorld world = NewOpportunityWorld();

        ExpeditionPlanningSnapshot snapshot = ExpeditionPlanningSnapshot.From(world);

        // Two near-country sources, so two things to ask for -- and the trail is not
        // among them, because its reward is a discovery and not a material errand.
        Assert.Equal(
            new[] { ResourceType.Food, ResourceType.Wood }.OrderBy(value => (int)value),
            snapshot.Errands.Select(errand => errand.Resource));
        Assert.All(snapshot.Errands, errand => Assert.True(errand.CanDispatch));
        // Near country: there is no distance to warn about, so the panel is told none.
        Assert.All(snapshot.Errands, errand => Assert.Equal(0, errand.DistanceMetres));
    }

    [Fact]
    public void Errands_AreLockedUntilCampfireAndCacheStand()
    {
        CityWorld world = NewOpportunityWorld(unlockResourceSorties: false);

        ExpeditionPlanningSnapshot snapshot = ExpeditionPlanningSnapshot.From(world);

        Assert.NotEmpty(snapshot.Errands);
        Assert.All(snapshot.Errands, errand => Assert.False(errand.AccessUnlocked));
        Assert.All(snapshot.Errands, errand => Assert.False(errand.CanDispatch));
    }

    [Fact]
    public void Errands_AreBoundedByWhatTheSourceHoldsAndWhatTheStoreCanTake()
    {
        CityWorld world = NewOpportunityWorld();
        int capacity = world.AvailableFoundingStorageCapacity();

        ExpeditionPlanningSnapshot snapshot = ExpeditionPlanningSnapshot.From(world);

        ExpeditionPlanningSnapshot.ErrandOption wood =
            snapshot.Errands.Single(errand => errand.Resource == ResourceType.Wood);
        Assert.Equal(
            System.Math.Min(
                ResourceExpeditionRules
                    .Definition(ResourceOpportunityKind.FallenWoodSearch).FullReturn,
                capacity),
            wood.MaxAmount);
        // Anything at or below the bound is dispatchable, which is the whole point of
        // writing the amount instead of picking a row.
        Assert.True(
            world.StartExploration(
                new[] { world.Hero!.Id },
                ResourceType.Wood,
                wood.MaxAmount).IsSuccess);
    }

    [Fact]
    public void Errands_SayWhenEveryKnownSourceIsSpent_RatherThanDisappearing()
    {
        CityWorld world = NewOpportunityWorld();
        world.Resources.DepositToCityInventory(ResourceType.Food, 2);
        ExpeditionStartResult started = world.StartExploration(
            new[] { world.Hero!.Id },
            ResourceType.Wood,
            amount: 1);
        Assert.True(started.IsSuccess, started.Outcome.ToString());

        ExpeditionPlanningSnapshot.ErrandOption wood = ExpeditionPlanningSnapshot
            .From(world)
            .Errands
            .Single(errand => errand.Resource == ResourceType.Wood);

        // Still listed. "The wood we knew about is taken" is a different sentence from
        // "wood is not a thing here", and the first one teaches the lesson: walking
        // further is what finds more.
        Assert.True(wood.AllSourcesExhausted);
        Assert.False(wood.CanDispatch);
    }

    private static CityWorld NewOpportunityWorld(bool unlockResourceSorties = true)
    {
        CityWorld world = TestHelpers.NewHeroWorld();
        world.SeedStartingOpportunities();
        if (!unlockResourceSorties) return world;

        DepositCost(world, FoundingSiteModule.Campfire);
        ConstructionAuthorizationResult authorization =
            world.TryAuthorizeConstruction(ConstructionKind.FoundingSite);
        Assert.True(authorization.IsSuccess, authorization.Outcome.ToString());
        ConstructionProject project = world.Projects[authorization.ProjectId!.Value];
        CompleteActiveModule(world, project);
        CompleteModule(world, project, FoundingSiteModule.Cache);
        return world;
    }

    private static ResourceOpportunity Opportunity(
        CityWorld world,
        ResourceOpportunityKind kind) =>
        world.ResourceOpportunities.Values.Single(item => item.Kind == kind);

    private static void CompleteModule(
        CityWorld world,
        ConstructionProject project,
        FoundingSiteModule module)
    {
        DepositCost(world, module);
        ConstructionAuthorizationResult result =
            world.TryAuthorizeFoundingSiteModule(project.Id, module);
        Assert.True(result.IsSuccess, result.Outcome.ToString());
        CompleteActiveModule(world, project);
    }

    private static void CompleteActiveModule(CityWorld world, ConstructionProject project)
    {
        project.Progress = project.RequiredWork;
        world.AdvanceWorldTick();
    }

    private static void DepositCost(CityWorld world, FoundingSiteModule module)
    {
        foreach (RecipeInput input in FoundingSiteRules.InputsFor(module))
        {
            world.Resources.DepositToCityInventory(input.Resource, input.Amount);
        }
    }
}
