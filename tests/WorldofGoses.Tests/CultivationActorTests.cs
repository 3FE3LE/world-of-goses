using WorldofGoses.Domain;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// Tending a plot is work, and work has somebody doing it. Both cultivation actions used
/// to resolve that somebody as <c>Hero</c> with no way to say otherwise, and the refusal
/// they returned was even called <c>FounderUnavailable</c> — the coupling had reached the
/// vocabulary. A named citizen now tends the plot, and the founder answers only when
/// nobody was named (DEC-0037).
/// </summary>
public sealed class CultivationActorTests
{
    [Fact]
    public void ANamedCitizenSowsThePlot()
    {
        CityWorld world = PreparedPlot(out BuildingId plot, out CitizenId neighbour);

        CultivationActionResult sown = world.TrySowCultivationSite(plot, neighbour);

        Assert.True(sown.IsSuccess, sown.Outcome.ToString());
        Assert.Equal(CultivationPlotState.Sown, world.GetCultivationSite(plot)!.State);
    }

    [Fact]
    public void ANamedCitizenHarvestsIt()
    {
        CityWorld world = PreparedPlot(out BuildingId plot, out CitizenId neighbour);
        Assert.True(world.TrySowCultivationSite(plot, neighbour).IsSuccess);
        for (int tick = 0; tick < CultivationRules.GrowthTicks; tick++) world.AdvanceWorldTick();

        CultivationActionResult harvested = world.TryHarvestCultivationSite(plot, neighbour);

        Assert.True(harvested.IsSuccess, harvested.Outcome.ToString());
        Assert.True(harvested.FoodDelta > 0, "a harvest that yielded nothing is not a harvest");
    }

    /// <summary>
    /// A name this city does not know is a refusal, not a quiet substitution — the same
    /// rule gathering keeps, and for the same reason: acting as somebody the player did
    /// not choose is worse than declining.
    /// </summary>
    [Fact]
    public void AStrangerIsRefusedRatherThanReplacedByTheFounder()
    {
        CityWorld world = PreparedPlot(out BuildingId plot, out _);

        CultivationActionResult refused =
            world.TrySowCultivationSite(plot, new CitizenId(4242));

        Assert.Equal(CultivationActionOutcome.WorkerUnavailable, refused.Outcome);
        Assert.Equal(CultivationPlotState.Prepared, world.GetCultivationSite(plot)!.State);
    }

    [Fact]
    public void WithNobodyNamedTheFounderTendsIt()
    {
        CityWorld world = PreparedPlot(out BuildingId plot, out _);

        Assert.True(world.TrySowCultivationSite(plot).IsSuccess);
        Assert.Equal(CultivationPlotState.Sown, world.GetCultivationSite(plot)!.State);
    }

    private static CityWorld PreparedPlot(out BuildingId plot, out CitizenId neighbour)
    {
        CityWorld world = TestHelpers.WorldWithHome();
        // What authorising a plot costs, same as Eg3CultivationSiteTests pays.
        world.Resources.DepositToCityInventory(ResourceType.Branches, 1);
        world.Resources.DepositToCityInventory(ResourceType.SmallStone, 1);
        Citizen resident = TestHelpers.NewCitizen(701);
        world.RegisterCitizen(resident);
        neighbour = resident.Id;

        ConstructionAuthorizationResult authorized =
            world.TryAuthorizeConstruction(ConstructionKind.CultivationSite);
        Assert.True(authorized.IsSuccess, authorized.Outcome.ToString());
        plot = authorized.ProjectId!.Value;
        ConstructionProject project = world.GetProject(plot)!;
        project.Progress = project.RequiredWork;
        world.AdvanceWorldTick();
        world.Resources.DepositToCityInventory(ResourceType.Food, 20);
        return world;
    }
}
