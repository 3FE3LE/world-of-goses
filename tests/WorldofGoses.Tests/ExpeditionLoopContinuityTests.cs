using System.Collections.Generic;
using System.Linq;
using WorldofGoses.Domain;
using WorldofGoses.Persistence;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// The pillar has to survive its own opening. A city starts with two finite sources
/// and the canon is deliberate that repeating them cannot sustain growth — but until
/// exploration could reveal another, the whole system ran twice and the panel was
/// dead for the rest of the game.
/// </summary>
public sealed class ExpeditionLoopContinuityTests
{
    /// <summary>
    /// The measurement that motivated this: dispatch, return, dispatch, return, and
    /// keep going. Before, round three had nothing available and the loop ended.
    /// </summary>
    [Fact]
    public void ACityKeepsHavingSomewhereToGo()
    {
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();
        var reasons = new List<string>();

        int completed = 0;
        for (int round = 1; round <= 6; round++)
        {
            // Keep the store from being the thing that stops it: this test is about
            // whether anywhere is left to go, not about headroom.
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
            world.Resources.DepositToCityInventory(ResourceType.Food, 2);
            world.Resources.DepositToCityInventory(ResourceType.Branches, 2);

            ResourceOpportunity? opportunity = world.ResourceOpportunities.Values
                .FirstOrDefault(candidate =>
                    candidate.State == ResourceOpportunityState.Available
                    && candidate.Kind != ResourceOpportunityKind.SpiritTrailSearch);
            if (opportunity is null)
            {
                reasons.Add($"round {round}: nothing available");
                break;
            }

            while (!world.Hero!.CanJoinExpedition) world.AdvanceWorldTick();
            ExpeditionStartResult started = world.StartResourceExpedition(
                opportunity.Id,
                new[] { world.Hero!.Id },
                ExpeditionRetreatPosture.ContinueAfterSetback);
            if (!started.IsSuccess)
            {
                reasons.Add($"round {round}: {started.Outcome}");
                break;
            }
            TestHelpers.AdvanceUntilExpeditionSettles(
                world,
                started.ExpeditionId!.Value,
                safetyTicks: 40000);
            completed++;
        }

        Assert.True(
            completed >= 3,
            $"The loop stopped after {completed} sorties: {string.Join("; ", reasons)}. "
                + "Two starting sources and nothing that opens more is the pillar "
                + "running exactly twice.");
    }

    /// <summary>
    /// And it keeps going because the road revealed somewhere new, which the chronicle
    /// records — not because a source quietly refilled itself. A depleted source stays
    /// depleted; growth comes from walking further.
    /// </summary>
    [Fact]
    public void NewSourcesAreDiscoveredAndDepletedOnesStayDepleted()
    {
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();
        int startingCount = world.ResourceOpportunities.Count;
        var depleted = new HashSet<int>();

        for (int round = 1; round <= 6; round++)
        {
            world.Resources.DepositToCityInventory(ResourceType.Food, 1);
            world.Resources.DepositToCityInventory(ResourceType.Branches, 1);
            foreach (ResourceOpportunity spent in world.ResourceOpportunities.Values
                .Where(o => o.State == ResourceOpportunityState.Depleted))
            {
                depleted.Add(spent.Id.Value);
            }

            ResourceOpportunity? opportunity = world.ResourceOpportunities.Values
                .FirstOrDefault(candidate =>
                    candidate.State == ResourceOpportunityState.Available
                    && candidate.Kind != ResourceOpportunityKind.SpiritTrailSearch);
            if (opportunity is null) break;
            while (!world.Hero!.CanJoinExpedition) world.AdvanceWorldTick();
            ExpeditionStartResult started = world.StartResourceExpedition(
                opportunity.Id,
                new[] { world.Hero!.Id },
                ExpeditionRetreatPosture.ContinueAfterSetback);
            if (!started.IsSuccess) break;
            TestHelpers.AdvanceUntilExpeditionSettles(
                world,
                started.ExpeditionId!.Value,
                safetyTicks: 40000);

            // Nothing that was spent ever comes back.
            foreach (int spentId in depleted)
            {
                Assert.Equal(
                    ResourceOpportunityState.Depleted,
                    world.ResourceOpportunities[new ResourceOpportunityId(spentId)].State);
            }
        }

        Assert.True(
            world.ResourceOpportunities.Count > startingCount,
            "No source was ever discovered, so the city only ever had the two it started with.");
        Assert.Contains(
            world.Log.Events,
            evt => evt.Kind == WorldEventKind.ResourceOpportunityDiscovered);
    }

    /// <summary>
    /// The cap is a bound against a lucky deep march handing the player a list they
    /// could never work through.
    /// </summary>
    [Fact]
    public void TheCityNeverHoldsMoreAvailableSourcesThanTheCap()
    {
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();

        for (int round = 1; round <= 6; round++)
        {
            world.Resources.DepositToCityInventory(ResourceType.Food, 1);
            world.Resources.DepositToCityInventory(ResourceType.Branches, 1);
            ResourceOpportunity? opportunity = world.ResourceOpportunities.Values
                .FirstOrDefault(candidate =>
                    candidate.State == ResourceOpportunityState.Available
                    && candidate.Kind != ResourceOpportunityKind.SpiritTrailSearch);
            if (opportunity is null) break;
            while (!world.Hero!.CanJoinExpedition) world.AdvanceWorldTick();
            ExpeditionStartResult started = world.StartResourceExpedition(
                opportunity.Id,
                new[] { world.Hero!.Id },
                ExpeditionRetreatPosture.ContinueAfterSetback);
            if (!started.IsSuccess) break;
            TestHelpers.AdvanceUntilExpeditionSettles(
                world,
                started.ExpeditionId!.Value,
                safetyTicks: 40000);

            Assert.True(
                world.ResourceOpportunities.Values.Count(
                    o => o.State == ResourceOpportunityState.Available)
                    <= ExpeditionExplorationConfig.Default.MaximumAvailableOpportunities + 1,
                "More available sources than the cap allows.");
        }
    }

    /// <summary>
    /// A discovered source survives a save with its own id and its own state, so a
    /// reopened city still has somewhere to go.
    /// </summary>
    [Fact]
    public void DiscoveredSourcesRoundTripThroughASave()
    {
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();
        for (int round = 1; round <= 4; round++)
        {
            world.Resources.DepositToCityInventory(ResourceType.Food, 1);
            world.Resources.DepositToCityInventory(ResourceType.Branches, 1);
            ResourceOpportunity? opportunity = world.ResourceOpportunities.Values
                .FirstOrDefault(candidate =>
                    candidate.State == ResourceOpportunityState.Available
                    && candidate.Kind != ResourceOpportunityKind.SpiritTrailSearch);
            if (opportunity is null) break;
            while (!world.Hero!.CanJoinExpedition) world.AdvanceWorldTick();
            ExpeditionStartResult started = world.StartResourceExpedition(
                opportunity.Id,
                new[] { world.Hero!.Id },
                ExpeditionRetreatPosture.ContinueAfterSetback);
            if (!started.IsSuccess) break;
            TestHelpers.AdvanceUntilExpeditionSettles(
                world,
                started.ExpeditionId!.Value,
                safetyTicks: 40000);
        }

        Dictionary<int, ResourceOpportunityState> before = world.ResourceOpportunities.Values
            .ToDictionary(o => o.Id.Value, o => o.State);
        CityWorld restored = WorldPersistence.FromSave(
            WorldPersistence.DeserializeFromJson(
                WorldPersistence.SerializeToJson(WorldPersistence.Capture(world))));

        Assert.Equal(before.Count, restored.ResourceOpportunities.Count);
        foreach ((int id, ResourceOpportunityState state) in before)
        {
            Assert.Equal(
                state,
                restored.ResourceOpportunities[new ResourceOpportunityId(id)].State);
        }
    }
}
