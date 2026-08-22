using System.Linq;
using WorldofGoses.Domain;
using WorldofGoses.Persistence;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// v43 → v44: the city remembers whether it has already met its first neighbour.
/// </summary>
public sealed class MigrateV43ToV44Tests
{
    /// <summary>
    /// A city that already holds more than one citizen is plainly past the milestone, and is
    /// stamped as such at the tick the save was written. Leaving it null would hand an
    /// established city a free neighbour on its next sortie; back-dating it to a journey
    /// nobody recorded would invent history.
    /// </summary>
    [Fact]
    public void ACityThatAlreadyHasNeighboursIsPastTheMilestone()
    {
        CityWorld world = TestHelpers.NewProductionWorld();
        Assert.True(world.Citizens.Count > 1);
        WorldSave v43 = WorldPersistence.Capture(world);
        v43.Version = 43;
        v43.FirstCitizenMetAtTick = null;

        WorldSave migrated = WorldPersistence.MigrateV43ToV44(v43);

        Assert.Equal(44, migrated.Version);
        Assert.Equal(migrated.CurrentTick, migrated.FirstCitizenMetAtTick);
        // The step under test lands on 44; the rest of the way to today is the
        // chain's job, so this test survives the next schema bump.
        WorldPersistence.MigrateToCurrent(migrated);
        WorldPersistence.Validate(migrated);
        Assert.Equal(
            migrated.FirstCitizenMetAtTick,
            WorldPersistence.FromSave(migrated).FirstCitizenMetAtTick);
    }

    /// <summary>And a city still alone has met nobody, which null is the truth about.</summary>
    [Fact]
    public void ACityStillAloneHasMetNobody()
    {
        CityWorld world = TestHelpers.NewHeroWorld();
        Assert.Single(world.Citizens);
        WorldSave v43 = WorldPersistence.Capture(world);
        v43.Version = 43;
        v43.FirstCitizenMetAtTick = 4242;

        WorldSave migrated = WorldPersistence.MigrateV43ToV44(v43);

        Assert.Null(migrated.FirstCitizenMetAtTick);
        Assert.Null(WorldPersistence.FromSave(WorldPersistence.MigrateToCurrent(migrated)).FirstCitizenMetAtTick);
    }

    [Fact]
    public void MigratingTheWrongVersionIsRefused()
    {
        WorldSave save = WorldPersistence.Capture(TestHelpers.NewHeroWorld());
        save.Version = 42;

        Assert.Throws<System.InvalidOperationException>(
            () => WorldPersistence.MigrateV43ToV44(save));
    }
}
