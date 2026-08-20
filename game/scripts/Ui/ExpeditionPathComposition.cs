#nullable enable
using System;
using System.Collections.Generic;
using WorldofGoses.Prototypes;

namespace WorldofGoses.Ui;

/// <summary>
/// Turns a world offset and a window of chunks into the exact screen
/// geometry the expedition stage paints.
///
/// <para>
/// This class exists because of what the reopening of #22-#25 found:
/// the recycler, the parallax factors and the dressing all existed and
/// were all tested, and none of them reached a pixel. The stage drew
/// static bands beside them. Tests that build their own pool prove the
/// pool; they cannot prove the picture. So the decisions about what
/// the path looks like live here, in pure functions the stage calls
/// and a test can call too — the same call, not a re-enactment of it.
/// </para>
///
/// <para>
/// Nothing here is a Godot node and nothing here is mechanical state.
/// Every output is a pure function of (chunks, world offset, anchor).
/// </para>
/// </summary>
public static class ExpeditionPathComposition
{
    /// <summary>
    /// Depth the rear dressing stands on: the lot depth immediately behind the
    /// calle the party walks.
    /// </summary>
    /// <remarks>
    /// Derived from the playable band rather than authored as <c>2f</c>, which
    /// was behind the party only while the playable band was row 0. With the
    /// band on the calle at row 3 that literal put every rear prop *in front*
    /// of the group — <c>RearDressing_StaysBehindThePlayableBand</c> is the
    /// test that says so.
    /// </remarks>
    public const float RearPropDepth = ExpeditionPathRenderer.PlayableDepth + 1f;

    /// <summary>How tall a rear prop is on the playable band's scale,
    /// before its own row's perspective shrinks it.</summary>
    public const float RearPropBaseHeightPx = 26f;

    /// <summary>How tall a foreground prop is. Larger than the rear so
    /// the fringe reads as close even before it moves.</summary>
    public const float ForegroundPropHeightPx = 58f;

    /// <summary>Width of one distant silhouette block.</summary>
    public const float DistanceBlockWidthPx = 34f;

    /// <summary>World-space spacing between distant silhouette blocks.
    /// The backdrop owns no chunk, so it repeats on its own rhythm.</summary>
    public const float DistanceBlockSpacingUnits = 150f;

    /// <summary>
    /// The ground rows, nearest first, including the foreground
    /// fringe at negative depth.
    /// </summary>
    public static IReadOnlyList<ExpeditionPathBand> Bands(in ExpeditionPathAnchor anchor)
    {
        var bands = new List<ExpeditionPathBand>(ExpeditionPathRenderer.RowCount + 1);
        for (float depth = ExpeditionPathRenderer.ForegroundDepth;
            depth < ExpeditionPathRenderer.RowCount;
            depth += 1f)
        {
            float depthFar = depth + 1f;
            float scaleNear = StreetDepthProjection.HorizontalScale(depth);
            float scaleFar = StreetDepthProjection.HorizontalScale(depthFar);
            bands.Add(new ExpeditionPathBand(
                Depth: depth,
                Layer: ExpeditionPathRenderer.LayerForDepth(depth),
                IsPlayable: ExpeditionPathRenderer.IsPlayableDepth(depth),
                ScreenYNear: ExpeditionPathRenderer.RowScreenY(depth, anchor),
                ScreenYFar: ExpeditionPathRenderer.RowScreenY(depthFar, anchor),
                LeftNear: anchor.CenterX - anchor.HalfWidthPx * scaleNear,
                RightNear: anchor.CenterX + anchor.HalfWidthPx * scaleNear,
                LeftFar: anchor.CenterX - anchor.HalfWidthPx * scaleFar,
                RightFar: anchor.CenterX + anchor.HalfWidthPx * scaleFar));
        }
        return bands;
    }

    /// <summary>
    /// Screen X of every chunk boundary on the playable band. Drawn as
    /// a tread mark so the road itself, not only the dressing beside
    /// it, is seen to move.
    /// </summary>
    public static IReadOnlyList<float> ChunkSeams(
        IReadOnlyList<ExpeditionPathChunk> chunks,
        long worldOffsetUnits,
        in ExpeditionPathAnchor anchor)
    {
        ArgumentNullException.ThrowIfNull(chunks);
        var seams = new List<float>(chunks.Count);
        foreach (ExpeditionPathChunk chunk in chunks)
        {
            seams.Add(ExpeditionPathRenderer.PlayableScreenX(
                chunk.WorldStartUnits, worldOffsetUnits, anchor));
        }
        return seams;
    }

    /// <summary>
    /// The dressing of the chunk window: rear props from every chunk's
    /// deterministic prop count, plus one foreground prop per chunk.
    /// Bounded by construction — the pool never grows, so neither does
    /// this list.
    /// </summary>
    public static IReadOnlyList<ExpeditionPathProp> Props(
        IReadOnlyList<ExpeditionPathChunk> chunks,
        long worldOffsetUnits,
        in ExpeditionPathAnchor anchor)
    {
        ArgumentNullException.ThrowIfNull(chunks);
        float rearFactor = ExpeditionPathParallax.RearFactor;
        float rearScale = StreetDepthProjection.VerticalScale(RearPropDepth);
        float rearY = ExpeditionPathRenderer.RowScreenY(RearPropDepth, anchor);
        float foregroundFactor = ExpeditionPathRenderer.ParallaxFactorForDepth(
            ExpeditionPathRenderer.ForegroundDepth);
        float foregroundY = ExpeditionPathRenderer.RowScreenY(
            ExpeditionPathRenderer.ForegroundDepth, anchor);

        var props = new List<ExpeditionPathProp>();
        foreach (ExpeditionPathChunk chunk in chunks)
        {
            for (int i = 0; i < chunk.PropCount; i++)
            {
                double worldX = chunk.PropWorldX(i);
                props.Add(new ExpeditionPathProp(
                    Layer: ExpeditionPathLayer.Rear,
                    LogicalIndex: chunk.LogicalIndex,
                    BiomeId: chunk.BiomeId,
                    ScreenX: ExpeditionPathRenderer.WorldToScreenX(
                        worldX, worldOffsetUnits, rearFactor, anchor),
                    ScreenBaseY: rearY,
                    WidthPx: RearPropBaseHeightPx * rearScale * 0.7f,
                    HeightPx: RearPropBaseHeightPx * rearScale * (1f + (i & 1) * 0.4f)));
            }

            // One fringe prop per chunk, anchored to the chunk's middle
            // so the foreground density stays flat however the biome
            // decides to dress the rear.
            double fringeWorldX = chunk.WorldStartUnits
                + ExpeditionPathChunkPool.ChunkWidthUnits * 0.5;
            props.Add(new ExpeditionPathProp(
                Layer: ExpeditionPathLayer.Foreground,
                LogicalIndex: chunk.LogicalIndex,
                BiomeId: chunk.BiomeId,
                ScreenX: ExpeditionPathRenderer.WorldToScreenX(
                    fringeWorldX, worldOffsetUnits, foregroundFactor, anchor),
                ScreenBaseY: foregroundY,
                WidthPx: ForegroundPropHeightPx * 0.55f,
                HeightPx: ForegroundPropHeightPx));
        }
        return props;
    }

    /// <summary>Width of the gateway itself, in world units.</summary>
    /// <remarks>
    /// The party walks out through it, so it has to be wider than a walker and narrow
    /// enough to read as a gap in a wall rather than a missing wall.
    /// </remarks>
    public const float GateGapUnits = 26f;

    /// <summary>How far the wall runs back into the settlement from the inner post.</summary>
    public const float WallRunUnits = 46f;

    /// <summary>How tall the gate posts stand, before their row's perspective shrinks them.</summary>
    public const float GatePostHeightPx = 44f;

    /// <summary>How tall the wall stands. Lower than the posts, so the gate reads as a gate.</summary>
    public const float WallHeightPx = 26f;

    /// <summary>
    /// The settlement's own edge: two posts with a lintel across the gateway between them,
    /// and a wall running back inside. Empty when it is off screen.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The pieces carry their role in <c>BiomeId</c> — 0 wall, 1 post, 2 lintel — so the
    /// painter can tell them apart without knowing the order they were built in.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Anchored at world zero, which is the city (<c>ExpeditionTiming.CityPositionX</c>) —
    /// the same zero the party leaves from and returns to. So the gate is a <em>place</em>,
    /// not a decoration that follows the camera: walking out slides it left and off, and
    /// coming home brings it back to exactly where it was. Before this, distance zero
    /// looked like every other stretch of road and a party leaving looked identical to one
    /// arriving.
    /// </para>
    /// <para>
    /// It owns no chunk, for the same reason the far silhouette does not: the recycler
    /// deals in interchangeable stretches of road and this is the one stretch that is not
    /// interchangeable. Nothing about the chunk window changes, and the gate is not an
    /// exception to the depth-band grammar either — it stands on the rear row like the rest
    /// of the dressing, so the party walks in front of it.
    /// </para>
    /// <para>
    /// Everything on the outward side of the gateway is deliberately absent: the world at
    /// positive distance is the world the party is walking into, and putting a wall there
    /// would say the city surrounds them.
    /// </para>
    /// </remarks>
    public static IReadOnlyList<ExpeditionPathProp> SettlementEdge(
        long worldOffsetUnits,
        float stageWidth,
        in ExpeditionPathAnchor anchor)
    {
        float factor = ExpeditionPathParallax.RearFactor;
        float scale = StreetDepthProjection.VerticalScale(RearPropDepth);
        float baseY = ExpeditionPathRenderer.RowScreenY(RearPropDepth, anchor);

        // World coordinates, all at or behind the gateway. The outer post stands exactly on
        // the city's zero; the party starts in the gap.
        const double OuterPostWorldX = 0;
        double innerPostWorldX = -GateGapUnits;
        double wallWorldX = innerPostWorldX - (WallRunUnits * 0.5);

        // The lintel is what turns two posts into a gateway. It is the one piece whose base
        // is not the ground: it rests on top of the posts, so it spans the gap at their
        // height. Without it the edge read as three unrelated silhouettes.
        double lintelWorldX = innerPostWorldX;
        float lintelWidthUnits = GateGapUnits + GatePostWidthUnits;

        (double WorldX, float WidthUnits, float HeightPx, float LiftPx, int BiomeId)[] plan =
        {
            (wallWorldX, WallRunUnits, WallHeightPx, 0f, 0),
            (innerPostWorldX, GatePostWidthUnits, GatePostHeightPx, 0f, 1),
            (OuterPostWorldX, GatePostWidthUnits, GatePostHeightPx, 0f, 1),
            (lintelWorldX, lintelWidthUnits, GateLintelHeightPx, GatePostHeightPx, 2),
        };

        var visible = new List<ExpeditionPathProp>(plan.Length);
        foreach ((double worldX, float widthUnits, float heightPx, float liftPx, int biomeId)
            in plan)
        {
            float screenX = ExpeditionPathRenderer.WorldToScreenX(
                worldX, worldOffsetUnits, factor, anchor);
            float widthPx = widthUnits * scale;
            if (screenX + widthPx < 0 || screenX > stageWidth) continue;
            visible.Add(new ExpeditionPathProp(
                Layer: ExpeditionPathLayer.Settlement,
                // Not a chunk index: the gate is one place and there is only ever one.
                LogicalIndex: 0,
                BiomeId: biomeId,
                ScreenX: screenX,
                ScreenBaseY: baseY - (liftPx * scale),
                WidthPx: widthPx,
                HeightPx: heightPx * scale));
        }
        return visible;
    }

    /// <summary>Width of one gate post, in world units.</summary>
    public const float GatePostWidthUnits = 8f;

    /// <summary>How thick the lintel across the gateway is.</summary>
    public const float GateLintelHeightPx = 9f;

    /// <summary>
    /// The far silhouette. It owns no chunk — it is not a place, it is
    /// a horizon — so it repeats on its own world rhythm and crawls at
    /// <see cref="ExpeditionPathParallax.DistanceFactor"/>.
    /// </summary>
    public static IReadOnlyList<ExpeditionPathProp> DistanceBlocks(
        long worldOffsetUnits,
        float stageWidth,
        in ExpeditionPathAnchor anchor)
    {
        float factor = ExpeditionPathRenderer.ParallaxFactorForDepth(
            ExpeditionPathRenderer.RowCount - 1f);
        float horizonY = ExpeditionPathRenderer.RowScreenY(
            ExpeditionPathRenderer.RowCount - 1f, anchor);

        // Walk world positions around the offset rather than screen
        // positions, so the blocks belong to the world and reappear in
        // the same places on a return leg.
        long firstIndex = (long)Math.Floor(
            (worldOffsetUnits - stageWidth) / DistanceBlockSpacingUnits);
        long lastIndex = (long)Math.Ceiling(
            (worldOffsetUnits + stageWidth) / DistanceBlockSpacingUnits);
        var blocks = new List<ExpeditionPathProp>();
        for (long index = firstIndex; index <= lastIndex; index++)
        {
            float screenX = ExpeditionPathRenderer.WorldToScreenX(
                index * DistanceBlockSpacingUnits, worldOffsetUnits, factor, anchor);
            if (screenX < -DistanceBlockWidthPx || screenX > stageWidth + DistanceBlockWidthPx)
            {
                continue;
            }
            int silhouette = (int)(((index % 3) + 3) % 3);
            blocks.Add(new ExpeditionPathProp(
                Layer: ExpeditionPathLayer.Distance,
                LogicalIndex: index,
                BiomeId: silhouette,
                ScreenX: screenX,
                ScreenBaseY: horizonY,
                WidthPx: DistanceBlockWidthPx,
                HeightPx: 12f + silhouette * 7f));
        }
        return blocks;
    }
}
