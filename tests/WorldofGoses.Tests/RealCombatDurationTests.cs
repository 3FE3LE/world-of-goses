using System;
using System.Collections.Generic;
using System.Linq;
using WorldofGoses.Domain;
using WorldofGoses.Domain.Combat;
using Xunit;
using Xunit.Abstractions;

namespace WorldofGoses.Tests;

/// <summary>
/// How long does a real fight actually last, and what would the road be charged if every
/// encounter used the built model instead of the flat charge?
/// </summary>
/// <remarks>
/// <para>
/// `DEC-0037` says there is no «20 ticks per combat», and #91 removes the constant. That is
/// not a free edit: `ExpeditionExplorationConfig.AbstractEncounterTicks` is what a party
/// currently pays for meeting something, and a fight whose length emerges will charge
/// something else. Whether it charges more or less is the question the depth and return
/// calibration will be re-argued from (#85, #86), and it cannot be argued from prose.
/// </para>
/// <para>
/// This measures, it does not assert a target. Each sortie's <em>first</em> encounter is
/// rebuilt as a real <see cref="CombatSession"/> from the same persistent state the
/// production factory reads, and resolved to its end; the step count is the fight's own
/// length. Only the first, on purpose: the world does not write a fight's damage back onto
/// the party today, so a second fight in the same sortie would start from an untouched
/// party against the same seed and repeat the first one. A fresh fight is the honest unit
/// to measure, and the per-sortie count is already measured next door in
/// <see cref="ObservableCombatReachTests"/>.
/// </para>
/// <para>
/// Building a session does not touch the world: `PrepareSessionMember` reads a Citizen and
/// composes a `CombatantState` from it, and applying a result is a separate call nobody
/// makes here. The run therefore measures the same road the reach harness walked.
/// </para>
/// </remarks>
public sealed class RealCombatDurationTests
{
    private readonly ITestOutputHelper _output;

    public RealCombatDurationTests(ITestOutputHelper output) => _output = output;

    private sealed record Fight(int Steps, CombatOutcome Outcome, int PartySize);

    private static readonly int[] SeedOffsets =
    {
        0, 137, 211, 401, 577, 733, 913, 1109, 1291, 1487,
        1777, 1913, 2111, 2311, 2503, 2707, 2903, 3109, 3301, 3499,
    };

    /// <summary>What the road charges for an encounter today, and is about to stop
    /// charging. Read from the config rather than written here so this measurement dies
    /// with the constant instead of outliving it as a stale number in a test.</summary>
    private static int FlatChargeTicks => ExpeditionExplorationConfig.Default.AbstractEncounterTicks;

    [Fact]
    public void MeasureWhatARealFightWouldChargeTheRoad()
    {
        var fights = new List<Fight>();
        var notes = new List<string>();

        foreach (int offset in SeedOffsets)
        {
            fights.AddRange(RunLoneFounderCity(offset, notes));
        }

        Assert.NotEmpty(fights);
        Assert.All(
            fights,
            fight => Assert.NotEqual(CombatOutcome.InProgress, fight.Outcome));

        int[] lengths = fights.Select(fight => fight.Steps).OrderBy(steps => steps).ToArray();
        _output.WriteLine($"{fights.Count} fresh fights, resolved with the real model.");
        _output.WriteLine(
            $"  length in ticks: min {lengths[0]}, "
            + $"median {lengths[lengths.Length / 2]}, "
            + $"p90 {lengths[(int)(lengths.Length * 0.9)]}, "
            + $"max {lengths[^1]}");
        _output.WriteLine($"  mean {lengths.Average():0.0} against a flat charge of {FlatChargeTicks}");
        _output.WriteLine(string.Empty);

        _output.WriteLine("How they ended:");
        foreach (var group in fights
            .GroupBy(fight => fight.Outcome)
            .OrderByDescending(group => group.Count()))
        {
            _output.WriteLine(
                $"  {group.Count(),4} x  {group.Key,-14} "
                + $"median {group.Select(f => f.Steps).OrderBy(s => s).ElementAt(group.Count() / 2)} ticks");
        }
        _output.WriteLine(string.Empty);

        // The consequence for the road, stated as the arithmetic rather than as a claim:
        // the reach harness measured 3.2-3.7 encounters per sortie, so a sortie's standing
        // time moves from that many flat charges to that many real fights.
        const double MeasuredEncountersPerSortie = 3.65;
        double realPerSortie = lengths.Average() * MeasuredEncountersPerSortie;
        double flatPerSortie = FlatChargeTicks * MeasuredEncountersPerSortie;
        _output.WriteLine(
            $"At the 3.65 encounters per sortie the reach harness measured, a sortie's "
            + $"standing time goes from {flatPerSortie:0} ticks to {realPerSortie:0} "
            + $"({realPerSortie / flatPerSortie:0.00}x).");
        _output.WriteLine(
            "That multiple is what #85 and #86 will have to re-argue depth and the return "
            + "margin against. It is reported, not asserted: this test measures the model, "
            + "it does not defend a target.");

        foreach (var group in notes.GroupBy(note => note).OrderByDescending(g => g.Count()))
        {
            _output.WriteLine($"  {group.Count(),4} x  {group.Key}");
        }
    }

    /// <summary>
    /// Which enemies the road actually fields. Reported because the measurement above only
    /// makes sense against it: every one of those fights was won, and the reason is not
    /// that the party is strong.
    /// </summary>
    /// <remarks>
    /// `ExpeditionCombatSessionFactory` picks its enemy tuning off
    /// <c>CombatRulesVersion</c>, not off the route — so the tuning named for the opening
    /// is fielded by **every** modern expedition, while the tutorial stat floor next to it
    /// is correctly scoped to the Spirit Trail. Whether that is intended is a design
    /// question; that it is what runs today is a fact, and #91 has to decide it before
    /// removing the flat charge, because the flat charge came with a dice roll that could
    /// produce a setback and a real fight against these enemies cannot.
    /// </remarks>
    [Fact]
    public void MeasureWhichEnemiesTheRoadFields()
    {
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();
        RestockForOneDispatch(world);
        ResourceOpportunity opportunity = FirstMaterialOpportunity(world)
            ?? throw new InvalidOperationException("The fixture city has no material source.");
        while (!world.Hero!.CanJoinExpedition) world.AdvanceWorldTick();
        ExpeditionStartResult started = world.StartResourceExpedition(
            opportunity.Id,
            new[] { world.Hero!.Id },
            ExpeditionRetreatPosture.ContinueAfterSetback);
        Assert.True(started.IsSuccess, $"dispatch refused: {started.Outcome}");
        Expedition expedition = world.Expeditions[started.ExpeditionId!.Value];

        CombatSession session = ExpeditionCombatSessionFactory.Create(expedition, world.Citizens);
        _output.WriteLine(
            $"A material sortie is not the Spirit Trail: "
            + $"{expedition.ResourceOpportunityKind}, rules version "
            + $"{expedition.CombatRulesVersion}.");
        foreach (CombatantState enemy in session.Enemies)
        {
            _output.WriteLine($"  fielded: {enemy.DisplayName} at {enemy.MaxHealth:0.0} health");
        }
        foreach (EnemyArchetype archetype in new[]
        {
            EnemyArchetype.MeleeEnemy,
            EnemyArchetype.RangedEnemy,
        })
        {
            CombatantState standard = EnemyCatalog.Create(
                archetype,
                $"probe.{archetype}",
                tuning: EnemyCatalog.EncounterTuning.Standard);
            _output.WriteLine(
                $"  standard: {standard.DisplayName} at {standard.MaxHealth:0.0} health");
        }

        double fieldedHealth = session.Enemies.Sum(enemy => enemy.MaxHealth);
        double standardHealth =
            EnemyCatalog.Create(EnemyArchetype.MeleeEnemy, "probe.melee").MaxHealth
            + EnemyCatalog.Create(EnemyArchetype.RangedEnemy, "probe.ranged").MaxHealth;
        _output.WriteLine(string.Empty);
        _output.WriteLine(
            $"The road fields {fieldedHealth / standardHealth:P0} of the standard health, "
            + "and the same constant cuts the enemies' power to a fraction of it. Both come "
            + "from the tuning the factory names for the opening.");

        // The one fact the question rests on: the road is not fielding the standard enemy.
        Assert.True(
            fieldedHealth < standardHealth,
            "If the fielded enemy is already the standard one there is nothing to decide.");
    }

    /// <summary>
    /// The opening as it is played: one founder, one party at a time, dispatched until the
    /// city has nowhere left to go. Ticked one at a time so the transition into an
    /// encounter can be caught on the tick it happens — which is the only moment the party
    /// state that fight would start from is the party state the world has.
    /// </summary>
    private static IEnumerable<Fight> RunLoneFounderCity(int startingOffsetTicks, List<string> notes)
    {
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();
        for (int tick = 0; tick < startingOffsetTicks; tick++) world.AdvanceWorldTick();

        var fights = new List<Fight>();
        const int SortieCeiling = 30;
        const int SafetyTicks = 40000;
        int sorties = 0;
        while (sorties < SortieCeiling)
        {
            RestockForOneDispatch(world);
            ResourceOpportunity? opportunity = FirstMaterialOpportunity(world);
            if (opportunity is null)
            {
                notes.Add("stopped: no material source available");
                break;
            }
            while (!world.Hero!.CanJoinExpedition) world.AdvanceWorldTick();
            ExpeditionStartResult started = world.StartResourceExpedition(
                opportunity.Id,
                new[] { world.Hero!.Id },
                ExpeditionRetreatPosture.ContinueAfterSetback);
            if (!started.IsSuccess)
            {
                notes.Add($"stopped: dispatch refused ({started.Outcome})");
                break;
            }
            sorties++;

            ExpeditionId id = started.ExpeditionId!.Value;
            bool measured = false;
            for (int tick = 0; tick < SafetyTicks; tick++)
            {
                if (!world.Expeditions.TryGetValue(id, out Expedition? expedition)) break;
                if (expedition.Status != ExpeditionStatus.Active) break;
                world.AdvanceWorldTick();
                if (measured
                    || expedition.Phase != ExpeditionPhase.Encounter
                    || expedition.EncounterStartedAtTick != world.CurrentTick)
                {
                    continue;
                }
                measured = true;
                fights.Add(ResolveFreshFight(world, expedition));
            }
            if (!measured) notes.Add("a sortie met nothing at all");
        }
        return fights;
    }

    /// <summary>
    /// Builds the fight the production factory would build for this encounter and runs it
    /// to its end, counting the steps it took. The session is thrown away: this asks how
    /// long the fight lasts, not what it does to anyone.
    /// </summary>
    private static Fight ResolveFreshFight(CityWorld world, Expedition expedition)
    {
        CombatSession session = ExpeditionCombatSessionFactory.Create(expedition, world.Citizens);
        int steps = 0;
        while (session.IsActive && steps < CombatBalanceConfig.Default.MaximumEncounterSteps + 1)
        {
            session.Advance();
            steps++;
        }
        return new Fight(session.Step, session.Outcome, expedition.MemberIds.Count);
    }

    /// <summary>
    /// Empties the store and leaves exactly what one dispatch needs — the same choice
    /// <see cref="ObservableCombatReachTests"/> makes, and for the same reason: a full
    /// store refuses a dispatch outright (#85), so feeding the party generously grounds it.
    /// </summary>
    private static void RestockForOneDispatch(CityWorld world)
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
        world.Resources.DepositToCityInventory(ResourceType.Food, 4);
        world.Resources.DepositToCityInventory(ResourceType.Branches, 2);
    }

    private static ResourceOpportunity? FirstMaterialOpportunity(CityWorld world) =>
        world.ResourceOpportunities.Values.FirstOrDefault(candidate =>
            candidate.State == ResourceOpportunityState.Available
            && candidate.Kind != ResourceOpportunityKind.SpiritTrailSearch);
}
