#nullable enable
using System.Collections.Generic;
using System.Linq;
using WorldofGoses.Domain;

namespace WorldofGoses;

public sealed record ExpeditionPlanningSnapshot(
    bool ResourceSortiesUnlocked,

    /// <summary>
    /// True when the fire spirit has departed
    /// (<c>WorldEventKind.SpiritDeparted</c> in the log) so the
    /// <see cref="ResourceOpportunityKind.SpiritTrailSearch"/>
    /// objective is meaningful — the trail cannot be read while the
    /// spirit is still present
    /// (<c>docs/systems/first-night.md</c> §11–12). The
    /// Spirit Trail is a narrative objective and therefore does not share the
    /// Campfire + Cache gate used by material sorties. This gate must remain
    /// false until the night concludes.
    /// </summary>
    bool SpiritTrailUnlocked,
    int AvailableReturnCapacity,
    IReadOnlyList<ExpeditionPlanningSnapshot.OpportunityItem> Opportunities)
{
    public sealed record OpportunityItem(
        ResourceOpportunityId Id,
        ResourceOpportunityKind Kind,
        ResourceOpportunityState State,
        int DurationTicks,
        ExpeditionReward Reward,
        int MinimumReturn,
        int PartialReturn,
        int MaximumReturn,
        int CarryCapacity,
        string DisplayName,
        bool AccessUnlocked,
        double DistancePx = 0)
    {
        public ResourceType? RewardResource => Reward.Resource;

        /// <summary>
        /// How far out the source is, in the same unit the rail card shows depth in.
        /// Zero is near country, and reads as such: the player is told a distance only
        /// when there is one to walk.
        /// </summary>
        public int DistanceMetres =>
            (int)System.Math.Round(DistancePx / CityTravel.WalkPixelsPerTick);
        /// <summary>
        /// Room for something is enough. It used to ask for <c>MinimumReturn</c> — the
        /// worst of three planned outcomes — which stopped meaning anything when a
        /// sortie started coming home with what it picked up (DEC-0026), and locked
        /// the player out of a full store's last opportunity.
        /// </summary>
        public bool CanDispatch => State == ResourceOpportunityState.Available
            && AccessUnlocked
            && (!Reward.IsMaterial || CarryCapacity >= 1);
    }

    public static ExpeditionPlanningSnapshot From(CityWorld world)
    {
        bool unlocked = world.HasFoundingSiteModule(FoundingSiteModule.Campfire)
            && world.HasFoundingSiteModule(FoundingSiteModule.Cache);
        bool spiritTrailUnlocked = world.Log.Events.Any(
            evt => evt.Kind == WorldEventKind.SpiritDeparted);
        int capacity = world.AvailableFoundingStorageCapacity();
        var opportunities = new List<OpportunityItem>();
        foreach (ResourceOpportunity opportunity in world.ResourceOpportunities.Values)
        {
            ResourceExpeditionDefinition definition =
                ResourceExpeditionRules.Definition(opportunity.Kind);
            opportunities.Add(new OpportunityItem(
                opportunity.Id,
                opportunity.Kind,
                opportunity.State,
                definition.DurationTicks,
                definition.Reward,
                definition.SetbackReturn,
                definition.PartialReturn,
                definition.FullReturn,
                unlocked && definition.Reward.IsMaterial
                    ? System.Math.Min(definition.FullReturn, capacity)
                    : 0,
                definition.DisplayName,
                opportunity.Kind == ResourceOpportunityKind.SpiritTrailSearch
                    ? spiritTrailUnlocked
                    : unlocked,
                opportunity.DistancePx));
        }
        return new ExpeditionPlanningSnapshot(unlocked, spiritTrailUnlocked, capacity, opportunities);
    }
}
