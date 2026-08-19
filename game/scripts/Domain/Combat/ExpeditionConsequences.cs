#nullable enable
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
    /// Per-member consequences of <paramref name="session"/>. Empty when the
    /// expedition's encounter was resolved abstractly.
    /// </summary>
    public static IReadOnlyList<ExpeditionMemberResult> For(
        CombatSession? session,
        CombatBalanceConfig? balance = null)
    {
        if (session is null) return System.Array.Empty<ExpeditionMemberResult>();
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
