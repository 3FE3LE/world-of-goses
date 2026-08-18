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
        ResourceType? SupplyResource,
        int SupplyAmount,
        int StartTick,
        int EstimatedArrivalTick,
        bool CanCancel,
        ExpeditionObjectiveKind ObjectiveKind = ExpeditionObjectiveKind.ReachWaypoint,
        ResourceType? ObjectiveResource = null,
        int ObjectiveAmount = 0,
        int CollectedAmount = 0,
        double PositionX = 0,
        double ObjectiveDistancePx = 0,
        bool HasTurnedAround = false)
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

    public static ExpeditionRailSnapshot From(CityWorld world)
    {
        var active = new List<Item>();
        foreach (Expedition expedition in world.Expeditions.Values)
        {
            if (expedition.Status != ExpeditionStatus.Active) continue;

            var memberNames = new List<string>(expedition.MemberIds.Count);
            foreach (CitizenId memberId in expedition.MemberIds)
            {
                Citizen? citizen = world.GetCitizen(memberId);
                if (citizen is not null) memberNames.Add(citizen.Name);
            }

            active.Add(new Item(
                expedition.Id,
                expedition.DisplayName,
                expedition.Phase,
                memberNames,
                expedition.SupplyResource,
                expedition.SupplyAmount,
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
                expedition.HasTurnedAround));
        }

        return new ExpeditionRailSnapshot(
            world.CurrentTick,
            active,
            new List<WorldEvent>(world.Log.Events));
    }
}
