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
    /// Going further would have meant not being able to walk back fed. With no
    /// distance ceiling in the model, this is <em>the</em> limit on how far an
    /// expedition can go, and it is a judgement the squadron makes rather than a
    /// number the implementation imposes.
    /// </summary>
    SuppliesLow = 3,
}

/// <summary>
/// Supplies as survival capacity: how much a party eats while it is away, and
/// whether what is left still covers the walk home.
/// </summary>
/// <remarks>
/// <para>
/// Supplies are never a trip length. Food for two days does not make a two-day
/// expedition — it makes an expedition that can be away for up to two days. What
/// ends it is the objective; what supplies decide is how far the party dares get
/// from home before it has to turn back to eat.
/// </para>
/// <para>
/// The ration is the city's own: <see cref="Upkeep.FoodPerResidentPerDay"/>, one
/// unit per person per in-game day. Reusing it rather than inventing an expedition
/// ration is deliberate — a person away eats what a person at home eats, and two
/// numbers for one appetite would drift apart the first time either moved.
/// </para>
/// </remarks>
public static class ExpeditionSupplyRules
{
    /// <summary>
    /// How much of its remaining supplies a party wants left over when it reaches
    /// the gate. PROVISIONAL.
    /// </summary>
    /// <remarks>
    /// Zero would mean turning back at the exact moment the last mouthful covers
    /// the last step, which is not caution, it is arithmetic. A fifth of a ration is
    /// a margin a person would actually keep.
    /// </remarks>
    public const double ReturnMarginRations = 0.2;

    /// <summary>
    /// The margin this party keeps, given the risk its orders tolerate.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The retreat posture is the <em>policy</em>; this is the squadron applying it. Before
    /// this the posture was read in exactly one place — whether to turn after a losing
    /// fight — so configuring it changed nothing about how far anyone dared go, which made
    /// it a setting rather than a decision.
    /// </para>
    /// <para>
    /// Both values are the base margin scaled rather than two new magnitudes, so the
    /// relationship is the statement: a party told to press on after a setback keeps half
    /// the cushion, and one told to come home keeps double it.
    /// </para>
    /// </remarks>
    public static double ReturnMarginFor(ExpeditionRetreatPosture posture) => posture switch
    {
        ExpeditionRetreatPosture.RetreatAfterSetback => ReturnMarginRations * 2,
        _ => ReturnMarginRations / 2,
    };

    /// <summary>Rations eaten by <paramref name="memberCount"/> people in one tick.</summary>
    public static double RationsPerTick(int memberCount) =>
        memberCount <= 0
            ? 0
            : memberCount / (double)GameClock.TicksPerInGameDay;

    /// <summary>
    /// Rations it costs <paramref name="memberCount"/> people to walk
    /// <paramref name="distancePx"/> at walking pace.
    /// </summary>
    public static double RationsToWalk(double distancePx, int memberCount)
    {
        if (memberCount <= 0 || !double.IsFinite(distancePx) || distancePx <= 0) return 0;
        return CityTravel.WalkTicksFor(distancePx) * RationsPerTick(memberCount);
    }

    /// <summary>
    /// Whether a party standing <paramref name="positionX"/> pixels from the city,
    /// holding <paramref name="suppliesRemaining"/> rations, can still walk home fed.
    /// </summary>
    /// <remarks>
    /// This is the question that makes depth a decision rather than a slider: every
    /// step outward has to be paid for twice, once to take it and once to undo it.
    /// </remarks>
    public static bool CanStillReturn(
        double suppliesRemaining,
        double positionX,
        int memberCount,
        ExpeditionRetreatPosture posture = ExpeditionRetreatPosture.ContinueAfterSetback) =>
        suppliesRemaining
            >= RationsToWalk(positionX, memberCount) + ReturnMarginFor(posture);
}
