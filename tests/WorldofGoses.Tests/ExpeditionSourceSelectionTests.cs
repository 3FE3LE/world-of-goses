using WorldofGoses.Domain;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// The player names what the party is going for; the world answers where that is.
/// These hold the "where" to a rule rather than to dictionary order, which is the
/// difference between a road and a coin flip that survives a save.
/// </summary>
public sealed class ExpeditionSourceSelectionTests
{
    [Fact]
    public void PrefersTheCloserSource()
    {
        ResourceOpportunity near = Wood(id: 7, distancePx: 512);
        ResourceOpportunity far = Wood(id: 2, distancePx: 4096);

        Assert.Same(
            near,
            ResourceExpeditionRules.NearestWorkable(new[] { far, near }, ResourceType.Wood));
    }

    [Fact]
    public void BreaksTiesOnId_SoTheSameCityAnswersTheSameWayTwice()
    {
        ResourceOpportunity lower = Wood(id: 3, distancePx: 1024);
        ResourceOpportunity higher = Wood(id: 9, distancePx: 1024);

        Assert.Same(
            lower,
            ResourceExpeditionRules.NearestWorkable(new[] { higher, lower }, ResourceType.Wood));
        Assert.Same(
            lower,
            ResourceExpeditionRules.NearestWorkable(new[] { lower, higher }, ResourceType.Wood));
    }

    [Fact]
    public void SkipsWhatIsNotAvailableAndWhatHoldsSomethingElse()
    {
        var depleted = new ResourceOpportunity(
            new ResourceOpportunityId(1),
            ResourceOpportunityKind.FallenWoodSearch,
            ResourceOpportunityState.Depleted);
        var food = new ResourceOpportunity(
            new ResourceOpportunityId(2),
            ResourceOpportunityKind.NearbyFoodForage);
        ResourceOpportunity workable = Wood(id: 3, distancePx: 8192);

        Assert.Same(
            workable,
            ResourceExpeditionRules.NearestWorkable(
                new[] { depleted, food, workable },
                ResourceType.Wood));
        Assert.Null(ResourceExpeditionRules.NearestWorkable(
            new[] { depleted, food },
            ResourceType.Wood));
    }

    [Fact]
    public void ANarrativeSourceIsNeverAMaterialErrand()
    {
        var trail = new ResourceOpportunity(
            new ResourceOpportunityId(1),
            ResourceOpportunityKind.SpiritTrailSearch);

        // Its reward is Discovery, so no amount of Wood or Food ever resolves to it.
        // The trail is a story beat, and reaching it through a material errand would
        // be the `1 Food -> Wood` conversion DEC-0022 refused.
        Assert.Null(ResourceExpeditionRules.NearestWorkable(
            new[] { trail },
            ResourceType.Wood));
        Assert.Null(ResourceExpeditionRules.NearestWorkable(
            new[] { trail },
            ResourceType.Food));
    }

    private static ResourceOpportunity Wood(int id, double distancePx) => new(
        new ResourceOpportunityId(id),
        ResourceOpportunityKind.FallenWoodSearch,
        distancePx: distancePx);
}
