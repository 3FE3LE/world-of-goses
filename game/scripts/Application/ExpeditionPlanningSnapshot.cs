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
    IReadOnlyList<ExpeditionPlanningSnapshot.OpportunityItem> Opportunities,

    /// <summary>
    /// What the city can send a party to bring back, one entry per resource it knows a
    /// source of. This is the configurable half of the objective: the player writes
    /// what and how much, and the world resolves which source answers it.
    /// </summary>
    IReadOnlyList<ExpeditionPlanningSnapshot.ErrandOption> Errands,

    /// <summary>
    /// The story beat that owns the next sortie, or null when exploration is ordinary.
    /// There is one expedition system and one dispatch, so the first journey of a game
    /// is the spirit's trail written as an objective rather than offered as a separate
    /// route: a second button for the same walk would be a second system.
    /// </summary>
    ExpeditionPlanningSnapshot.StoryObjective? Story)
{
    /// <summary>Whether the story, rather than the player, writes the next objective.</summary>
    public bool HasStoryObjective => Story is not null;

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

    /// <summary>
    /// One thing the city can send a party for, and the most a single sortie can ask.
    /// </summary>
    /// <remarks>
    /// An errand the city cannot currently walk is still listed, because "the wood we
    /// knew about is finished" is a different sentence from "wood is not a thing here",
    /// and the first one is the lesson: a spent source never refills, so what grows a
    /// city is walking further (DEC-0029).
    /// </remarks>
    public sealed record ErrandOption(
        ResourceType Resource,
        int MaxAmount,
        int DistanceMetres,
        bool AccessUnlocked,
        bool AllSourcesExhausted)
    {
        public bool CanDispatch => AccessUnlocked && !AllSourcesExhausted && MaxAmount >= 1;
    }

    /// <summary>The authored objective of a sortie the story owns.</summary>
    public sealed record StoryObjective(
        ResourceOpportunityId Id,
        ResourceOpportunityKind Kind,
        bool FounderOnly);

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
        return new ExpeditionPlanningSnapshot(
            unlocked,
            spiritTrailUnlocked,
            capacity,
            opportunities,
            ErrandsFor(world, unlocked, capacity),
            StoryFor(world, spiritTrailUnlocked));
    }

    /// <summary>
    /// One errand per resource the city knows a source of, carrying the nearest
    /// workable source's distance and the most a single sortie can ask for.
    /// </summary>
    private static IReadOnlyList<ErrandOption> ErrandsFor(
        CityWorld world,
        bool unlocked,
        int capacity)
    {
        var byResource = new Dictionary<ResourceType, List<ResourceOpportunity>>();
        foreach (ResourceOpportunity opportunity in world.ResourceOpportunities.Values)
        {
            if (ResourceExpeditionRules.Definition(opportunity.Kind).RewardResource
                is not ResourceType resource)
            {
                continue;
            }
            if (!byResource.TryGetValue(resource, out List<ResourceOpportunity>? sources))
            {
                sources = new List<ResourceOpportunity>();
                byResource[resource] = sources;
            }
            sources.Add(opportunity);
        }

        var errands = new List<ErrandOption>();
        // Ordered by resource so the row does not reshuffle itself between refreshes.
        foreach (ResourceType resource in byResource.Keys.OrderBy(value => (int)value))
        {
            ResourceOpportunity? nearest =
                ResourceExpeditionRules.NearestWorkable(byResource[resource], resource);
            int mostHeld = nearest is null
                ? 0
                : ResourceExpeditionRules.Definition(nearest.Kind).FullReturn;
            errands.Add(new ErrandOption(
                resource,
                // The store's headroom still bounds the errand; #85 owns that question.
                // What changed is that every amount below the bound is the player's.
                unlocked ? System.Math.Min(mostHeld, capacity) : 0,
                nearest is null
                    ? 0
                    : (int)System.Math.Round(nearest.DistancePx / CityTravel.WalkPixelsPerTick),
                unlocked,
                nearest is null));
        }
        return errands;
    }

    /// <summary>
    /// The trail, while there is still trail to walk. It stops owning the objective the
    /// moment it is reserved or spent, and exploration is ordinary from then on.
    /// </summary>
    private static StoryObjective? StoryFor(CityWorld world, bool spiritTrailUnlocked)
    {
        if (!spiritTrailUnlocked) return null;
        foreach (ResourceOpportunity opportunity in world.ResourceOpportunities.Values)
        {
            if (opportunity.Kind != ResourceOpportunityKind.SpiritTrailSearch) continue;
            if (opportunity.State != ResourceOpportunityState.Available) continue;
            return new StoryObjective(opportunity.Id, opportunity.Kind, FounderOnly: true);
        }
        return null;
    }
}
