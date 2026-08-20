#nullable enable
using System;
using System.Collections.Generic;
using WorldofGoses.Domain.Combat;

namespace WorldofGoses.Domain;

/// <summary>
/// On-demand application seam for derived citizen statistics. It performs no
/// caching and therefore cannot drift from equipment, competency or condition.
/// </summary>
public sealed class CitizenStatisticsService
{
    private readonly StatisticsCalculator _calculator;

    public CitizenStatisticsService(StatisticsBalanceConfig? balance = null)
    {
        _calculator = new StatisticsCalculator(balance);
    }

    public DerivedStatistics Calculate(Citizen citizen, double citySupportFactor)
    {
        ArgumentNullException.ThrowIfNull(citizen);
        WeaponChannelProfile weapon = citizen.EquipmentLoadout.Weapon
            ?? throw new InvalidOperationException("Derived offensive statistics require an equipped weapon.");
        StatCalculationContext context = ContextFor(citizen, citySupportFactor, weapon.Family);
        return _calculator.Calculate(citizen.CubeProfile, citizen.EquipmentLoadout, context);
    }

    public DefensiveStatistics CalculateDefense(Citizen citizen, double citySupportFactor) =>
        _calculator.Defense.Calculate(
            citizen.CubeProfile,
            citizen.EquipmentLoadout,
            ContextFor(citizen, citySupportFactor, EquippedFamily(citizen)));

    public RecoveryStatistics CalculateRecovery(Citizen citizen, double citySupportFactor) =>
        _calculator.Recovery.Calculate(
            citizen.CubeProfile,
            citizen.EquipmentLoadout,
            ContextFor(citizen, citySupportFactor, EquippedFamily(citizen)));

    public TempoStatistics CalculateTempo(Citizen citizen, double citySupportFactor) =>
        _calculator.Tempo.Calculate(
            citizen.CubeProfile,
            citizen.EquipmentLoadout,
            ContextFor(citizen, citySupportFactor, EquippedFamily(citizen)));

    /// <summary>
    /// The citizen's ConditionFactor, derived from the causes that survive a save:
    /// health, stamina and a carried wound.
    /// </summary>
    /// <remarks>
    /// <para>
    /// It used to be a number stored on the citizen beside those causes and read back,
    /// which made it a second authority: nothing recomputed it, so a save written before a
    /// rule changed kept a factor its own causes no longer produce. That already happened
    /// once — `DEC-0018` changed what the combat expression derives from, and older saves
    /// loaded with a different one.
    /// </para>
    /// <para>
    /// No circularity: MaxHealth deliberately ignores the context factors, so it can be
    /// computed against a neutral condition and then used to derive the real one.
    /// </para>
    /// <para>
    /// Tiredness comes from the stamina the citizen is missing rather than from a combat
    /// fatigue number, because stamina is what persists and what recovers. A citizen at
    /// zero stamina carries the whole fatigue term; one at full carries none.
    /// </para>
    /// </remarks>
    public double ConditionFactorFor(Citizen citizen, double citySupportFactor = 1.0)
    {
        ArgumentNullException.ThrowIfNull(citizen);
        double maxHealth = MaxHealthIgnoringCondition(citizen, citySupportFactor);
        double currentHealth = citizen.CurrentHealthAndCondition.CurrentHealth ?? maxHealth;
        return CombatConditionFactor.Derive(
            currentHealth,
            maxHealth,
            TirednessOf(citizen),
            InjuriesOf(citizen),
            _calculator.Balance).Value;
    }

    private double MaxHealthIgnoringCondition(Citizen citizen, double citySupportFactor)
    {
        WeaponFamily? family = EquippedFamily(citizen);
        int level = family.HasValue
            ? citizen.WeaponSkillLevel(family.Value)
            : _calculator.Balance.MinimumSkillLevel;
        var neutral = new StatCalculationContext(
            level,
            _calculator.Balance.NeutralConditionFactor,
            citySupportFactor,
            _calculator.Balance);
        return _calculator.Defense
            .Calculate(citizen.CubeProfile, citizen.EquipmentLoadout, neutral)
            .MaxHealth.Value;
    }

    /// <summary>
    /// The fatigue term, read off the stamina the citizen is missing. Anchored on the
    /// fatigue that reaches the condition floor, so empty stamina means a spent person.
    /// </summary>
    private static double TirednessOf(Citizen citizen)
    {
        int cap = citizen.EffectiveMaxStamina;
        if (cap <= 0) return CombatBalanceConfig.Default.FatigueForMinimumCondition;
        double missing = Math.Clamp(
            1 - (citizen.CurrentStamina / (double)cap),
            0,
            1);
        return missing * CombatBalanceConfig.Default.FatigueForMinimumCondition;
    }

    /// <summary>
    /// The injury term, read off the wound the citizen is actually carrying. The combat
    /// injury list is a fact about a fight and does not survive it; a wound does, and it is
    /// the one the city has to treat.
    /// </summary>
    private static IReadOnlyList<InjuryKind> InjuriesOf(Citizen citizen) =>
        citizen.Wound is null
            ? Array.Empty<InjuryKind>()
            : new[]
            {
                citizen.Wound.Severity == WoundSeverity.Severe
                    ? InjuryKind.TemporaryIncapacitation
                    : InjuryKind.OpenWound,
            };

    private StatCalculationContext ContextFor(
        Citizen citizen,
        double citySupportFactor,
        WeaponFamily? applicableFamily)
    {
        ArgumentNullException.ThrowIfNull(citizen);
        int level = applicableFamily.HasValue
            ? citizen.WeaponSkillLevel(applicableFamily.Value)
            : _calculator.Balance.MinimumSkillLevel;
        return new StatCalculationContext(
            level,
            ConditionFactorFor(citizen, citySupportFactor),
            citySupportFactor,
            _calculator.Balance);
    }

    private static WeaponFamily? EquippedFamily(Citizen citizen) =>
        citizen.EquipmentLoadout.Weapon?.Family;
}
