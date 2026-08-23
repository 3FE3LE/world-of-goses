using System.Collections.Generic;
using WorldofGoses.Prototypes;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// What an order tells the player when it was given to more than one person. A party is
/// not a unit: three people pointed at the same tree get three answers, and the message
/// has to survive the case where only one of them was refused.
/// </summary>
public sealed class MacroPartyOrderTests
{
    private static readonly IReadOnlyList<(string Name, string Reason)> None =
        new List<(string, string)>();

    [Fact]
    public void NobodyRefusedSaysNothing()
    {
        Assert.Null(MacroStreetLiveView.DescribeGatherRefusals(None, partySize: 3));
    }

    /// <summary>
    /// With one person picked the message is the blocker alone, exactly as it was before
    /// parties existed. Naming somebody the player never had to choose reads like a bug.
    /// </summary>
    [Fact]
    public void OnePersonPickedKeepsTheBareBlocker()
    {
        var refusals = new List<(string Name, string Reason)> { ("Aster", "Necesita un hacha.") };

        Assert.Equal(
            "Necesita un hacha.",
            MacroStreetLiveView.DescribeGatherRefusals(refusals, partySize: 1));
    }

    [Fact]
    public void SeveralPickedMeansEveryRefusalCarriesItsName()
    {
        var refusals = new List<(string Name, string Reason)>
        {
            ("Vecina", "Necesita un hacha."),
            ("Rovan", "Ya está comprometido."),
        };

        Assert.Equal(
            "Vecina: Necesita un hacha.\nRovan: Ya está comprometido.",
            MacroStreetLiveView.DescribeGatherRefusals(refusals, partySize: 3));
    }

    /// <summary>
    /// The party of three above had one person who went. The message says nothing about
    /// them on purpose: an order that worked is reported by the walk, not by a notice.
    /// </summary>
    [Fact]
    public void OneRefusalOutOfThreeNamesOnlyThePersonWhoDidNotGo()
    {
        var refusals = new List<(string Name, string Reason)> { ("Rovan", "Está herido.") };

        Assert.Equal(
            "Rovan: Está herido.",
            MacroStreetLiveView.DescribeGatherRefusals(refusals, partySize: 3));
    }

    [Fact]
    public void ThePartyReadsAsItsNamesInPickOrder()
    {
        Assert.Equal(
            "Aster, Vecina, Rovan",
            MacroStreetLiveView.JoinNames(new[] { "Aster", "Vecina", "Rovan" }));
    }
}
