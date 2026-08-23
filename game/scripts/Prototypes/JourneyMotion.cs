#nullable enable
using System.Collections.Generic;

namespace WorldofGoses.Prototypes;

/// <summary>
/// Where somebody is on the street network and what they are walking towards. One
/// definition, used by every walker.
/// </summary>
/// <remarks>
/// <para>
/// This exists because there were two. <see cref="CitizenJourneyPresenter.JourneyState"/>
/// held all of it for ordinary citizens, and the presenter held a flattened copy of the
/// same fifteen values for the founder — street, lateral, depth anchor and target, the
/// transition accumulator, route, route index, walking, ambient, the next ambient
/// decision, the pacing start and window, total and applied steps, the pending gather.
/// Not a special case of one system: a second implementation of it. Every fix had to be
/// made twice or it was made once and quietly only for one of them, which is how the
/// founder ended up with escapes nobody else had.
/// </para>
/// <para>
/// The carrier deliberately stays out. <c>JourneyState.Carrier</c> is non-nullable on
/// purpose — its own note records that making it nullable cost sixteen warnings and left
/// a reachable null dereference — while the founder's carrier is only created once the
/// view first learns about him, which is after this state has already been written to.
/// Keeping the sprite out of the shared type is what lets both walkers share the state
/// without either giving up its guarantee.
/// </para>
/// <para>
/// Mutable fields rather than a record: the motion loop writes single values many times
/// per second and every existing call site assigns through a property, so a
/// with-expression would allocate on every step and change every one of them.
/// </para>
/// </remarks>
internal sealed class JourneyMotion
{
    /// <summary>Street index — the row of the network this walker stands on.</summary>
    public int Street;

    /// <summary>Lateral position in macro pixels along that street.</summary>
    public float Lateral;

    /// <summary>Depth the sprite is drawn at, which trails <see cref="Street"/>.</summary>
    public float DepthAnchor;

    /// <summary>Depth being moved towards, or null when settled.</summary>
    public float? DepthTarget;

    /// <summary>Accumulator for the smoothed depth transition.</summary>
    public float TransitionAccumulator;

    /// <summary>The planned route, or null when standing still.</summary>
    public List<StreetRoutePlanner.Waypoint>? Route;

    /// <summary>How far along <see cref="Route"/> this walker has got.</summary>
    public int RouteIndex;

    /// <summary>Whether the walk animation should be running.</summary>
    public bool Walking;

    /// <summary>Whether this route is an idle wander rather than an errand.</summary>
    public bool IsAmbient;

    /// <summary>Tick at which a new ambient route may be rolled.</summary>
    public int NextAmbientDecisionTick;

    /// <summary>
    /// Tick the domain says this journey started, or null when the walk has no domain
    /// window to be paced against — an ambient wander, or an errand the domain does not
    /// track as travel.
    /// </summary>
    public int? PacingStartTick;

    /// <summary>
    /// How many ticks the domain gave this journey. Null falls back to the flat window.
    /// </summary>
    public int? PacingDurationTicks;

    /// <summary>Total walking steps the planned route costs.</summary>
    public int TotalSteps;

    /// <summary>Steps spent so far.</summary>
    public int StepsApplied;

    /// <summary>
    /// The tree this walker was sent to work, consumed on arrival. One order each: the
    /// founder used to keep this in a single slot on the presenter, and one slot is one
    /// order, which is why two people could not walk to two trees at once.
    /// </summary>
    public (int ForestId, int UnitId)? PendingGather;
}
