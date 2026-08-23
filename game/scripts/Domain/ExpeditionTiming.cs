using System;

namespace WorldofGoses.Domain;

/// <summary>Named world-clock milestones for the bounded opening route.</summary>
public static class ExpeditionTiming
{
    /// <summary>
    /// The trail's length in pixels. **This is the declared fact**; the four
    /// hours the walk takes are derived from it at walking pace.
    /// </summary>
    /// <remarks>
    /// <para>
    /// It was the other way round: a flat
    /// <c>4 * GameClock.TicksPerInGameHour</c> with the route's positions
    /// interpolated to fill it. The route spanned about 750 px, so a party
    /// covered 1.25 px per tick — a fiftieth of the 64 px/tick the same people
    /// walk at inside the city, and the same inversion
    /// <see href="https://github.com/3FE3LE/world-of-goses/issues/58">#58</see>
    /// found there: distance fitted to a duration instead of the reverse.
    /// </para>
    /// <para>
    /// The length is chosen so the walked duration stays at the 600 ticks it
    /// has always been. Nothing about the pace of the opening route changes;
    /// what changes is that the number is now a consequence, so a longer trail
    /// takes longer and running one shortens it.
    /// </para>
    /// </remarks>
    public const double SpiritTrailLengthPx =
        4 * GameClock.TicksPerInGameHour * CityTravel.WalkPixelsPerTick;

    /// <summary>Duration of the trail on foot, derived from its length.</summary>
    public const int SpiritTrailDurationTicks =
        (int)(SpiritTrailLengthPx / CityTravel.WalkPixelsPerTick);

    /// <summary>
    /// How far out the objective sits. The party walks there and walks back, so
    /// it is half of what the trail costs in total.
    /// </summary>
    public const double OutboundLengthPx = SpiritTrailLengthPx / 2;

    // Waypoints along the outbound leg, in pixels from the city.
    public const double RouteMinimumX = 0;
    public const double RouteMaximumX = OutboundLengthPx;
    public const double CityPositionX = 0;
    public const double EncounterPositionX = 0.36 * OutboundLengthPx;
    public const double SpiritTrailObjectivePositionX = OutboundLengthPx;

    /// <summary>
    /// The tick a leg ends on, derived from how far it runs at walking pace.
    /// </summary>
    /// <remarks>
    /// These were authored constants —
    /// <c>TicksPerInGameHour / 2</c> and <c>5 * TicksPerInGameHour / 2</c>— while
    /// the waypoints were fractions of the route. Each leg therefore covered its
    /// share of the distance in a share of the time that had nothing to do with
    /// the pace: measured, the outbound leg ran at 133 px/tick, the objective
    /// leg at 63 and the return at 124, for a party that walks at 64. The phase
    /// changed at a moment and the position was interpolated to arrive there —
    /// distance fitted to time, the same inversion one level down.
    /// </remarks>
    public const int SpiritTrailEncounterOffsetTicks =
        (int)(EncounterPositionX / CityTravel.WalkPixelsPerTick);

    public const int SpiritTrailObjectiveOffsetTicks =
        (int)(OutboundLengthPx / CityTravel.WalkPixelsPerTick);

    /// <summary>
    /// What the same trail costs at a given pace. Walking is
    /// <see cref="SpiritTrailDurationTicks"/>; running it is the seam for a
    /// forced march, which buys time and spends the reserve that lets a party
    /// close distance when it arrives.
    /// </summary>
    public static int DurationTicksAt(double pixelsPerTick) =>
        pixelsPerTick <= 0
            ? SpiritTrailDurationTicks
            : Math.Max(1, (int)Math.Ceiling(SpiritTrailLengthPx / pixelsPerTick));

    /// <summary>
    /// How far out this route's objective sits, in pixels. The authored trail
    /// declares it; any other route derives it from the length it was dispatched
    /// with, halved, because the party walks there and walks back.
    /// </summary>
    /// <remarks>
    /// This is the seam the objective-condition work replaces: a route whose
    /// objective is "four stone" has no objective distance at all, and stops
    /// exploring when the condition is met rather than when a waypoint is reached
    /// (<see href="https://github.com/3FE3LE/world-of-goses/issues/62">#62</see>).
    /// Until then the waypoint is derived from a length rather than from a
    /// duration, which is at least the right kind of number.
    /// </remarks>
    /// <summary>
    /// How far out this route's waypoint sits, or <c>0</c> for a gathering route —
    /// which has no waypoint, because its objective is an amount and the distance is
    /// whatever the road turns out to make it.
    /// </summary>
    public static double WaypointDistancePx(Expedition expedition)
    {
        ArgumentNullException.ThrowIfNull(expedition);
        return expedition.Objective.WaypointDistancePx;
    }

    /// <summary>
    /// How far out an authored encounter waits, in pixels. A gathering route has no
    /// authored encounter — what it meets, it meets by rolling the road.
    /// </summary>
    public static double EncounterDistancePx(Expedition expedition)
    {
        ArgumentNullException.ThrowIfNull(expedition);
        return IsSpiritTrail(expedition)
            ? EncounterPositionX
            : WaypointDistancePx(expedition) / 2;
    }

    /// <summary>
    /// What is left to walk. Feeds the shown estimate and nothing else.
    /// </summary>
    /// <remarks>
    /// For a party walking home this is simply where it is. For one still heading out
    /// it is a <em>projection</em>: a waypoint route knows what it has left, and a
    /// gathering route projects how much further it should have to walk to finish
    /// collecting at the chances the road is rolled with, plus that whole distance
    /// again to get home. Being a projection is the point — it changes as the party's
    /// luck does, which is what an estimate is supposed to do.
    /// </remarks>
    public static double RemainingJourneyPx(Expedition expedition)
    {
        ArgumentNullException.ThrowIfNull(expedition);
        if (expedition.HasTurnedAround) return Math.Max(0, expedition.PositionX);
        if (expedition.Objective.Kind == ExpeditionObjectiveKind.Gather)
        {
            // The road up to the source holds nothing for this errand, so the walk out
            // to it is part of the projection rather than road that might pay. Without
            // this the estimate promised a party sent to a deep source that it would be
            // home about when a near errand would — and then slid the whole way there.
            double barrenLeft = Math.Max(
                0,
                expedition.Objective.FoundBeyondPx - expedition.PositionX);
            double searchFrom = Math.Max(
                expedition.PositionX,
                expedition.Objective.FoundBeyondPx);
            double stretchesLeft = ExpeditionExploration.ExpectedStretchesToFind(
                expedition.Objective.Amount - expedition.CollectedAmount,
                searchFrom);
            double outboundLeft = barrenLeft
                + (stretchesLeft * ExpeditionExplorationConfig.Default.StretchPx);
            return outboundLeft + expedition.PositionX + outboundLeft;
        }
        double waypoint = WaypointDistancePx(expedition);
        return Math.Max(0, waypoint - expedition.PositionX) + waypoint;
    }

    public static bool IsSpiritTrail(Expedition expedition) =>
        expedition.ResourceOpportunityKind == ResourceOpportunityKind.SpiritTrailSearch;

    /// <summary>
    /// Where the party is, in pixels from the city. A read, not a calculation: the
    /// domain walks the expedition (<c>Expedition.AdvanceWalk</c>) and stores the
    /// result, so the live view, the macro and an offline catch-up all answer this
    /// question identically without any of them reconstructing the journey from a
    /// clock.
    /// </summary>
    /// <remarks>
    /// <para>
    /// It used to interpolate each leg from fractions of the expedition's duration.
    /// That made the drawn walk agree with the domain only by arithmetic
    /// coincidence, and the coincidence broke wherever a leg was not the share of
    /// the trip its duration claimed: a retreating party covered its real distance
    /// at a third of its own pace, and stood still for the difference.
    /// </para>
    /// <para>
    /// <paramref name="currentTick"/> is unused and kept on purpose. Every caller
    /// holds the tick, and a signature that drops it reads as though some other code
    /// path still derives position from time.
    /// </para>
    /// </remarks>
    public static double TravelPositionX(Expedition expedition, int currentTick)
    {
        ArgumentNullException.ThrowIfNull(expedition);
        _ = currentTick;
        return Math.Max(CityPositionX, expedition.PositionX);
    }

    /// <summary>
    /// Where a v37 expedition in flight must have been standing, on the model it
    /// was dispatched under. The migration calls this once so the geometry lives in
    /// one place; it goes away with v37 support.
    /// </summary>
    public static double LegacyPositionAt(
        int startTick,
        int currentTick,
        int chargedTicks,
        int travelDurationTicks,
        bool isSpiritTrail,
        ExpeditionPhase phase,
        bool retreatTriggered)
    {
        int duration = Math.Max(1, travelDurationTicks);
        int elapsed = Math.Clamp(currentTick - startTick - chargedTicks, 0, duration);
        int encounterOffset = isSpiritTrail
            ? SpiritTrailEncounterOffsetTicks
            : duration / 4;
        int objectiveOffset = isSpiritTrail
            ? SpiritTrailObjectiveOffsetTicks
            : duration * 3 / 4;

        if (phase is ExpeditionPhase.Returning or ExpeditionPhase.Retreating)
        {
            int returnStart = retreatTriggered ? duration / 2 : objectiveOffset;
            double from = retreatTriggered ? EncounterPositionX : SpiritTrailObjectivePositionX;
            return Lerp(from, CityPositionX, Ratio(elapsed - returnStart, duration - returnStart));
        }
        if (phase == ExpeditionPhase.Objective)
        {
            return Lerp(
                EncounterPositionX,
                SpiritTrailObjectivePositionX,
                Ratio(elapsed - encounterOffset, objectiveOffset - encounterOffset));
        }
        return Lerp(CityPositionX, EncounterPositionX, Ratio(elapsed, encounterOffset));
    }

    private static double Ratio(int elapsed, int duration) =>
        duration <= 0 ? 1 : Math.Clamp(elapsed / (double)duration, 0, 1);

    private static double Lerp(double from, double to, double ratio) =>
        from + (to - from) * ratio;

    /// <summary>
    /// How long the journey is <em>walked</em> for, ignoring whatever the road
    /// charged. It is the estimate, which is exactly the distance at pace.
    /// </summary>
    private static int TravelDuration(Expedition expedition) =>
        Math.Max(1, expedition.DispatchEstimateTick - expedition.StartTick);
}
