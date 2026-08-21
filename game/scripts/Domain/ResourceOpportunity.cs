using System;

namespace WorldofGoses.Domain;

public sealed class ResourceOpportunity
{
    public ResourceOpportunity(
        ResourceOpportunityId id,
        ResourceOpportunityKind kind,
        ResourceOpportunityState state = ResourceOpportunityState.Available,
        ExpeditionId? reservedByExpeditionId = null,
        double distancePx = 0)
    {
        if (id.Value <= 0) throw new ArgumentOutOfRangeException(nameof(id));
        if (!Enum.IsDefined(kind)) throw new ArgumentOutOfRangeException(nameof(kind));
        if (!Enum.IsDefined(state)) throw new ArgumentOutOfRangeException(nameof(state));
        if (!double.IsFinite(distancePx) || distancePx < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(distancePx));
        }
        if ((state == ResourceOpportunityState.Reserved) != reservedByExpeditionId.HasValue)
        {
            throw new ArgumentException(
                "Only a reserved opportunity may identify its expedition.",
                nameof(reservedByExpeditionId));
        }
        Id = id;
        Kind = kind;
        State = state;
        ReservedByExpeditionId = reservedByExpeditionId;
        DistancePx = distancePx;
    }

    public ResourceOpportunityId Id { get; }
    public ResourceOpportunityKind Kind { get; }

    /// <summary>
    /// Where this source is: how far from the gate a party has to walk before it can
    /// work it. Zero is near country — the ground the city already knows.
    /// </summary>
    /// <remarks>
    /// A source found by walking keeps the depth it was found at, which is what makes
    /// recognition (DEC-0029) push the frontier outward instead of handing out another
    /// errand next door: the sortie that works a deep source spends its road out there,
    /// where the encounter and discovery curves are steeper, and what it finds out there
    /// sits deeper still. The city's own two starting sources are near country by
    /// definition, so the opening is unchanged.
    /// </remarks>
    public double DistancePx { get; }
    public ResourceOpportunityState State { get; private set; }
    public ExpeditionId? ReservedByExpeditionId { get; private set; }

    internal bool TryReserve(ExpeditionId expeditionId)
    {
        if (State != ResourceOpportunityState.Available || expeditionId.Value <= 0) return false;
        State = ResourceOpportunityState.Reserved;
        ReservedByExpeditionId = expeditionId;
        return true;
    }

    internal bool Release(ExpeditionId expeditionId)
    {
        if (State != ResourceOpportunityState.Reserved
            || ReservedByExpeditionId != expeditionId) return false;
        State = ResourceOpportunityState.Available;
        ReservedByExpeditionId = null;
        return true;
    }

    internal bool Deplete(ExpeditionId expeditionId)
    {
        if (State != ResourceOpportunityState.Reserved
            || ReservedByExpeditionId != expeditionId) return false;
        State = ResourceOpportunityState.Depleted;
        ReservedByExpeditionId = null;
        return true;
    }
}
