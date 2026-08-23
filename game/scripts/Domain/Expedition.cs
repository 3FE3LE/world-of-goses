#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using WorldofGoses.Domain.Combat;

namespace WorldofGoses.Domain;

public sealed class Expedition
{
    public Expedition(
        ExpeditionId id,
        string displayName,
        IReadOnlyList<CitizenId> memberIds,
        int startTick,
        int estimatedArrivalTick,
        ExpeditionProvisions provisions,
        ExpeditionReward reward,
        ResourceReservationId? reservationId,
        ExpeditionStatus status = ExpeditionStatus.Active,
        ExpeditionPhase phase = ExpeditionPhase.Outbound,
        ExpeditionEncounterOutcome? encounterOutcome = null,
        ExpeditionRetreatPosture retreatPosture = ExpeditionRetreatPosture.ContinueAfterSetback,
        WorldEventId? dispatchEventId = null,
        int? returnedAmount = null,
        CitizenId? deliveredMigrantId = null,
        ParcelId? targetParcelId = null,
        ResourceOpportunityId? resourceOpportunityId = null,
        ResourceOpportunityKind? resourceOpportunityKind = null,
        int setbackReturn = 0,
        int partialReturn = 0,
        int carryCapacity = 0,
        int? objectiveReachedAtTick = null,
        int combatRulesVersion = ExpeditionCombatSessionFactory.CurrentRulesVersion,
        int? dispatchEstimateTick = null,
        IReadOnlyList<ExpeditionTimeEvent>? timeEvents = null,
        double? turnaroundPositionX = null,
        double positionX = 0,
        bool hasTurnedAround = false,
        ExpeditionObjective? objective = null,
        int collectedAmount = 0,
        int lastRolledStretchIndex = -1,
        int memberTicksAway = 0,
        int rationsEaten = 0,
        ExpeditionTurnaroundReason turnaroundReason = ExpeditionTurnaroundReason.None)
    {
        if (id.Value <= 0) throw new ArgumentOutOfRangeException(nameof(id));
        if (string.IsNullOrWhiteSpace(displayName)) throw new ArgumentException("Display name is required.", nameof(displayName));
        if (memberIds is null || memberIds.Count == 0 || memberIds.Count > ExpeditionRequest.MaxTeamSize)
        {
            throw new ArgumentOutOfRangeException(nameof(memberIds), "An expedition needs 1-2 members.");
        }
        if (memberIds.Any(member => member.Value <= 0))
        {
            throw new ArgumentOutOfRangeException(nameof(memberIds), "Every member id must be positive.");
        }
        if (memberIds.Distinct().Count() != memberIds.Count)
        {
            throw new ArgumentException("An expedition cannot list the same citizen twice.", nameof(memberIds));
        }
        if (startTick < 0 || estimatedArrivalTick < startTick) throw new ArgumentOutOfRangeException(nameof(estimatedArrivalTick));
        if (provisions.IsNone != !reservationId.HasValue)
            throw new ArgumentException("Only provisions carried own a reservation.");
        if (objectiveReachedAtTick is int objectiveTick
            && (objectiveTick < startTick || objectiveTick > estimatedArrivalTick))
            throw new ArgumentOutOfRangeException(nameof(objectiveReachedAtTick));
        if (combatRulesVersion < ExpeditionCombatSessionFactory.LegacyRulesVersion
            || combatRulesVersion > ExpeditionCombatSessionFactory.CurrentRulesVersion)
            throw new ArgumentOutOfRangeException(nameof(combatRulesVersion));
        if (targetParcelId is ParcelId target && target.Value <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(targetParcelId));
        }
        if (resourceOpportunityId.HasValue
            && (!resourceOpportunityKind.HasValue
                || (reward.IsMaterial
                    && (setbackReturn <= 0
                        || partialReturn < setbackReturn
                        || reward.Amount < partialReturn
                        // A carry of at least one, not at least the old minimum tier.
                        // The store's headroom sets the carry, so demanding four when
                        // two fit rejected the dispatch outright — with an exception,
                        // not a refusal.
                        || carryCapacity < 1
                        || carryCapacity > reward.Amount))
                || (!reward.IsMaterial
                    && (setbackReturn != 0
                        || partialReturn != 0
                        || carryCapacity != 0))))
        {
            throw new ArgumentException("Resource expedition return values are invalid.");
        }
        if (!resourceOpportunityId.HasValue
            && (resourceOpportunityKind.HasValue
                || setbackReturn != 0
                || partialReturn != 0
                || carryCapacity != 0))
        {
            throw new ArgumentException("Legacy expeditions cannot carry resource-opportunity state.");
        }

        Id = id;
        DisplayName = displayName;
        MemberIds = memberIds.ToArray();
        StartTick = startTick;
        EstimatedArrivalTick = estimatedArrivalTick;
        DispatchEstimateTick = dispatchEstimateTick ?? estimatedArrivalTick;
        if (timeEvents is { Count: > 0 })
        {
            _timeEvents.AddRange(timeEvents);
            foreach (ExpeditionTimeEvent recorded in _timeEvents)
            {
                EstimateDeltaTicks += recorded.Ticks;
            }
        }
        TurnaroundPositionX = turnaroundPositionX;
        PositionX = positionX;
        HasTurnedAround = hasTurnedAround || turnaroundPositionX.HasValue;
        // No objective given means a route from before objectives were conditions:
        // it walked to a waypoint half its projected length out, and it still does.
        Objective = objective ?? ExpeditionObjective.Waypoint(
            Math.Max(1, (DispatchEstimateTick - startTick) / 2.0)
                * CityTravel.WalkPixelsPerTick);
        CollectedAmount = Math.Max(0, collectedAmount);
        LastRolledStretchIndex = Math.Max(-1, lastRolledStretchIndex);
        MemberTicksAway = Math.Max(0, memberTicksAway);
        TurnaroundReason = turnaroundReason;
        Provisions = provisions;
        RationsEaten = Math.Clamp(rationsEaten, 0, provisions.Rations);
        Reward = reward;
        ReservationId = reservationId;
        Status = status;
        Phase = phase;
        EncounterOutcome = encounterOutcome;
        RetreatPosture = retreatPosture;
        DispatchEventId = dispatchEventId;
        ReturnedAmount = returnedAmount;
        DeliveredMigrantId = deliveredMigrantId;
        TargetParcelId = targetParcelId;
        ResourceOpportunityId = resourceOpportunityId;
        ResourceOpportunityKind = resourceOpportunityKind;
        SetbackReturn = setbackReturn;
        PartialReturn = partialReturn;
        CarryCapacity = carryCapacity;
        ObjectiveReachedAtTick = objectiveReachedAtTick;
        CombatRulesVersion = combatRulesVersion;
    }

    private readonly List<ExpeditionTimeEvent> _timeEvents = new();

    public ExpeditionId Id { get; }
    public string DisplayName { get; }
    public IReadOnlyList<CitizenId> MemberIds { get; }

    /// <summary>The first member, kept for presentation that only needs one name (e.g. a compact list row).</summary>
    public CitizenId LeadCitizenId => MemberIds[0];
    public int StartTick { get; }

    /// <summary>
    /// When the party is currently <em>expected</em> back — an estimate, never a
    /// promise and never a deadline. It is refreshed from the distance still to
    /// walk and moved by everything the road charges, so it is the answer to
    /// "about when?" and to nothing else.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Nothing binds the expedition to it. A journey that has turned around ends
    /// when it runs out of distance (<see cref="IsComplete"/> asks
    /// <see cref="HasWalkedHome"/>), so this number can move every tick
    /// without the arrival moving at all, and the party will not wait for it. The
    /// name is the contract: presentation that shows it must show it as an
    /// estimate.
    /// </para>
    /// <para>
    /// It used to be fixed at dispatch, which made an expedition a timer with a
    /// known end rather than a journey. A fight that dragged could not cost
    /// anything, and an empty road could not save anything — the only thing an
    /// encounter could change was its own outcome.
    /// </para>
    /// </remarks>
    public int EstimatedArrivalTick { get; private set; }

    /// <summary>
    /// What the journey was projected to take <em>at dispatch</em>, from its
    /// distance and the party's pace alone. Never moves, so the difference
    /// against <see cref="EstimatedArrivalTick"/> is what the road has cost so
    /// far. A route whose objective is still a waypoint also still completes on
    /// it — the last piece of the older model, and the point of
    /// <see href="https://github.com/3FE3LE/world-of-goses/issues/62">#62</see>.
    /// </summary>
    public int DispatchEstimateTick { get; }

    /// <summary>
    /// Ticks the road charged (positive) or saved (negative): the sum of every
    /// recorded <see cref="ExpeditionTimeEvent"/>, and therefore exactly the
    /// time the party spent not walking.
    /// </summary>
    /// <remarks>
    /// It used to be computed as <c>EstimatedArrivalTick - DispatchEstimateTick</c>,
    /// which held
    /// only while the return was a fraction of a duration fixed at dispatch.
    /// Once the walk home is a distance being spent
    /// (<see cref="DistanceRemainingPx"/>), <see cref="EstimatedArrivalTick"/> is a projection
    /// that moves whenever the remaining distance or the pace does, and reading
    /// the road's charge off it reported a retreat as a road that saved time.
    /// Ticks walked is the number the outbound leg boundaries are measured in, so
    /// it cannot be derived from a number that means two things.
    /// </remarks>
    public int EstimateDeltaTicks { get; private set; }

    /// <summary>
    /// Where the party is, in pixels from the city. It is <em>the</em> geometry of
    /// the journey: it rises as the party walks out, falls as it walks home, and
    /// is moved by nothing but real displacement (<see cref="AdvanceWalk"/>).
    /// </summary>
    /// <remarks>
    /// <para>
    /// One number for the whole trip, deliberately. Position used to be
    /// reconstructed per leg from fractions of a duration, which meant the drawn
    /// walk and the domain's idea of where the party was could only agree by
    /// arithmetic coincidence — and stopped agreeing the moment a leg was not the
    /// share of the trip its duration said it was.
    /// </para>
    /// <para>
    /// Deliberately a distance and never a tick count. Ticks walked on the way out
    /// impose nothing on the way back: the two legs cover the same kilometre and
    /// may take completely different amounts of time, because what a leg costs is
    /// decided by the pace it is walked at and by what happens on it. Storing
    /// displacement and spending it makes that independence structural rather than
    /// a promise — the moment a party walks at a different pace, its arrival moves
    /// and nothing else has to be told.
    /// </para>
    /// </remarks>
    public double PositionX { get; private set; }

    /// <summary>
    /// True once the party is walking home, whichever reason turned it around.
    /// It is what gives <see cref="AdvanceWalk"/> its sign.
    /// </summary>
    public bool HasTurnedAround { get; private set; }

    /// <summary>
    /// How far out the party was when it turned around, or <c>null</c> while it is
    /// still heading out. Kept as the record of the depth reached; the distance
    /// still owed is <see cref="PositionX"/> itself.
    /// </summary>
    public double? TurnaroundPositionX { get; private set; }

    /// <summary>
    /// True once the walk home has run out of distance. It is the only thing that
    /// ends a journey that has turned around — no estimate, no duration.
    /// </summary>
    public bool HasWalkedHome => HasTurnedAround && PositionX <= 0;

    /// <summary>
    /// The condition that ends the outbound leg. A gathering objective turns the
    /// party around when it has what it came for; the authored route still turns
    /// around at its waypoint.
    /// </summary>
    public ExpeditionObjective Objective { get; }

    /// <summary>How much of the objective's resource the party is carrying.</summary>
    public int CollectedAmount { get; private set; }

    /// <summary>
    /// Member-ticks spent away: one member for one tick is one. What the road cost
    /// the city in person-days, and no longer what the party ate — food is charged by
    /// the jornada, not by the tick. The stored unit is an integer so a live session
    /// and a batched offline catch-up cannot disagree in the sixteenth decimal.
    /// </summary>
    public int MemberTicksAway { get; private set; }

    /// <summary>
    /// Rations eaten so far: one per member for every jornada boundary the party has
    /// crossed while away. A whole number, because a meal is.
    /// </summary>
    public int RationsEaten { get; private set; }

    /// <summary>What the party still has to eat, in rations.</summary>
    public int RationsRemaining => Math.Max(0, RationsCarried - RationsEaten);

    /// <summary>Why the party turned for home, or <c>None</c> while still heading out.</summary>
    public ExpeditionTurnaroundReason TurnaroundReason { get; private set; }

    /// <summary>
    /// Charges <paramref name="tickCount"/> ticks of being away to every member.
    /// </summary>
    internal void ConsumeSupplies(int tickCount)
    {
        if (tickCount <= 0) return;
        MemberTicksAway = checked(MemberTicksAway + (tickCount * MemberIds.Count));
    }

    /// <summary>What a crossed jornada owes the party: one ration per member.</summary>
    public int RationsOwedPerJornada =>
        ExpeditionSupplyRules.RationsPerJornada(MemberIds.Count);

    /// <summary>
    /// Books a meal already taken out of the packs. The ledger drains first, so this
    /// records what happened rather than deciding it.
    /// </summary>
    internal void RecordJornadaMeal(int rations)
    {
        if (rations <= 0) return;
        RationsEaten = Math.Min(RationsCarried, RationsEaten + rations);
    }

    /// <summary>
    /// Whether the party can still be home before it reaches a jornada it cannot
    /// feed.
    /// </summary>
    /// <remarks>
    /// Asked in time, because that is the unit food is charged in. An authored
    /// waypoint route does not answer this question at all: it carries no provisions
    /// by contract (DEC-0022) and its beat happens at a fixed place, so turning it
    /// back for food would break the story it exists to tell.
    /// </remarks>
    public bool CanStillReturnFed(int tick) =>
        Objective.Kind == ExpeditionObjectiveKind.ReachWaypoint
        || ExpeditionSupplyRules.CanStillReturn(
            tick,
            PositionX,
            RationsRemaining,
            MemberIds.Count,
            RetreatPosture);

    /// <summary>
    /// The last stretch of road already diced, so a stretch is never rolled twice
    /// and never skipped. <c>-1</c> means the party has not left the city gate.
    /// </summary>
    /// <remarks>
    /// Persisted, and the reason a batched offline jump produces the same road a
    /// live session does: the catch-up rolls every stretch it crossed rather than
    /// only the one it landed in.
    /// </remarks>
    public int LastRolledStretchIndex { get; private set; } = -1;

    /// <summary>Picks up what a stretch of road held.</summary>
    internal void RecordFind(int amount)
    {
        if (amount <= 0) return;
        CollectedAmount += amount;
    }

    /// <summary>Marks a stretch as diced. Monotonic: a stretch cannot be re-rolled.</summary>
    internal bool TryClaimStretch(int stretchIndex)
    {
        if (stretchIndex <= LastRolledStretchIndex) return false;
        LastRolledStretchIndex = stretchIndex;
        return true;
    }

    /// <summary>
    /// Whether the party has what it came for, or has gone as far as this route
    /// allows.
    /// </summary>
    public bool IsObjectiveMet => Objective.IsMet(PositionX, CollectedAmount);

    /// <summary>Everything that moved the return, in the order it happened.</summary>
    public IReadOnlyList<ExpeditionTimeEvent> TimeEvents => _timeEvents;

    /// <summary>
    /// Records something the road cost or saved in time.
    /// </summary>
    /// <remarks>
    /// It no longer pushes <see cref="EstimatedArrivalTick"/>, and it no longer has
    /// to: the estimate is re-derived from the distance still to walk, so a fight
    /// slides it forward on its own simply because the clock moved while the party
    /// did not. An event that also moved the estimate by hand was charging the same
    /// delay twice as soon as the estimate stopped being a fixed schedule.
    /// </remarks>
    public void RecordTimeEvent(ExpeditionTimeEventKind kind, int ticks, int atTick)
    {
        if (ticks == 0) return;
        _timeEvents.Add(new ExpeditionTimeEvent(kind, ticks, atTick));
        EstimateDeltaTicks += ticks;
    }
    public ExpeditionProvisions Provisions { get; }
    public ResourceType? ProvisionResource => Provisions.Resource;

    /// <summary>Rations the party set out with, one jornada of food each.</summary>
    public int RationsCarried => Provisions.Rations;
    public ExpeditionReward Reward { get; }
    public ResourceType? RewardResource => Reward.Resource;
    public int RewardAmount => Reward.Amount;
    public ExpeditionRewardKind RewardKind => Reward.Kind;
    public ResourceReservationId? ReservationId { get; }
    public ExpeditionStatus Status { get; private set; }
    public int? ReturnedAmount { get; private set; }
    public WorldEventId? DispatchEventId { get; private set; }
    public CitizenId? DeliveredMigrantId { get; private set; }
    public ExpeditionPhase Phase { get; private set; }
    public ExpeditionEncounterOutcome? EncounterOutcome { get; private set; }
    public ExpeditionRetreatPosture RetreatPosture { get; }
    public ParcelId? TargetParcelId { get; }
    public ResourceOpportunityId? ResourceOpportunityId { get; }
    public ResourceOpportunityKind? ResourceOpportunityKind { get; }
    public int SetbackReturn { get; }
    public int PartialReturn { get; }
    public int CarryCapacity { get; }
    public int? ObjectiveReachedAtTick { get; private set; }
    public int CombatRulesVersion { get; }

    /// <summary>
    /// What comes home. For a gathering objective it is what the party actually
    /// picked up, capped by what it can carry — not a planned amount scaled by how a
    /// fight went.
    /// </summary>
    /// <remarks>
    /// The scaling did not disappear, it became a consequence: a party that turns
    /// back early carries less because it collected less, and one that never found
    /// what it was sent for comes home with what it found. A reward the road cannot
    /// change is the resource button this pillar exists not to be.
    /// </remarks>
    public int ReturnFor(ExpeditionEncounterOutcome outcome)
    {
        if (!Reward.IsMaterial) return 0;
        if (Objective.Kind == ExpeditionObjectiveKind.Gather)
        {
            return CarryCapacity > 0
                ? Math.Min(CollectedAmount, CarryCapacity)
                : CollectedAmount;
        }
        int planned = ResourceOpportunityId.HasValue
            ? outcome switch
            {
                ExpeditionEncounterOutcome.FullSuccess => RewardAmount,
                ExpeditionEncounterOutcome.PartialSuccess => PartialReturn,
                _ => SetbackReturn,
            }
            : outcome switch
            {
                ExpeditionEncounterOutcome.FullSuccess => RewardAmount,
                ExpeditionEncounterOutcome.PartialSuccess => Math.Max(1, RewardAmount / 2),
                _ => 0,
            };
        return ResourceOpportunityId.HasValue
            ? Math.Min(planned, CarryCapacity)
            : planned;
    }
    public bool RetreatTriggered =>
        RetreatPosture == ExpeditionRetreatPosture.RetreatAfterSetback
        && EncounterOutcome == ExpeditionEncounterOutcome.Setback;

    public bool HasMember(CitizenId citizenId)
    {
        for (int i = 0; i < MemberIds.Count; i++)
        {
            if (MemberIds[i] == citizenId) return true;
        }
        return false;
    }

    /// <summary>
    /// An expedition is complete when it has walked back to the city, and at no
    /// other moment: the geometry ends the journey and the clock only says when.
    /// </summary>
    /// <remarks>
    /// <paramref name="currentTick"/> is unused and kept deliberately. Every caller
    /// asks this question while holding the world tick, and a signature that stops
    /// taking it invites the next reader to conclude the clock still has a say
    /// somewhere else.
    /// </remarks>
    public bool IsComplete(int currentTick)
    {
        _ = currentTick;
        return Status == ExpeditionStatus.Active && HasWalkedHome;
    }

    internal void SetDispatchEventId(WorldEventId id) => DispatchEventId = id;

    /// <summary>
    /// Stops the party to fight. The incremental combat session may then span
    /// several world ticks before storing its outcome.
    /// </summary>
    /// <remarks>
    /// Once one-way and once-only, because a route held exactly one authored
    /// encounter. A diced road can hold several, so this is enterable from either
    /// exploring phase and clears the previous outcome as it goes:
    /// <see cref="EncounterOutcome"/> is how the meeting the party is in went, not a
    /// verdict on the whole trip. What the earlier fights cost is already recorded
    /// where cost belongs, in <see cref="TimeEvents"/>.
    /// </remarks>
    internal bool BeginEncounter(int atTick)
    {
        if (Phase is not (ExpeditionPhase.Outbound or ExpeditionPhase.Objective)) return false;
        Phase = ExpeditionPhase.Encounter;
        EncounterStartedAtTick = atTick;
        EncounterOutcome = null;
        return true;
    }

    /// <summary>The tick the party stopped travelling to fight.</summary>
    public int? EncounterStartedAtTick { get; private set; }

    /// <summary>
    /// Restores an in-flight encounter's start after a load, so a fight that
    /// spans a save still charges the road for its whole length instead of only
    /// the part that happened after reopening the game.
    /// </summary>
    internal void RestoreEncounterStart(int? atTick) => EncounterStartedAtTick = atTick;

    /// <summary>
    /// Closes the encounter and charges the road for it: whatever the fight
    /// took is time the party did not spend walking, so the return moves by
    /// exactly that much. A fight that dragged costs more than a short one,
    /// with nothing rolled and nothing assumed.
    /// </summary>
    internal bool CompleteEncounter(ExpeditionEncounterOutcome outcome, int atTick)
    {
        if (Phase != ExpeditionPhase.Encounter || EncounterOutcome.HasValue) return false;
        EncounterOutcome = outcome;
        if (EncounterStartedAtTick is int startedAt)
        {
            RecordTimeEvent(ExpeditionTimeEventKind.Encounter, atTick - startedAt, atTick);
        }
        return true;
    }

    internal bool TryAdvancePhase(ExpeditionPhase next)
    {
        bool legal = (Phase, next) switch
        {
            (ExpeditionPhase.Encounter, ExpeditionPhase.Objective) => true,
            (ExpeditionPhase.Encounter, ExpeditionPhase.Retreating) => true,
            (ExpeditionPhase.Objective, ExpeditionPhase.Returning) => true,
            // A diced road can hold more than one meeting, so exploring after a
            // fight is a place the next fight can interrupt again.
            (ExpeditionPhase.Objective, ExpeditionPhase.Encounter) => true,
            // And a gathering route can have what it came for before it ever met
            // anything, which is the whole point of an objective that is not a place.
            (ExpeditionPhase.Outbound, ExpeditionPhase.Returning) => true,
            (ExpeditionPhase.Outbound, ExpeditionPhase.Retreating) => true,
            _ => false,
        };
        if (!legal) return false;
        Phase = next;
        return true;
    }

    /// <summary>
    /// Turns the party around at the distance it actually reached and begins the
    /// walk home. <see cref="ExpeditionPhase.Retreating"/> and
    /// <see cref="ExpeditionPhase.Returning"/> are both homeward walks; which
    /// one it is says <em>why</em> the party turned, not how far it has to go.
    /// </summary>
    internal bool BeginRetreat()
    {
        if (!TryAdvancePhase(ExpeditionPhase.Retreating)) return false;
        TurnAround(ExpeditionTurnaroundReason.ObjectiveMet);
        return true;
    }

    /// <summary>
    /// Reached the objective and turned around there. The party stops <em>at</em> it
    /// rather than wherever the last step happened to land, so the distance it owes
    /// home is the objective's, not a step's worth of overshoot — a short route
    /// otherwise paid its way home for ground it never meant to cover.
    /// </summary>
    internal bool ReachObjectiveAndBeginReturn(
        int currentTick,
        double objectiveDistancePx,
        ExpeditionTurnaroundReason reason = ExpeditionTurnaroundReason.ObjectiveMet)
    {
        if (Phase is not (ExpeditionPhase.Objective or ExpeditionPhase.Outbound)) return false;
        if (currentTick < StartTick) return false;
        ObjectiveReachedAtTick = currentTick;
        Phase = ExpeditionPhase.Returning;
        if (reason == ExpeditionTurnaroundReason.ObjectiveMet
            && double.IsFinite(objectiveDistancePx)
            && objectiveDistancePx > 0)
        {
            // Only a party that walked all the way to a *waypoint* stops at it. One
            // that turned back early is standing wherever it turned, and pretending
            // otherwise would move it outward for free.
            //
            // Strictly greater than zero, and that is load-bearing: a gathering route
            // has no waypoint and passes zero, and clamping to that put the party at
            // the city gate the instant it filled its bag — a free ride home, and the
            // walk back this whole model exists to make real.
            PositionX = Math.Min(PositionX, objectiveDistancePx);
        }
        TurnAround(reason);
        return true;
    }

    /// <summary>
    /// Points the walk back at the city. Nothing is calculated: the party is
    /// already standing at <see cref="PositionX"/>, and that is both the depth it
    /// reached and the distance it now owes.
    /// </summary>
    /// <remarks>
    /// What the way home will cost is not decided here and is not decided
    /// anywhere. <see cref="AdvanceWalk"/> spends the distance and the party
    /// arrives on whatever tick the last pixel falls on. The arrival used to be
    /// fixed at dispatch, which only held while every expedition turned around at
    /// the same waypoint: a retreat kept the full-length arrival, stood still until
    /// the second half of its original duration began, and then covered the real
    /// distance at a third of its own pace. Fixing it at the turn instead was the
    /// same mistake one step later — it made the way home owe exactly what the way
    /// out had cost in time. World time is still the only authority that ends the
    /// journey (<c>DEC-0023</c>).
    /// </remarks>
    private void TurnAround(ExpeditionTurnaroundReason reason)
    {
        if (HasTurnedAround) return;
        HasTurnedAround = true;
        TurnaroundPositionX = PositionX;
        TurnaroundReason = reason;
    }

    /// <summary>
    /// Walks <paramref name="displacementPx"/>: outwards until the party has turned
    /// around, homewards afterwards. This is the only thing that moves an
    /// expedition.
    /// </summary>
    /// <returns>True on the tick the party reaches the city.</returns>
    internal bool AdvanceWalk(double displacementPx)
    {
        if (!double.IsFinite(displacementPx) || displacementPx <= 0) return false;
        if (HasWalkedHome) return false;
        PositionX = HasTurnedAround
            ? Math.Max(0, PositionX - displacementPx)
            : PositionX + displacementPx;
        return HasWalkedHome;
    }

    /// <summary>
    /// Refreshes the shown estimate: <paramref name="remainingJourneyPx"/> is what
    /// is left to walk, and this is how long that would take at walking pace if
    /// nothing else happened. Something else usually happens.
    /// </summary>
    /// <remarks>
    /// Injected rather than computed here, and recomputed from scratch every tick,
    /// so it can never harden into the duration this model exists to remove. The
    /// expedition does not consult it: a journey that has turned around ends on
    /// <see cref="HasWalkedHome"/>. It exists because a player asking "about when?"
    /// deserves an answer, and the answer has to be labelled as an estimate
    /// wherever it is shown.
    /// </remarks>
    internal void ProjectArrival(int currentTick, double remainingJourneyPx) =>
        EstimatedArrivalTick = currentTick + CityTravel.WalkTicksFor(remainingJourneyPx);

    internal void MarkReturnedSupplies(int amount)
    {
        ReturnedAmount = amount;
        Status = ExpeditionStatus.Returned;
        Phase = ExpeditionPhase.Resolved;
    }

    internal void MarkReturnedMigrant(CitizenId migrantId, int carried)
    {
        DeliveredMigrantId = migrantId;
        ReturnedAmount = carried;
        Status = ExpeditionStatus.Returned;
        Phase = ExpeditionPhase.Resolved;
    }

    internal void MarkReturnedProspect()
    {
        ReturnedAmount = 0;
        Status = ExpeditionStatus.Returned;
        Phase = ExpeditionPhase.Resolved;
    }

    internal void MarkReturnedDiscovery()
    {
        ReturnedAmount = 0;
        Status = ExpeditionStatus.Returned;
        Phase = ExpeditionPhase.Resolved;
    }

    internal void MarkFailed()
    {
        ReturnedAmount = 0;
        Status = ExpeditionStatus.Failed;
        Phase = ExpeditionPhase.Resolved;
    }

    internal void MarkRetreated()
    {
        ReturnedAmount = 0;
        Status = ExpeditionStatus.Retreated;
        Phase = ExpeditionPhase.Resolved;
    }

    internal void MarkCancelled()
    {
        ReturnedAmount = 0;
        Status = ExpeditionStatus.Cancelled;
        Phase = ExpeditionPhase.Resolved;
    }
}

public sealed class ExpeditionChangedEventArgs : EventArgs
{
    public ExpeditionChangedEventArgs(ExpeditionId expeditionId, ExpeditionStatus status)
    {
        ExpeditionId = expeditionId;
        Status = status;
    }

    public ExpeditionId ExpeditionId { get; }
    public ExpeditionStatus Status { get; }
}
