#nullable enable
using System.Collections.Generic;
using WorldofGoses.Domain.Combat;

namespace WorldofGoses.Domain;

/// <summary>
/// What one expedition turned out to be: how deep it got, why it turned, what it
/// brought home, what it cost the people who went, and the fight if there was one.
/// </summary>
/// <remarks>
/// <para>
/// The single description of a finished sortie, and the reason there is only one
/// expedition system left (issue #61). It is diagnostic and not persisted: every
/// number in it is derived from state that <em>is</em> persisted, so a reloaded
/// world re-derives it rather than restoring a stale copy. The chronicle owns what
/// the player is told; this is what a reviewer reads while calibrating.
/// </para>
/// </remarks>
public sealed record ExpeditionResult(
    ExpeditionId Id,
    string DisplayName,
    ExpeditionStatus Status,
    ExpeditionTurnaroundReason TurnaroundReason,
    double DepthReachedPx,
    int Collected,
    int? Delivered,
    ResourceType? Resource,
    double RationsConsumed,
    int ElapsedTicks,
    ExpeditionEncounterOutcome? EncounterOutcome,
    IReadOnlyList<ExpeditionMemberResult> Members,
    IReadOnlyList<CombatLogEntry> CombatLog)
{
    /// <summary>Reads a finished expedition, and its session when it had one.</summary>
    /// <remarks>
    /// Depth is the turnaround position when the party has one — that is the
    /// furthest it ever stood — and its current position otherwise, which is the
    /// only honest answer for a sortie that never turned.
    /// </remarks>
    internal static ExpeditionResult From(
        Expedition expedition,
        CombatSession? session,
        int elapsedTicks,
        IReadOnlyList<ExpeditionMemberResult> members) =>
        new(
            expedition.Id,
            expedition.DisplayName,
            expedition.Status,
            expedition.TurnaroundReason,
            expedition.TurnaroundPositionX ?? expedition.PositionX,
            expedition.CollectedAmount,
            expedition.ReturnedAmount,
            expedition.RewardResource,
            expedition.SuppliesConsumed,
            elapsedTicks,
            expedition.EncounterOutcome,
            members,
            session?.Log ?? System.Array.Empty<CombatLogEntry>());
}
