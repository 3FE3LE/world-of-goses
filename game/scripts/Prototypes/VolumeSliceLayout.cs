#nullable enable
using Godot;
using WorldofGoses.Ui;

namespace WorldofGoses.Prototypes;

/// <summary>
/// Where a volume slice lands on screen: the ground's own projection,
/// evaluated at the slice's depth (GitHub #104).
/// </summary>
/// <remarks>
/// A street is one lot deep, so a slice <c>DepthPx</c> behind the facade sits
/// <c>DepthPx / LotUnitPx</c> streets behind it. Feeding that depth to
/// <see cref="StreetDepthProjection.Project"/> is the whole trick: deeper
/// slices shrink and drift toward the vanishing point exactly as the ground
/// under them does, so a side wall appears on the side that faces the screen
/// centre, with no precaptured angle. The art is drawn at its own size,
/// centred on the footprint: a wider frontage is a different set of views,
/// never a stretched one (frontage-and-corridors.md §12.2). Edges snap to the
/// same pixel step as the ground.
/// </remarks>
internal static class VolumeSliceLayout
{
    /// <param name="facadeDepth">Relative street depth of the facade (the
    /// renderer's anchor depth).</param>
    /// <param name="lateralOffset">Footprint centre relative to the camera,
    /// in unscaled logical pixels.</param>
    public static Rect2 SliceRect(
        float facadeDepth,
        float lateralOffset,
        int artWidthPx,
        int artHeightPx,
        int sliceDepthPx)
    {
        float depth = facadeDepth + sliceDepthPx / MacroViewConstants.LotUnitPx;
        (Vector2 position, Vector2 scale) = StreetDepthProjection.Project(
            depth, lateralOffset, MacroViewConstants.CenterX, MacroViewConstants.BaseY);
        float width = artWidthPx * scale.X;
        float height = artHeightPx * scale.Y;
        float left = Snap(position.X - width * 0.5f);
        float right = Snap(position.X + width * 0.5f);
        float bottom = Snap(position.Y);
        float top = Snap(position.Y - height);
        return new Rect2(left, top, right - left, bottom - top);
    }

    private static float Snap(float value) =>
        SharedDepthBands.SnapPixel(value, MacroViewConstants.PixelStepPx);
}
