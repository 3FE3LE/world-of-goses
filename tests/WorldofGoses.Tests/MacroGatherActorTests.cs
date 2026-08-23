using WorldofGoses.Domain;
using WorldofGoses.Prototypes;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// The two rules that decide whether a gather order belongs to somebody other than the
/// founder, and whether that somebody survives the next snapshot. Both are predicates on
/// purpose: the macro view's journey state needs a scene tree, its rules do not.
/// </summary>
public sealed class MacroGatherActorTests
{
    private static readonly CitizenId Founder = new(1);
    private static readonly CitizenId Neighbour = new(701);

    /// <summary>
    /// With nobody picked the founder goes — the convenience a city of one is entitled to
    /// (DEC-0037). Picking the founder is not a different case: it is the founder going.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NothingSelectedMeansTheFounderGoes(bool cityHasAFounder)
    {
        Assert.False(MacroStreetLiveView.OrderBelongsToAnotherCitizen(
            selectedCitizenId: null,
            founderId: cityHasAFounder ? Founder : null));
    }

    [Fact]
    public void SelectingTheFounderIsStillTheFounderGoing()
    {
        Assert.False(
            MacroStreetLiveView.OrderBelongsToAnotherCitizen(Founder, Founder));
    }

    [Fact]
    public void SelectingSomebodyElseSendsThemInstead()
    {
        Assert.True(
            MacroStreetLiveView.OrderBelongsToAnotherCitizen(Neighbour, Founder));
    }

    /// <summary>
    /// A city with no founder at all still honours a pick. There is no state where a
    /// selected citizen is silently replaced by somebody the player did not choose.
    /// </summary>
    [Fact]
    public void SelectingSomebodyWithNoFounderPresentStillSendsThem()
    {
        Assert.True(
            MacroStreetLiveView.OrderBelongsToAnotherCitizen(Neighbour, founderId: null));
    }

    /// <summary>
    /// Working a tree does not move the domain location, so a gatherer reads as at home
    /// for the whole errand. Both halves of the errand have to hold the journey open: the
    /// walk out, before any task exists, and the work itself once it does.
    /// </summary>
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, true, true)]
    public void AGathererIsKeptOnTheRoadForBothHalvesOfTheErrand(
        bool hasPendingOrder,
        bool hasActiveTask,
        bool expected)
    {
        Assert.Equal(
            expected,
            MacroStreetLiveView.ShouldKeepGathererOnTheRoad(hasPendingOrder, hasActiveTask));
    }

    /// <summary>
    /// Each walker owns their own pending order, so the duplicate-press guard is asked
    /// about theirs. One shared slot is what made two people walking to two trees
    /// impossible however well the domain coped.
    /// </summary>
    [Fact]
    public void ADuplicatePressIsJudgedAgainstThatWalkersOwnOrder()
    {
        Assert.True(MacroStreetLiveView.IsDuplicateGatherRequest((7, 2), 7, 2));
        Assert.False(MacroStreetLiveView.IsDuplicateGatherRequest((7, 2), 7, 3));
        Assert.False(MacroStreetLiveView.IsDuplicateGatherRequest(null, 7, 2));
    }
}
