using System.Collections.Generic;
using System.Linq;
using WorldofGoses.Domain;
using Xunit;
using Xunit.Abstractions;

namespace WorldofGoses.Tests;

/// <summary>
/// Can a city of one become a city of three with what is built today? The four-layer
/// population contract (DEC-0036) is decided and unimplemented, so the only door open
/// right now is the deliberate one: finish the founding site, quarry the stone a Town Hall
/// needs, build it, and send a sortie to make contact. This walks that door end to end and
/// reports what it costs — or where it stops.
/// </summary>
/// <remarks>
/// Materials are deposited rather than gathered on purpose. How fast a founder fills a
/// store is measured elsewhere (<see cref="ExpeditionLoopContinuityTests"/>,
/// <c>EarlyGameMetricsReport</c>); what this asks is whether the chain exists at all.
/// Everything after the deposit is an operation a player can perform.
/// </remarks>
public sealed class PopulationReachTests
{
    private readonly ITestOutputHelper _output;

    public PopulationReachTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void ACityOfOneCanBecomeACityOfThree()
    {
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();
        int startTick = world.CurrentTick;
        var timeline = new List<string>();
        void Mark(string milestone) => timeline.Add(
            $"  {milestone,-32} day {GameClock.DayNumber(world.CurrentTick),-3}"
                + $" (+{(world.CurrentTick - startTick) / (double)GameClock.TicksPerInGameDay:N2} d)"
                + $"  housing {world.HousingCapacity}, people {world.Citizens.Count}");

        world.Resources.DepositToCityInventory(ResourceType.Wood, 40);
        world.Resources.DepositToCityInventory(ResourceType.Food, 30);
        Mark("store stocked");

        // The founding site has to be finished before anything else can be authorised: a
        // city may hold one project at a time and the site stays open waiting for its next
        // module, which is what every capture shows as "esperando el siguiente módulo".
        foreach (FoundingSiteModule module in new[]
        {
            FoundingSiteModule.Bedroll,
            FoundingSiteModule.Canopy,
        })
        {
            foreach (RecipeInput input in FoundingSiteRules.InputsFor(module))
            {
                world.Resources.DepositToCityInventory(input.Resource, input.Amount);
            }
            ConstructionProject site = world.Projects.Values.Single();
            ConstructionAuthorizationResult next =
                world.TryAuthorizeFoundingSiteModule(site.Id, module);
            Assert.True(next.IsSuccess, $"authorise {module}: {next.Outcome}");
            world.TryAssignToProject(site.Id, world.Hero!.Id);
            Assert.True(
                AdvanceUntil(world, () => world.HasFoundingSiteModule(module), 200_000) > 0,
                $"{module} never finished");
        }
        Mark("founding site finished");

        // The founding home is already standing — the site is the roof — so the shelter is
        // not built again. What matters is whether it houses anyone else.
        Assert.Equal(
            ConstructionAuthorizationOutcome.HomeAlreadyBuilt,
            world.TryAuthorizeConstruction(ConstructionKind.BasicShelter).Outcome);

        Assert.True(Build(world, ConstructionKind.Quarry), "the only source of Stone");
        Mark("quarry built");

        // Stone is worked, not found: the Town Hall needs six and the opening has no other
        // way to make it, so this is the founder standing in a quarry for as long as it
        // takes.
        Building quarry = world.Buildings.Values.First(
            building => building.Kind == BuildingKind.Quarry);
        Assert.True(world.TryAssignCitizen(quarry.Id, world.Hero!.Id).IsSuccess);
        Assert.True(
            AdvanceUntil(world, () => world.Resources.Total(ResourceType.Stone) >= 6, 400_000) > 0,
            $"six Stone never arrived: {StoreLine(world)}");
        Mark("six stone quarried");

        world.TryUnassignCitizen(quarry.Id, world.Hero!.Id);
        Assert.True(Build(world, ConstructionKind.TownHall), "the door people come through");
        Mark("town hall built");

        // And now the question itself: a sortie sent to make contact, and someone who says
        // yes. Every refusal is recorded instead of thrown, because where this stops is the
        // answer being looked for.
        var walls = new List<string>();
        for (int citizen = 2; citizen <= 3; citizen++)
        {
            if (world.AvailableHousing == 0)
            {
                walls.Add(
                    $"citizen {citizen}: no housing — capacity {world.HousingCapacity} for "
                        + $"{world.Citizens.Count} people, and another home is refused with "
                        + $"{world.TryAuthorizeConstruction(ConstructionKind.BasicShelter).Outcome}");
                break;
            }
            while (!world.Hero!.CanJoinExpedition) world.AdvanceWorldTick();
            ExpeditionStartResult contact = world.StartExpedition(
                ExpeditionRequest.SeekProspect(world.Hero!.Id));
            if (!contact.IsSuccess)
            {
                walls.Add($"citizen {citizen}: dispatch refused with {contact.Outcome}");
                break;
            }
            TestHelpers.AdvanceUntilExpeditionSettles(
                world,
                contact.ExpeditionId!.Value,
                safetyTicks: 200_000);
            if (world.PendingProspect is null)
            {
                walls.Add($"citizen {citizen}: the contact sortie came home with nobody");
                break;
            }
            CityWorld.MigrantResult accepted = world.TryAcceptPendingProspect();
            if (!accepted.IsSuccess)
            {
                walls.Add($"citizen {citizen}: accepting refused with {accepted.Outcome}");
                break;
            }
            Mark($"citizen {citizen} joined");
        }

        if (world.Citizens.Values.FirstOrDefault(citizen => !citizen.IsHero)
            is Citizen newcomer)
        {
            HeroIncorporationResult incorporated = world.TryIncorporateHero(newcomer.Id);
            if (incorporated.IsSuccess) Mark("newcomer incorporated");
            else walls.Add($"incorporation refused with {incorporated.Outcome}");
        }

        _output.WriteLine("From one founder to three citizens");
        _output.WriteLine("==================================");
        foreach (string line in timeline) _output.WriteLine(line);
        _output.WriteLine($"  {StoreLine(world)}");
        _output.WriteLine(
            $"  citizens {world.Citizens.Count}, heroes "
                + $"{world.Citizens.Values.Count(citizen => citizen.IsHero)}, "
                + $"housing {world.HousingCapacity}");
        if (walls.Count > 0)
        {
            _output.WriteLine(string.Empty);
            _output.WriteLine("Walls hit:");
            foreach (string wall in walls) _output.WriteLine($"  {wall}");
        }

        Assert.Equal(3, world.Citizens.Count);
    }

    private static string StoreLine(CityWorld world) =>
        $"store: wood {world.Resources.Total(ResourceType.Wood)}, "
            + $"stone {world.Resources.Total(ResourceType.Stone)}, "
            + $"food {world.Resources.Total(ResourceType.Food)}";

    /// <summary>
    /// Authorises one building and lets the founder work it to completion, which is what a
    /// player does: the deposit is paid at authorisation and the rest is delivered as the
    /// work happens.
    /// </summary>
    private static bool Build(CityWorld world, ConstructionKind kind)
    {
        ConstructionAuthorizationResult authorization = world.TryAuthorizeConstruction(kind);
        Assert.True(authorization.IsSuccess, $"authorise {kind}: {authorization.Outcome}");
        ConstructionProject project = world.Projects[authorization.ProjectId!.Value];
        world.TryAssignToProject(project.Id, world.Hero!.Id);
        return AdvanceUntil(world, () => !world.Projects.ContainsKey(project.Id), 400_000) > 0;
    }

    private static int AdvanceUntil(CityWorld world, System.Func<bool> done, int safetyTicks)
    {
        for (int spent = 1; spent <= safetyTicks; spent++)
        {
            world.AdvanceWorldTick();
            if (done()) return spent;
        }
        return 0;
    }
}
