#nullable enable
using System;
using System.Collections.Generic;
using WorldofGoses.Domain;

namespace WorldofGoses;

/// <summary>Read-only city-HUD projection of the expedition system.</summary>
public sealed record ExpeditionRailSnapshot(
    int CurrentTick,
    IReadOnlyList<ExpeditionRailSnapshot.Item> ActiveExpeditions,
    IReadOnlyList<WorldEvent> Events)
{
    public sealed record Item(
        ExpeditionId Id,
        string DisplayName,
        ExpeditionPhase Phase,
        IReadOnlyList<string> MemberNames,
        ResourceType? ProvisionResource,
        int RationsCarried,
        int StartTick,
        int EstimatedArrivalTick,
        bool CanCancel,
        ExpeditionObjectiveKind ObjectiveKind = ExpeditionObjectiveKind.ReachWaypoint,
        ResourceType? ObjectiveResource = null,
        int ObjectiveAmount = 0,
        int CollectedAmount = 0,
        double PositionX = 0,
        double ObjectiveDistancePx = 0,
        bool HasTurnedAround = false,
        int RationsRemaining = 0,
        ExpeditionTurnaroundReason TurnaroundReason = ExpeditionTurnaroundReason.None)
    {
        public int MemberCount => MemberNames.Count;

        /// <summary>
        /// How long the party is <em>estimated</em> to still be out. Surfaces must
        /// present it as an estimate: the expedition arrives when it finishes walking
        /// its distance, and this number is re-derived every tick from what is left
        /// (DEC-0025).
        /// </summary>
        public int EstimatedRemainingTicks(int currentTick) =>
            Math.Max(0, EstimatedArrivalTick - currentTick);

        /// <summary>True when the party was sent for an amount of something.</summary>
        public bool IsGathering => ObjectiveKind == ExpeditionObjectiveKind.Gather;

        /// <summary>
        /// True when the party turned because going further would have meant not walking
        /// home fed. A surface that shows a turn has to be able to say <em>why</em>: coming
        /// back with what you were sent for and coming back because the food ran short are
        /// not the same outcome, and they used to look identical.
        /// </summary>
        public bool TurnedOnSupplies =>
            TurnaroundReason == ExpeditionTurnaroundReason.SuppliesLow;

        /// <summary>
        /// How far out the party is, in whole metres of the route's own scale. Pixels
        /// are an implementation unit and a player has no use for them; what they can
        /// read is "further out than last time".
        /// </summary>
        public int DepthMetres => (int)Math.Round(PositionX / CityTravel.WalkPixelsPerTick);

        /// <summary>
        /// What is done of the journey. For a gathering route it is the amount, which
        /// is what the player actually chose; for a waypoint route it is the distance,
        /// which is all there is. Never elapsed-over-estimated time — that would make
        /// a delayed expedition look like a finished one.
        /// </summary>
        public double Progress(int currentTick)
        {
            _ = currentTick;
            if (IsGathering && ObjectiveAmount > 0)
            {
                return Math.Clamp(CollectedAmount / (double)ObjectiveAmount, 0d, 1d);
            }
            if (ObjectiveDistancePx <= 0) return HasTurnedAround ? 1d : 0d;
            double walkedOut = Math.Clamp(PositionX / ObjectiveDistancePx, 0d, 1d);
            return HasTurnedAround
                ? 0.5 + ((1 - walkedOut) / 2)
                : walkedOut / 2;
        }
    }

    /// <summary>
    /// Projects one expedition. Extracted so the planning panel reads the same item the
    /// rail card does instead of describing the same party a second time in prose — two
    /// descriptions of one expedition could disagree, and did.
    /// </summary>
    public static Item ItemFor(CityWorld world, Expedition expedition)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(expedition);
        var memberNames = new List<string>(expedition.MemberIds.Count);
        foreach (CitizenId memberId in expedition.MemberIds)
        {
            Citizen? citizen = world.GetCitizen(memberId);
            if (citizen is not null) memberNames.Add(citizen.Name);
        }
        return new Item(
            expedition.Id,
            expedition.DisplayName,
            expedition.Phase,
            memberNames,
            expedition.ProvisionResource,
            expedition.RationsCarried,
            expedition.StartTick,
            expedition.EstimatedArrivalTick,
            CanCancel: expedition.Phase == ExpeditionPhase.Outbound
                && world.CurrentTick == expedition.StartTick,
            expedition.Objective.Kind,
            expedition.Objective.Resource,
            expedition.Objective.Amount,
            expedition.CollectedAmount,
            expedition.PositionX,
            expedition.Objective.WaypointDistancePx,
            expedition.HasTurnedAround,
            expedition.RationsRemaining,
            expedition.TurnaroundReason);
    }

    public static ExpeditionRailSnapshot From(CityWorld world)
    {
        var active = new List<Item>();
        foreach (Expedition expedition in world.Expeditions.Values)
        {
            if (expedition.Status != ExpeditionStatus.Active) continue;
            active.Add(ItemFor(world, expedition));
        }

        return new ExpeditionRailSnapshot(
            world.CurrentTick,
            active,
            new List<WorldEvent>(world.Log.Events));
    }
}
