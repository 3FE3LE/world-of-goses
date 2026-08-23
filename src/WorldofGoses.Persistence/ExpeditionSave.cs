#nullable enable
using System.Collections.Generic;

using WorldofGoses.Domain;
namespace WorldofGoses.Persistence;

public sealed class ExpeditionSave
{
    public int Id { get; set; }
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>
    /// The full team (1-2 citizens). v14 and earlier saves only had
    /// <see cref="LeadCitizenId"/>; <c>MigrateV14ToV15</c> copies that single
    /// id in here. New saves always populate this and keep
    /// <see cref="LeadCitizenId"/> in sync as its first entry for any tool
    /// still reading the old field.
    /// </summary>
    public List<int> MemberCitizenIds { get; set; } = new();

    public int LeadCitizenId { get; set; }
    public int StartTick { get; set; }
    public int EndTick { get; set; }

    /// <summary>
    /// What the journey was projected to take at dispatch. Zero on v36 and
    /// earlier saves, where the return could not move and the estimate was
    /// therefore the same number as <see cref="EndTick"/>;
    /// <c>MigrateV36ToV37</c> copies it across.
    /// </summary>
    public int EstimatedEndTick { get; set; }

    /// <summary>
    /// Everything that moved the return. Empty on v36 and earlier, where
    /// nothing could.
    /// </summary>
    public List<ExpeditionTimeEventSave> TimeEvents { get; set; } = new();

    /// <summary>The tick an in-flight encounter began, if one is open.</summary>
    public int? EncounterStartedAtTick { get; set; }

    /// <summary>
    /// Where the party is, in pixels from the city, and whether it is already
    /// walking home. Geometry, with no time in it: this pair is what the whole
    /// journey is made of, and the arrival is whatever tick
    /// <see cref="PositionX"/> reaches zero on. A v37 save carried neither —
    /// position was interpolated from fractions of a duration — so
    /// <c>MigrateV37ToV38</c> reconstructs both from the model that save was
    /// dispatched under.
    /// </summary>
    public double PositionX { get; set; }

    /// <inheritdoc cref="PositionX"/>
    public bool HasTurnedAround { get; set; }

    /// <summary>
    /// How far out the party got when it turned around. The record of the depth
    /// reached; what it still owes is <see cref="PositionX"/>.
    /// </summary>
    public double? TurnaroundPositionX { get; set; }

    /// <summary>
    /// The condition that ends the outbound leg: <c>Gather</c> with a resource and
    /// an amount, or <c>ReachWaypoint</c> with only a depth. Empty on saves written
    /// before objectives were conditions, where a route always walked to a waypoint
    /// half its projected length out; the domain derives exactly that when this is
    /// absent.
    /// </summary>
    public string ObjectiveKind { get; set; } = string.Empty;

    /// <inheritdoc cref="ObjectiveKind"/>
    public double ObjectiveWaypointDistancePx { get; set; }

    /// <inheritdoc cref="ObjectiveKind"/>
    public string? ObjectiveResource { get; set; }

    /// <inheritdoc cref="ObjectiveKind"/>
    public int ObjectiveAmount { get; set; }

    /// <summary>
    /// How far out the source of a gathering objective is: the road closer in than this
    /// holds nothing for that errand. Zero before v43, and zero for a source in near
    /// country.
    /// </summary>
    public double ObjectiveFoundBeyondPx { get; set; }

    /// <summary>
    /// How much of the objective's resource the party is carrying, and the last
    /// stretch of road already diced. The pair is what makes a reopened save meet
    /// the road it was already on instead of a fresh one.
    /// </summary>
    public int CollectedAmount { get; set; }

    /// <inheritdoc cref="CollectedAmount"/>
    public int LastRolledStretchIndex { get; set; } = -1;

    /// <summary>
    /// Person-time spent away, and why the party turned for home. Member-ticks are
    /// what the road cost the city; they stopped being what the party ate at v42.
    /// Zero and <c>None</c> on saves written before either was tracked.
    /// </summary>
    public int MemberTicksAway { get; set; }

    /// <inheritdoc cref="MemberTicksAway"/>
    public string TurnaroundReason { get; set; } = string.Empty;

    /// <summary>
    /// What the party set out carrying and how much of it it has eaten. Before v42
    /// these two named the material an expedition was <em>required</em> to hold to be
    /// dispatched at all, and nothing recorded meals because supplies were a fraction
    /// derived from <see cref="MemberTicksAway"/>. They now name provisions: food, one
    /// ration per member per jornada crossed.
    /// </summary>
    public string? SupplyResource { get; set; }

    /// <inheritdoc cref="SupplyResource"/>
    public int SupplyAmount { get; set; }

    /// <inheritdoc cref="SupplyResource"/>
    public int RationsEaten { get; set; }
    public string? RewardResource { get; set; }
    public int RewardAmount { get; set; }
    public int? ReservationId { get; set; }
    public string Status { get; set; } = string.Empty;
    public int? ReturnedAmount { get; set; }
    public string RewardKind { get; set; } = string.Empty;
    public int? DeliveredMigrantId { get; set; }

    /// <summary>
    /// docs/systems/expeditions.md. Absent/empty on v15 and
    /// earlier saves; <c>MigrateV15ToV16</c> defaults every still-active
    /// expedition to <see cref="ExpeditionPhase.Outbound"/> (its encounter
    /// simply re-resolves — deterministically, from the same persisted id
    /// and start tick — on the next tick that world advances) and every
    /// already-finished one to <see cref="ExpeditionPhase.Resolved"/>.
    /// </summary>
    public string Phase { get; set; } = string.Empty;

    public string? EncounterOutcome { get; set; }
    public string RetreatPosture { get; set; } = string.Empty;
    public int? DispatchEventId { get; set; }
    public int? TargetParcelId { get; set; }
    public int? ResourceOpportunityId { get; set; }
    public string? ResourceOpportunityKind { get; set; }
    public int SetbackReturn { get; set; }
    public int PartialReturn { get; set; }
    public int CarryCapacity { get; set; }
    public int? ObjectiveReachedAtTick { get; set; }
    public int CombatRulesVersion { get; set; }
    public bool HasCombatSession { get; set; }
    public int CombatStepsAdvanced { get; set; }
    public List<CombatSessionCommandSave> CombatCommands { get; set; } = new();
}

public sealed class CombatSessionCommandSave
{
    public int BeforeStep { get; set; }
    public string Kind { get; set; } = string.Empty;
    public int Value { get; set; }
}
