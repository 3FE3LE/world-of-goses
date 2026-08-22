#nullable enable
using System.Collections.Generic;
using Godot;
using WorldofGoses.Domain;

namespace WorldofGoses.Prototypes;

/// <summary>
/// Owns the per-citizen journey state of the macro street view (A4).
/// The founder's hero state, the per-citizen journey dictionary, the
/// navmesh planner, and the ambient route state all live here. The
/// view exposes the founder's carrier through the presenter; the
/// presenter paces against the domain window via the same
/// <c>PacedRouteSteps</c> / <c>ReconstructRouteProgress</c> helpers A2
/// introduced, never against the render cadence. The presenter has no
/// arrival authority — the calculate arrival tick is the domain's; the
/// presenter only renders the route to that tick.
/// </summary>
/// <remarks>
/// The founder is no longer a second implementation of a journey. He and every other
/// citizen keep their position and route in a <see cref="JourneyMotion"/>, so the fifteen
/// values that used to exist twice exist once, and the properties on either side are
/// forwarding views onto it. See <see cref="JourneyMotion"/> for why the sprite carrier
/// deliberately stays outside the shared type.
/// </remarks>
internal sealed class CitizenJourneyPresenter
{
    /// <summary>Per-citizen journey state. Lifted from the view's
    /// nested type to a top-level type so tests reach it without
    /// pulling the view into the test process.</summary>
    public sealed class JourneyState
    {
        public CitizenJourneyPresenter? Presenter;
        public CitizenId CitizenId;

        /// <summary>
        /// The sprite that draws this citizen. Non-nullable: a journey
        /// without a carrier has nothing to project, and the view
        /// dereferences this on every reconcile and every frame. It was
        /// nullable only to serve a carrier-less constructor used by a
        /// dead A4 migration forwarder, which cost 16 CS8602/CS8604
        /// warnings and left a real null-dereference reachable if
        /// anything had ever called it. Both are gone; the single
        /// creation path in <c>MacroStreetLiveView</c> always mounts a
        /// carrier from <c>CitizenSpriteBank</c> first.
        /// </summary>
        public CitizenSpriteCarrier Carrier;

        /// <summary>Where this citizen is and what they walk towards. The same type the
        /// founder uses, which is the whole reason it exists.</summary>
        public readonly JourneyMotion Motion = new();

        public BuildingId? Destination;
        public bool ReturningHome;

        // ------------------------------------------------------------------
        // Forwarding views onto Motion. Every existing call site keeps
        // compiling and reading the same way while the storage is shared.
        // ------------------------------------------------------------------

        public int Street { get => Motion.Street; set => Motion.Street = value; }

        public float Lateral { get => Motion.Lateral; set => Motion.Lateral = value; }

        public float DepthAnchor
        {
            get => Motion.DepthAnchor;
            set => Motion.DepthAnchor = value;
        }

        public float? DepthTarget
        {
            get => Motion.DepthTarget;
            set => Motion.DepthTarget = value;
        }

        public float TransitionAccumulator
        {
            get => Motion.TransitionAccumulator;
            set => Motion.TransitionAccumulator = value;
        }

        public List<StreetRoutePlanner.Waypoint>? Route
        {
            get => Motion.Route;
            set => Motion.Route = value;
        }

        public int RouteIndex { get => Motion.RouteIndex; set => Motion.RouteIndex = value; }

        public bool Walking { get => Motion.Walking; set => Motion.Walking = value; }

        public bool IsAmbient { get => Motion.IsAmbient; set => Motion.IsAmbient = value; }

        public int NextAmbientDecisionTick
        {
            get => Motion.NextAmbientDecisionTick;
            set => Motion.NextAmbientDecisionTick = value;
        }

        public int? PacingStartTick
        {
            get => Motion.PacingStartTick;
            set => Motion.PacingStartTick = value;
        }

        /// <summary>
        /// How many ticks the domain gave <em>this</em> journey, i.e.
        /// <c>TransitArrivalTick - TransitStartedAtTick</c>. Null until the
        /// domain supplies both ends, in which case the pacing falls back to
        /// the legacy flat window.
        /// </summary>
        public int? PacingDurationTicks
        {
            get => Motion.PacingDurationTicks;
            set => Motion.PacingDurationTicks = value;
        }

        public int TotalSteps { get => Motion.TotalSteps; set => Motion.TotalSteps = value; }

        public int StepsApplied
        {
            get => Motion.StepsApplied;
            set => Motion.StepsApplied = value;
        }

        /// <summary>
        /// The tree this citizen was sent to work, consumed on arrival. One order each:
        /// the founder used to keep the same thing in a single slot on the presenter, and
        /// one slot is one order, which is why two people could not walk to two trees at
        /// once however well the domain coped.
        /// </summary>
        public (int ForestId, int UnitId)? PendingGather
        {
            get => Motion.PendingGather;
            set => Motion.PendingGather = value;
        }

        public JourneyState(
            CitizenJourneyPresenter presenter,
            CitizenId citizenId,
            CitizenSpriteCarrier carrier,
            int street,
            float lateral)
        {
            Presenter = presenter;
            CitizenId = citizenId;
            Carrier = carrier;
            Street = street;
            Lateral = lateral;
            // A walker's depth is their street until something moves them. This was left
            // at zero, and the projection reads the depth anchor rather than the street —
            // so a citizen who had not walked anywhere yet was drawn at the very front
            // band of the map whatever street they were standing on, which put an early
            // city's neighbours off the bottom edge of the frame. The founder set both
            // from the start; this is the same rule, in the type both now share.
            DepthAnchor = street;
        }
    }

    private readonly Dictionary<int, JourneyState> _citizenJourneys = new();

    /// <summary>
    /// The founder's own motion, in the same type every other walker uses. This replaced
    /// fifteen separate fields; the hero properties below are forwarding views onto it, so
    /// nothing that read them had to change.
    /// </summary>
    private readonly JourneyMotion _founderMotion = new();

    private CitizenSpriteCarrier? _heroCarrier;
    private float _motionAccumulator;
    private bool _heroPositionInitialized;
    private BuildingId? _pendingAssignment;
    private bool _pendingReturnHome;
    private bool _heroIsGatheringOutsideHome;
    private BuildingId? _lastKnownAssignment;
    private CitizenLocation? _lastKnownHeroLocation;

    private StreetNavigationServerPlanner? _navmeshPlanner;

    /// <summary>Per-citizen journeys dictionary. The renderer reads
    /// through this to project the visual carriers; the view's
    /// <c>UpdateCitizenHitRects</c> reads hits from it. Exposed as
    /// the underlying <c>Dictionary</c> so the presenter can also
    /// own write paths (start / stop / ambient reroll).</summary>
    public Dictionary<int, JourneyState> Journeys => _citizenJourneys;

    /// <summary>Hero carrier. The view's <c>UpdateHeroVisual</c>
    /// reads through this; the <c>CitizenSpriteBank</c> mounts the
    /// carrier through this reference.</summary>
    public CitizenSpriteCarrier? HeroCarrier
    {
        get => _heroCarrier;
        set => _heroCarrier = value;
    }

    /// <summary>Hero street. The view's <c>_Process</c> cadence loop
    /// queries this to drive the founder's tile index for terrain
    /// wear.</summary>
    public int HeroStreet
    {
        get => _founderMotion.Street;
        set => _founderMotion.Street = value;
    }

    /// <summary>Hero lateral. The view's <c>_Process</c> cadence loop
    /// queries this to drive the founder's tile index for terrain
    /// wear.</summary>
    public float HeroLateral
    {
        get => _founderMotion.Lateral;
        set => _founderMotion.Lateral = value;
    }

    /// <summary>Hero position initialization flag. The view's
    /// <c>EnsureHeroCarrier</c> hook flips this once.</summary>
    public bool HeroPositionInitialized
    {
        get => _heroPositionInitialized;
        set => _heroPositionInitialized = value;
    }

    /// <summary>Depth anchor for the hero carrier visual. The view
    /// reads through this for the carrier's <c>ZIndex</c>.</summary>
    public float DepthAnchor
    {
        get => _founderMotion.DepthAnchor;
        set => _founderMotion.DepthAnchor = value;
    }

    /// <summary>Depth target for the hero carrier visual. The view
    /// reads through this when the carrier is in transit.</summary>
    public float? DepthTarget
    {
        get => _founderMotion.DepthTarget;
        set => _founderMotion.DepthTarget = value;
    }

    /// <summary>Motion accumulator for the 12 Hz cadence. The view's
    /// <c>_Process</c> loop adds delta to this and consumes it in
    /// cadence steps. Founder-only on purpose: the other walkers are
    /// advanced by the shared tick loop rather than per journey.</summary>
    public float MotionAccumulator
    {
        get => _motionAccumulator;
        set => _motionAccumulator = value;
    }

    /// <summary>Transition accumulator for the founder's smoothed
    /// depth. The view's <c>AdvanceTransition</c> reads this.</summary>
    public float TransitionAccumulator
    {
        get => _founderMotion.TransitionAccumulator;
        set => _founderMotion.TransitionAccumulator = value;
    }

    /// <summary>Walker flag for the hero. The view's <c>UpdateHeroVisual</c>
    /// checks this to decide whether to keep the carrier mounted.</summary>
    public bool HeroWalking
    {
        get => _founderMotion.Walking;
        set => _founderMotion.Walking = value;
    }

    /// <summary>Current planned route. The view's <c>MotionTick</c>
    /// reads and consumes this when the founder reaches a waypoint.</summary>
    public List<StreetRoutePlanner.Waypoint>? Route
    {
        get => _founderMotion.Route;
        set => _founderMotion.Route = value;
    }

    /// <summary>Current route index. The view's <c>MotionTick</c>
    /// advances this.</summary>
    public int RouteIndex
    {
        get => _founderMotion.RouteIndex;
        set => _founderMotion.RouteIndex = value;
    }

    /// <summary>Pending gather target. The view's <c>OpenGatherMenu</c>
    /// reads this to fire the gather popup.</summary>
    public (int ForestId, int UnitId)? PendingGather
    {
        get => _founderMotion.PendingGather;
        set => _founderMotion.PendingGather = value;
    }

    /// <summary>Pending assignment target. The view's <c>EnsureHeroCarrier</c>
    /// hooks into this when the assignment changes.</summary>
    public BuildingId? PendingAssignment
    {
        get => _pendingAssignment;
        set => _pendingAssignment = value;
    }

    /// <summary>Pending return-home flag. The view's <c>EnsureHeroCarrier</c>
    /// hooks into this when the founder returns home.</summary>
    public bool PendingReturnHome
    {
        get => _pendingReturnHome;
        set => _pendingReturnHome = value;
    }

    /// <summary>Hero-is-currently-gathering-outside-home flag. The view
    /// reads this to keep the carrier visible during gather travel.</summary>
    public bool HeroIsGatheringOutsideHome
    {
        get => _heroIsGatheringOutsideHome;
        set => _heroIsGatheringOutsideHome = value;
    }

    /// <summary>Hero is on an ambient wander route. The view's
    /// <c>TryStartHeroAmbientRoute</c> queries this when the hero is
    /// idle.</summary>
    public bool HeroAmbientRoute
    {
        get => _founderMotion.IsAmbient;
        set => _founderMotion.IsAmbient = value;
    }

    /// <summary>Next ambient-route decision tick. The view's
    /// <c>TryStartHeroAmbientRoute</c> uses this to decide whether to
    /// reroll the ambient route.</summary>
    public int HeroNextAmbientDecisionTick
    {
        get => _founderMotion.NextAmbientDecisionTick;
        set => _founderMotion.NextAmbientDecisionTick = value;
    }

    /// <summary>Pacing start tick for the founder's planned route.
    /// A2's <c>PacedRouteSteps</c> reads this to compute the
    /// current step. Never set by the renderer — only the domain
    /// journey supplies the start tick.</summary>
    public int? RoutePacingStartTick
    {
        get => _founderMotion.PacingStartTick;
        set => _founderMotion.PacingStartTick = value;
    }

    /// <summary>
    /// The founder's pacing window in ticks — how long the domain says
    /// <em>this</em> journey lasts. It is the duration the route is stretched
    /// over, and it was a flat constant for every distance until the domain
    /// started deriving it.
    /// </summary>
    public int? RoutePacingDurationTicks
    {
        get => _founderMotion.PacingDurationTicks;
        set => _founderMotion.PacingDurationTicks = value;
    }

    /// <summary>Total steps for the founder's planned route. The
    /// <c>PacedRouteSteps</c> helper reads this.</summary>
    public int RouteTotalSteps
    {
        get => _founderMotion.TotalSteps;
        set => _founderMotion.TotalSteps = value;
    }

    /// <summary>Steps applied so far for the founder's planned route.
    /// The <c>PacedRouteSteps</c> helper reads this.</summary>
    public int RouteStepsApplied
    {
        get => _founderMotion.StepsApplied;
        set => _founderMotion.StepsApplied = value;
    }

    /// <summary>Last known assignment building id. The view's
    /// <c>EnsureHeroCarrier</c> reads this to detect changes.</summary>
    public BuildingId? LastKnownAssignment
    {
        get => _lastKnownAssignment;
        set => _lastKnownAssignment = value;
    }

    /// <summary>Last known hero location. The view's <c>EnsureHeroCarrier</c>
    /// reads this to detect transit changes.</summary>
    public CitizenLocation? LastKnownHeroLocation
    {
        get => _lastKnownHeroLocation;
        set => _lastKnownHeroLocation = value;
    }

    /// <summary>Navmesh planner. Created in the view's <c>_Ready</c>;
    /// disposed in <c>_ExitTree</c>. The presenter only owns the
    /// reference; the planner is built by the view because the planner
    /// is a Godot resource.</summary>
    public StreetNavigationServerPlanner? NavmeshPlanner
    {
        get => _navmeshPlanner;
        set => _navmeshPlanner = value;
    }

    /// <summary>Disposes the navmesh planner. The view calls this
    /// from its <c>_ExitTree</c> pass.</summary>
    public void DisposeNavmeshPlanner() => _navmeshPlanner?.Dispose();

    /// <summary>Mutation helper for the founder's per-frame transition.
    /// The view's <c>AdvanceTransition</c> takes <c>ref</c> parameters;
    /// because the source fields are properties on this presenter, the
    /// view reads them into locals, calls <c>AdvanceTransition</c>, and
    /// writes the result back through this single setter.</summary>
    public void UpdateFounderTransition(float depthAnchor, float? depthTarget, float accumulator)
    {
        _founderMotion.DepthAnchor = depthAnchor;
        _founderMotion.DepthTarget = depthTarget;
        _founderMotion.TransitionAccumulator = accumulator;
    }
}
