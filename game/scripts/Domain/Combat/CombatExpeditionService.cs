#nullable enable
using System;
using System.Collections.Generic;

namespace WorldofGoses.Domain.Combat;

/// <summary>
/// Application seam for combat consequences. It prepares a citizen into a
/// combatant and writes an expedition's results back, and is the ONLY
/// place that writes consequences onto a persistent
/// <see cref="Citizen"/>. A scene calls this; a scene never mutates a citizen.
///
/// <para>
/// The party is built from the real citizens: each member's derived statistics
/// come from <see cref="CitizenStatisticsService"/> at preparation time, and each
/// <see cref="CombatantState"/> keeps its <see cref="CitizenId"/> so the result can
/// be written back to the same person. No parallel persistent combatant exists.
/// </para>
/// </summary>
public sealed class CombatExpeditionService
{
    private readonly CitizenStatisticsService _statistics;
    private readonly CompetencyLevelCurve _curve;
    private readonly StatisticsBalanceConfig _stats;
    private readonly CombatBalanceConfig _combat;

    public CombatExpeditionService(
        StatisticsBalanceConfig? stats = null,
        CombatBalanceConfig? combat = null)
    {
        _stats = stats ?? StatisticsBalanceConfig.Default;
        _combat = combat ?? CombatBalanceConfig.Default;
        _stats.Validate();
        _combat.Validate();
        _statistics = new CitizenStatisticsService(_stats);
        _curve = new CompetencyLevelCurve(_stats, _combat);
    }

    /// <summary>
    /// Snapshots a citizen into an encounter-ready combatant. General combat
    /// preparation requires a real equipped weapon; the opening Spirit Trail uses
    /// <see cref="PrepareSessionMember"/>'s explicit, non-persistent baseline until
    /// onboarding owns the first real weapon choice.
    /// </summary>
    public CombatantState PrepareMember(Citizen citizen, double citySupportFactor = 1.0)
        => PrepareMember(citizen, citySupportFactor, oneActiveSkill: false);

    /// <summary>
    /// Prepares the bounded live-view slice: exactly one Active Skill per member.
    /// The broader debug run retains the full modular catalog.
    /// </summary>
    internal CombatantState PrepareSessionMember(
        Citizen citizen,
        WeaponChannelProfile? openingBaseline = null,
        bool applyOpeningTutorialBaseline = false,
        double citySupportFactor = 1.0,
        double positionX = 0)
        => PrepareMember(
            citizen,
            citySupportFactor,
            oneActiveSkill: true,
            positionX,
            openingBaseline,
            applyOpeningTutorialBaseline);

    private CombatantState PrepareMember(
        Citizen citizen,
        double citySupportFactor,
        bool oneActiveSkill,
        double positionX = 0,
        WeaponChannelProfile? openingBaseline = null,
        bool applyOpeningTutorialBaseline = false)
    {
        ArgumentNullException.ThrowIfNull(citizen);
        WeaponChannelProfile weapon = citizen.EquipmentLoadout.Weapon
            ?? openingBaseline
            ?? throw new InvalidOperationException(
                $"Citizen {citizen.Id.Value} needs an equipped weapon before departing.");
        bool usesOpeningBaseline = citizen.EquipmentLoadout.Weapon is null;
        EquipmentLoadout combatLoadout = usesOpeningBaseline
            ? new EquipmentLoadout(
                weapon,
                citizen.EquipmentLoadout.Helmet,
                citizen.EquipmentLoadout.Chest,
                citizen.EquipmentLoadout.Legs,
                citizen.EquipmentLoadout.Boots,
                citizen.EquipmentLoadout.Gloves)
            : citizen.EquipmentLoadout;

        // Resolve condition from persistent causes so the statistics context is
        // derived, never assigned arbitrarily.
        double maxHealth = MaxHealthOf(citizen, citySupportFactor);
        double currentHealth = citizen.CurrentHealthAndCondition.CurrentHealth ?? maxHealth;
        ConditionFactorBreakdown condition = CombatConditionFactor.Derive(
            currentHealth,
            maxHealth,
            fatigue: 0,
            injuries: Array.Empty<InjuryKind>(),
            _stats,
            _combat);
        citizen.SetCurrentHealthAndCondition(new CurrentHealthAndCondition(currentHealth, _stats));

        DerivedStatistics derived = usesOpeningBaseline
            ? new StatisticsCalculator(_stats).Calculate(
                citizen.CubeProfile,
                combatLoadout,
                new StatCalculationContext(
                    citizen.WeaponSkillLevel(weapon.Family),
                    condition.Value,
                    citySupportFactor,
                    _stats))
            : _statistics.Calculate(citizen, citySupportFactor);
        EffectiveCubeProfile effectiveCube = EffectiveCubeProfile.From(
            citizen.CubeProfile,
            combatLoadout.TotalGearSupport);
        int level = citizen.WeaponSkillLevel(weapon.Family);
        var techniques = new List<TechniqueDefinition>();
        bool activeAdded = false;
        foreach (TechniqueDefinition technique in
            TechniqueCatalog.For(weapon.Family, citizen.CombatNature))
        {
            if (oneActiveSkill && technique.Kind == TechniqueKind.Active)
            {
                if (activeAdded) continue;
                activeAdded = true;
            }
            // Apply the citizen's competency level so evolutions take effect.
            techniques.Add(technique.AtLevel(level, _combat));
        }

        double combatMaxHealth = applyOpeningTutorialBaseline
            ? Math.Max(OpeningCombatBaseline.MaxHealth, derived.Defense.MaxHealth.Value)
            : derived.Defense.MaxHealth.Value;
        double combatCurrentHealth = applyOpeningTutorialBaseline
            ? combatMaxHealth * Math.Clamp(currentHealth / maxHealth, 0, 1)
            : Math.Min(currentHealth, combatMaxHealth);
        return new CombatantState(
            id: $"citizen.{citizen.Id.Value}",
            displayName: citizen.Name,
            side: CombatSide.Party,
            citizenId: citizen.Id,
            maxHealth: combatMaxHealth,
            currentHealth: combatCurrentHealth,
            physicalChannelPower: applyOpeningTutorialBaseline
                ? Math.Max(OpeningCombatBaseline.ChannelPower, derived.Offense.PhysicalChannelPower.Value)
                : derived.Offense.PhysicalChannelPower.Value,
            elementalChannelPower: applyOpeningTutorialBaseline
                ? Math.Max(OpeningCombatBaseline.ChannelPower, derived.Offense.ElementalChannelPower.Value)
                : derived.Offense.ElementalChannelPower.Value,
            physicalMitigation: applyOpeningTutorialBaseline
                ? Math.Max(OpeningCombatBaseline.Mitigation, derived.Defense.PhysicalMitigation.Value)
                : derived.Defense.PhysicalMitigation.Value,
            elementalMitigation: applyOpeningTutorialBaseline
                ? Math.Max(OpeningCombatBaseline.Mitigation, derived.Defense.ElementalMitigation.Value)
                : derived.Defense.ElementalMitigation.Value,
            generalDamageReduction: applyOpeningTutorialBaseline
                ? Math.Max(OpeningCombatBaseline.DamageReduction, derived.Defense.GeneralDamageReduction.Value)
                : derived.Defense.GeneralDamageReduction.Value,
            criticalChance: applyOpeningTutorialBaseline
                ? Math.Max(OpeningCombatBaseline.CriticalChance, derived.Tempo.CriticalChance.Value)
                : derived.Tempo.CriticalChance.Value,
            attackSpeed: applyOpeningTutorialBaseline
                ? Math.Max(OpeningCombatBaseline.AttackSpeed, derived.Tempo.AttackSpeed.Value)
                : derived.Tempo.AttackSpeed.Value,
            // The tutorial baseline deliberately does not floor these four.
            // It exists to stop the opening encounter killing a badly rolled
            // founder, and neither evasion nor control does that: flooring them
            // would hand the player a dodge and a control edge they did not
            // build, in the one fight meant to teach what their build does.
            physicalEvasion: derived.Tempo.PhysicalEvasion.Value,
            elementalEvasion: derived.Tempo.ElementalEvasion.Value,
            controlPower: derived.Tempo.ControlPower.Value,
            controlResistance: derived.Tempo.ControlResistance.Value,
            elementalAffinity: citizen.CombatNature.ElementalAffinity,
            physicalExpression: citizen.CombatNature.PhysicalExpression,
            weaponFamily: usesOpeningBaseline ? null : weapon.Family,
            techniques: techniques,
            spatial: new CombatSpatialState(
                positionX,
                movementSpeed: applyOpeningTutorialBaseline
                    ? Math.Max(OpeningCombatBaseline.MovementSpeed, derived.Tempo.MovementSpeed.Value)
                    : derived.Tempo.MovementSpeed.Value,
                attackRange: CitizenAttackRange(weapon.Family),
                bodyRadius: _combat.CitizenBodyRadius,
                stability: effectiveCube.Stability,
                impulse: effectiveCube.Impulse,
                facing: CombatFacing.Right));
    }

    private static class OpeningCombatBaseline
    {
        public const double MaxHealth = 300;
        public const double ChannelPower = 50;
        public const double Mitigation = 0.12;
        public const double DamageReduction = 0.04;
        public const double CriticalChance = 0.05;
        public const double AttackSpeed = 1.0;
        public const double MovementSpeed = 1.5;
    }

    private double CitizenAttackRange(WeaponFamily family) => family switch
    {
        WeaponFamily.Staff or WeaponFamily.Orb => _combat.CitizenRangedAttackRange,
        WeaponFamily.Spear => _combat.CitizenSpearAttackRange,
        _ => _combat.CitizenShortAttackRange,
    };

    /// <summary>
    /// Writes an expedition's consequences onto the persistent citizens: health, the
    /// derived condition including fatigue and injuries, weapon competency
    /// experience with its level re-derived from the curve, and Survival experience.
    /// The only writer on a persistent <see cref="Citizen"/>, whichever expedition
    /// produced the results.
    ///
    /// <para>
    /// Identity, competencies and equipment are preserved: nothing here replaces a
    /// citizen or its loadout.
    /// </para>
    /// </summary>
    public void ApplyResult(
        IReadOnlyList<Citizen> members,
        IReadOnlyList<ExpeditionMemberResult> results)
    {
        ArgumentNullException.ThrowIfNull(members);
        ArgumentNullException.ThrowIfNull(results);

        var byId = new Dictionary<int, Citizen>();
        foreach (Citizen citizen in members) byId[citizen.Id.Value] = citizen;

        foreach (ExpeditionMemberResult member in results)
        {
            if (!byId.TryGetValue(member.CitizenId.Value, out Citizen? citizen)) continue;

            double persistentMaxHealth = MaxHealthOf(citizen, citySupportFactor: 1.0);
            double remainingHealth = member.MaxHealth <= 0
                ? 0
                : persistentMaxHealth * Math.Clamp(member.RemainingHealth / member.MaxHealth, 0, 1);
            // Coming home from an expedition never heals anyone. The ratio is scaled onto
            // the citizen's own maximum, and an unwatched fight reports its toll as a
            // share of what the party had rather than an absolute nobody measured — so
            // without this the two together could hand a wounded founder health back.
            // Treatment is the shelter's job and goes through its own path.
            double healthOnDeparture =
                citizen.CurrentHealthAndCondition.CurrentHealth ?? persistentMaxHealth;
            remainingHealth = Math.Min(remainingHealth, healthOnDeparture);
            ConditionFactorBreakdown condition = CombatConditionFactor.Derive(
                remainingHealth,
                persistentMaxHealth,
                member.Fatigue,
                member.Injuries,
                _stats,
                _combat);
            citizen.SetCurrentHealthAndCondition(
                new CurrentHealthAndCondition(remainingHealth, _stats));
            // The road is charged where it can survive a save. Fatigue is a fact about a
            // moment and is stored nowhere; stamina is the persisted, recovering version of
            // the same thing, and it is what the condition is now derived from. Reported
            // fatigue is a share of the amount that reaches the condition floor, so it
            // spends that same share of the pool.
            if (member.Fatigue > 0 && _combat.FatigueForMinimumCondition > 0)
            {
                double share = Math.Clamp(
                    member.Fatigue / _combat.FatigueForMinimumCondition,
                    0,
                    1);
                citizen.ConsumeStamina((int)Math.Round(share * citizen.EffectiveMaxStamina));
            }

            if (member.WeaponFamily is WeaponFamily family && member.WeaponExperience > 0)
            {
                CompetencyProgress current =
                    citizen.WeaponCompetencies.TryGetValue(family, out CompetencyProgress? existing)
                        ? existing
                        : new CompetencyProgress(family, _stats.MinimumSkillLevel, 0, _stats);
                citizen.SetWeaponCompetency(current.GrantAndLevel(
                    member.WeaponExperience,
                    citizen.Profile.Lineage,
                    citizen.CombatNature,
                    _curve,
                    learningCeiling: null,
                    _stats));
            }

            if (member.SurvivalExperience > 0)
            {
                // Survival is a profession: no natural/foreign weapon penalty applies.
                citizen.AddExperience(
                    CompetencyId.Survival,
                    (int)Math.Round(member.SurvivalExperience));
            }
        }
    }

    private double MaxHealthOf(Citizen citizen, double citySupportFactor)
    {
        // Health is needed before condition is known, so ask for it at a neutral
        // condition: MaxHealth deliberately ignores the context factors anyway.
        citizen.SetCurrentHealthAndCondition(new CurrentHealthAndCondition(
            citizen.CurrentHealthAndCondition.CurrentHealth ?? _stats.BaseMaxHealth,
            _stats));
        return _statistics.CalculateDefense(citizen, citySupportFactor).MaxHealth.Value;
    }
}
