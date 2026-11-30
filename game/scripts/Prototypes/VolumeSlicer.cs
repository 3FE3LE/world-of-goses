#nullable enable
using System;
using System.Collections.Generic;

namespace WorldofGoses.Prototypes;

/// <summary>
/// Turns the four flat views of a structure into the depth slices the macro
/// draws with the ground's own projection (GitHub #104).
/// </summary>
/// <remarks>
/// <para>
/// The views follow third-angle orthographic convention, so each one is drawn
/// the way an artist would look at that side:
/// </para>
/// <list type="bullet">
/// <item><b>front</b> <c>W x H</c>: the facade, as seen from the street.</item>
/// <item><b>side</b> <c>D x H</c>: the right side, as seen from the right.
/// Its left column touches the facade. The left wall reuses it.</item>
/// <item><b>top</b> <c>W x D</c>: the roof from above. Its bottom row touches
/// the facade.</item>
/// <item><b>back</b> <c>W x H</c>: the rear, as seen from behind (so mirrored
/// against the front).</item>
/// </list>
/// <para>
/// The solid is the visual hull of front, side and top: a voxel exists only
/// where all three are opaque. A slice pixel takes its colour from the view
/// that faces the camera first (front, then top, then back). Every other
/// pixel of a slice is hidden behind the nearer slices except for the thin
/// band that drift or row spacing exposes at the slice's edges, so it takes
/// the colour of the <em>nearest</em> exposed face: the side view when an
/// outer wall is closer, the top view when the roof above is, and always the
/// top view within one slice step of the roof. Without that, a two-pixel strip
/// of side wall would show one column of wall and one of roof, and a one-pixel
/// roof line would break into dashes wherever snapping spaces two slices
/// apart. The outline an artist draws on a view's border is carried along
/// every edge that recedes from it, so retouching the four images retouches
/// every angle.
/// </para>
/// </remarks>
internal static class VolumeSlicer
{
    /// <summary>World pixels of depth per slice. Two matches
    /// <c>MacroViewConstants.PixelStepPx</c>: a finer slice would land on the
    /// same snapped screen row as its neighbour.</summary>
    public const int SliceDepthPx = 2;

    public static IReadOnlyList<VolumeSlice> Slice(
        PixelGrid front, PixelGrid side, PixelGrid top, PixelGrid back)
    {
        int width = front.Width;
        int height = front.Height;
        int depth = side.Width;
        RequireSize(nameof(side), side, depth, height);
        RequireSize(nameof(top), top, width, depth);
        RequireSize(nameof(back), back, width, height);

        bool Solid(int x, int y, int z)
        {
            if (x < 0 || y < 0 || z < 0 || x >= width || y >= depth || z >= height) return false;
            int row = height - 1 - z;
            return front.IsSolid(x, row) && side.IsSolid(y, row) && top.IsSolid(x, depth - 1 - y);
        }

        // Distance to an outer wall: the horizontal run must leave the
        // footprint. A run that ends inside it ends under a roof slope, which
        // is roof, not wall, however close it is.
        int DistanceToWall(int x, int y, int z)
        {
            int left = 1;
            while (Solid(x - left, y, z)) left++;
            int right = 1;
            while (Solid(x + right, y, z)) right++;
            int toLeft = x - left < 0 ? left : int.MaxValue;
            int toRight = x + right >= width ? right : int.MaxValue;
            return Math.Min(toLeft, toRight);
        }

        int DistanceToTop(int x, int y, int z)
        {
            int d = 1;
            while (Solid(x, y, z + d)) d++;
            return d;
        }

        var slices = new List<VolumeSlice>();
        foreach (int y in SampleDepths(depth))
        {
            PixelGrid image = PixelGrid.Empty(width, height);
            for (int z = 0; z < height; z++)
            {
                int row = height - 1 - z;
                for (int x = 0; x < width; x++)
                {
                    if (!Solid(x, y, z)) continue;
                    if (y == 0 || !Solid(x, y - 1, z))
                        image.CopyPixel(x, row, front, x, row);
                    else if (!Solid(x, y, z + 1))
                        image.CopyPixel(x, row, top, x, depth - 1 - y);
                    else if (y == depth - 1)
                        image.CopyPixel(x, row, back, width - 1 - x, row);
                    else
                    {
                        // The roof surface is one slice step thick, so the gap
                        // a snapped step opens between two slices shows the
                        // same roof row and its lines stay continuous.
                        int toTop = DistanceToTop(x, y, z);
                        if (toTop <= SliceDepthPx || toTop < DistanceToWall(x, y, z))
                            image.CopyPixel(x, row, top, x, depth - 1 - y);
                        else
                            image.CopyPixel(x, row, side, y, row);
                    }
                }
            }
            slices.Add(new VolumeSlice(y, image));
        }
        return slices;
    }

    /// <summary>The facade, every <see cref="SliceDepthPx"/> after it, and the
    /// rear face, each once.</summary>
    public static IEnumerable<int> SampleDepths(int depth)
    {
        for (int y = 0; y < depth - 1; y += SliceDepthPx) yield return y;
        yield return depth - 1;
    }

    private static void RequireSize(string view, PixelGrid grid, int width, int height)
    {
        if (grid.Width != width || grid.Height != height)
            throw new ArgumentException(
                $"The {view} view is {grid.Width}x{grid.Height}; the other views require {width}x{height}.",
                view);
    }
}
