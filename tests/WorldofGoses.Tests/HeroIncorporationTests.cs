using System;
using System.Linq;
using WorldofGoses.Domain;
using WorldofGoses.Persistence;
using Xunit;

namespace WorldofGoses.Tests;

public class HeroIncorporationTests
{
    [Fact]
    public void TryIncorporateHero_RecognisesCitizenWithoutReplacingFounder()
    {
        CityWorld world = TestHelpers.NewProductionWorld();
        Citizen founder = world.Hero!;
        var citizenId = new CitizenId(4);

        HeroIncorporationResult result = world.TryIncorporateHero(citizenId);

        Assert.True(result.IsSuccess);
        Assert.True(world.GetCitizen(citizenId)!.IsHero);
        Assert.Equal(founder.Id, world.Hero!.Id);
    }

    [Fact]
    public void TryIncorporateHero_RejectsUnknownAndExistingHero()
    {
        CityWorld world = TestHelpers.NewHeroWorld();

        Assert.Equal(
            HeroIncorporationOutcome.CitizenNotFound,
            world.TryIncorporateHero(new CitizenId(999)).Outcome);
        Assert.Equal(
            HeroIncorporationOutcome.AlreadyHero,
            world.TryIncorporateHero(world.Hero!.Id).Outcome);
    }

    /// <summary>
    /// Walking is availability, not identity. This test asserted the exact opposite
    /// until DEC-0037: dispatch refused any member without <c>RoleId.Hero</c>, so the
    /// founder could leave from birth and everyone else needed a grant first. A citizen
    /// who is whole, uncommitted and stable sets out, hero or not — and incorporation
    /// stays available for what it means rather than for what it used to unlock.
    /// </summary>
    [Fact]
    public void StartExpedition_AcceptsAnAvailableCitizenWhoWasNeverIncorporated()
    {
        CityWorld world = TestHelpers.NewProductionWorld();
        var citizenId = new CitizenId(4);
        world.Resources.DepositToCityInventory(ResourceType.Wood, 1);
        Assert.False(world.GetCitizen(citizenId)!.IsHero);

        ExpeditionStartResult accepted = world.StartExpedition(
            ExpeditionRequest.Reconnaissance(citizenId));

        Assert.True(accepted.IsSuccess, accepted.Outcome.ToString());
        Assert.True(world.IsCitizenOnActiveExpedition(citizenId));
        Assert.False(world.GetCitizen(citizenId)!.IsHero);
    }

    [Fact]
    public void IncorporatedHero_RoundTripsWithoutChangingPrincipalHero()
    {
        CityWorld world = TestHelpers.NewProductionWorld();
        Citizen founder = world.Hero!;
        var citizenId = new CitizenId(4);
        Assert.True(world.TryIncorporateHero(citizenId).IsSuccess);

        CityWorld restored = WorldPersistence.FromSave(WorldPersistence.Capture(world));

        Assert.True(restored.GetCitizen(citizenId)!.IsHero);
        Assert.Equal(founder.Id, restored.Hero!.Id);
    }

    /// <summary>
    /// What a save owes about an expedition member is that the person exists — not that
    /// somebody granted them a role. This asserted the exact opposite until DEC-0038,
    /// and it pinned the leftover in the one layer where a leftover is not cosmetic:
    /// dispatch already accepted an available citizen who was never incorporated, so the
    /// first such journey would have written a save that refuses to load.
    /// </summary>
    [Fact]
    public void Validate_AcceptsExpeditionMemberWhoWasNeverIncorporated()
    {
        CityWorld world = TestHelpers.NewProductionWorld();
        var citizenId = new CitizenId(4);
        world.Resources.DepositToCityInventory(ResourceType.Wood, 1);
        Assert.True(world.StartExpedition(
            ExpeditionRequest.Reconnaissance(citizenId)).IsSuccess);
        Assert.False(world.GetCitizen(citizenId)!.IsHero);
        WorldSave save = WorldPersistence.Capture(world);

        WorldPersistence.Validate(save);
        CityWorld restored = WorldPersistence.FromSave(save);

        Assert.True(restored.IsCitizenOnActiveExpedition(citizenId));
        Assert.False(restored.GetCitizen(citizenId)!.IsHero);
    }

    [Fact]
    public void MigrateV16ToV17_RecognisesPreviouslyDispatchedMembers()
    {
        CityWorld world = TestHelpers.NewProductionWorld();
        var citizenId = new CitizenId(4);
        world.Resources.DepositToCityInventory(ResourceType.Wood, 1);
        Assert.True(world.TryIncorporateHero(citizenId).IsSuccess);
        Assert.True(world.StartExpedition(
            ExpeditionRequest.Reconnaissance(citizenId)).IsSuccess);
        WorldSave legacy = WorldPersistence.Capture(world);
        legacy.Version = 16;
        legacy.Citizens.Single(c => c.Id == citizenId.Value).Roles.RemoveAll(
            role => role.Id == RoleId.Hero.Value);

        WorldSave migrated = WorldPersistence.MigrateV16ToV17(legacy);

        Assert.Equal(17, migrated.Version);
        Assert.Contains(
            migrated.Citizens.Single(c => c.Id == citizenId.Value).Roles,
            role => role.Id == RoleId.Hero.Value);
        // The step under test is asserted above; the rest of the way to today
        // is the chain's own job, so this test survives future schema bumps.
        WorldSave current = WorldPersistence.MigrateToCurrent(migrated);
        Assert.Equal(WorldSave.CurrentVersion, current.Version);
        WorldPersistence.Validate(current);
    }
}
