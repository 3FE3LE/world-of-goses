using System.Linq;
using WorldofGoses.Domain;
using WorldofGoses.Persistence;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// v42 → v43: a source has a place, and a gathering objective demands it.
/// </summary>
public sealed class MigrateV42ToV43Tests
{
    /// <summary>
    /// Everything a v42 city knew about is near country, and that is the truth rather
    /// than a compromise: the two sources it starts with are the ground by the gate, and
    /// a discovered one had no place to record because nothing recorded one. Back-filling
    /// a plausible depth would move sources the player has already been shown.
    /// </summary>
    [Fact]
    public void EverySourceAV42CityKnewAboutIsNearCountry()
    {
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();
        world.Resources.DepositToCityInventory(ResourceType.Food, 2);
        ResourceOpportunity wood = world.ResourceOpportunities.Values.First(
            opportunity => opportunity.Kind == ResourceOpportunityKind.FallenWoodSearch);
        ExpeditionStartResult started = world.StartResourceExpedition(
            wood.Id,
            new[] { world.Hero!.Id },
            ExpeditionRetreatPosture.ContinueAfterSetback);
        Assert.True(started.IsSuccess, started.Outcome.ToString());

        WorldSave v42 = WorldPersistence.Capture(world);
        v42.Version = 42;
        // The v42 shape: neither field existed, so a save read from disk arrives with
        // whatever the deserializer defaults them to. Written explicitly here so the
        // migration is what zeroes them and not the fixture.
        foreach (ResourceOpportunitySave opportunity in v42.ResourceOpportunities)
        {
            opportunity.DistancePx = 4_242;
        }
        foreach (ExpeditionSave expedition in v42.Expeditions)
        {
            expedition.ObjectiveFoundBeyondPx = 4_242;
        }

        WorldSave migrated = WorldPersistence.MigrateV42ToV43(v42);

        Assert.Equal(43, migrated.Version);

        // The rest of the chain is not this test's subject; it runs so the result reaches a
        // version Validate accepts.
        migrated = WorldPersistence.MigrateToCurrent(migrated);
        Assert.Equal(WorldSave.CurrentVersion, migrated.Version);
        Assert.All(migrated.ResourceOpportunities, o => Assert.Equal(0, o.DistancePx));
        Assert.All(migrated.Expeditions, e => Assert.Equal(0, e.ObjectiveFoundBeyondPx));

        WorldPersistence.Validate(migrated);
        CityWorld restored = WorldPersistence.FromSave(migrated);
        Assert.All(
            restored.ResourceOpportunities.Values,
            opportunity => Assert.Equal(0, opportunity.DistancePx));
        // And the party in flight keeps gathering where it already was.
        Expedition reloaded = restored.Expeditions[started.ExpeditionId!.Value];
        Assert.Equal(0, reloaded.Objective.FoundBeyondPx);
        Assert.True(reloaded.Objective.CountsAsFindAt(0));
    }

    [Fact]
    public void MigratingTheWrongVersionIsRefused()
    {
        WorldSave save = WorldPersistence.Capture(TestHelpers.NewHeroWorld());
        save.Version = 41;

        Assert.Throws<System.InvalidOperationException>(
            () => WorldPersistence.MigrateV42ToV43(save));
    }
}
