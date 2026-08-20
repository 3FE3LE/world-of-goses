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
    /// Per-member consequences of an expedition, from its combat session when the fight
    /// was watched and from its outcome when it was not.
    /// </summary>
    public static IReadOnlyList<ExpeditionMemberResult> For(
        Expedition expedition,
        CombatSession? session,
        IReadOnlyDictionary<CitizenId, Citizen> citizens,
        CombatBalanceConfig? balance = null)
    {
        ArgumentNullException.ThrowIfNull(expedition);
        ArgumentNullException.ThrowIfNull(citizens);
        return session is not null
            ? FromSession(session, balance)
            : FromOutcome(expedition, citizens, balance);
    }

    /// <summary>
    /// What an unwatched fight cost the people in it, derived from its outcome.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Only the authored opening route is watched, so before this every other sortie cost
    /// its party <em>nothing</em>: a group could meet something, come off worse, and walk
    /// home at full health having learned nothing. "Danger rises with depth" had no
    /// consequence outside one route — the same argument
    /// <see cref="ExpeditionExplorationConfig.AbstractEncounterTicks"/> already makes about
    /// time.
    /// </para>
    /// <para>
    /// Health is expressed as a <strong>fraction of what they had</strong>, never as an
    /// absolute: an absolute would have to guess at a maximum this type cannot compute, and
    /// <see cref="CombatExpeditionService.ApplyResult"/> scales the ratio onto the
    /// citizen's own maximum. Paired with the rule that applying a result never raises
    /// health, that makes it impossible for a sortie to heal the person who went on it.
    /// </para>
    /// <para>
    /// Injuries are deliberately not reported here. A setback already goes through
    /// <c>CityWorld.ApplyExpeditionWound</c>, which asks whether the city can treat a wound
    /// at all before recording one (<c>WoundRules.CanCityCarryWound</c>); a second,
    /// unguarded source would wound a founder the city cannot look after.
    /// </para>
    /// </remarks>
    private static IReadOnlyList<ExpeditionMemberResult> FromOutcome(
        Expedition expedition,
        IReadOnlyDictionary<CitizenId, Citizen> citizens,
        CombatBalanceConfig? balance)
    {
        if (expedition.EncounterOutcome is not ExpeditionEncounterOutcome outcome)
        {
            return Array.Empty<ExpeditionMemberResult>();
        }
        CombatBalanceConfig combat = balance ?? CombatBalanceConfig.Default;
        double toll = HealthTollFor(outcome);
        int cleared = outcome == ExpeditionEncounterOutcome.Setback ? 0 : 1;
        var results = new List<ExpeditionMemberResult>(expedition.MemberIds.Count);
        foreach (CitizenId memberId in expedition.MemberIds)
        {
            if (!citizens.TryGetValue(memberId, out Citizen? citizen)) continue;
            results.Add(new ExpeditionMemberResult(
                citizen.Id,
                citizen.Name,
                Survived: true,
                Incapacitated: false,
                // A ratio, not a health value: one is what the party has left of itself,
                // the other is a number only the statistics service can produce.
                RemainingHealth: 1 - toll,
                MaxHealth: 1,
                Fatigue: 0,
                Injuries: Array.Empty<InjuryKind>(),
                WeaponFamily: citizen.EquipmentLoadout.Weapon?.Family,
                WeaponExperience: cleared * combat.ExperiencePerEncounterCleared,
                SurvivalExperience: 0));
        }
        return results;
    }

    /// <summary>
    /// What each outcome costs, as a share of the health the party still had. PROVISIONAL.
    /// </summary>
    /// <remarks>
    /// A clean win is not free — something was fought — and a setback is not fatal, because
    /// death has its own decision and its own consequences. The shape is what matters: worse
    /// outcome, higher toll, and none of them zero.
    /// </remarks>
    private static double HealthTollFor(ExpeditionEncounterOutcome outcome) => outcome switch
    {
        ExpeditionEncounterOutcome.FullSuccess => 0.05,
        ExpeditionEncounterOutcome.PartialSuccess => 0.15,
        _ => 0.35,
    };

    /// <summary>Per-member consequences read off a fight that was actually watched.</summary>
    private static IReadOnlyList<ExpeditionMemberResult> FromSession(
        CombatSession session,
        CombatBalanceConfig? balance)
    {
        CombatBalanceConfig combat = balance ?? CombatBalanceConfig.Default;
        var techniqueCounts = new Dictionary<string, int>();
        foreach (CombatLogEntry entry in session.Log)
        {
            if (entry.Kind != CombatLogKind.TechniqueResolved) continue;
            techniqueCounts.TryGetValue(entry.ActorId, out int count);
            techniqueCounts[entry.ActorId] = count + 1;
        }
        int cleared = session.Outcome == CombatOutcome.PartyVictory ? 1 : 0;

        var results = new List<ExpeditionMemberResult>(session.Party.Count);
        foreach (CombatantState member in session.Party)
        {
            if (member.CitizenId is not CitizenId citizenId) continue;
            AssignInjuries(member);
            techniqueCounts.TryGetValue(member.Id, out int resolved);
            double weaponExperience =
                resolved * combat.ExperiencePerResolvedTechnique
                + cleared * combat.ExperiencePerEncounterCleared;
            results.Add(new ExpeditionMemberResult(
                citizenId,
                member.DisplayName,
                Survived: member.IsAlive,
                Incapacitated: member.IsDefeated,
                RemainingHealth: member.CurrentHealth,
                MaxHealth: member.MaxHealth,
                // What the fight cost, and only that. Walking does not tire anyone
                // yet: the fixed "segment" the travel scale was written against
                // stopped existing when the distance ceiling went (DEC-0028), and a
                // road that is now hundreds of stretches long would multiply the old
                // per-segment number instead of translating it. Issue-tracked rather
                // than guessed.
                Fatigue: member.Fatigue,
                Injuries: new List<InjuryKind>(member.Injuries),
                WeaponFamily: member.WeaponFamily,
                // A member who did not come back keeps half of what they learned:
                // the lesson happened, the person carrying it did not finish it.
                WeaponExperience: member.IsAlive ? weaponExperience : weaponExperience * 0.5,
                // Zero for the same reason fatigue carries only the fight: the
                // journey has no unit of Survival left to pay in.
                SurvivalExperience: 0));
        }
        return results;
    }

    /// <summary>
    /// Injuries follow from what the encounter actually did, so they persist on
    /// return. Healing life later will not remove them.
    /// </summary>
    private static void AssignInjuries(CombatantState member)
    {
        // Fracture is the one expression whose cost is not paid during the
        // encounter. It does nothing to a step; what it does is still be active
        // when the fight ends, and then it follows the citizen out. Checked before
        // health, and independently of it, because a fractured arm does not care
        // that the fight went well.
        bool fractured = false;
        foreach (StatusEffect status in member.Statuses)
        {
            if (status.Id != StatusEffectId.Fracture || !status.IsActive) continue;
            fractured = true;
            break;
        }
        if (fractured) member.AddInjury(InjuryKind.Fracture);

        if (member.IsDefeated)
        {
            member.AddInjury(InjuryKind.TemporaryIncapacitation);
            member.AddInjury(InjuryKind.OpenWound);
            return;
        }
        if (member.HealthRatio <= 0.35) member.AddInjury(InjuryKind.OpenWound);
        else if (member.HealthRatio < 1.0) member.AddInjury(InjuryKind.Contusion);
    }
}
