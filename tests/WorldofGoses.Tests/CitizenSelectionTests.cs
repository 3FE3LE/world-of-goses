using WorldofGoses;
using WorldofGoses.Domain;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// Who the player picked, and in what order. The rules are here rather than in the
/// controller on purpose: the controller needs a scene tree and this needs nothing, so
/// "the primary is the first pick" is a fact a test can hold rather than a claim about a
/// running game.
/// </summary>
public sealed class CitizenSelectionTests
{
    private static readonly CitizenId Founder = new(1);
    private static readonly CitizenId Neighbour = new(701);
    private static readonly CitizenId Third = new(702);

    [Fact]
    public void NobodyIsPickedToStartWith()
    {
        var selection = new CitizenSelection();

        Assert.Equal(0, selection.Count);
        Assert.Null(selection.Primary);
        Assert.False(selection.Contains(Founder));
    }

    [Fact]
    public void PickingOneReplacesWhoeverWasPicked()
    {
        var selection = new CitizenSelection();

        Assert.True(selection.SelectOnly(Founder));
        Assert.True(selection.SelectOnly(Neighbour));

        Assert.Equal(new[] { Neighbour }, selection.Members);
        Assert.Equal(Neighbour, selection.Primary);
    }

    /// <summary>
    /// Re-picking the only person picked is not a change. The controller emits its signals
    /// off this answer, so a panel that re-renders its rows on every press would otherwise
    /// redraw the whole roster for a click that decided nothing.
    /// </summary>
    [Fact]
    public void PickingTheSamePersonAgainChangesNothing()
    {
        var selection = new CitizenSelection();
        selection.SelectOnly(Neighbour);

        Assert.False(selection.SelectOnly(Neighbour));
        Assert.Equal(Neighbour, selection.Primary);
    }

    [Fact]
    public void AddingKeepsThePickOrderAndTheFirstPickStaysPrimary()
    {
        var selection = new CitizenSelection();
        selection.SelectOnly(Founder);

        Assert.True(selection.Toggle(Neighbour));
        Assert.True(selection.Toggle(Third));

        Assert.Equal(new[] { Founder, Neighbour, Third }, selection.Members);
        Assert.Equal(Founder, selection.Primary);
    }

    [Fact]
    public void AddingSomebodyAlreadyPickedTakesThemOut()
    {
        var selection = new CitizenSelection();
        selection.SelectOnly(Founder);
        selection.Toggle(Neighbour);

        Assert.True(selection.Toggle(Founder));

        Assert.Equal(new[] { Neighbour }, selection.Members);
        Assert.Equal(Neighbour, selection.Primary);
    }

    /// <summary>
    /// An empty selection means "nobody was ever picked", which sends the founder. A player
    /// shift-clicking their last pick off did not ask for the founder to go instead, so the
    /// removal is refused and the selection stands.
    /// </summary>
    [Fact]
    public void TheLastPickCannotBeToggledAwayIntoNobody()
    {
        var selection = new CitizenSelection();
        selection.SelectOnly(Neighbour);

        Assert.False(selection.Toggle(Neighbour));

        Assert.Equal(new[] { Neighbour }, selection.Members);
        Assert.Equal(Neighbour, selection.Primary);
    }

    /// <summary>
    /// Picking one person plainly, after a party was assembled, clears the party. This is
    /// the gesture that gets a player out of a selection they did not mean to build.
    /// </summary>
    [Fact]
    public void AnUnmodifiedPickCollapsesThePartyToOnePerson()
    {
        var selection = new CitizenSelection();
        selection.SelectOnly(Founder);
        selection.Toggle(Neighbour);
        selection.Toggle(Third);

        Assert.True(selection.SelectOnly(Third));

        Assert.Equal(new[] { Third }, selection.Members);
        Assert.Equal(1, selection.Count);
    }
}
