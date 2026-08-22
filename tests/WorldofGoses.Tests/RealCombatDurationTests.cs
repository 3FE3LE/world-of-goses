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

    private static readonly int[] SeedOffsets =
    {
        0, 137, 211, 401, 577, 733, 913, 1109, 1291, 1487,
        1777, 1913, 2111, 2311, 2503, 2707, 2903, 3109, 3301, 3499,
    };

    [Fact]
    public void MeasureWhatARealFightWouldChargeTheRoad()
    {
        var fights = new List<FightDurationProbe.Fight>();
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
        _output.WriteLine($"  mean {lengths.Average():0.0}");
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

        // What the road is charged per sortie, at the encounter rate the reach harness
        // measured next door. Reported, not asserted: this measures the model, it does not
        // defend a target, and #85 and #86 are where depth and the return margin are
        // re-argued against it.
        const double MeasuredEncountersPerSortie = 3.65;
        _output.WriteLine(
            $"At the 3.65 encounters per sortie the reach harness measured, a sortie stands "
            + $"still for about {lengths.Average() * MeasuredEncountersPerSortie:0} ticks.");
        _output.WriteLine(
            $"The calibration model charges an encounter the median this same engine "
            + $"produces: {FightDurationProbe.MedianFightTicks} ticks.");

        foreach (string note in notes.Take(24)) _output.WriteLine($"  {note}");
    }

    /// <summary>
    /// Which enemies the road actually fields. Reported because the measurement above only
    /// makes sense against it: every one of those fights was won, and the reason is not
    /// that the party is strong.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The enemy is now chosen by the route rather than by the save's rules version, and
    /// the road's choice is deliberately still the opening's gentle pair. That is a
    /// placeholder with a measured reason: against the standard enemy a lone founder wins
    /// its first meeting and loses the second, and a party at zero health has no way back —
    /// nothing restores health, so one bad sortie would be permanent. #43 owns the scaling
    /// that replaces this, #69 death, and #70/#72 the recovery it needs.
    /// </para>
    /// <para>
    /// This measures, it does not defend a target. It fails the day the road stops fielding
    /// the opening's enemy, which is exactly when somebody should be reading it.
    /// </para>
    /// </remarks>
    [Fact]
    public void MeasureWhichEnemiesTheRoadFields()
    {
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();
        FightDurationProbe.RestockForOneDispatch(world);
        ResourceOpportunity opportunity = FightDurationProbe.FirstMaterialOpportunity(world)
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
            + "and the same tuning cuts the enemies' power to a fraction of it — the "
            + "opening's numbers, standing in until the road has its own (#43).");

        // The placeholder, pinned so that replacing it is a deliberate act.
        Assert.True(
            fieldedHealth < standardHealth,
            "The road is fielding the standard enemy. If that is intended, this measurement "
                + "has been superseded by #43 and should be rewritten rather than relaxed.");
    }

    /// <summary>
    /// The opening as it is played: one founder, one party at a time, dispatched until the
    /// city has nowhere left to go. Ticked one at a time so the transition into an
    /// encounter can be caught on the tick it happens — which is the only moment the party
    /// state that fight would start from is the party state the world has.
    /// </summary>
    private static IEnumerable<FightDurationProbe.Fight> RunLoneFounderCity(int startingOffsetTicks, List<string> notes)
    {
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();
        for (int tick = 0; tick < startingOffsetTicks; tick++) world.AdvanceWorldTick();

        var fights = new List<FightDurationProbe.Fight>();
        const int SortieCeiling = 30;
        const int SafetyTicks = 40000;
        int sorties = 0;
        while (sorties < SortieCeiling)
        {
            FightDurationProbe.RestockForOneDispatch(world);
            ResourceOpportunity? opportunity = FightDurationProbe.FirstMaterialOpportunity(world);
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
                FightDurationProbe.Fight fight =
                    FightDurationProbe.ResolveFreshFight(world, expedition);
                fights.Add(fight);
                // The party's state on the way in, because a fight that ends on step zero
                // is not a fight the enemy won: it is a party that arrived already spent.
                Citizen founder = world.Citizens[expedition.MemberIds[0]];
                notes.Add(
                    $"sortie {sorties,2}: {fight.Outcome,-14} in {fight.Steps,3} ticks, "
                    + $"founder health {founder.CurrentHealthAndCondition.CurrentHealth ?? -1:0.0}, "
                    + $"stamina {founder.CurrentStamina}/{founder.MaxStamina}");
            }
            if (!measured) notes.Add("a sortie met nothing at all");
        }
        return fights;
    }

}
