#nullable enable
using System;

namespace WorldofGoses.Domain;

/// <summary>Why a party stopped exploring and turned for home.</summary>
public enum ExpeditionTurnaroundReason
{
    /// <summary>Still heading out.</summary>
    None = 0,

    /// <summary>It has what it was sent for, or it reached its waypoint.</summary>
    ObjectiveMet = 1,

    /// <summary>
    /// Staying out would have meant reaching a jornada it cannot feed. With no
    /// distance ceiling in the model, this is <em>the</em> limit on how far an
    /// expedition can go, and it is a judgement the squadron makes rather than a
    /// number the implementation imposes.
    /// </summary>
    SuppliesLow = 3,
}

/// <summary>
/// Supplies as survival capacity, charged by the jornada: what a party eats is a
/// meal a person needs, not a toll on the distance it walked.
/// </summary>
/// <remarks>
/// <para>
/// A ration is one person's food for one jornada. It is <strong>not</strong> a
/// duration and never a distance: an expedition that leaves after breakfast and is
/// home before the next daybreak eats nothing extra, however far it went, and one
/// that is still out when the day turns over eats one ration per member whether it
/// spent the night walking, fighting or waiting. Distance decides displacement; time
/// decides when the jornada turns; the jornada decides when food is eaten.
/// </para>
/// <para>
/// The previous model charged rations per member-tick, which made a ration a
/// distance meter — <c>0.12</c> of a ration for a short sortie, fractions
/// accumulating on the way — and no posture ever changed how far anyone dared go
/// because the arithmetic was two orders of magnitude away from biting. The unit
/// here is the city's own jornada boundary: the same crossing that charges every
/// resident their Food at daybreak (<see cref="Upkeep.FoodPerResidentPerDay"/>,
/// <c>CityWorld.ApplyResidentFoodRation</c>). One appetite, one clock; only the
/// larder differs, because a party two jornadas out eats what it carried.
/// </para>
/// </remarks>
public static class ExpeditionSupplyRules
{
    /// <summary>
    /// How many jornadas of food one person sets out carrying. PROVISIONAL.
    /// </summary>
    /// <remarks>
    /// A bound on what a person can shoulder, not a requirement to be met: a party
    /// leaves with whatever share of this the store can actually give, and a store
    /// with nothing in it sends the party out with nothing. Three jornadas is
    /// generous on purpose — one ration buys about one <see
    /// cref="ExpeditionExplorationConfig.DeepDistancePx"/> of outbound reach, so
    /// three is far country and still bounded, and what stops a party first should be
    /// the calendar and the night rather than an inventory rule.
    /// </remarks>
    public const int JornadasCarriedPerMember = 3;

    /// <summary>
    /// The slack a party keeps between arriving home and the jornada turning over.
    /// PROVISIONAL, and expressed as a fraction of a jornada.
    /// </summary>
    /// <remarks>
    /// Zero would mean walking through the gate on the exact tick the day turns,
    /// which is not caution, it is arithmetic. A fifth of a jornada is the slack a
    /// person would actually keep — and it is deliberately the same 0.2 the
    /// distance-based margin used, so the reach this model grants a party carrying
    /// nothing is the reach the measured baseline already had.
    /// </remarks>
    public const double ReturnMarginJornadas = 0.2;

    /// <summary>
    /// The margin this party keeps, given the risk its orders tolerate.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The retreat posture is the <em>policy</em>; this is the squadron applying it. It
    /// is read here and in the decision to turn after a losing fight, and nowhere else:
    /// a setting that changed nothing about how far anyone dared go would not be a
    /// decision.
    /// </para>
    /// <para>
    /// Both values are the base margin scaled rather than two new magnitudes, so the
    /// relationship is the statement: a party told to press on after a setback keeps
    /// half the cushion, and one told to come home keeps double it. What the cushion
    /// buys is the unforeseen — a fight is the usual one, and a fight is exactly what
    /// spends it.
    /// </para>
    /// </remarks>
    public static double ReturnMarginFor(ExpeditionRetreatPosture posture) => posture switch
    {
        ExpeditionRetreatPosture.RetreatAfterSetback => ReturnMarginJornadas * 2,
        _ => ReturnMarginJornadas / 2,
    };

    /// <summary>The same margin as ticks of clock.</summary>
    public static int ReturnMarginTicks(ExpeditionRetreatPosture posture) =>
        (int)Math.Round(ReturnMarginFor(posture) * GameClock.TicksPerInGameDay);

    /// <summary>
    /// What one crossing of the jornada boundary costs a party of
    /// <paramref name="memberCount"/>: the city's ration, once per mouth.
    /// </summary>
    public static int RationsPerJornada(int memberCount) =>
        memberCount <= 0 ? 0 : Upkeep.FoodPerResidentPerDay(memberCount);

    /// <summary>
    /// The most food a party of <paramref name="memberCount"/> can shoulder. What it
    /// actually leaves with is this or what the store has, whichever is less.
    /// </summary>
    public static int RationsToCarry(int memberCount) =>
        memberCount <= 0 ? 0 : memberCount * JornadasCarriedPerMember;

    /// <summary>
    /// How many more jornada boundaries <paramref name="rationsRemaining"/> can feed.
    /// </summary>
    public static int PayableJornadas(int rationsRemaining, int memberCount)
    {
        int perJornada = RationsPerJornada(memberCount);
        return perJornada <= 0 || rationsRemaining <= 0 ? 0 : rationsRemaining / perJornada;
    }

    /// <summary>
    /// The absolute tick of the <paramref name="count"/>-th jornada boundary after
    /// <paramref name="tick"/>. The first one is the next daybreak.
    /// </summary>
    public static int JornadaBoundaryAfter(int tick, int count)
    {
        if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count));
        return GameClock.NextWorkdayStart(tick)
            + ((count - 1) * GameClock.TicksPerInGameDay);
    }

    /// <summary>
    /// The tick by which the party has to be through the gate: the first jornada
    /// boundary it could not feed.
    /// </summary>
    /// <remarks>
    /// A party that has eaten at home this morning is fed for the jornada it is in,
    /// so with nothing in its packs it still owns the day it left on. That is why the
    /// deadline is the <em>next</em> boundary plus one for every jornada it can pay,
    /// and why leaving with an empty larder is a risk rather than a refusal.
    /// </remarks>
    public static int MustBeHomeByTick(int tick, int rationsRemaining, int memberCount) =>
        JornadaBoundaryAfter(tick, PayableJornadas(rationsRemaining, memberCount) + 1);

    /// <summary>
    /// Whether a party standing <paramref name="positionX"/> pixels from the city can
    /// still be home before it reaches a jornada it cannot feed.
    /// </summary>
    /// <remarks>
    /// This is the question that makes depth a decision rather than a slider, and it
    /// is asked in time because that is the unit food is charged in: every step
    /// outward has to be walked back before the day turns over one time too many.
    /// </remarks>
    public static bool CanStillReturn(
        int tick,
        double positionX,
        int rationsRemaining,
        int memberCount,
        ExpeditionRetreatPosture posture = ExpeditionRetreatPosture.ContinueAfterSetback) =>
        (long)tick + CityTravel.WalkTicksFor(positionX) + ReturnMarginTicks(posture)
            <= MustBeHomeByTick(tick, rationsRemaining, memberCount);
}
