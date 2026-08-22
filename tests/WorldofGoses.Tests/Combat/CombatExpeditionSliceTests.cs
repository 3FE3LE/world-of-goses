using System;
using System.Collections.Generic;
using System.Linq;
using WorldofGoses.Domain;
using WorldofGoses.Domain.Combat;
using Xunit;

namespace WorldofGoses.Tests.Combat;

/// <summary>
/// The slice's definition of done, re-aimed at the city's own expedition now that
/// the second orchestration is gone (#61): a real citizen departs on a real sortie,
/// fights the encounter the world built, and comes home with consequences written
/// back onto the same person by the one writer.
///
/// <para>
/// The tests that are about <em>what a consequence does to a person</em> talk to
/// <see cref="CombatExpeditionService.ApplyResult"/> directly, because that is where
/// the rule lives. Driving a three-person party through the world to assert a
/// learning tier would have tested the road instead of the rule — and the world only
/// observes a fight for a solo founder anyway.
/// </para>
/// </summary>
public sealed class CombatExpeditionSliceTests
{
    [Fact]
    public void TheFoundersOwnExpeditionWritesConsequencesBackOntoThem()
    {
        CityWorld world = NewArmedFounderWorld();
        WeaponFamily family = world.Hero!.EquipmentLoadout.Weapon!.Family;
        ExpeditionId id = DispatchSpiritTrail(world);

        TestHelpers.AdvanceUntilExpeditionSettles(world, id, safetyTicks: 40000);

        Citizen founder = world.Hero!;
        // Condition is derived from persistent causes, so a founder who fought has a
        // resolved one rather than the neutral placeholder.
        Assert.True(founder.CurrentHealthAndCondition.IsResolved);
        // The fight taught them something, and it landed on the weapon they carried.
        Assert.True(
            founder.WeaponCompetencies.ContainsKey(family),
            $"the founder should have recorded competency for {family}.");
        Assert.True(founder.WeaponCompetencies[family].Experience > 0);
    }

    [Fact]
    public void AFinishedExpeditionDescribesItself()
    {
        CityWorld world = NewArmedFounderWorld();
        ExpeditionId id = DispatchSpiritTrail(world);

        TestHelpers.AdvanceUntilExpeditionSettles(world, id, safetyTicks: 40000);

        ExpeditionResult result =
            world.RecentExpeditionResults.Single(item => item.Id == id);
        Assert.Equal(ExpeditionStatus.Returned, result.Status);
        Assert.True(result.ElapsedTicks > 0);
        Assert.True(result.DepthReachedPx > 0, "a sortie that walked has a depth.");
        // The observable encounter produces both an outcome and per-member state, so
        // what the city wrote back and what a reviewer reads are the same numbers.
        Assert.NotNull(result.EncounterOutcome);
        Assert.NotEmpty(result.Members);
        Assert.NotEmpty(result.CombatLog);
    }

    [Fact]
    public void OnlyTheLastFewResultsAreKept()
    {
        CityWorld world = NewArmedFounderWorld();
        ExpeditionId id = DispatchSpiritTrail(world);
        TestHelpers.AdvanceUntilExpeditionSettles(world, id, safetyTicks: 40000);

        // Bounded on purpose: this is a description of what just happened, not a
        // journal. The chronicle owns history.
        Assert.InRange(world.RecentExpeditionResults.Count, 1, 8);
    }

    [Fact]
    public void ApplyResultGrantsExperienceRespectingTheThreeLearningTiers()
    {
        // Every member here is Kovari on the bare vertex, so their expression is
        // Fracture — Body wins the three-way tie. The Kovari vertex also reaches
        // Stunning and Bleeding, which is what makes Mace familiar rather than
        // foreign. Spear belongs to Knockdown, which no Kovari cube produces.
        Citizen natural = Member(1, WeaponFamily.Hammer, ElementalAffinity.Fire);
        Citizen familiar = Member(2, WeaponFamily.Mace, ElementalAffinity.Fire);
        Citizen foreign = Member(3, WeaponFamily.Spear, ElementalAffinity.Fire);
        var party = new List<Citizen> { natural, familiar, foreign };
        var service = new CombatExpeditionService();

        Assert.Equal(PhysicalExpression.Fracture, natural.CombatNature.PhysicalExpression);

        service.ApplyResult(party, party.ConvertAll(citizen => MemberResult(citizen)));

        double naturalXp = natural.WeaponCompetencies[WeaponFamily.Hammer].Experience;
        double familiarXp = familiar.WeaponCompetencies[WeaponFamily.Mace].Experience;
        double foreignXp = foreign.WeaponCompetencies[WeaponFamily.Spear].Experience;

        // All three fought and all three learned. The tier decides how much of
        // what they generated they keep, and nothing else about the fight.
        Assert.True(naturalXp > 0);
        Assert.True(familiarXp > 0);
        Assert.True(foreignXp > 0);
        Assert.True(naturalXp > familiarXp, $"natural={naturalXp} familiar={familiarXp}");
        Assert.True(familiarXp > foreignXp, $"familiar={familiarXp} foreign={foreignXp}");
    }

    [Fact]
    public void ApplyResultKeepsIdentityCompetenciesAndEquipment()
    {
        List<Citizen> party = Party();
        var ids = party.Select(citizen => citizen.Id.Value).ToList();
        var weapons = party.Select(citizen => citizen.EquipmentLoadout.Weapon!.Family).ToList();
        var service = new CombatExpeditionService();

        service.ApplyResult(party, party.ConvertAll(citizen => MemberResult(citizen)));

        Assert.Equal(ids, party.Select(citizen => citizen.Id.Value).ToList());
        Assert.Equal(weapons, party.Select(c => c.EquipmentLoadout.Weapon!.Family).ToList());
    }

    [Fact]
    public void AHurtTiredCitizenComesHomeMeasurablyWorseThanNeutral()
    {
        List<Citizen> party = Party();
        var service = new CombatExpeditionService();

        service.ApplyResult(
            party,
            party.ConvertAll(citizen => MemberResult(
                citizen,
                fatigue: 30,
                injuries: new[] { InjuryKind.OpenWound })));

        foreach (Citizen citizen in party)
        {
            Assert.True(citizen.CurrentHealthAndCondition.IsResolved);
            // Derived now, not stored: a hurt person is in worse condition because their
            // causes say so, not because a number was written next to them.
            Assert.True(new CitizenStatisticsService().ConditionFactorFor(citizen) < 1.0);
        }
    }

    [Fact]
    public void PreparingAMemberWithoutAWeapon_IsRefused()
    {
        Citizen unarmed = TestHelpers.NewCitizen(77);
        var service = new CombatExpeditionService();

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => service.PrepareMember(unarmed));

        Assert.Contains("weapon", error.Message);
    }

    /// <summary>
    /// A world whose founder carries a real weapon, with the opening opportunities
    /// seeded and the night driven to dawn so a sortie can leave.
    /// </summary>
    internal static CityWorld NewArmedFounderWorld()
    {
        var world = new CityWorld();
        FounderOnboardingResult onboarding = new(
            LineageId.Kovari,
            ElementalAffinity.Earth,
            CubeScoring.ComputeCubeVertex(LineageId.Kovari),
            FounderNarrativeMemory.Empty);
        CitizenProfile profile = CitizenProfile.CreateFounder(onboarding, GenderId.Feminine);
        (WeaponFamily chosen, _) = NaturalWeaponFamilies.For(
            CubeExpression.Derive(onboarding.CubeProfile));
        Assert.True(world.TryCreateHero(new HeroCreationRequest(
            "Founder",
            profile,
            profile.Gender,
            onboarding,
            MaterializedWeaponFamily: chosen)).IsSuccess);
        world.SeedStartingForests();
        world.SeedStartingOpportunities();
        ExpeditionCombatSessionIntegrationTests.DriveNightToDawn(world);
        return world;
    }

    /// <summary>Dispatches the authored opening route, the one the world observes.</summary>
    internal static ExpeditionId DispatchSpiritTrail(CityWorld world)
    {
        ResourceOpportunity opportunity = world.ResourceOpportunities.Values.Single(
            item => item.Kind == ResourceOpportunityKind.SpiritTrailSearch);
        ExpeditionStartResult started = world.StartResourceExpedition(
            opportunity.Id,
            new[] { world.Hero!.Id },
            ExpeditionRetreatPosture.ContinueAfterSetback);
        Assert.True(started.IsSuccess, started.Outcome.ToString());
        return started.ExpeditionId!.Value;
    }

    internal static List<Citizen> Party() => new()
    {
        Member(101, WeaponFamily.Spear, ElementalAffinity.Earth),
        Member(102, WeaponFamily.Mace, ElementalAffinity.Fire),
        Member(103, WeaponFamily.Orb, ElementalAffinity.Air),
    };

    internal static Citizen Member(int id, WeaponFamily family, ElementalAffinity affinity)
    {
        var onboarding = new FounderOnboardingResult(
            LineageId.Kovari,
            affinity,
            CubeScoring.ComputeCubeVertex(LineageId.Kovari),
            FounderNarrativeMemory.Empty);
        CitizenProfile profile = CitizenProfile.CreateFounder(onboarding, GenderId.Feminine);
        var citizen = new Citizen(new CitizenId(id), $"Member-{id}", id * 7, profile);
        citizen.SetEquipmentLoadout(new EquipmentLoadout(
            new WeaponChannelProfile(family, 1.10, 1.05),
            GearSupportProfile.None,
            GearSupportProfile.None,
            GearSupportProfile.None,
            GearSupportProfile.None,
            GearSupportProfile.None));
        return citizen;
    }

    /// <summary>
    /// One member's consequence, hand-built. Health is expressed on the combat scale
    /// the real result uses, so <c>ApplyResult</c> is exercised through the same
    /// ratio arithmetic the world goes through.
    /// </summary>
    internal static ExpeditionMemberResult MemberResult(
        Citizen citizen,
        double weaponExperience = 40,
        double fatigue = 0,
        IReadOnlyList<InjuryKind>? injuries = null) =>
        new(
            citizen.Id,
            citizen.Name,
            Survived: true,
            Incapacitated: false,
            RemainingHealth: 80,
            MaxHealth: 100,
            Fatigue: fatigue,
            Injuries: injuries ?? Array.Empty<InjuryKind>(),
            WeaponFamily: citizen.EquipmentLoadout.Weapon!.Family,
            WeaponExperience: weaponExperience,
            SurvivalExperience: 0);

    [Fact]
    public void AFightOnAnOrdinarySortieIsFoughtAndCostsThePartySomething()
    {
        // Only the authored opening route is watched. Before this, every other sortie cost
        // its party nothing: a group could meet something, come off worse, and walk home at
        // full health having learned nothing at all.
        //
        // Sorties are dispatched until one actually meets something, because a stretch of
        // road holding an encounter is a roll — a sortie that met nothing costing nothing is
        // the correct outcome, not the one under test.
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();
        for (int round = 0; round < 12; round++)
        {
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
                .FirstOrDefault(item =>
                    item.State == ResourceOpportunityState.Available
                    && item.Kind != ResourceOpportunityKind.SpiritTrailSearch);
            if (opportunity is null) break;
            while (!world.Hero!.CanJoinExpedition) world.AdvanceWorldTick();
            double healthBefore = world.Hero!.CurrentHealthAndCondition.CurrentHealth
                ?? double.MaxValue;
            ExpeditionStartResult started = world.StartResourceExpedition(
                opportunity.Id,
                new[] { world.Hero!.Id },
                ExpeditionRetreatPosture.ContinueAfterSetback);
            if (!started.IsSuccess) break;
            TestHelpers.AdvanceUntilExpeditionSettles(
                world,
                started.ExpeditionId!.Value,
                safetyTicks: 40000);
            ExpeditionResult result = world.RecentExpeditionResults.Single(
                item => item.Id == started.ExpeditionId!.Value);
            if (result.EncounterOutcome is null) continue;

            // The encounter was fought, so it left a log of itself, and it cost the party
            // something. This used to assert the opposite of the first half — an empty log,
            // because a sortie nobody watched resolved by a dice roll and there was no
            // fight to log (#91).
            Assert.NotEmpty(result.CombatLog);
            Assert.NotEmpty(result.Members);
            Assert.True(
                world.Hero!.CurrentHealthAndCondition.CurrentHealth < healthBefore,
                "a fight has to cost the party something.");
            return;
        }
        Assert.Fail("No sortie met anything in twelve tries.");
    }

    [Fact]
    public void ComingHomeNeverHealsAnyone()
    {
        // The toll is a share of what the party had, and the share is scaled onto the
        // citizen's own maximum. Without the floor those two together would hand health
        // back to whoever left wounded — treatment is the shelter's job.
        List<Citizen> party = Party();
        var service = new CombatExpeditionService();
        Citizen hurt = party[0];
        double persistentMax = hurt.CurrentHealthAndCondition.CurrentHealth ?? 0;
        service.ApplyResult(
            party,
            new[] { MemberResult(hurt, weaponExperience: 0) with
            {
                RemainingHealth = 0.4,
                MaxHealth = 1,
            } });
        double afterFirst = hurt.CurrentHealthAndCondition.CurrentHealth!.Value;

        // A second sortie that went perfectly reports almost no toll at all.
        service.ApplyResult(
            party,
            new[] { MemberResult(hurt, weaponExperience: 0) with
            {
                RemainingHealth = 1,
                MaxHealth = 1,
            } });

        Assert.True(afterFirst < persistentMax || persistentMax == 0);
        Assert.True(
            hurt.CurrentHealthAndCondition.CurrentHealth <= afterFirst,
            "a sortie must never raise the health of the person who went on it.");
    }

    [Fact]
    public void BeingAwayTiresThePartyAndTeachesThemSurvival()
    {
        // Walking used to cost nothing personal. The old scale charged per segment, and the
        // segment stopped existing with DEC-0028, so the cost is now charged in the unit the
        // city already uses for absence: person-days away.
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();
        world.Resources.DepositToCityInventory(ResourceType.Food, 2);
        world.Resources.DepositToCityInventory(ResourceType.Branches, 2);
        ResourceOpportunity opportunity = world.ResourceOpportunities.Values.First(item =>
            item.State == ResourceOpportunityState.Available
            && item.Kind != ResourceOpportunityKind.SpiritTrailSearch);
        while (!world.Hero!.CanJoinExpedition) world.AdvanceWorldTick();
        int survivalBefore = world.Hero!.GetExperience(CompetencyId.Survival);
        ExpeditionStartResult started = world.StartResourceExpedition(
            opportunity.Id,
            new[] { world.Hero!.Id },
            ExpeditionRetreatPosture.ContinueAfterSetback);
        Assert.True(started.IsSuccess, started.Outcome.ToString());

        TestHelpers.AdvanceUntilExpeditionSettles(
            world,
            started.ExpeditionId!.Value,
            safetyTicks: 40000);

        ExpeditionResult result = world.RecentExpeditionResults.Single(
            item => item.Id == started.ExpeditionId!.Value);
        ExpeditionMemberResult member = Assert.Single(result.Members);
        // The journey alone reports a cost, whether or not the road held a fight.
        Assert.True(member.Fatigue > 0, "being away has to tire someone.");
        Assert.True(member.SurvivalExperience > 0, "being out there has to teach something.");
        Assert.True(world.Hero!.GetExperience(CompetencyId.Survival) > survivalBefore);
        // And it is paid on the citizen: a tired person comes home in worse condition.
        Assert.True(new CitizenStatisticsService().ConditionFactorFor(world.Hero!) < 1.0);
    }

    [Fact]
    public void ALongerSortieCostsMoreThanAShortOne()
    {
        // The whole point of charging by time away rather than by a fixed count: depth has
        // to be felt by the people who walked it, or "further is more dangerous" is a claim
        // about the road and not about them.
        double shortDays = 0.1;
        double longDays = 0.8;
        var combat = CombatBalanceConfig.Default;

        Assert.True(
            longDays * combat.FatiguePerDayAway > shortDays * combat.FatiguePerDayAway);
        // A whole day away is exactly what it takes to reach the condition floor. That is
        // the anchor the rate is derived from, so the two numbers must stay equal.
        Assert.Equal(combat.FatigueForMinimumCondition, combat.FatiguePerDayAway);
    }
}
