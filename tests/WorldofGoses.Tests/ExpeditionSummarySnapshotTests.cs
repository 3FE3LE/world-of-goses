using System.Linq;
using WorldofGoses.Domain;
using WorldofGoses.Persistence;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// The return summary's projection (#59). An expedition resolves itself, so the only
/// thing a player can do with it is understand it afterwards; these fix what the surface
/// is allowed to say and where each number comes from.
/// </summary>
public sealed class ExpeditionSummarySnapshotTests
{
    /// <summary>
    /// The identity that makes the account readable: what the events cost plus what the
    /// search itself cost is exactly the difference from the projection. Without the
    /// search line, a real sortie showed sixteen minutes of encounters against a
    /// ninety-two minute delay and the list did not add up.
    /// </summary>
    [Fact]
    public void TheRoadAndTheSearchAccountForTheWholeDelta()
    {
        ExpeditionSummarySnapshot summary = SummaryOfAFinishedSortie();

        Assert.Equal(summary.ElapsedTicks - summary.EstimatedTicks, summary.DeltaTicks);
        Assert.Equal(summary.DeltaTicks, summary.RoadTicks + summary.SearchTicks);
    }

    /// <summary>
    /// Ground covered is out and back, because the turn happens where the party stands
    /// and it walks the same line home (DEC-0025). Exact, not an estimate.
    /// </summary>
    [Fact]
    public void GroundCoveredIsTheDepthOutAndTheDepthBack()
    {
        CityWorld world = FinishedSortieWorld(out ExpeditionResult result);
        _ = world;
        ExpeditionSummarySnapshot summary = ExpeditionSummarySnapshot.From(result);

        Assert.Equal(result.DepthReachedPx * 2, result.WalkedPx);
        Assert.Equal(
            (int)System.Math.Round(result.DepthReachedPx * 2 / CityTravel.WalkPixelsPerTick),
            summary.WalkedMetres);
        Assert.True(summary.DepthMetres > 0, "a sortie that came home went somewhere.");
    }

    /// <summary>
    /// Who came back and in what state — the piece the issue named as missing from every
    /// snapshot. Read from the injuries the member carries, never from whether the fight
    /// was won: a party can win and come home hurt.
    /// </summary>
    [Fact]
    public void ThePartyIsProjectedWithWhoIsHurt()
    {
        CityWorld world = FinishedSortieWorld(out ExpeditionResult result);
        ExpeditionSummarySnapshot summary = ExpeditionSummarySnapshot.From(result);

        ExpeditionSummarySnapshot.MemberItem member = Assert.Single(summary.Members);
        Assert.Equal(world.Hero!.Id, member.Id);
        Assert.Equal(world.Hero!.Name, member.DisplayName);
        Assert.True(member.Survived);
        Assert.InRange(member.HealthPercent, 0, 100);
        Assert.Equal(
            result.Members.Count(candidate =>
                candidate.Injuries.Count > 0 || candidate.Incapacitated),
            summary.WoundedCount);
    }

    /// <summary>
    /// A city with nothing finished has nothing to report, and says so with a null
    /// rather than an empty summary that would open a modal about no journey.
    /// </summary>
    [Fact]
    public void ACityWithNoFinishedSortieHasNoSummary()
    {
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();

        Assert.Null(ExpeditionSummarySnapshot.Latest(world));
    }

    /// <summary>
    /// And it does not survive a reload, which is the deliberate consequence of the
    /// description not being persisted: the domain keeps a bounded few for the session
    /// and a reopened city re-derives nothing. Asserted so the day it needs to survive,
    /// it is a decision rather than a surprise.
    /// </summary>
    [Fact]
    public void ASummaryIsASessionsAccountAndNotARestorableRecord()
    {
        CityWorld world = FinishedSortieWorld(out _);
        Assert.NotNull(ExpeditionSummarySnapshot.Latest(world));

        CityWorld restored = WorldPersistence.FromSave(
            WorldPersistence.DeserializeFromJson(
                WorldPersistence.SerializeToJson(WorldPersistence.Capture(world))));

        Assert.Null(ExpeditionSummarySnapshot.Latest(restored));
    }

    private static ExpeditionSummarySnapshot SummaryOfAFinishedSortie()
    {
        CityWorld world = FinishedSortieWorld(out _);
        ExpeditionSummarySnapshot? summary = ExpeditionSummarySnapshot.Latest(world);
        Assert.NotNull(summary);
        return summary!;
    }

    /// <summary>
    /// One real sortie, dispatched against a real source and walked to its end, so every
    /// number under test is one the domain wrote rather than one the test composed.
    /// </summary>
    private static CityWorld FinishedSortieWorld(out ExpeditionResult result)
    {
        CityWorld world = Eg4ResourceExpeditionTests.NewOpportunityWorldForTests();
        world.Resources.DepositToCityInventory(ResourceType.Food, 2);
        ResourceOpportunity wood = world.ResourceOpportunities.Values.First(
            opportunity => opportunity.Kind == ResourceOpportunityKind.FallenWoodSearch);
        while (!world.Hero!.CanJoinExpedition) world.AdvanceWorldTick();
        ExpeditionStartResult started = world.StartResourceExpedition(
            wood.Id,
            new[] { world.Hero!.Id },
            ExpeditionRetreatPosture.ContinueAfterSetback);
        Assert.True(started.IsSuccess, started.Outcome.ToString());
        TestHelpers.AdvanceUntilExpeditionSettles(
            world,
            started.ExpeditionId!.Value,
            safetyTicks: 40_000);

        result = world.RecentExpeditionResults.Last();
        return world;
    }
}
