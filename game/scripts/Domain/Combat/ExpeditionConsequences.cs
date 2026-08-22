#nullable enable
using System;
using System.Collections.Generic;

namespace WorldofGoses.Domain.Combat;

/// <summary>
/// Turns what happened on an expedition into one <see cref="ExpeditionMemberResult"/>
/// per person who went, so the city has a single description of the cost of a
/// sortie instead of one per surface.
/// </summary>
/// <remarks>
/// <para>
/// Pure domain and deterministic: it reads the combat session the world already
/// built and computes nothing of its own beyond arithmetic over the log. It writes
/// nothing — <see cref="CombatExpeditionService.ApplyResult"/> is the only writer on
/// a persistent <see cref="Citizen"/>.
/// </para>
/// <para>
/// Only combatants that map to a real citizen produce a result. A sortie whose
/// encounter was never observed has no per-member state to report, and inventing one
/// would mean writing a health value nobody measured — which, scaled back onto the
/// citizen's own maximum, would silently heal a wounded person.
/// </para>
/// </remarks>
public static class ExpeditionConsequences
{
    /// <summary>
    /// What one fight did to the people in it: the learning off the fight itself, and the
    /// health off its outcome.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Charged when the fight ends rather than when the sortie does, because a road can
    /// hold several meetings and only the last session survives to the homecoming — before
    /// this, the first two fights of a three-fight sortie cost nobody anything. It reports
    /// no journey cost at all: being away is charged once, by <see cref="ForJourney"/>.
    /// </para>
    /// <para>
    /// The <strong>health the fight actually left</strong> is deliberately not applied yet,
    /// and this is the one place in the unified model where a bucket still stands in for a
    /// measurement. The reason is measured, not aesthetic: nothing in the game restores a
    /// citizen's health — <c>ApplyResult</c> never raises it, wound recovery clears the
    /// wound and not the wound's cost, and death does not exist yet — so applying real
    /// combat damage over a road that holds several fights per sortie takes a founder from
    /// full health to zero in about six sorties, and a party at zero health loses every
    /// subsequent fight on step zero, for the rest of the game. A toll that is a share of
    /// what the party still has decays and never arrives at zero, which is the shape the
    /// game can carry until the recovery economy exists (#70, #72) and death with it (#69).
    /// The outcome the toll reads is a real fight's verdict now rather than a dice roll,
    /// which is the half of this that `DEC-0037` was actually about.
    /// </para>
    /// </remarks>
    public static IReadOnlyList<ExpeditionMemberResult> ForEncounter(
        CombatSession session,
        CombatBalanceConfig? balance = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        CombatBalanceConfig combat = balance ?? CombatBalanceConfig.Default;
        double toll = HealthTollFor(session.Outcome);
        int cleared = session.Outcome == CombatOutcome.PartyVictory ? 1 : 0;
        var techniqueCounts = new Dictionary<string, int>();
        foreach (CombatLogEntry entry in session.Log)
        {
            if (entry.Kind != CombatLogKind.TechniqueResolved) continue;
            techniqueCounts.TryGetValue(entry.ActorId, out int count);
            techniqueCounts[entry.ActorId] = count + 1;
        }

        var results = new List<ExpeditionMemberResult>(session.Party.Count);
        foreach (CombatantState member in session.Party)
        {
            if (member.CitizenId is not CitizenId citizenId) continue;
            techniqueCounts.TryGetValue(member.Id, out int resolved);
            double weaponExperience =
                resolved * combat.ExperiencePerResolvedTechnique
                + cleared * combat.ExperiencePerEncounterCleared;
            results.Add(new ExpeditionMemberResult(
                citizenId,
                member.DisplayName,
                Survived: member.IsAlive,
                Incapacitated: member.IsDefeated,
                // A share of what they still had, not the absolute the fight measured.
                RemainingHealth: 1 - toll,
                MaxHealth: 1,
                // A fight tires you where you stand, and stamina is the persisted,
                // recovering version of that — so this one is safe to charge in full.
                Fatigue: member.Fatigue,
                // Injuries have their own gate: a setback goes through
                // `CityWorld.ApplyExpeditionWound`, which asks whether the city can treat
                // a wound at all before recording one. A second, unguarded source would
                // wound a founder nobody can look after.
                Injuries: Array.Empty<InjuryKind>(),
                WeaponFamily: member.WeaponFamily,
                // Somebody who did not come back keeps half of what they learned: the
                // lesson happened, the person carrying it did not finish it.
                WeaponExperience: member.IsAlive ? weaponExperience : weaponExperience * 0.5,
                SurvivalExperience: 0));
        }
        return results;
    }

    /// <summary>
    /// What each outcome costs, as a share of the health the party still had. PROVISIONAL:
    /// it stands in for the health the fight measured until losing health is something a
    /// city can answer. See <see cref="ForEncounter"/>.
    /// </summary>
    /// <remarks>
    /// A clean win is not free — something was fought — and a setback is not fatal, because
    /// death has its own decision and its own consequences. The shape is what matters:
    /// worse outcome, higher toll, and none of them zero.
    /// </remarks>
    private static double HealthTollFor(CombatOutcome outcome) => outcome switch
    {
        CombatOutcome.PartyVictory => 0.05,
        CombatOutcome.Exhausted => 0.15,
        _ => 0.35,
    };

    /// <summary>
    /// What being away cost the people who went, with the fighting left out of it.
    /// </summary>
    /// <remarks>
    /// Health is reported as the whole of itself — a ratio of one — which
    /// <see cref="CombatExpeditionService.ApplyResult"/> resolves to "leave it where it
    /// is", since coming home never heals anybody. Damage arrives through
    /// <see cref="ForEncounter"/>, one fight at a time. This is what replaced the
    /// per-outcome health toll: a bucket that guessed at a fight's cost from its verdict
    /// is exactly the estimate `DEC-0037` refuses now that every fight is fought.
    /// </remarks>
    public static IReadOnlyList<ExpeditionMemberResult> ForJourney(
        Expedition expedition,
        IReadOnlyDictionary<CitizenId, Citizen> citizens,
        CombatBalanceConfig? balance = null)
    {
        ArgumentNullException.ThrowIfNull(expedition);
        ArgumentNullException.ThrowIfNull(citizens);
        CombatBalanceConfig combat = balance ?? CombatBalanceConfig.Default;
        double daysAway = DaysAwayPerMember(expedition);
        var results = new List<ExpeditionMemberResult>(expedition.MemberIds.Count);
        foreach (CitizenId memberId in expedition.MemberIds)
        {
            if (!citizens.TryGetValue(memberId, out Citizen? citizen)) continue;
            results.Add(new ExpeditionMemberResult(
                citizen.Id,
                citizen.Name,
                Survived: true,
                Incapacitated: false,
                RemainingHealth: 1,
                MaxHealth: 1,
                Fatigue: daysAway * combat.FatiguePerDayAway,
                Injuries: Array.Empty<InjuryKind>(),
                WeaponFamily: citizen.EquipmentLoadout.Weapon?.Family,
                // Nothing was cleared by walking. Clearing an encounter is worth
                // something, and it is worth it where the encounter is.
                WeaponExperience: 0,
                SurvivalExperience: daysAway * combat.SurvivalExperiencePerDayAway));
        }
        return results;
    }

    /// <summary>
    /// What being away cost one person, in the unit the city already charges for absence.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Walking used to cost nothing at all. The old scale charged fatigue and Survival per
    /// <em>segment</em> — a fixed count per run — and the run stopped existing when the
    /// distance ceiling went (<c>DEC-0028</c>): a road that can be hundreds of stretches
    /// long has no fixed number of anything, and translating the constant would have
    /// multiplied it rather than converted it.
    /// </para>
    /// <para>
    /// So the cost is charged in <strong>person-days away</strong>, which is not a new unit:
    /// <see cref="Expedition.MemberTicksAway"/> is already persisted, already charged per
    /// member, and already the denominator of the ration —
    /// <see cref="ExpeditionSupplyRules"/> reuses the city's own appetite for exactly this
    /// reason, that two numbers for one absence would drift apart. Fatigue, hunger and what
    /// the road teaches are all paid for by the same thing: being out there.
    /// </para>
    /// </remarks>
    private static double DaysAwayPerMember(Expedition expedition)
    {
        int members = expedition.MemberIds.Count;
        if (members <= 0) return 0;
        return expedition.MemberTicksAway
            / (double)members
            / GameClock.TicksPerInGameDay;
    }


}
