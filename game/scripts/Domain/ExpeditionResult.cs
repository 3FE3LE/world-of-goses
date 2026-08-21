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
    int RationsConsumed,
    int ElapsedTicks,
    ExpeditionEncounterOutcome? EncounterOutcome,
    IReadOnlyList<ExpeditionMemberResult> Members,
    IReadOnlyList<CombatLogEntry> CombatLog,
    int EstimatedTicks = 0,
    IReadOnlyList<ExpeditionTimeEvent>? TimeEvents = null)
{
    /// <summary>
    /// What the journey was projected to take when it was dispatched, against what it
    /// took. The pair is the only honest way to say a sortie ran long: an estimate that
    /// moved is not a promise that was broken, and a summary that showed the elapsed
    /// time alone could not tell a hard road from a long one.
    /// </summary>
    public int EstimateDeltaTicks => ElapsedTicks - EstimatedTicks;

    /// <summary>
    /// Everything that moved the return, in the order it happened. Empty for a journey
    /// nothing interrupted, which is a fact rather than a gap.
    /// </summary>
    public IReadOnlyList<ExpeditionTimeEvent> Road =>
        TimeEvents ?? System.Array.Empty<ExpeditionTimeEvent>();

    /// <summary>
    /// Ground covered: out to the deepest point and back again. Exact rather than an
    /// estimate — a party walks one line out and the same line home, and the turn
    /// happens where it stands (DEC-0025), so there is no third leg to guess at.
    /// </summary>
    public double WalkedPx => DepthReachedPx * 2;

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
            expedition.RationsEaten,
            elapsedTicks,
            expedition.EncounterOutcome,
            members,
            session?.Log ?? System.Array.Empty<CombatLogEntry>(),
            expedition.DispatchEstimateTick - expedition.StartTick,
            expedition.TimeEvents);
}
