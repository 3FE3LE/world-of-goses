using System.Collections.Generic;
using Godot;
using WorldofGoses.Domain;
using WorldofGoses.Prototypes;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// Two people standing in the same doorway have to be two clickable people. Until this
/// existed they were one: every citizen took the anchor's exact lateral, so the sprites
/// coincided, and the hit test returned the first rect containing the point — which is
/// the founder's, because the view adds his carrier to the list before anybody else's.
/// A capture proved it: the fixture clicked the second citizen's own sprite centre and
/// the selection came back as the founder.
/// </summary>
public sealed class MacroCrowdedAnchorTests
{
    [Fact]
    public void NobodySharesTheFoundersPixelAtAnAnchor()
    {
        // Slot zero belongs to the founder, so no citizen may resolve to no offset.
        for (int id = 1; id <= 24; id++)
        {
            Assert.NotEqual(
                0f,
                MacroStreetLiveView.AnchorCrowdOffsetPx(new CitizenId(id)));
        }
    }

    [Fact]
    public void FourConsecutiveNeighboursTakeFourDifferentPlaces()
    {
        var places = new HashSet<float>();
        for (int id = 1; id <= 4; id++)
        {
            Assert.True(
                places.Add(MacroStreetLiveView.AnchorCrowdOffsetPx(new CitizenId(id))),
                $"citizen {id} landed on a place already taken");
        }
    }

    /// <summary>
    /// The same person stands in the same spot every time, because a capture taken twice
    /// has to land on the same pixel.
    /// </summary>
    [Fact]
    public void APlaceIsStableForTheSamePerson()
    {
        float first = MacroStreetLiveView.AnchorCrowdOffsetPx(new CitizenId(701));
        float second = MacroStreetLiveView.AnchorCrowdOffsetPx(new CitizenId(701));
        Assert.Equal(first, second);
    }

    [Fact]
    public void AClickPicksTheNearestSpriteRatherThanTheFirstListed()
    {
        // The founder first, as the view builds it, with a neighbour nudged sideways by
        // less than half a body — which is the case that matters, because their centre
        // still falls inside the founder's rect and first-match would have taken it.
        var founder = new Rect2(new Vector2(100f, 100f), new Vector2(20f, 40f));
        var neighbour = new Rect2(new Vector2(108f, 100f), new Vector2(20f, 40f));
        var candidates = new List<(Rect2 Rect, CitizenId CitizenId)>
        {
            (founder, new CitizenId(1)),
            (neighbour, new CitizenId(701)),
        };
        Vector2 onTheNeighbour = neighbour.GetCenter();
        Assert.True(founder.HasPoint(onTheNeighbour), "the rects must overlap for this to mean anything");

        int index = MacroInteractionController.NearestContainingRect(onTheNeighbour, candidates);

        Assert.Equal(1, index);
        Assert.Equal(new CitizenId(701), candidates[index].CitizenId);
    }

    [Fact]
    public void AClickOnTheFoundersOwnCentreStillPicksTheFounder()
    {
        var founder = new Rect2(new Vector2(100f, 100f), new Vector2(20f, 40f));
        var neighbour = new Rect2(new Vector2(108f, 100f), new Vector2(20f, 40f));
        var candidates = new List<(Rect2 Rect, CitizenId CitizenId)>
        {
            (founder, new CitizenId(1)),
            (neighbour, new CitizenId(701)),
        };

        int index = MacroInteractionController.NearestContainingRect(
            founder.GetCenter(),
            candidates);

        Assert.Equal(0, index);
    }

    [Fact]
    public void AClickOnEmptyGroundPicksNobody()
    {
        var candidates = new List<(Rect2 Rect, CitizenId CitizenId)>
        {
            (new Rect2(new Vector2(100f, 100f), new Vector2(20f, 40f)), new CitizenId(1)),
        };

        Assert.Equal(
            -1,
            MacroInteractionController.NearestContainingRect(new Vector2(500f, 500f), candidates));
    }
}
