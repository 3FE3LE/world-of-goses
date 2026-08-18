#nullable enable
using System;

namespace WorldofGoses.Domain;

/// <summary>What ends an expedition's exploration.</summary>
public enum ExpeditionObjectiveKind
{
    /// <summary>
    /// Walk to a named place. The authored route's shape: it exists so a story
    /// beat can happen at a fixed point, and it is deliberately not the general
    /// case.
    /// </summary>
    ReachWaypoint = 0,

    /// <summary>
    /// Come back with an amount of something. The party keeps exploring until it
    /// has it — however far that turns out to be.
    /// </summary>
    Gather = 1,
}

/// <summary>
/// The condition that ends an expedition's outbound leg.
/// </summary>
/// <remarks>
/// <para>
/// This is the difference between "go for eight hours" and "go get what we need
/// and come back". An objective names an amount or a place; it never names a
/// duration, and — for a gathering objective — it does not name a distance either.
/// </para>
/// <para>
/// There is deliberately <strong>no maximum distance</strong>. A gathering party
/// walks until it has what it came for, and how far that is is a fact about the
/// road rather than a ceiling in the implementation. What stops a party that keeps
/// finding nothing is survival — supplies, then stamina, then health — which is a
/// reason a player can see and plan against, unlike a pixel budget. An earlier
/// version carried a <c>MaximumDepthPx</c> derived from the route's declared
/// length; measured, it was the only thing that ever ended a sortie, it capped a
/// four-hour walk at about a tenth of what its own food could fund, and it made
/// coming home short of the objective the normal outcome. Distance is a magnitude
/// this world is meant to grow into — village, region, another biome — and the
/// renderer already recycles a bounded ring of chunks so a long road costs no more
/// memory than a short one.
/// </para>
/// </remarks>
public readonly record struct ExpeditionObjective(
    ExpeditionObjectiveKind Kind,
    double WaypointDistancePx = 0,
    ResourceType? Resource = null,
    int Amount = 0)
{
    /// <summary>Walk out to <paramref name="distancePx"/> and turn around there.</summary>
    public static ExpeditionObjective Waypoint(double distancePx)
    {
        if (!double.IsFinite(distancePx) || distancePx <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(distancePx));
        }
        return new ExpeditionObjective(
            ExpeditionObjectiveKind.ReachWaypoint,
            WaypointDistancePx: distancePx);
    }

    /// <summary>
    /// Come back with <paramref name="amount"/> of <paramref name="resource"/>, from
    /// however far away it turns out to be.
    /// </summary>
    public static ExpeditionObjective Gather(ResourceType resource, int amount)
    {
        if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount));
        return new ExpeditionObjective(
            ExpeditionObjectiveKind.Gather,
            WaypointDistancePx: 0,
            resource,
            amount);
    }

    /// <summary>Whether the party has what it came for, or has arrived where it was going.</summary>
    /// <param name="positionX">How far out the party is now.</param>
    /// <param name="collected">How much of <see cref="Resource"/> it holds.</param>
    public bool IsMet(double positionX, int collected) => Kind switch
    {
        ExpeditionObjectiveKind.Gather => collected >= Amount,
        _ => positionX >= WaypointDistancePx,
    };

    /// <summary>
    /// True when the party turned back with less than it went for. Not a failure
    /// state: it is what a hard road costs, and it is legible precisely because the
    /// amount it did bring home is the amount it brings home.
    /// </summary>
    public bool FellShort(int collected) =>
        Kind == ExpeditionObjectiveKind.Gather && collected < Amount;
}
