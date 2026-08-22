using System;
using System.Collections.Generic;
using System.Linq;
using WorldofGoses.Domain;
using WorldofGoses.Domain.Combat;

namespace WorldofGoses.Tests;

/// <summary>
/// How long a fight on the road takes, measured from the combat model rather than named
/// by a constant.
/// </summary>
/// <remarks>
/// <para>
/// `ExpeditionExplorationConfig.AbstractEncounterTicks` used to answer this with a flat
/// twenty, and #91 removed it because a fight's length is a consequence of the fight. Any
/// test that models a sortie analytically still has to charge an encounter *something*, and
/// the only honest something is what the engine produces: this dispatches real sorties,
/// takes the first fight of each, resolves it with the production factory, and reports the
/// median.
/// </para>
/// <para>
/// Measured once per test run and cached, because it is a property of the model and not of
/// the caller. A hand-copied median would drift the moment the balance config moved, which
/// is the failure mode `docs/session-state` exists to prevent.
/// </para>
/// </remarks>
internal static class FightDurationProbe
{
    private static readonly Lazy<int> LazyMedian = new(MeasureMedianFightTicks);

    /// <summary>The median length, in world ticks, of a fresh fight on a material route.</summary>
    internal static int MedianFightTicks => LazyMedian.Value;

    private static readonly int[] ProbeOffsets = { 0, 137, 401, 913, 1777 };

    private static int MeasureMedianFightTicks()
    {
        var lengths = new List<int>();
        foreach (int offset in ProbeOffsets)
        {
            if (FirstFightTicks(offset) is int ticks) lengths.Add(ticks);
        }
        if (lengths.Count == 0)
        {
            throw new InvalidOperationException(
                "No sortie on any probe seed met anything, so a fight's length cannot be "
                + "measured. The encounter roll or the dispatch path changed shape.");
        }
        lengths.Sort();
        return lengths[lengths.Count / 2];
    }

    /// <summary>
    /// Dispatches one sortie and resolves the first fight it walks into, without letting the
    /// resolution touch the world: building a session reads the party, and applying a result
    /// is a separate call nobody makes here.
    /// </summary>
    private static int? FirstFightTicks(int startingOffsetTicks)
    {
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();
        for (int tick = 0; tick < startingOffsetTicks; tick++) world.AdvanceWorldTick();
        RestockForOneDispatch(world);
        ResourceOpportunity? opportunity = FirstMaterialOpportunity(world);
        if (opportunity is null) return null;
        while (!world.Hero!.CanJoinExpedition) world.AdvanceWorldTick();
        ExpeditionStartResult started = world.StartResourceExpedition(
            opportunity.Id,
            new[] { world.Hero!.Id },
            ExpeditionRetreatPosture.ContinueAfterSetback);
        if (!started.IsSuccess) return null;

        ExpeditionId id = started.ExpeditionId!.Value;
        const int SafetyTicks = 40000;
        for (int tick = 0; tick < SafetyTicks; tick++)
        {
            if (!world.Expeditions.TryGetValue(id, out Expedition? expedition)) return null;
            if (expedition.Status != ExpeditionStatus.Active) return null;
            world.AdvanceWorldTick();
            if (expedition.Phase != ExpeditionPhase.Encounter
                || expedition.EncounterStartedAtTick != world.CurrentTick)
            {
                continue;
            }
            return ResolveFreshFight(world, expedition).Steps;
        }
        return null;
    }

    /// <summary>One resolved fight: how many steps it took and how it ended.</summary>
    internal readonly record struct Fight(int Steps, CombatOutcome Outcome, int PartySize);

    internal static Fight ResolveFreshFight(CityWorld world, Expedition expedition)
    {
        CombatSession session = ExpeditionCombatSessionFactory.Create(expedition, world.Citizens);
        // Bounded by the engine's own ceiling plus one, so a fight that refuses to end is a
        // failed assertion in the caller rather than a hung test run.
        int guard = CombatBalanceConfig.Default.MaximumEncounterSteps + 1;
        while (session.IsActive && guard-- > 0) session.Advance();
        return new Fight(session.Step, session.Outcome, expedition.MemberIds.Count);
    }

    /// <summary>
    /// Empties the store and leaves exactly what one dispatch needs — the same choice
    /// <see cref="ObservableCombatReachTests"/> makes, and for the same reason: a full store
    /// refuses a dispatch outright (#85), so feeding the party generously grounds it.
    /// </summary>
    internal static void RestockForOneDispatch(CityWorld world)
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

    internal static ResourceOpportunity? FirstMaterialOpportunity(CityWorld world) =>
        world.ResourceOpportunities.Values.FirstOrDefault(candidate =>
            candidate.State == ResourceOpportunityState.Available
            && candidate.Kind != ResourceOpportunityKind.SpiritTrailSearch);
}
