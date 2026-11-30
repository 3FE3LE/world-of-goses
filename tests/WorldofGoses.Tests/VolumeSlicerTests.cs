using System;
using System.Linq;
using Godot;
using WorldofGoses.Prototypes;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// GitHub #104: a structure is four flat views; the macro draws it as depth
/// slices projected like the ground. These pin the two contracts that make
/// that safe: the slices reproduce the volume the views describe, and the
/// facade stays exactly where the flat sprite and the navigation obstacle
/// already are.
/// </summary>
public class VolumeSlicerTests
{
    private static readonly byte[] Front = { 200, 0, 0, 255 };
    private static readonly byte[] Side = { 0, 200, 0, 255 };
    private static readonly byte[] Top = { 0, 0, 200, 255 };
    private static readonly byte[] Back = { 90, 90, 90, 255 };

    private static PixelGrid Filled(int width, int height, byte[] colour, Func<int, int, bool>? solid = null)
    {
        var grid = PixelGrid.Empty(width, height);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                if (solid is null || solid(x, y))
                    Array.Copy(colour, 0, grid.Rgba, (y * width + x) * 4, 4);
        return grid;
    }

    private static byte[] Pixel(PixelGrid grid, int x, int y) =>
        grid.Rgba.Skip((y * grid.Width + x) * 4).Take(4).ToArray();

    [Fact]
    public void Box_FrontSliceIsTheFacade_AndDeeperSlicesShowSideAndRoof()
    {
        const int w = 8, h = 6, d = 6;
        var slices = VolumeSlicer.Slice(
            Filled(w, h, Front), Filled(d, h, Side), Filled(w, d, Top), Filled(w, h, Back));

        Assert.Equal(0, slices[0].DepthPx);
        Assert.Equal(Front, Pixel(slices[0].Image, 3, 3));

        PixelGrid middle = slices[1].Image;
        Assert.Equal(Top, Pixel(middle, 3, 0));      // top row: roof
        Assert.Equal(Side, Pixel(middle, 0, 3));     // left column: wall
        Assert.Equal(Side, Pixel(middle, w - 1, 3)); // right column: wall
    }

    [Fact]
    public void ExposedWallStrip_IsWallEvenWhenWiderThanOneColumn()
    {
        // Snapping exposes side wall two screen pixels at a time, so the
        // second column of a slice must read as wall too, never as roof.
        const int w = 24, h = 20, d = 8;
        var slices = VolumeSlicer.Slice(
            Filled(w, h, Front), Filled(d, h, Side), Filled(w, d, Top), Filled(w, h, Back));

        PixelGrid middle = slices[1].Image;
        for (int x = 0; x < 3; x++)
        {
            Assert.Equal(Side, Pixel(middle, x, 12));
            Assert.Equal(Side, Pixel(middle, w - 1 - x, 12));
        }
        Assert.Equal(Top, Pixel(middle, w / 2, 1));
    }

    [Theory]
    [InlineData(1, new[] { 0 })]
    [InlineData(2, new[] { 0, 1 })]
    [InlineData(5, new[] { 0, 2, 4 })]
    [InlineData(6, new[] { 0, 2, 4, 5 })]
    public void SampleDepths_KeepTheFacadeTheRearAndEveryStep(int depth, int[] expected)
    {
        Assert.Equal(expected, VolumeSlicer.SampleDepths(depth).ToArray());
    }

    [Fact]
    public void LastSlice_IsTheRearFace_EvenWhenDepthIsNotAMultipleOfTheStep()
    {
        const int w = 4, h = 4, d = 5;
        var slices = VolumeSlicer.Slice(
            Filled(w, h, Front), Filled(d, h, Side), Filled(w, d, Top), Filled(w, h, Back));

        Assert.Equal(d - 1, slices[^1].DepthPx);
        Assert.Equal(Back, Pixel(slices[^1].Image, 1, 2));
        Assert.Equal(slices.Select(s => s.DepthPx).Distinct().Count(), slices.Count);
    }

    [Fact]
    public void GableFront_ExtrudesIntoAPrism_WhoseSlicesKeepTheFacadeSilhouette()
    {
        const int w = 9, h = 8, d = 6;
        // A gable: walls up to row 4, then a triangle narrowing to the ridge.
        bool Gable(int x, int y) => y >= 4 || Math.Abs(x - 4) <= y;
        var slices = VolumeSlicer.Slice(
            Filled(w, h, Front, Gable), Filled(d, h, Side), Filled(w, d, Top), Filled(w, h, Back, Gable));

        foreach (VolumeSlice slice in slices)
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    Assert.Equal(Gable(x, y), slice.Image.IsSolid(x, y));
    }

    [Fact]
    public void MismatchedViews_AreRejectedByName()
    {
        var ex = Assert.Throws<ArgumentException>(() => VolumeSlicer.Slice(
            Filled(8, 6, Front), Filled(6, 6, Side), Filled(8, 5, Top), Filled(8, 6, Back)));
        Assert.Contains("top", ex.Message);
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(0f, 200f)]
    [InlineData(2f, -150f)]
    public void FacadeSlice_SitsWhereTheFlatSpriteSits(float depth, float lateral)
    {
        const float footprint = 96f;
        Rect2 facade = VolumeSliceLayout.SliceRect(depth, lateral, 96, 96, 0);
        (Vector2 anchor, Vector2 scale) = StreetDepthProjection.Project(
            depth, lateral, MacroViewConstants.CenterX, MacroViewConstants.BaseY);

        float step = MacroViewConstants.PixelStepPx;
        Assert.InRange(facade.GetCenter().X, anchor.X - step, anchor.X + step);
        Assert.InRange(facade.End.Y, anchor.Y - step, anchor.Y + step);
        Assert.InRange(facade.Size.X, footprint * scale.X - 2 * step, footprint * scale.X + 2 * step);
    }

    [Fact]
    public void DeeperSlices_ShrinkRiseAndDriftTowardTheScreenCentre()
    {
        Rect2 near = VolumeSliceLayout.SliceRect(0f, 250f, 96, 96, 0);
        Rect2 far = VolumeSliceLayout.SliceRect(0f, 250f, 96, 96, 48);

        Assert.True(far.Size.X < near.Size.X);
        Assert.True(far.End.Y < near.End.Y);
        // Right of centre, the rear drifts left: the left wall shows.
        Assert.True(far.Position.X < near.Position.X);
    }

    [Fact]
    public void Art_IsDrawnAtItsOwnSize_NeverStretchedToAWiderFrontage()
    {
        Rect2 standard = VolumeSliceLayout.SliceRect(0f, 0f, 96, 96, 0);
        Rect2 wider = VolumeSliceLayout.SliceRect(0f, 0f, 128, 96, 0);
        Assert.Equal(96f, standard.Size.X);
        Assert.Equal(128f, wider.Size.X);
        Assert.Equal(standard.Size.Y, wider.Size.Y);
    }
}
