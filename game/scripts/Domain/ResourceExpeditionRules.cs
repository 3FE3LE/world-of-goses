#nullable enable
using System;
using System.Collections.Generic;

namespace WorldofGoses.Domain;

public static class ResourceExpeditionRules
{
    public static ResourceExpeditionDefinition Definition(ResourceOpportunityKind kind) => kind switch
    {
        ResourceOpportunityKind.NearbyFoodForage => new ResourceExpeditionDefinition(
            kind,
            DurationTicks: 120,
            Reward: ExpeditionReward.Supplies(ResourceType.Food, 7),
            SetbackReturn: 3,
            PartialReturn: 5,
            FullReturn: 7,
            DisplayName: "Nearby Food Forage"),
        ResourceOpportunityKind.FallenWoodSearch => new ResourceExpeditionDefinition(
            kind,
            DurationTicks: 180,
            Reward: ExpeditionReward.Supplies(ResourceType.Wood, 8),
            SetbackReturn: 4,
            PartialReturn: 6,
            FullReturn: 8,
            DisplayName: "Fallen Wood Search"),
        ResourceOpportunityKind.SpiritTrailSearch => new ResourceExpeditionDefinition(
            kind,
            DurationTicks: ExpeditionTiming.SpiritTrailDurationTicks,
            Reward: ExpeditionReward.Discovery,
            SetbackReturn: 0,
            PartialReturn: 0,
            FullReturn: 0,
            DisplayName: "Spirit Trail Search"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    /// <summary>
    /// The closest source of <paramref name="resource"/> in <paramref name="sources"/>
    /// that can still be worked, or null when there is none.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This is the answer to <em>where</em>, and the player never types it. They name
    /// what the party is going for; a source of that thing which the city already
    /// knows about is a fact, not a decision, so the road is a consequence of the
    /// errand instead of a menu in front of it.
    /// </para>
    /// <para>
    /// Nearest first, and ties broken on id. Two sources at the same depth must not be
    /// separated by dictionary order: the same city, asked the same question, has to
    /// answer the same way after a save.
    /// </para>
    /// </remarks>
    public static ResourceOpportunity? NearestWorkable(
        IEnumerable<ResourceOpportunity> sources,
        ResourceType resource)
    {
        ResourceOpportunity? nearest = null;
        foreach (ResourceOpportunity candidate in sources)
        {
            if (candidate.State != ResourceOpportunityState.Available) continue;
            if (Definition(candidate.Kind).RewardResource != resource) continue;
            if (nearest is null
                || candidate.DistancePx < nearest.DistancePx
                || (candidate.DistancePx == nearest.DistancePx
                    && candidate.Id.Value < nearest.Id.Value))
            {
                nearest = candidate;
            }
        }
        return nearest;
    }
}
