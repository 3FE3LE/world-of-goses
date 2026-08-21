using System.Collections.Generic;
using System.Linq;
using WorldofGoses.Domain;
using Xunit;
using Xunit.Abstractions;

namespace WorldofGoses.Tests;

/// <summary>
/// How many of the fights the road actually generates would the built combat model
/// resolve, under each candidate rule for "observable"?
/// </summary>
/// <remarks>
/// <para>
/// <c>Domain/Combat</c> is a complete model — techniques, status effects, an enemy
/// catalog, spatial state, condition factors — and <c>CityWorld.UsesObservableCombat</c>
/// admits it only when the founder walks the Spirit Trail alone. Every other encounter
/// is charged <c>AbstractEncounterTicks</c> and never touches it. Whether that is the
/// intended privilege of an authored milestone or an accident of the opening is a design
/// question, and it cannot be argued from prose: the answer depends on how many fights
/// each rule would actually show.
/// </para>
/// <para>
/// This measures, it does not assert a target. The only assertion is the one fact the
/// question rests on — that the road generates fights the current rule cannot reach.
/// Route kind, party size and founder membership are fixed for the whole journey, so an
/// encounter inherits them from its expedition. "Alone on the road" is defined at
/// dispatch: no other party was still in flight when this one set out. That is the
/// definition a player experiences, because it is the one that decides whether the
/// camera could have been somewhere else.
/// </para>
/// </remarks>
public sealed class ObservableCombatReachTests
{
    private readonly ITestOutputHelper _output;

    public ObservableCombatReachTests(ITestOutputHelper output) => _output = output;

    /// <summary>One journey's worth of the attributes every candidate rule reads.</summary>
    private sealed record Journey(
        int Encounters,
        int PartySize,
        bool FounderAboard,
        bool SpiritTrail,
        bool AloneOnTheRoad);

    private static readonly int[] SeedOffsets =
    {
        0, 137, 211, 401, 577, 733, 913, 1109, 1291, 1487,
        1777, 1913, 2111, 2311, 2503, 2707, 2903, 3109, 3301, 3499,
    };

    [Fact]
    public void MeasureWhatEachObservableCombatRuleWouldShow()
    {
        var loneCity = new List<Journey>();
        var grownCity = new List<Journey>();
        var notes = new List<string>();

        foreach (int offset in SeedOffsets)
        {
            loneCity.AddRange(RunLoneFounderCity(offset));
            grownCity.AddRange(RunCityOfThree(offset, notes));
        }

        Report("A city of one — the opening as it is played", loneCity);
        _output.WriteLine(string.Empty);
        Report("A city of three, two parties on the road", grownCity);

        int reachableToday = loneCity.Concat(grownCity)
            .Where(j => j.SpiritTrail && j.PartySize == 1 && j.FounderAboard)
            .Sum(j => j.Encounters);
        int total = loneCity.Concat(grownCity).Sum(j => j.Encounters);

        _output.WriteLine(string.Empty);
        _output.WriteLine("What the grown city ran into:");
        foreach (var group in notes.GroupBy(n => n).OrderByDescending(g => g.Count()))
        {
            _output.WriteLine($"  {group.Count(),4} x  {group.Key}");
        }
        _output.WriteLine(string.Empty);
        _output.WriteLine(
            $"Across both scenarios: {total} fights, {reachableToday} of them reachable "
            + "by the rule in force.");
        _output.WriteLine(
            "Rule B reads zero by construction, not by accident: this harness dispatches "
            + "material sorties only, and the authored Spirit Trail is one fight in a "
            + "whole game. That is the point — one authored fight against the four "
            + "thousand the road rolls.");

        Assert.True(
            total > 0,
            "The measurement is meaningless if the road generated no fights at all.");
    }

    private void Report(string title, IReadOnlyList<Journey> journeys)
    {
        int total = journeys.Sum(j => j.Encounters);
        int sorties = journeys.Count;

        _output.WriteLine(title);
        _output.WriteLine(new string('=', title.Length));
        _output.WriteLine(
            $"  {sorties} sorties, {total} fights "
            + $"({(sorties == 0 ? 0 : total / (double)sorties):0.00} per sortie)");
        // The composition is printed because a scenario that silently failed to
        // dispatch its pairs reports the same numbers as one where every rule agrees.
        // The first run of this measurement did exactly that: the store held rations
        // for one party, so "party of one" read 100% for a reason that was not a rule.
        _output.WriteLine(
            $"  composition: {journeys.Count(j => j.PartySize == 1)} alone, "
            + $"{journeys.Count(j => j.PartySize >= 2)} in company");
        _output.WriteLine(string.Empty);

        Line("A  any encounter, always observable", journeys, total, _ => true);
        Line(
            "B  authored milestone only (in force today)",
            journeys, total,
            j => j.SpiritTrail && j.PartySize == 1 && j.FounderAboard);
        Line(
            "C  any route, party of one",
            journeys, total,
            j => j.PartySize == 1);
        Line(
            "D  any route, party of one, alone on the road",
            journeys, total,
            j => j.PartySize == 1 && j.AloneOnTheRoad);
        Line(
            "E  any route with the founder aboard",
            journeys, total,
            j => j.FounderAboard);
    }

    private void Line(
        string label,
        IReadOnlyList<Journey> journeys,
        int total,
        System.Func<Journey, bool> admits)
    {
        int shown = journeys.Where(admits).Sum(j => j.Encounters);
        double share = total == 0 ? 0 : shown / (double)total;
        _output.WriteLine($"  {label,-44} {shown,5} fights   {share,7:P1}");
    }

    /// <summary>
    /// The opening: one founder, one party at a time, dispatched until the city has
    /// nowhere left to go. The store is drained each round so this measures the road
    /// rather than warehouse headroom, which is the same choice
    /// <see cref="ExpeditionLoopContinuityTests"/> makes.
    /// </summary>
    private static IEnumerable<Journey> RunLoneFounderCity(int startingOffsetTicks)
    {
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();
        for (int tick = 0; tick < startingOffsetTicks; tick++) world.AdvanceWorldTick();

        var journeys = new List<Journey>();
        const int Ceiling = 30;
        while (journeys.Count < Ceiling)
        {
            RestockForDispatches(world);
            ResourceOpportunity? opportunity = FirstMaterialOpportunity(world);
            if (opportunity is null) break;

            while (!world.Hero!.CanJoinExpedition) world.AdvanceWorldTick();
            ExpeditionStartResult started = world.StartResourceExpedition(
                opportunity.Id,
                new[] { world.Hero!.Id },
                ExpeditionRetreatPosture.ContinueAfterSetback);
            if (!started.IsSuccess) break;

            ExpeditionId id = started.ExpeditionId!.Value;
            TestHelpers.AdvanceUntilExpeditionSettles(world, id, safetyTicks: 40000);
            journeys.Add(Describe(world, id, aloneOnTheRoad: true));
        }
        return journeys;
    }

    /// <summary>
    /// The city the last two increments made possible: three people, and two parties
    /// out at the same time. One goes alone, the other goes as a pair, which is the
    /// composition every candidate rule disagrees about.
    /// </summary>
    private static IEnumerable<Journey> RunCityOfThree(
        int startingOffsetTicks,
        List<string> notes)
    {
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();
        world.RegisterCitizen(TestHelpers.NewCitizen(701));
        world.RegisterCitizen(TestHelpers.NewCitizen(702));
        // Walking requires RoleId.Hero: CityWorld rejects any member whose
        // CanJoinExpedition is false, and that property starts with IsHero. Two
        // explicit incorporations are what turns three residents into three people
        // who can leave — a player action, not a test shortcut.
        foreach (Citizen resident in world.Citizens.Values.Where(c => !c.IsHero).ToList())
        {
            HeroIncorporationResult incorporated = world.TryIncorporateHero(resident.Id);
            Assert.True(incorporated.IsSuccess, incorporated.Outcome.ToString());
        }
        for (int tick = 0; tick < startingOffsetTicks; tick++) world.AdvanceWorldTick();

        var journeys = new List<Journey>();
        const int Ceiling = 30;
        while (journeys.Count < Ceiling)
        {
            // Enough rations for two parties. Calling the one-party restock twice does
            // not work: it drains the store first, so the second call takes back what
            // the first left and the pair silently fails on supplies.
            // Rations for one party only. Depositing for two fills the store, and a full
            // store is a dispatch refusal (InsufficientReturnCapacity, issue #85): the
            // objective is capped by free room, so feeding two parties grounds both.
            RestockForDispatches(world);

            List<CitizenId> available = world.Citizens.Values
                .Where(citizen => citizen.CanJoinExpedition)
                .Select(citizen => citizen.Id)
                .ToList();
            if (available.Count < 2)
            {
                notes.Add($"stopped: only {available.Count} of "
                    + $"{world.Citizens.Count} residents could leave");
                break;
            }

            // First out: a lone walker. Nothing else is in flight yet.
            ResourceOpportunity? solo = FirstMaterialOpportunity(world);
            if (solo is null)
            {
                notes.Add("stopped: no material source available");
                break;
            }
            ExpeditionStartResult first = world.StartResourceExpedition(
                solo.Id,
                new[] { available[0] },
                ExpeditionRetreatPosture.ContinueAfterSetback);
            if (!first.IsSuccess)
            {
                notes.Add($"stopped: solo dispatch refused ({first.Outcome})");
                break;
            }

            // Second out: a pair, dispatched while the first is still walking. This is
            // the composition every candidate rule disagrees about, so a failure here
            // is recorded rather than swallowed.
            ResourceOpportunity? pairTarget = FirstMaterialOpportunity(world);
            ExpeditionId? pairId = null;
            if (pairTarget is null)
            {
                notes.Add("no pair: the city had only one source to send anyone to");
            }
            else if (available.Count < 3)
            {
                notes.Add($"no pair: only {available.Count} could leave at once");
            }
            else
            {
                ExpeditionStartResult second = world.StartResourceExpedition(
                    pairTarget.Id,
                    new[] { available[1], available[2] },
                    ExpeditionRetreatPosture.ContinueAfterSetback);
                if (second.IsSuccess) pairId = second.ExpeditionId!.Value;
                else notes.Add($"no pair: dispatch refused ({second.Outcome})");
            }

            ExpeditionId soloId = first.ExpeditionId!.Value;
            TestHelpers.AdvanceUntilExpeditionSettles(world, soloId, safetyTicks: 40000);
            journeys.Add(Describe(world, soloId, aloneOnTheRoad: true));

            if (pairId is ExpeditionId settled)
            {
                TestHelpers.AdvanceUntilExpeditionSettles(world, settled, safetyTicks: 40000);
                journeys.Add(Describe(world, settled, aloneOnTheRoad: false));
            }
        }
        return journeys;
    }

    private static Journey Describe(CityWorld world, ExpeditionId id, bool aloneOnTheRoad)
    {
        Expedition expedition = world.Expeditions[id];
        int encounters = expedition.TimeEvents
            .Count(entry => entry.Kind == ExpeditionTimeEventKind.Encounter);
        CitizenId? heroId = world.Hero?.Id;
        return new Journey(
            Encounters: encounters,
            PartySize: expedition.MemberIds.Count,
            FounderAboard: heroId.HasValue && expedition.MemberIds.Contains(heroId.Value),
            SpiritTrail: expedition.ResourceOpportunityKind
                == ResourceOpportunityKind.SpiritTrailSearch,
            AloneOnTheRoad: aloneOnTheRoad);
    }

    /// <summary>
    /// Empties the store and leaves exactly what one dispatch needs. Setting out costs
    /// the store nothing since DEC-0034, so this is about the rations the party carries,
    /// not a toll.
    /// </summary>
    private static void RestockForDispatches(CityWorld world, int parties = 1)
    {
        foreach (ResourceType stored in new[]
        {
            ResourceType.Food,
            ResourceType.Wood,
            ResourceType.Branches,
            ResourceType.WildFood,
            ResourceType.PlantFiber,
            ResourceType.SmallStone,
        })
        {
            world.Resources.TryConsume(stored, world.Resources.Total(stored));
        }
        world.Resources.DepositToCityInventory(ResourceType.Food, 4 * parties);
        world.Resources.DepositToCityInventory(ResourceType.Branches, 2 * parties);
    }

    private static ResourceOpportunity? FirstMaterialOpportunity(CityWorld world) =>
        world.ResourceOpportunities.Values.FirstOrDefault(candidate =>
            candidate.State == ResourceOpportunityState.Available
            && candidate.Kind != ResourceOpportunityKind.SpiritTrailSearch);
}
