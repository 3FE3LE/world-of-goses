#nullable enable
using System;
using System.Collections.Generic;

namespace WorldofGoses.Domain.Combat;

/// <summary>
/// Constructs the first observable expedition encounter from persistent world
/// state. No scene chooses participants, equipment, enemies, seed or rules.
/// </summary>
public static class ExpeditionCombatSessionFactory
{
    public const int LegacyRulesVersion = 1;

    /// <summary>
    /// The rules a saved expedition needs before the guided opening protects the party
    /// with its stat floor. Kept as its own constant rather than compared against
    /// <see cref="CurrentRulesVersion"/>: the floor arrived in version 2, and reading it
    /// off "the newest rules" silently took it away from every expedition already in
    /// flight the moment the newest rules changed.
    /// </summary>
    public const int TutorialFloorRulesVersion = 2;

    /// <summary>
    /// The rules under which the enemy is a property of the <em>route</em> and a fight is
    /// a property of the <em>encounter</em>. Before this, the tuning named for the opening
    /// was fielded by every modern expedition — measured, a material sortie met 75% of the
    /// standard enemy's health and a fraction of its power — and every encounter in one
    /// sortie was seeded alike, so the second fight of a journey re-rolled the first.
    /// </summary>
    public const int RouteScopedEnemyRulesVersion = 3;

    public const int CurrentRulesVersion = RouteScopedEnemyRulesVersion;

    /// <summary>
    /// The guided opening's enemies: weaker and far gentler than the standard, because the
    /// first thing a founder ever fights is a lesson. A property of that one route, not of
    /// the combat model.
    /// </summary>
    private static readonly EnemyCatalog.EncounterTuning OpeningEncounterTuning = new(
        HealthFactor: 0.75,
        PowerFactor: 0.08);

    /// <summary>
    /// What the road fields. PROVISIONAL, and deliberately the same numbers the opening
    /// uses.
    /// </summary>
    /// <remarks>
    /// The standard enemy is what belongs here, and the city cannot survive it yet:
    /// measured over 554 fights on 20 seeds, a lone founder wins the first meeting of a
    /// sortie and is defeated by the second, and from then on every fight ends on step zero
    /// because a party at zero health has no way back — nothing in the game restores health
    /// except wound treatment, and death does not exist yet (#69, #70, #72). Fielding the
    /// standard enemy today would not make the road dangerous, it would make one bad sortie
    /// permanent. The scaling this constant is standing in for is #43's, and the seam is
    /// here so that work has somewhere to land.
    /// </remarks>
    private static readonly EnemyCatalog.EncounterTuning RoadEncounterTuning =
        OpeningEncounterTuning;

    /// <summary>
    /// Deterministic, non-persistent opening baseline used only when the Founder
    /// has no real weapon. It reproduces from expedition identity for save replay
    /// but never mutates or masquerades as the Citizen's equipment loadout.
    /// A real equipped weapon takes precedence in <see cref="Create"/>.
    /// </summary>
    internal static WeaponChannelProfile OpeningBaselineFor(
        ExpeditionId expeditionId,
        int startTick)
    {
        ulong seed = unchecked((ulong)(uint)CityWorld.StableExpeditionSeed(
            expeditionId.Value,
            startTick));
        var random = new DeterministicRandom(seed);
        IReadOnlyList<WeaponFamily> families = TechniqueCatalog.SliceWeaponFamilies;
        // The family is drawn, but its channels are not invented: a borrowed
        // weapon is still a plain weapon of its family. Shipping 1.0/1.0 here
        // made the drawn family cosmetic.
        return WeaponFamilyChannels.ProfileFor(families[random.NextInt(families.Count)]);
    }

    /// <summary>
    /// Whether this encounter is the guided opening and therefore carries the
    /// tutorial stat floor. A property of the route, not of the party: the
    /// Spirit Trail is the first thing a founder ever fights, and it protects
    /// them whether they arrive armed or not.
    /// </summary>
    internal static bool IsOpeningTutorialEncounter(Expedition expedition) =>
        expedition.ResourceOpportunityKind == ResourceOpportunityKind.SpiritTrailSearch
        && expedition.CombatRulesVersion >= TutorialFloorRulesVersion;

    /// <summary>
    /// Whether a citizen has to borrow the deterministic non-persistent
    /// profile because they own no weapon. Compatibility only: a founder
    /// created through onboarding materialises a real one, and a legacy save
    /// that was genuinely unarmed stays unarmed rather than growing a weapon
    /// its player never chose.
    /// </summary>
    internal static bool NeedsLegacyWeaponFallback(Citizen citizen) =>
        citizen.EquipmentLoadout.Weapon is null;

    public static CombatSession Create(
        Expedition expedition,
        IReadOnlyDictionary<CitizenId, Citizen> citizens)
    {
        ArgumentNullException.ThrowIfNull(expedition);
        ArgumentNullException.ThrowIfNull(citizens);

        var balance = CombatBalanceConfig.Default;
        var service = new CombatExpeditionService(combat: balance);
        var party = new List<CombatantState>(expedition.MemberIds.Count);
        var plans = new Dictionary<string, CombatantPlan>();
        for (int index = 0; index < expedition.MemberIds.Count; index++)
        {
            CitizenId citizenId = expedition.MemberIds[index];
            if (!citizens.TryGetValue(citizenId, out Citizen? citizen))
            {
                throw new InvalidOperationException(
                    $"Expedition {expedition.Id.Value} references missing citizen {citizenId.Value}.");
            }
            CombatantState member = service.PrepareSessionMember(
                citizen,
                // Two independent questions that used to share one answer
                // (#26). "Which weapon profile does this combatant fight
                // with" is about the citizen; "does the opening protect the
                // player" is about the expedition. Keying both on
                // `Weapon is null` meant that giving the founder a real
                // weapon would silently take the tutorial floor away with it
                // — the fallback and the protection were the same branch, so
                // removing the fallback removed the protection.
                openingBaseline: NeedsLegacyWeaponFallback(citizen)
                    ? OpeningBaselineFor(expedition.Id, expedition.StartTick)
                    : null,
                applyOpeningTutorialBaseline:
                    IsOpeningTutorialEncounter(expedition),
                positionX: balance.PartyStartingX + index * balance.PartyStartingSpacing);
            party.Add(member);
            plans[member.Id] = new CombatantPlan(
                index,
                Array.Empty<string>(),
                PreferredTargetId: null,
                RetreatWhenBelowThreshold: false);
        }

        EnemyCatalog.EncounterTuning tuning = EnemyTuningFor(expedition);
        string encounterId = EncounterIdFor(expedition);
        var enemies = new List<CombatantState>
        {
            EnemyCatalog.Create(
                EnemyArchetype.MeleeEnemy,
                $"{encounterId}.enemy0",
                positionX: balance.EnemyMeleeStartingX,
                tuning: tuning),
            EnemyCatalog.Create(
                EnemyArchetype.RangedEnemy,
                $"{encounterId}.enemy1",
                positionX: balance.EnemyRangedStartingX,
                tuning: tuning),
        };
        var statuses = new StatusResolver(balance);
        var resolver = new TechniqueResolver(
            new DefensiveStatisticsCalculator(StatisticsBalanceConfig.Default),
            statuses,
            balance);
        var encounter = new CombatEncounter(
            encounterId,
            party,
            enemies,
            plans,
            resolver,
            statuses,
            new DeterministicRandom(SeedFor(expedition)),
            balance);
        return new CombatSession(encounter);
    }

    /// <summary>
    /// Which enemy this route fields. The opening's gentler pair belongs to the opening;
    /// everywhere else the standard one, which is what makes a road able to go badly.
    /// </summary>
    /// <remarks>
    /// This used to read <c>CombatRulesVersion &gt;= CurrentRulesVersion</c>, so the
    /// opening's tuning was fielded by every modern expedition and no road fight could
    /// produce a setback. An expedition saved under the older rules keeps the enemy it was
    /// fighting: changing the enemy under an in-flight fight would make its persisted
    /// replay disagree with its recorded outcome, which the save applier refuses outright.
    /// </remarks>
    private static EnemyCatalog.EncounterTuning EnemyTuningFor(Expedition expedition)
    {
        if (expedition.CombatRulesVersion < RouteScopedEnemyRulesVersion)
        {
            return expedition.CombatRulesVersion >= TutorialFloorRulesVersion
                ? OpeningEncounterTuning
                : EnemyCatalog.EncounterTuning.Standard;
        }
        return IsOpeningTutorialEncounter(expedition)
            ? OpeningEncounterTuning
            : RoadEncounterTuning;
    }

    /// <summary>
    /// This encounter's identity. A diced road holds several meetings, so the identity of a
    /// fight is the expedition <em>and</em> the tick the party stopped to fight it.
    /// </summary>
    private static string EncounterIdFor(Expedition expedition)
    {
        string root = $"expedition.{expedition.Id.Value}.encounter";
        return expedition.CombatRulesVersion >= RouteScopedEnemyRulesVersion
            && !IsOpeningTutorialEncounter(expedition)
            && expedition.EncounterStartedAtTick is int startedAt
                ? $"{root}@{startedAt}"
                : root;
    }

    /// <summary>
    /// The dice this fight rolls. Drawn from persisted state only, so a save replays the
    /// same fight: the expedition's stable seed, mixed with the tick the fight began.
    /// </summary>
    /// <remarks>
    /// Without the tick, every encounter of one sortie drew the same numbers — the second
    /// fight of a journey re-rolled the first against a party that had not changed, so a
    /// road that held three meetings held one meeting three times.
    /// </remarks>
    private static ulong SeedFor(Expedition expedition)
    {
        ulong seed = unchecked((ulong)(uint)CityWorld.StableExpeditionSeed(
            expedition.Id.Value,
            expedition.StartTick));
        // The authored opening keeps the dice it was tuned with. It holds exactly one
        // meeting, so it has nothing to distinguish — and that fight is the tutorial: it
        // was balanced against a particular fight, long enough for a player to see a skill
        // come off cooldown, and re-seeding it would quietly re-roll the lesson.
        if (expedition.CombatRulesVersion < RouteScopedEnemyRulesVersion
            || IsOpeningTutorialEncounter(expedition)
            || expedition.EncounterStartedAtTick is not int startedAt)
        {
            return seed;
        }
        // Mixed rather than added: the 64-bit sibling of the constant
        // `StableExpeditionSeed` already multiplies by, so two fights a tick apart are
        // not two fights one number apart.
        return unchecked((seed ^ (ulong)(uint)startedAt) * 0x9E3779B97F4A7C15UL);
    }
}
