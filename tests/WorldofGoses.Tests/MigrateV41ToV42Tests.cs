using System.Linq;
using WorldofGoses.Domain;
using WorldofGoses.Persistence;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// v41 → v42: food stops being a requirement met at the gate and becomes provisions
/// eaten by the jornada.
/// </summary>
public sealed class MigrateV41ToV42Tests
{
    /// <summary>
    /// A party in flight was holding whatever its route demanded to be dispatched —
    /// a unit of Branches for a food forage, which was never food and was never going
    /// to be eaten. The hold goes back to the store it came from, and the party keeps
    /// walking on the jornada it already ate at home.
    /// </summary>
    [Fact]
    public void AnInFlightPartyGivesBackTheHoldItCouldNeverHaveEaten()
    {
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();
        world.Resources.DepositToCityInventory(ResourceType.Branches, 1);
        ResourceOpportunity forage = world.ResourceOpportunities.Values.First(
            opportunity => opportunity.Kind == ResourceOpportunityKind.NearbyFoodForage);
        ExpeditionStartResult started = world.StartResourceExpedition(
            forage.Id,
            new[] { world.Hero!.Id },
            ExpeditionRetreatPosture.ContinueAfterSetback);
        Assert.True(started.IsSuccess, started.Outcome.ToString());

        WorldSave v41 = WorldPersistence.Capture(world);
        v41.Version = 41;
        ExpeditionSave expedition = Assert.Single(v41.Expeditions);
        // The v41 shape: a requirement met at the gate, of whatever the route named.
        expedition.SupplyResource = ResourceType.Branches.ToString();
        expedition.SupplyAmount = 1;
        expedition.ReservationId = 91;
        expedition.RationsEaten = 0;
        v41.ResourceReservations.RemoveAll(
            reservation => reservation.OwnerEntityId == expedition.Id);
        v41.ResourceReservations.Add(new ResourceReservationSave
        {
            Id = 91,
            Resource = ResourceType.Branches.ToString(),
            Amount = 1,
            OwnerKind = ResourceReservationOwnerKind.Expedition.ToString(),
            OwnerEntityId = expedition.Id,
        });

        WorldSave migrated = WorldPersistence.MigrateV41ToV42(v41);
        Assert.Equal(42, migrated.Version);

        // Chain the remainder through MigrateToCurrent rather than naming each step:
        // this test is about the v41 → v42 conversion, and the chain only exists so the
        // result reaches a version Validate will accept.
        migrated = WorldPersistence.MigrateToCurrent(migrated);
        Assert.Equal(WorldSave.CurrentVersion, migrated.Version);
        Assert.Null(expedition.SupplyResource);
        Assert.Equal(0, expedition.SupplyAmount);
        Assert.Equal(0, expedition.RationsEaten);
        Assert.Null(expedition.ReservationId);
        Assert.DoesNotContain(
            migrated.ResourceReservations,
            reservation => reservation.Id == 91);

        // And it loads: a party carrying nothing owns the jornada it is in, which is
        // the honest state for one whose packs held something it could not eat.
        WorldPersistence.Validate(migrated);
        CityWorld restored = WorldPersistence.FromSave(migrated);
        Expedition reloaded = restored.Expeditions[started.ExpeditionId!.Value];
        Assert.Equal(0, reloaded.RationsCarried);
        Assert.Equal(0, reloaded.RationsEaten);
        Assert.Null(reloaded.ReservationId);
        Assert.Equal(1, restored.Resources.Available(ResourceType.Branches));
    }

    [Fact]
    public void MigratingTheWrongVersionIsRefused()
    {
        WorldSave save = WorldPersistence.Capture(TestHelpers.NewHeroWorld());
        save.Version = 40;

        Assert.Throws<System.InvalidOperationException>(
            () => WorldPersistence.MigrateV41ToV42(save));
    }
}
