#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using WorldofGoses.Domain.Combat;

namespace WorldofGoses.Domain;

/// <summary>
/// Deterministic, in-memory world state. A new world starts empty and becomes
/// active only when onboarding establishes its principal hero. Citizens and
/// buildings are then composed explicitly through domain operations or a
/// validated persisted snapshot.
///
/// The world exposes events instead of being polled by the presentation layer.
/// The presentation layer never reaches into a building or citizen to mutate
/// state directly.
/// </summary>
public sealed class CityWorld
{
    private static readonly string[] MigrantNames =
    {
        "Inara", "Tovan", "Mirel", "Sada", "Orin", "Veya", "Cael", "Neris",
    };

    // Architecture Hardening A6: these fields are `internal` (not
    // `private`) so the persistence assembly can drive `Restore` from
    // outside Domain. Domain does not depend on Persistence; Persistence
    // reaches these fields through `InternalsVisibleTo`. The fields stay
    // `readonly` for every collection that is conceptually append-only
    // for ordinary gameplay; the persistence restore seam is the only
    // operation that clears or replaces them.
    internal readonly Dictionary<CitizenId, Citizen> _citizens = new();
    internal readonly Dictionary<BuildingId, Building> _buildings = new();
    internal readonly Dictionary<BuildingId, ConstructionProject> _projects = new();
    internal readonly Dictionary<BuildingId, CultivationSite> _cultivationSites = new();
    internal readonly Dictionary<ParcelId, CityParcel> _parcels = new();
    internal readonly Dictionary<int, NaturalResourcePatch> _naturalResourcePatches = new();
    internal readonly Dictionary<BuildingId, ParcelPlacement> _parcelPlacements = new();
    internal readonly Dictionary<int, CorridorReservation> _corridorReservations = new();
    internal readonly WorldEventLog _log = new();
    internal readonly CityInventory _inventory = new();
    internal readonly CityResourceLedger _resources;
    private readonly CitizenAssignmentService _assignments;
    private readonly BuildingProductionSimulation _production;
    private readonly ConstructionSimulation _construction;
    internal readonly Dictionary<ExpeditionId, Expedition> _expeditions = new();
    internal readonly Dictionary<ExpeditionId, CombatSession> _combatSessions = new();
    internal readonly Dictionary<CitizenId, GatheringTask> _gatheringTasks = new();

    /// <summary>How many finished expeditions the balance surfaces can look back at.</summary>
    private const int RetainedExpeditionResults = 8;

    private readonly List<ExpeditionResult> _expeditionResults = new();
    private readonly CombatExpeditionService _consequences = new();
    internal readonly Dictionary<ResourceOpportunityId, ResourceOpportunity>
        _resourceOpportunities = new();
    internal readonly HashSet<ToolKind> _tools = new();
    internal FirstNightState? _firstNight;
    internal int _tick;
    internal int _nextProjectId = 1;
    internal int _nextExpeditionId = 1;
    internal int _nextCorridorReservationId = 1;
    internal readonly EarlyGameMetrics _metrics = new();

    private static readonly CitizenId PrincipalHeroId = new(1);

    /// <summary>A new world is intentionally empty until onboarding creates its hero.</summary>
    public CityWorld()
    {
        _resources = new CityResourceLedger(_buildings, _inventory);
        _resources.ObserveFlows(_metrics);
        _assignments = new CitizenAssignmentService(
            _citizens,
            _buildings,
            _projects,
            RaiseBuildingChanged,
            RaiseProjectChanged,
            IsLaborTime,
            TravelTicksFor);
        _production = new BuildingProductionSimulation(
            _citizens,
            _log,
            () => _tick,
            TryConsumeOperatingInputs,
            FindCauseEvent,
            RaiseBuildingChanged);
        _construction = new ConstructionSimulation(
            _citizens,
            _log,
            () => _tick,
            TryConsumeResources,
            () => FindCauseEvent(),
            RaiseProjectChanged);
    }

    public int CurrentTick => _tick;
    public IReadOnlyDictionary<CitizenId, Citizen> Citizens => _citizens;
    public CitizenProspect? PendingProspect { get; private set; }
    internal void SetPendingProspectForRestore(CitizenProspect? prospect) => PendingProspect = prospect;

    /// <summary>
    /// When this city met its first neighbour on the road, or null while it still has not.
    /// A milestone and not a counter: the directed meeting happens once (DEC-0036), and
    /// whether the player took them in afterwards is their own answer.
    /// </summary>
    public int? FirstCitizenMetAtTick { get; private set; }

    internal void SetFirstCitizenMetAtTickForRestore(int? tick) => FirstCitizenMetAtTick = tick;
    public IReadOnlyDictionary<BuildingId, Building> Buildings => _buildings;
    public IReadOnlyDictionary<BuildingId, ConstructionProject> Projects => _projects;
    public IReadOnlyDictionary<BuildingId, CultivationSite> CultivationSites =>
        _cultivationSites;
    public IReadOnlyDictionary<ParcelId, CityParcel> Parcels => _parcels;
    public IReadOnlyDictionary<int, NaturalResourcePatch> NaturalResourcePatches =>
        _naturalResourcePatches;
    public IReadOnlyDictionary<BuildingId, ParcelPlacement> ParcelPlacements =>
        _parcelPlacements;
    public IReadOnlyDictionary<int, CorridorReservation> CorridorReservations =>
        _corridorReservations;
    public IReadOnlyDictionary<ExpeditionId, Expedition> Expeditions => _expeditions;

    /// <summary>
    /// The last few finished expeditions, oldest first. Diagnostic: read by the
    /// balance surfaces, never by a gameplay rule.
    /// </summary>
    public IReadOnlyList<ExpeditionResult> RecentExpeditionResults => _expeditionResults;
    public IReadOnlyDictionary<ResourceOpportunityId, ResourceOpportunity> ResourceOpportunities =>
        _resourceOpportunities;
    public IReadOnlySet<ToolKind> Tools => _tools;

    /// <summary>
    /// The authored first night, or <c>null</c> before a founder exists. Cities
    /// restored from a pre-v31 save carry a concluded night.
    /// </summary>
    public FirstNightState? FirstNight => _firstNight;

    /// <summary>
    /// Whether the authored first night is still running. Every gate that has to
    /// hold the calendar or keep the spirit present reads this one predicate.
    /// </summary>
    public bool IsFirstNightActive => _firstNight?.IsActive == true;

    /// <summary>
    /// Every decision this city's story has taken. City-level on purpose: an
    /// answer that shapes what the settlement becomes is not the property of
    /// whoever happened to be asked (#97).
    /// </summary>
    public DecisionLedger Decisions { get; } = new();
    // Territory expansion is intentionally suspended while the finite visual
    // boundary is redesigned. Persisted frontier parcels remain valid save
    // data, but no expedition may target or expose them in this increment.
    public CityParcel? NextTerritoryTarget => null;

    /// <summary>Read-only view of the chronological event log.</summary>
    public WorldEventLog Log => _log;
    public CityResourceLedger Resources => _resources;

    /// <summary>
    /// EG-0 measurement of this city's opening. Read-only observation; no rule
    /// reads it. See <see cref="EarlyGameMetrics"/>.
    /// </summary>
    public EarlyGameMetrics Metrics => _metrics;

    public event EventHandler<CityWorldChangedEventArgs>? BuildingChanged;
    public event EventHandler<CityWorldChangedEventArgs>? ProjectChanged;
    public event EventHandler<CityWorldChangedEventArgs>? CultivationSiteChanged;
    public event EventHandler<ExpeditionChangedEventArgs>? ExpeditionChanged;

    /// <summary>
    /// The citizen recognised as the principal hero, or <c>null</c> before
    /// onboarding. Hero status remains a role attached to a regular citizen.
    /// </summary>
    public Citizen? Hero
    {
        get
        {
            // Hero remains the compatibility name for the founding hero.
            // Other citizens may also carry RoleId.Hero after explicit
            // incorporation, but they must never replace the founder in
            // onboarding, gathering, construction, or profile flows.
            if (_citizens.TryGetValue(PrincipalHeroId, out Citizen? founder)
                && founder.IsHero)
            {
                return founder;
            }
            foreach (var citizen in _citizens.Values)
            {
                if (citizen.IsHero) return citizen;
            }
            return null;
        }
    }

    public bool NeedsOnboarding => Hero is null;

    public bool IsCitizenOnActiveExpedition(CitizenId citizenId)
    {
        if (!_citizens.TryGetValue(citizenId, out Citizen? citizen)
            || citizen.Commitment.Kind != CitizenCommitmentKind.Expedition)
        {
            return false;
        }
        foreach (Expedition expedition in _expeditions.Values)
        {
            if (expedition.Status == ExpeditionStatus.Active
                && expedition.HasMember(citizenId)
                && citizen.Commitment.EntityId == expedition.Id.Value)
            {
                return true;
            }
        }
        return false;
    }

    public ExpeditionStartResult StartResourceExpedition(
        ResourceOpportunityId opportunityId,
        IReadOnlyList<CitizenId> memberIds,
        ExpeditionRetreatPosture retreatPosture)
    {
        if (!_resourceOpportunities.TryGetValue(
                opportunityId,
                out ResourceOpportunity? opportunity))
        {
            return ExpeditionStartResult.Fail(ExpeditionStartOutcome.OpportunityNotFound);
        }

        return StartExpedition(ExpeditionRequest.ResourceSortie(
            opportunity,
            memberIds,
            retreatPosture));
    }

    /// <summary>
    /// Sends a party out with an objective the player wrote: come back with
    /// <paramref name="amount"/> of <paramref name="resource"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// One action, and the objective is a field of it. The player names <em>what</em>
    /// the party is going for; the world answers <em>where</em> that is. Choosing a
    /// destination was never the decision it looked like: every field of the request
    /// but the kind was validated against <see cref="ResourceExpeditionRules"/>, so
    /// the amount belonged to the table and the depth belonged to the source. The
    /// amount is the player's sentence now, and finding the road is a consequence
    /// rather than a choice.
    /// </para>
    /// <para>
    /// Nearest workable first, because a party sent for wood walks to the wood the
    /// city knows about, and the near country is where the city already stands. The
    /// source keeps its identity, its distance, its reservation and its exhaustion
    /// (DEC-0029): what stopped being a list the player reads is the list, not the
    /// model. Its distance is still what the objective is found beyond, which is the
    /// one thing that makes depth observable (DEC-0035, #81) -- an errand whose source
    /// sits at the gate would fill its bag at the gate.
    /// </para>
    /// </remarks>
    public ExpeditionStartResult StartExploration(
        IReadOnlyList<CitizenId> memberIds,
        ResourceType resource,
        int amount,
        ExpeditionRetreatPosture retreatPosture = ExpeditionRetreatPosture.ContinueAfterSetback)
    {
        if (amount <= 0)
        {
            return ExpeditionStartResult.Fail(ExpeditionStartOutcome.InvalidRequest);
        }
        ResourceOpportunity? source = NearestWorkableSource(resource);
        if (source is null)
        {
            return ExpeditionStartResult.Fail(ExpeditionStartOutcome.NoKnownSource);
        }
        return StartExpedition(
            ExpeditionRequest.ResourceSortie(source, memberIds, amount, retreatPosture));
    }

    /// <summary>
    /// The closest source of <paramref name="resource"/> the city can still work, or
    /// null when it knows of none. The criterion itself is
    /// <see cref="ResourceExpeditionRules.NearestWorkable"/> so that it can be proved
    /// against hand-built sources instead of only against a road that has to be walked.
    /// </summary>
    private ResourceOpportunity? NearestWorkableSource(ResourceType resource) =>
        ResourceExpeditionRules.NearestWorkable(_resourceOpportunities.Values, resource);

    public ExpeditionStartResult StartExpedition(ExpeditionRequest request)
    {
        if (Hero is null) return ExpeditionStartResult.Fail(ExpeditionStartOutcome.NoHero);
        if (request.RewardKind == ExpeditionRewardKind.Migrant
            && (!_buildings.Values.Any(building => building.Kind == BuildingKind.TownHall)
                || PendingProspect is not null))
        {
            return ExpeditionStartResult.Fail(ExpeditionStartOutcome.TownHallUnavailable);
        }

        IReadOnlyList<CitizenId> memberIds = request.MemberIds;
        if (memberIds is null || memberIds.Count == 0 || memberIds.Count > ExpeditionRequest.MaxTeamSize)
        {
            return ExpeditionStartResult.Fail(ExpeditionStartOutcome.InvalidRequest);
        }
        if (memberIds.Distinct().Count() != memberIds.Count)
        {
            return ExpeditionStartResult.Fail(ExpeditionStartOutcome.DuplicateMember);
        }

        var members = new List<Citizen>(memberIds.Count);
        foreach (CitizenId memberId in memberIds)
        {
            if (!_citizens.TryGetValue(memberId, out Citizen? member))
            {
                return ExpeditionStartResult.Fail(ExpeditionStartOutcome.MemberNotFound);
            }
            // No hero check. Membership is availability, not identity (DEC-0037):
            // requiring RoleId.Hero to walk made the founder privileged by birth and
            // everyone else a grant, which is the coupling that issue #90 unwinds.
            if (!member.CanJoinExpedition)
            {
                return ExpeditionStartResult.Fail(
                    ExpeditionStartOutcome.MemberUnavailable,
                    member.AvailabilityReason);
            }
            members.Add(member);
        }

        if (request.DurationTicks <= 0
            || !Enum.IsDefined(request.RetreatPosture)
            || string.IsNullOrWhiteSpace(request.DisplayName))
        {
            return ExpeditionStartResult.Fail(ExpeditionStartOutcome.InvalidRequest);
        }

        ResourceOpportunity? resourceOpportunity = null;
        int carryCapacity = 0;
        if (request.ResourceOpportunityId is ResourceOpportunityId opportunityId)
        {
            if (!_resourceOpportunities.TryGetValue(opportunityId, out resourceOpportunity))
            {
                return ExpeditionStartResult.Fail(ExpeditionStartOutcome.OpportunityNotFound);
            }
            bool isSpiritTrail = resourceOpportunity.Kind ==
                ResourceOpportunityKind.SpiritTrailSearch;
            if (!isSpiritTrail
                && (!HasFoundingSiteModule(FoundingSiteModule.Campfire)
                    || !HasFoundingSiteModule(FoundingSiteModule.Cache)))
            {
                return ExpeditionStartResult.Fail(
                    ExpeditionStartOutcome.ResourceSortiesUnavailable);
            }
            if (resourceOpportunity.State != ResourceOpportunityState.Available)
            {
                return ExpeditionStartResult.Fail(ExpeditionStartOutcome.OpportunityUnavailable);
            }
            ResourceExpeditionDefinition definition =
                ResourceExpeditionRules.Definition(resourceOpportunity.Kind);
            if (resourceOpportunity.Kind == ResourceOpportunityKind.SpiritTrailSearch
                && (members.Count != 1 || members[0].Id != Hero.Id))
            {
                return ExpeditionStartResult.Fail(ExpeditionStartOutcome.InvalidRequest);
            }
            // The request no longer echoes the table's amount. Every other field still
            // has to match the definition -- a caller cannot invent a duration or a
            // consolation return -- but *how much* the party is going for is the player's
            // sentence, anywhere from one unit up to what the source holds. It used to be
            // `RewardAmount != definition.FullReturn`, and that single comparison was the
            // whole reason the panel had a menu: the only expedition the city could
            // dispatch was an entire table row, so picking a row was the entire decision.
            int wanted = request.RewardAmount;
            bool rewardMatches = request.Reward.Kind == definition.Reward.Kind
                && request.RewardResource == definition.RewardResource
                && (definition.Reward.IsMaterial
                    ? wanted >= 1
                        && wanted <= definition.FullReturn
                        && request.SetbackReturn == Math.Min(definition.SetbackReturn, wanted)
                        && request.PartialReturn == Math.Min(definition.PartialReturn, wanted)
                    : wanted == definition.Reward.Amount
                        && request.SetbackReturn == definition.SetbackReturn
                        && request.PartialReturn == definition.PartialReturn);
            if (request.ResourceOpportunityKind != resourceOpportunity.Kind
                || request.DurationTicks != definition.DurationTicks
                || !rewardMatches)
            {
                return ExpeditionStartResult.Fail(ExpeditionStartOutcome.InvalidRequest);
            }
            int returnHeadroom = definition.Reward.IsMaterial
                ? AvailableFoundingStorageCapacity()
                : 0;
            // Room for *something*, not room for a minimum tier. The old gate asked
            // for `SetbackReturn` — the worst of three planned outcomes — because a
            // sortie used to come home with one of three fixed amounts. It comes home
            // with what it picked up now (DEC-0026), so a store with two free units is
            // a store worth walking out for, and demanding four locked the player out
            // of the only other opportunity they had left.
            if (definition.Reward.IsMaterial && returnHeadroom < 1)
            {
                return ExpeditionStartResult.Fail(
                    ExpeditionStartOutcome.InsufficientReturnCapacity);
            }
            // The bag is never bigger than the errand. It used to be the table row,
            // which was the same number back when the row *was* the errand.
            carryCapacity = definition.Reward.IsMaterial
                ? Math.Min(wanted, returnHeadroom)
                : 0;
        }
        else if (request.ResourceOpportunityKind.HasValue
            || request.SetbackReturn != 0
            || request.PartialReturn != 0)
        {
            return ExpeditionStartResult.Fail(ExpeditionStartOutcome.InvalidRequest);
        }
        // No "one at a time" guard. There is one expedition system and it holds as many
        // journeys as the city has people to send (#84): what bounds it is the
        // commitment model — a citizen away is an exclusive commitment, so nobody can be
        // in two parties — and the opportunity reservation, so two parties cannot work
        // one source. A city-wide lock added nothing to either, and once a deep sortie
        // could be out for several jornadas (DEC-0034, DEC-0035) it meant the outer half
        // of the game switched off for days at a time.
        var id = new ExpeditionId(_nextExpeditionId++);
        ExpeditionObjective objective = ObjectiveFor(
            request,
            carryCapacity,
            resourceOpportunity?.DistancePx ?? 0);
        // Provisions, never a requirement. A party shoulders the share of the larder
        // it can carry, and a city with an empty store still sends its people out —
        // whether someone can walk through the gate is a fact about them, not about
        // the shelf. What an empty store decides is how long they can stay out, and
        // that question is answered on the road. The authored route carries none by
        // contract (DEC-0022): its beat happens at a fixed place, so food would only
        // lock a unit it can never spend.
        ExpeditionProvisions provisions = ExpeditionProvisions.None;
        ResourceReservation? reservation = null;
        int rations = objective.Kind == ExpeditionObjectiveKind.Gather
            ? Math.Min(
                ExpeditionSupplyRules.RationsToCarry(memberIds.Count),
                _resources.Available(ResourceType.Food))
            : 0;
        if (rations > 0
            && _resources.TryReserve(
                ResourceType.Food,
                rations,
                new ResourceReservationOwner(ResourceReservationOwnerKind.Expedition, id.Value),
                out reservation)
            && reservation is not null)
        {
            provisions = ExpeditionProvisions.Carried(ResourceType.Food, rations);
        }
        if (resourceOpportunity is not null && !resourceOpportunity.TryReserve(id))
        {
            if (reservation is not null) _resources.Release(reservation.Id);
            return ExpeditionStartResult.Fail(ExpeditionStartOutcome.OpportunityUnavailable);
        }

        var expedition = new Expedition(
            id,
            request.DisplayName.Trim(),
            memberIds,
            _tick,
            checked(_tick + request.DurationTicks),
            provisions,
            request.Reward,
            reservation?.Id,
            retreatPosture: request.RetreatPosture,
            targetParcelId: request.RewardKind == ExpeditionRewardKind.Supplies
                && resourceOpportunity is null
                ? NextTerritoryTarget?.Id
                : null,
            resourceOpportunityId: request.ResourceOpportunityId,
            resourceOpportunityKind: request.ResourceOpportunityKind,
            setbackReturn: request.SetbackReturn,
            partialReturn: request.PartialReturn,
            carryCapacity: carryCapacity,
            objective: objective);

        // Dispatch is all-or-nothing: if any member becomes unavailable
        // between validation above and here (there is no reentrancy in this
        // synchronous call, but the check stays authoritative rather than
        // trusting the earlier loop), roll back every member already
        // dispatched and release the reservation so no partial team ever
        // exists.
        var dispatched = new List<Citizen>(members.Count);
        foreach (Citizen member in members)
        {
            if (!member.DispatchOnExpedition(id))
            {
                foreach (Citizen toRollBack in dispatched)
                {
                    toRollBack.CancelExpeditionDispatch(id);
                }
                if (reservation is not null) _resources.Release(reservation.Id);
                resourceOpportunity?.Release(id);
                return ExpeditionStartResult.Fail(
                    ExpeditionStartOutcome.MemberUnavailable,
                    member.AvailabilityReason);
            }
            dispatched.Add(member);
        }
        _expeditions.Add(id, expedition);
        _metrics.RecordExpeditionDispatched(_tick);
        WorldEvent dispatchEvent = _log.Record(
            _tick,
            WorldEventKind.ExpeditionDispatched,
            WorldEventSubject.Expedition(id.Value, expedition.DisplayName),
            provisions.Rations);
        expedition.SetDispatchEventId(dispatchEvent.Id);
        foreach (Citizen member in members) AbandonGatheringToDepart(member);
        ExpeditionChanged?.Invoke(
            this,
            new ExpeditionChangedEventArgs(id, expedition.Status));
        return ExpeditionStartResult.Success(id);
    }

    /// <summary>
    /// Incorporates an existing citizen into the expedition-capable hero
    /// role by explicit player authorization. Heroism is an accumulated role
    /// on <see cref="Citizen"/>, never a parallel person type.
    /// </summary>
    public HeroIncorporationResult TryIncorporateHero(CitizenId citizenId)
    {
        if (Hero is null)
        {
            return HeroIncorporationResult.Fail(HeroIncorporationOutcome.NoFounder);
        }
        if (!_citizens.TryGetValue(citizenId, out Citizen? citizen))
        {
            return HeroIncorporationResult.Fail(HeroIncorporationOutcome.CitizenNotFound);
        }
        if (citizen.IsHero)
        {
            return HeroIncorporationResult.Fail(HeroIncorporationOutcome.AlreadyHero);
        }

        citizen.GrantRole(RoleId.Hero, _tick);
        return HeroIncorporationResult.Success(citizenId);
    }

    public bool CancelExpedition(ExpeditionId id)
    {
        if (!_expeditions.TryGetValue(id, out Expedition? expedition)
            || expedition.Status != ExpeditionStatus.Active
            || expedition.Phase != ExpeditionPhase.Outbound
            || _tick != expedition.StartTick)
        {
            return false;
        }
        if (expedition.ReservationId is ResourceReservationId reservationId)
            _resources.Release(reservationId);
        ReleaseResourceOpportunity(expedition);
        expedition.MarkCancelled();
        CancelMemberDispatches(expedition);
        _log.Record(
            _tick,
            WorldEventKind.ExpeditionCancelled,
            WorldEventSubject.Expedition(id.Value, expedition.DisplayName),
            causeEventId: expedition.DispatchEventId);
        ExpeditionChanged?.Invoke(
            this,
            new ExpeditionChangedEventArgs(id, expedition.Status));
        return true;
    }

    public CombatSessionSnapshot? GetCombatSessionSnapshot(ExpeditionId expeditionId) =>
        _combatSessions.TryGetValue(expeditionId, out CombatSession? session)
            ? session.Snapshot()
            : null;

    internal CombatSession? GetCombatSession(ExpeditionId expeditionId) =>
        _combatSessions.TryGetValue(expeditionId, out CombatSession? session)
            ? session
            : null;

    public bool SetCombatAutoSkillsEnabled(ExpeditionId expeditionId, bool enabled)
    {
        if (!_combatSessions.TryGetValue(expeditionId, out CombatSession? session)
            || !session.IsActive)
        {
            return false;
        }
        session.SetAutoSkillsEnabled(enabled);
        return true;
    }

    public bool TryActivateMemberSkill(ExpeditionId expeditionId, int slotIndex) =>
        _combatSessions.TryGetValue(expeditionId, out CombatSession? session)
        && session.TryActivateMemberSkill(slotIndex);

    private void CancelMemberDispatches(Expedition expedition)
    {
        foreach (CitizenId memberId in expedition.MemberIds)
        {
            if (_citizens.TryGetValue(memberId, out Citizen? member))
            {
                member.CancelExpeditionDispatch(expedition.Id);
            }
        }
    }

    /// <summary>S-1.5 follow-up: the FSM counterpart to every expedition end state (returned/failed/cancelled).</summary>
    private void ReturnMembersFromExpedition(
        Expedition expedition,
        ExpeditionEncounterOutcome outcome)
    {
        ApplyExpeditionConsequences(expedition);
        // EG-0: every return path — objective, retreat, failure — funnels
        // through here, so the absence is counted once no matter how the
        // sortie ended. Per member, because a two-person team costs the city
        // twice the labour a solo trip does.
        _metrics.RecordExpeditionAbsence(
            _tick - expedition.StartTick,
            expedition.MemberIds.Count);
        foreach (CitizenId memberId in expedition.MemberIds)
        {
            if (_citizens.TryGetValue(memberId, out Citizen? member))
            {
                member.ReturnFromExpedition(expedition.Id, _tick);
            }
        }
        if (outcome == ExpeditionEncounterOutcome.Setback)
        {
            ApplyExpeditionWound(expedition);
        }
    }

    /// <summary>
    /// Describes what the sortie did to the people who went, writes it back through
    /// the single writer, and keeps the description for the balance surfaces.
    /// </summary>
    /// <remarks>
    /// One place, whatever the route: the world used to write health and condition
    /// here itself while a second orchestration wrote experience somewhere else, so
    /// "the only writer on a Citizen" was true of neither. `CombatExpeditionService`
    /// is now the only one, and it receives the same per-member description the
    /// telemetry prints.
    /// </remarks>
    private void ApplyExpeditionConsequences(Expedition expedition)
    {
        _combatSessions.TryGetValue(expedition.Id, out CombatSession? session);
        // The journey only. Every fight the party had on the way was charged when it
        // ended, by the encounter that held it: charging the road's absence here and the
        // fighting there is what makes a sortie with three meetings cost three fights
        // instead of one, and a sortie with none cost nothing but the walking.
        IReadOnlyList<ExpeditionMemberResult> members =
            ExpeditionConsequences.ForJourney(expedition, _citizens);
        ApplyMemberResults(expedition, members);
        RecordExpeditionResult(expedition, session, members);
    }

    /// <summary>
    /// What the fight that just ended did to the people in it, written back through the
    /// single writer while the party is still out there.
    /// </summary>
    private void ApplyEncounterConsequences(Expedition expedition)
    {
        if (!_combatSessions.TryGetValue(expedition.Id, out CombatSession? session)) return;
        ApplyMemberResults(expedition, ExpeditionConsequences.ForEncounter(session));
    }

    private void ApplyMemberResults(
        Expedition expedition,
        IReadOnlyList<ExpeditionMemberResult> members)
    {
        if (members.Count == 0) return;
        var party = new List<Citizen>(expedition.MemberIds.Count);
        foreach (CitizenId memberId in expedition.MemberIds)
        {
            if (_citizens.TryGetValue(memberId, out Citizen? member)) party.Add(member);
        }
        _consequences.ApplyResult(party, members);
    }

    /// <summary>
    /// The first neighbour, met at the far end of an ordinary errand.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The second layer of the population contract (DEC-0036), and the only one that is
    /// both deterministic and inside a diced journey. The road decided where the party went
    /// and how long it took; what this decides is that at the furthest point of that
    /// particular sortie there was someone — walking back with them, standing in the camp,
    /// waiting for an answer the player still owns.
    /// </para>
    /// <para>
    /// It needs no Town Hall, which is the whole point: a camp cannot send for people, but
    /// it can meet one. And it needs the fire to be lit, because nobody walks towards a tent
    /// in the middle of nowhere — they walk towards a signal.
    /// </para>
    /// </remarks>
    private void TryMeetFirstCitizenOnTheRoad(Expedition expedition)
    {
        if (Hero is null) return;
        if (!PopulationArrivalRules.FirstCitizenIsDue(
                expedition.Objective.Kind,
                _metrics.SortiesMeasured,
                HasFoundingSiteModule(FoundingSiteModule.Campfire),
                IsFirstNightActive,
                FirstCitizenMetAtTick.HasValue,
                PendingProspect is not null,
                AvailableHousing > 0))
        {
            return;
        }

        int seed = NextCitizenId();
        int citySeed = MigrantGenerator.CitySeed(Hero);
        CitizenProfile profile = MigrantGenerator.Profile(citySeed, _tick, seed);
        string name = MigrantGenerator.Name(citySeed, _tick, seed);
        if (TryHostExpeditionProspect(profile, name, seed, wentLookingForThem: false)
            != MigrantOutcome.Success)
        {
            return;
        }

        FirstCitizenMetAtTick = _tick;
        // Where they were met, in the unit every other distance is shown in. It is the
        // sortie's own furthest point, because that is where the party turned.
        double metPx = expedition.TurnaroundPositionX ?? expedition.PositionX;
        _log.Record(
            _tick,
            WorldEventKind.CitizenMetOnTheRoad,
            WorldEventSubject.Citizen(new CitizenId(seed), name),
            (int)Math.Round(metPx / CityTravel.WalkPixelsPerTick),
            expedition.DispatchEventId);
    }

    /// <summary>
    /// Keeps the last few finished expeditions for the balance surfaces to read.
    /// Bounded and not persisted: it is a description of what just happened, and a
    /// reloaded world re-derives one rather than restoring a stale copy.
    /// </summary>
    private void RecordExpeditionResult(
        Expedition expedition,
        CombatSession? session,
        IReadOnlyList<ExpeditionMemberResult> members)
    {
        ExpeditionResult result = ExpeditionResult.From(
            expedition,
            session,
            _tick - expedition.StartTick,
            members);
        _expeditionResults.Add(result);
        _metrics.RecordSortie(
            result.DepthReachedPx,
            result.TurnaroundReason,
            result.Collected,
            result.Delivered ?? 0);
        while (_expeditionResults.Count > RetainedExpeditionResults)
        {
            _expeditionResults.RemoveAt(0);
        }
    }

    /// <summary>
    /// The Basic Shelter that hosts wound treatment, or null while the city
    /// has none. Lowest building id wins so the choice is stable across a
    /// save/load and across the live/offline pair.
    /// </summary>
    private Building? TreatmentShelter => _buildings.Values
        .Where(building => building.Kind == BuildingKind.Home)
        .OrderBy(building => building.Id.Value)
        .FirstOrDefault();

    /// <summary>
    /// Unreserved edible stock, counted exactly as <see cref="TryConsumeFood"/>
    /// spends it: stored Food first, Wild Food as the survival buffer behind it.
    /// </summary>
    public int EdibleStock =>
        _resources.Available(ResourceType.Food)
        + _resources.Available(ResourceType.WildFood);

    /// <summary>
    /// Whether this city could actually carry a durable injury of
    /// <paramref name="severity"/> — see
    /// <see cref="WoundRules.CanCityCarryWound"/> for why inflicting one it
    /// cannot treat is a progress-liveness bug rather than a difficulty knob.
    /// </summary>
    public bool CanCarryWound(WoundSeverity severity) => WoundRules.CanCityCarryWound(
        severity,
        TreatmentShelter is not null,
        EdibleStock);

    private void ApplyExpeditionWound(Expedition expedition)
    {
        // VS-3 introduces one recoverable wound tier. The enum and rules are
        // intentionally extensible, but expedition content must earn a
        // harsher tier before the simulation starts creating one.
        const WoundSeverity severity = WoundSeverity.Moderate;

        // Progress liveness (GitHub #13). The opening Spirit Trail returns
        // before the Founding Site has consolidated into a Basic Shelter and
        // with no edible stock, so a wound recorded here would have no legal
        // route to recovery: the wound blocks gathering, construction and the
        // next expedition, which are the only three ways the city could earn
        // the shelter and the food that treatment needs. The setback still
        // costs the run — elapsed time, the combat's health/condition, no
        // reward — it just does not also become a durable injury the city has
        // no way to carry. Nothing changes once the city is equipped for
        // treatment: the ordinary Food cost in TryBeginWoundRecovery stands.
        if (!CanCarryWound(severity)) return;

        Citizen? wounded = expedition.MemberIds
            .Select(memberId => GetCitizen(memberId))
            .Where(member => member is not null)
            .Select(member => member!)
            .OrderBy(member => member.CurrentStamina * 100 / member.MaxStamina)
            .ThenBy(member => member.Id.Value)
            .FirstOrDefault();
        if (wounded is null) return;

        WorldEvent woundEvent = _log.Record(
            _tick,
            WorldEventKind.WoundSustained,
            WorldEventSubject.Citizen(wounded.Id, wounded.Name),
            (int)severity,
            expedition.DispatchEventId);
        wounded.SustainWound(severity, woundEvent.Id);
    }

    public WoundRecoveryResult TryBeginWoundRecovery(CitizenId citizenId)
    {
        if (!_citizens.TryGetValue(citizenId, out Citizen? citizen))
        {
            return WoundRecoveryResult.Fail(WoundRecoveryOutcome.CitizenNotFound);
        }
        if (citizen.Wound is null)
        {
            return WoundRecoveryResult.Fail(WoundRecoveryOutcome.NotWounded);
        }
        if (citizen.Commitment.Kind == CitizenCommitmentKind.Recovery)
        {
            return WoundRecoveryResult.Fail(WoundRecoveryOutcome.AlreadyRecovering);
        }
        if (citizen.Commitment.Kind == CitizenCommitmentKind.Expedition)
        {
            return WoundRecoveryResult.Fail(WoundRecoveryOutcome.OnExpedition);
        }
        Building? shelter = TreatmentShelter;
        if (shelter is null)
        {
            return WoundRecoveryResult.Fail(WoundRecoveryOutcome.ShelterUnavailable);
        }

        int foodCost = WoundRules.FoodCostFor(citizen.Wound.Severity);
        if (!TryConsumeFood(foodCost))
        {
            return WoundRecoveryResult.Fail(WoundRecoveryOutcome.MissingFood);
        }
        if (!citizen.BeginWoundRecovery(shelter.Id, _tick, TravelTicksFor(citizen, returningHome: true)))
        {
            throw new InvalidOperationException("Validated wound recovery could not begin.");
        }
        _log.Record(
            _tick,
            WorldEventKind.WoundRecoveryStarted,
            WorldEventSubject.Citizen(citizen.Id, citizen.Name),
            foodCost,
            citizen.Wound.OriginatingEventId);
        return WoundRecoveryResult.Success(citizenId, foodCost);
    }

    public enum MigrantOutcome
    {
        Success = 0,
        AtCapacity = 1,
        InvalidProfile = 2,
        TownHallRequired = 3,
        NoProspect = 4,
        ProspectAlreadyWaiting = 5,
    }

    public readonly record struct MigrantResult(
        MigrantOutcome Outcome,
        CitizenId? MigrantId)
    {
        public bool IsSuccess => Outcome == MigrantOutcome.Success;

        public static MigrantResult Success(CitizenId id) =>
            new(MigrantOutcome.Success, id);

        public static MigrantResult Fail(MigrantOutcome outcome) =>
            new(outcome, null);
    }

    /// <summary>
    /// Provisional housing rule for the vertical slice. Completed Homes expose
    /// their usable resident capacity through the same capacity value that the
    /// Shelter already presents. Construction projects do not count.
    /// </summary>
    public int HousingCapacity => _buildings.Values
        .Where(building => building.Kind == BuildingKind.Home)
        .Sum(building => building.WorkerCapacity);

    public int AvailableHousing => Math.Max(0, HousingCapacity - _citizens.Count);

    /// <summary>
    /// Adds a non-hero citizen to the city. The profile is taken
    /// verbatim (aptitudes, families, lineage, gender). A
    /// <see cref="CitizenId"/> is allocated beyond every existing
    /// hero and migrant; the new citizen is mobilised at home and
    /// not assigned. Hard-codes a deterministic two-line biography
    /// when <paramref name="name"/> is null/empty so test fixtures
    /// do not need a separate name source.
    /// </summary>
    /// <summary>
    /// Says no. The person walks on, and the camp is free to meet another.
    /// </summary>
    /// <remarks>
    /// Staying is not owed to anyone and neither is taking someone in (DEC-0036), but until
    /// this existed there was only a yes: a prospect nobody answered sat in
    /// <see cref="PendingProspect"/> for ever, and because a waiting prospect blocks the
    /// next one, ignoring one froze the city's population permanently. A refusal is a
    /// decision; a decision that cannot be made is a bug.
    /// </remarks>
    public bool TryDeclinePendingProspect()
    {
        if (PendingProspect is null) return false;
        CitizenProspect leaving = PendingProspect;
        PendingProspect = null;
        _log.Record(
            _tick,
            WorldEventKind.ProspectMovedOn,
            WorldEventSubject.Citizen(new CitizenId(leaving.Seed), leaving.Name));
        return true;
    }

    public MigrantResult TryAcceptPendingProspect()
    {
        if (Hero is null)
        {
            return MigrantResult.Fail(MigrantOutcome.InvalidProfile);
        }
        if (AvailableHousing == 0)
        {
            return MigrantResult.Fail(MigrantOutcome.AtCapacity);
        }
        if (PendingProspect is null)
        {
            return MigrantResult.Fail(MigrantOutcome.NoProspect);
        }
        int nextId = NextCitizenId();
        string displayName = PendingProspect.Name;
        var migrant = new Citizen(
            new CitizenId(nextId),
            displayName,
            appearanceSeed: nextId * 7,
            profile: PendingProspect.Profile);
        // An arrival had a life before the city. Seeding the professions they
        // already practised is what makes accepting one a decision — a mason
        // and a forager are worth different things on the same day — instead of
        // adding another identical blank worker.
        foreach ((CompetencyId competency, int experience) in
            MigrantGenerator.SeededExperience(
                PendingProspect.Profile,
                MigrantGenerator.CitySeed(Hero),
                // The tick they were hosted on, never the tick the player got
                // round to accepting them. Their working history happened
                // before they knocked on the door.
                PendingProspect.ArrivalTick,
                PendingProspect.Seed))
        {
            migrant.AddExperience(competency, experience);
        }
        _citizens.Add(migrant.Id, migrant);
        if (GameClock.IsDaytime(_tick))
        {
            migrant.SetLocation(CitizenLocation.AtHome);
        }
        else
        {
            migrant.SetLocation(CitizenLocation.AtHome);
        }
        _log.Record(
            _tick,
            WorldEventKind.MigrantArrived,
            WorldEventSubject.Citizen(migrant.Id, migrant.Name));
        PendingProspect = null;
        return MigrantResult.Success(migrant.Id);
    }

    /// <summary>
    /// Recruits a deterministic individual rather than cloning the founder.
    /// The allocated citizen id is the stable seed, so the generated identity
    /// is reproducible and becomes ordinary persisted profile data.
    /// </summary>
    public MigrantOutcome TryHostExpeditionProspect(string? name = null)
    {
        if (Hero is null)
        {
            return MigrantOutcome.InvalidProfile;
        }
        int nextId = NextCitizenId();
        int citySeed = MigrantGenerator.CitySeed(Hero);
        CitizenProfile profile = MigrantGenerator.Profile(citySeed, _tick, nextId);
        string generatedName = string.IsNullOrWhiteSpace(name)
            ? MigrantGenerator.Name(citySeed, _tick, nextId)
            : name;
        return TryHostExpeditionProspect(profile, generatedName, nextId);
    }

    /// <summary>
    /// Picks a migrant's display name from the citizen id alone.
    /// </summary>
    /// <remarks>
    /// Kept for callers that have no city and no clock — fixtures, mostly. It
    /// is a worse name source than <see cref="MigrantGenerator.Name"/>, which
    /// folds in the founder and the arrival tick, because the first migrant of
    /// every fresh city gets citizen id 2 and so this returns the same name in
    /// every playthrough. Real arrivals go through the generator.
    /// </remarks>
    public static string MigrantNameForSeed(int seed) =>
        MigrantGenerator.Name(citySeed: 0, arrivalTick: 0, citizenId: seed);

    public MigrantOutcome TryHostExpeditionProspect(CitizenProfile profile, string name)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return TryHostExpeditionProspect(profile, name, NextCitizenId());
    }

    /// <summary>
    /// Someone met on the road is now standing in the camp waiting for an answer.
    /// </summary>
    /// <remarks>
    /// The other door, and the one that needs no Town Hall: a camp cannot send for people
    /// but it can meet one (DEC-0036). Named after the fiction rather than after the flag it
    /// passes, because "hosted without the institution" is not what happened — what happened
    /// is that they walked back with the party.
    /// </remarks>
    public MigrantOutcome TryHostProspectMetOnTheRoad(CitizenProfile profile, string name)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return TryHostExpeditionProspect(
            profile,
            name,
            NextCitizenId(),
            wentLookingForThem: false);
    }

    private MigrantOutcome TryHostExpeditionProspect(
        CitizenProfile profile,
        string name,
        int seed,
        bool wentLookingForThem = true)
    {
        if (Hero is null) return MigrantOutcome.InvalidProfile;
        // Sending *for* someone needs a Town Hall: a city cannot go and fetch a person
        // with nowhere to receive them. **Meeting** someone on a road walked for stone is
        // not a search, and gating it would make the first neighbour wait for an
        // institution the camp cannot build yet (DEC-0036).
        if (wentLookingForThem
            && !_buildings.Values.Any(building => building.Kind == BuildingKind.TownHall))
        {
            return MigrantOutcome.TownHallRequired;
        }
        if (PendingProspect is not null)
        {
            return MigrantOutcome.ProspectAlreadyWaiting;
        }
        string prospectName = string.IsNullOrWhiteSpace(name) ? $"Prospect {seed}" : name.Trim();
        PendingProspect = new CitizenProspect(seed, prospectName, profile, _tick);
        return MigrantOutcome.Success;
    }

    private int NextCitizenId()
    {
        int nextId = 2;
        while (_citizens.ContainsKey(new CitizenId(nextId)))
        {
            nextId++;
        }
        return nextId;
    }

    internal static CitizenProfile CreateMigrantProfile(int seed)
    {
        LineageDefinition lineage =
            ProfileCatalog.Lineages[seed % ProfileCatalog.Lineages.Count];
        GenderId gender = seed % 2 == 0
            ? GenderId.Feminine
            : GenderId.Masculine;
        FounderCubeProfile cube = CubeScoring.GenerateOrdinaryProfile(lineage.Id, seed);
        bool created = CitizenProfile.TryCreate(
            lineage.Id,
            gender,
            SelectThree(ProfileCatalog.Aptitudes, seed),
            SelectThree(ProfileCatalog.ProfessionFamilies, seed + 2),
            ProfileCatalog.ElementalAffinities[
                seed % ProfileCatalog.ElementalAffinities.Count].Id,
            ProfileCatalog.CombatStyles[
                seed % ProfileCatalog.CombatStyles.Count].Id,
            new[]
            {
                ProfileCatalog.WeaponPreferences[
                    seed % ProfileCatalog.WeaponPreferences.Count].Id,
                ProfileCatalog.WeaponPreferences[
                    (seed + 1) % ProfileCatalog.WeaponPreferences.Count].Id,
            },
            SelectThree(ProfileCatalog.PersonalityTraits, seed + 4),
            ProfileCatalog.PoliticalOrientations[
                seed % ProfileCatalog.PoliticalOrientations.Count].Id,
            ProfileCatalog.SpiritualPostures[
                seed % ProfileCatalog.SpiritualPostures.Count].Id,
            cube,
            out CitizenProfile? profile,
            out string error);
        return created
            ? profile!
            : throw new InvalidOperationException(
                $"Generated migrant profile was invalid: {error}");
    }

    private static TId[] SelectThree<TId>(
        IReadOnlyList<ProfileOption<TId>> options,
        int offset)
        where TId : struct
    {
        return new[]
        {
            options[offset % options.Count].Id,
            options[(offset + 1) % options.Count].Id,
            options[(offset + 2) % options.Count].Id,
        };
    }

    public CityWorld CreateRestartedCityKeepingHero()
    {
        Citizen? hero = Hero;
        if (hero is null)
        {
            throw new InvalidOperationException(
                "A city without a founder cannot be soft-reset.");
        }

        var restarted = new CityWorld();
        HeroCreationResult result = restarted.TryCreateHero(
            new HeroCreationRequest(
                hero.Name,
                hero.Profile,
                hero.Profile.Gender));
        if (!result.IsSuccess)
        {
            throw new InvalidOperationException(
                $"Could not preserve the founder during soft reset: {result.Outcome}.");
        }
        restarted.SeedStartingForests();
        // Both seeders, exactly as a fresh city gets after onboarding. Seeding
        // only the forests left the restarted world — and the JSON written from
        // it — with no Branches, Plant Fiber, Small Stone or Wild Food and no
        // resource opportunities, so its Campfire (3 Branches + 2 Small Stone,
        // paid in full up front) was unpayable and no expedition existed. The
        // live path happened to recover because TryLoadFromPrimarySlot re-seeds
        // after the scene reload, but the saved city was unwinnable for anyone
        // loading it any other way.
        restarted.SeedStartingOpportunities();
        return restarted;
    }

    /// <summary>
    /// Establishes the only citizen in a fresh world. The profile is
    /// individual: no validation requires it to match common tendencies
    /// of the chosen lineage. The founding forests are not part of this
    /// call — the controller invokes <see cref="SeedStartingForests"/>
    /// separately so test fixtures can opt out of the empty-field
    /// gathering target.
    /// </summary>

    /// <summary>
    /// Records what the player answered, once. Returns false when that decision
    /// was already answered — the first answer stands.
    /// </summary>
    /// <remarks>
    /// Refusing the overwrite is a domain rule rather than a courtesy the UI does
    /// for us: a surface that forgets to hide a resolved branch must not be able
    /// to rewrite the story behind it.
    /// </remarks>
    public bool RecordDecision(string conversationId, string decisionId, string answerId) =>
        Decisions.TryRecord(new DecisionRecord(conversationId, decisionId, answerId, _tick));

    /// <summary>
    /// Seeds the ledger with the answers a founder already gave during
    /// onboarding, which the game has been collecting and persisting — inside the
    /// citizen's profile — with nothing able to read them.
    /// </summary>
    /// <remarks>
    /// The stored form is <c>"question:choice"</c>
    /// (<see cref="FounderNarrativeScorer"/>), so both halves survive and become
    /// a decision id and an answer id. A malformed entry is skipped rather than
    /// throwing: a hand-edited or truncated save must not stop a city from
    /// loading over a diary entry.
    /// </remarks>
    private void SeedFounderDecisions(FounderNarrativeMemory memory)
    {
        foreach (string entry in memory.AnswerIds)
        {
            int separator = entry.IndexOf(':');
            if (separator <= 0 || separator == entry.Length - 1) continue;
            RecordDecision(
                FounderNarrativeCatalog.ConversationId,
                entry.Substring(0, separator),
                entry.Substring(separator + 1));
        }
    }
    public HeroCreationResult TryCreateHero(HeroCreationRequest request)
    {
        if (Hero is not null)
        {
            return HeroCreationResult.Fail(HeroCreationOutcome.AlreadyExists);
        }
        if (_citizens.Count > 0 || _buildings.Count > 0)
        {
            return HeroCreationResult.Fail(HeroCreationOutcome.WorldNotEmpty);
        }
        if (request is null || request.Profile is null)
        {
            return HeroCreationResult.Fail(HeroCreationOutcome.MissingProfile);
        }

        string name = request.Name?.Trim() ?? string.Empty;
        if (name.Length is < 1 or > 32 || ContainsControlCharacter(name))
        {
            return HeroCreationResult.Fail(HeroCreationOutcome.InvalidName);
        }

        CitizenProfile founderProfile = request.OnboardingResult is { } onboarding
            ? request.Profile.WithFounderOnboardingResult(onboarding)
            : request.Profile.FounderOnboardingResult is not null
                ? request.Profile
                : request.Profile.WithFounderFallback();
        var hero = new Citizen(
            PrincipalHeroId,
            name,
            appearanceSeed: StableAppearanceSeed(name, founderProfile.Lineage),
            profile: founderProfile,
            origin: CitizenOrigin.AstralFounder);
        hero.GrantRole(RoleId.Hero, _tick);
        RegisterCitizen(hero);
        // #26: when the request carries the founder's chosen weapon
        // family, materialise a real WeaponItemInstance and equip it
        // before the world accepts the founder. The application
        // already validates the family belongs to the PhysicalExpression;
        // the domain re-validates and silently skips a mismatched
        // request so a buggy UI can never smuggle a third family in.
        if (request.MaterializedWeaponFamily is { } chosenFamily)
        {
            MaterializeFounderWeapon(hero.Id, chosenFamily);
        }
        // The authored first night begins where the manifestation ends, with no
        // extra scene and no clock change: a fresh world is already at Day 1
        // 00:00, which is night.
        if (founderProfile.FounderOnboardingResult is { } answered)
        {
            SeedFounderDecisions(answered.NarrativeMemory);
        }
        _firstNight = new FirstNightState(startedAtTick: _tick);
        return HeroCreationResult.Success(hero.Id, founderProfile.FounderOnboardingResult);
    }

    /// <summary>
    /// Materialises and equips the founder's starter weapon, or returns
    /// <c>null</c> when the request names a family the founder's physical
    /// expression does not reach.
    /// </summary>
    /// <remarks>
    /// The domain re-validates rather than trusting the caller: the onboarding
    /// view offers exactly two families, but "the UI only offers two" is not a
    /// rule, it is a hope. A third family arriving here is refused whether it
    /// came from a bug, a replayed request or a hand-edited save.
    /// </remarks>
    public ItemInstanceId? MaterializeFounderWeapon(CitizenId founderId, WeaponFamily weaponFamily)
    {
        if (Hero is null || Hero.Id != founderId) return null;
        if (!NaturalWeaponFamilies.Contains(
                Hero.CombatNature.PhysicalExpression,
                weaponFamily))
        {
            return null;
        }
        return _equipment.MaterializeStarterWeapon(Hero, weaponFamily).Id;
    }

    private readonly CitizenEquipmentService _equipment = new();

    /// <summary>Returns the founder's currently equipped weapon id,
    /// or <c>null</c> if the founder exists and is unequipped.</summary>
    public ItemInstanceId? FounderEquippedWeaponId()
    {
        if (Hero is null)
        {
            return null;
        }
        return Hero.PersonalEquipment.EquippedWeaponId;
    }

    /// <summary>
    /// Number of individually visible trees in each founding resource patch.
    /// </summary>
    public const int StartingForestUnitCount = 3;

    /// <summary>Wood held by each tree in a founding resource patch.</summary>
    public const int StartingTreeWoodReserve = 8;

    /// <summary>Total reserve across one founding resource patch.</summary>
    public const int StartingForestWoodReserve =
        StartingForestUnitCount * StartingTreeWoodReserve;

    /// <summary>Per-forest compatibility-storage capacity for gathered wood.</summary>
    public const int StartingForestStorageCapacity = StartingForestWoodReserve;

    /// <summary>
    /// EG-1 carry cap. Per <c>docs/systems/city-and-territory.md
    /// §4</c>, the founder can carry at most six collected units of the
    /// four rudimentary ground resources (Branches, Plant Fiber, Small
    /// Stone, Wild Food) before the Cache exists. Wood, Stone, Food and
    /// the other resource kinds ignore this cap because they flow into
    /// per-building storage instead of the carried inventory. EG-2
    /// replaces this with location-aware capacities (Cache = 12, Basic
    /// Shelter = 24) once the Founding Site modules ship; the cap
    /// itself is the only enforcement here, not the policy of where
    /// things sit.
    /// </summary>
    public const int CarriedGroundResourceCapacity = 6;

    private static readonly ResourceType[] CarriedGroundResourceTypes =
    {
        ResourceType.Branches,
        ResourceType.PlantFiber,
        ResourceType.SmallStone,
        ResourceType.WildFood,
    };

    /// <summary>
    /// Total units of <see cref="CarriedGroundResourceTypes"/> currently
    /// in the city inventory, i.e. ready to be spent on a Founding Site
    /// module. EG-2 will move this into a location-aware ledger query;
    /// for EG-1 it is the direct sum of the four type totals.
    /// </summary>
    public int CarriedGroundResourceCount()
    {
        int total = 0;
        foreach (ResourceType type in CarriedGroundResourceTypes)
        {
            total += _resources.Available(type);
        }
        return total;
    }

    /// <summary>
    /// Capacity granted by the current physical founding state: carried before
    /// Cache, bounded Cache storage while the site is open, and the consolidated
    /// shelter capacity after transformation.
    /// </summary>
    public int GroundResourceCapacity()
    {
        foreach (Building building in _buildings.Values)
        {
            if (building.Kind == BuildingKind.Home) return FoundingSiteRules.ShelterCapacity;
        }
        foreach (ConstructionProject project in _projects.Values)
        {
            if (project.Kind == ConstructionKind.FoundingSite
                && project.HasCompletedFoundingModule(FoundingSiteModule.Cache))
            {
                return FoundingSiteRules.CacheCapacity;
            }
        }
        return FoundingSiteRules.CarriedCapacity;
    }

    public int FoundingStorageCount()
    {
        int total = 0;
        foreach ((ResourceType _, int amount) in _inventory.Amounts)
        {
            total = checked(total + amount);
        }
        return total;
    }

    public int AvailableFoundingStorageCapacity(ExpeditionId? excludeExpeditionId = null)
    {
        int reserved = 0;
        foreach (Expedition expedition in _expeditions.Values)
        {
            if (expedition.Status != ExpeditionStatus.Active
                || expedition.ResourceOpportunityId is null
                || expedition.Id == excludeExpeditionId) continue;
            reserved = checked(reserved + expedition.CarryCapacity);
        }
        return Math.Max(0, GroundResourceCapacity() - FoundingStorageCount() - reserved);
    }

    /// <summary>
    /// Capacity available to the four rudimentary resources gathered from the
    /// ground. Before a Cache exists those units are carried by the founder,
    /// so unrelated legacy Food/Wood in city inventory cannot fill the
    /// six-unit personal load. Once a Cache or Shelter exists, every founding
    /// resource shares that physical storage and the aggregate capacity
    /// applies.
    /// </summary>
    private int AvailableGroundGatherCapacity()
    {
        if (!HasFoundingCacheOrShelter())
        {
            return Math.Max(0, FoundingSiteRules.CarriedCapacity
                - CarriedGroundResourceCount());
        }
        return AvailableFoundingStorageCapacity();
    }

    private bool HasFoundingCacheOrShelter()
    {
        foreach (Building building in _buildings.Values)
        {
            if (building.Kind == BuildingKind.Home) return true;
        }
        return HasFoundingSiteModule(FoundingSiteModule.Cache);
    }

    private int DepositToFoundingStorage(
        ResourceType resource,
        int amount,
        ExpeditionId? returningExpeditionId = null)
    {
        int accepted = Math.Min(
            Math.Max(0, amount),
            AvailableFoundingStorageCapacity(returningExpeditionId));
        return accepted <= 0
            ? 0
            : _resources.DepositToCityInventory(resource, accepted);
    }

    /// <summary>Queries persisted Founding Site capabilities without exposing storage details.</summary>
    /// <summary>
    /// Id of the building that grew out of the founding site, or <c>null</c>
    /// while it is still a project. Presentation uses it to anchor the
    /// campfire's embers on the real structure instead of guessing.
    /// </summary>
    public int? FoundingSiteBuildingId()
    {
        foreach (Building building in _buildings.Values)
        {
            if (building.Kind == BuildingKind.Home
                && building.FoundingSiteOriginModules.Count > 0) return building.Id.Value;
        }
        return null;
    }

    public bool HasFoundingSiteModule(FoundingSiteModule module)
    {
        foreach (ConstructionProject project in _projects.Values)
        {
            if (project.Kind == ConstructionKind.FoundingSite
                && project.HasCompletedFoundingModule(module)) return true;
        }
        foreach (Building building in _buildings.Values)
        {
            if (building.Kind == BuildingKind.Home
                && building.FoundingSiteOriginModules.Contains(module)) return true;
        }
        return false;
    }

    public bool HasTool(ToolKind tool) => _tools.Contains(tool);

    public ToolCraftResult ToolCraftAvailability(ToolKind tool)
    {
        if (!Enum.IsDefined(tool))
        {
            return new ToolCraftResult(ToolCraftOutcome.InvalidTool);
        }
        if (!HasCompletedFirstShelter())
        {
            return new ToolCraftResult(ToolCraftOutcome.ShelterRequired);
        }
        if (_tools.Contains(tool))
        {
            return new ToolCraftResult(ToolCraftOutcome.AlreadyOwned);
        }
        foreach (RecipeInput input in ToolRules.InputsFor(tool))
        {
            if (_resources.Available(input.Resource) < input.Amount)
            {
                return new ToolCraftResult(
                    ToolCraftOutcome.MissingResource,
                    input.Resource);
            }
        }
        return new ToolCraftResult(ToolCraftOutcome.Crafted);
    }

    public ToolCraftResult TryCraftTool(ToolKind tool)
    {
        ToolCraftResult availability = ToolCraftAvailability(tool);
        if (!availability.IsSuccess) return availability;
        if (!_resources.TryConsume(ToolRules.InputsFor(tool), out ResourceType? missing))
        {
            return new ToolCraftResult(ToolCraftOutcome.MissingResource, missing);
        }

        _tools.Add(tool);
        Building? shelter = PrimaryHome;
        if (shelter is not null) RaiseBuildingChanged(shelter.Id);
        return new ToolCraftResult(ToolCraftOutcome.Crafted);
    }

    /// <summary>
    /// Explicit recovery action while the Founding Site remains incomplete.
    /// It returns every carried rudimentary unit to its matching authored patch,
    /// allowing the player to gather the exact load for whichever module comes
    /// next without destroying or converting any opening resource.
    /// </summary>
    public int ReturnFoundingCargo()
    {
        if (HasCompletedFirstShelter()) return 0;
        int returned = 0;
        foreach (ResourceType type in CarriedGroundResourceTypes)
        {
            NaturalResourcePatch? returnPatch = null;
            foreach (NaturalResourcePatch patch in _naturalResourcePatches.Values)
            {
                if (patch.ResourceType == type)
                {
                    returnPatch = patch;
                    break;
                }
            }
            if (returnPatch is null) continue;
            if (!_parcels.TryGetValue(returnPatch.ParcelId, out CityParcel? returnParcel)) continue;
            NaturalResourcePatch targetPatch = returnPatch;
            bool CanReturnToUnit(int unitId)
            {
                NaturalResourceUnitPosition position = targetPatch.UnitPositions[unitId];
                return FrontageState(
                    position.GlobalRow(returnParcel),
                    position.GlobalFrontageColumn(returnParcel))
                    is not (FrontageCellState.ReservedByBuilding
                        or FrontageCellState.ReservedAsCorridor);
            }
            if (!returnPatch.CanAcceptReturn(CanReturnToUnit)) continue;
            int carried = _inventory.AmountOf(type);
            if (carried > 0 && _inventory.TryConsume(type, carried))
            {
                int accepted = returnPatch.Return(carried, CanReturnToUnit);
                // The patch is the authority on what it can hold. Anything it
                // refuses goes straight back to the city so cargo is never lost.
                if (accepted < carried) _inventory.Deposit(type, carried - accepted);
                returned += accepted;
                if (accepted > 0) RaisePatchChanged(returnPatch.Id);
            }
        }
        return returned;
    }

    public int ReturnableFoundingCargoCount() =>
        HasCompletedFirstShelter() ? 0 : CarriedGroundResourceCount();

    /// <summary>
    /// Drops two Forests into the world so the hero has a wood source
    /// to gather from. Each Forest starts with
    /// <see cref="StartingForestWoodReserve"/> wood still in it.
    /// IDs are reserved (100, 101) so they never collide with future
    /// player-authorised buildings. Safe to call from any path:
    /// - no-op when no hero exists (no point seeding before founding),
    /// - no-op when the world already has a Forest (idempotent),
    /// - otherwise seeds two Forests. This is intentionally permissive
    ///   about pre-existing non-Forest buildings so a hero who already
    ///   finished the founding step still receives forests when their
    ///   save predated the wood-gathering slice.
    /// </summary>
    public void SeedStartingForests()
    {
        if (_citizens.Count == 0) return;
        foreach (NaturalResourcePatch patch in _naturalResourcePatches.Values)
        {
            if (patch.ResourceType == ResourceType.Wood) return;
        }
        foreach (var b in _buildings.Values)
        {
            if (b.Kind == BuildingKind.Forest) return;
        }

        var forest1 = new Building(
            id: new BuildingId(100),
            displayName: "Forest",
            kind: BuildingKind.Forest,
            producedResourceType: ResourceType.Wood,
            producedCompetencyId: CompetencyId.Foraging,
            workerCapacity: 2,
            visualCapacity: 2,
            baseProductionPerWorker: 1,
            storageCapacity: StartingForestStorageCapacity,
            resourceLabel: "Wood",
            resourceUnit: "wood");
        forest1.RestoreWoodUnits(
            Enumerable.Repeat(StartingTreeWoodReserve, StartingForestUnitCount));

        var forest2 = new Building(
            id: new BuildingId(101),
            displayName: "Forest",
            kind: BuildingKind.Forest,
            producedResourceType: ResourceType.Wood,
            producedCompetencyId: CompetencyId.Foraging,
            workerCapacity: 2,
            visualCapacity: 2,
            baseProductionPerWorker: 1,
            storageCapacity: StartingForestStorageCapacity,
            resourceLabel: "Wood",
            resourceUnit: "wood");
        forest2.RestoreWoodUnits(
            Enumerable.Repeat(StartingTreeWoodReserve, StartingForestUnitCount));

        RegisterBuilding(forest1);
        RegisterBuilding(forest2);
        EnsureFoundingParcels();
        RegisterNaturalResourcePatch(CreateProceduralResourcePatch(
            forest1.Id.Value,
            ResourceType.Wood,
            forest1.WoodUnitReserves,
            forest1.Id));
        RegisterNaturalResourcePatch(CreateProceduralResourcePatch(
            forest2.Id.Value,
            ResourceType.Wood,
            forest2.WoodUnitReserves,
            forest2.Id));
    }

    /// <summary>
    /// EG-1 part two: seeds the four rudimentary ground resources from
    /// <c>docs/systems/city-and-territory.md §4</c>:
    /// 14 Branches (7 bundles × 2), 6 Plant Fiber (3 × 2), 6 Small
    /// Stone (3 × 2), 8 Wild Food (4 × 2). Units occupy independent frontage
    /// cells in deterministic scatter and may share a parcel with other resource
    /// types; no patch claims an entire building lot. Idempotent:
    /// a save that already has any of the four EG-1 resource types
    /// in its patch set is left alone. Mid-game cities allocate around
    /// existing buildings, corridors and resource cells.
    /// </summary>
    public void SeedStartingOpportunities()
    {
        if (_citizens.Count == 0) return;
        EnsureStartingResourceExpeditionOpportunities();
        foreach (NaturalResourcePatch patch in _naturalResourcePatches.Values)
        {
            if (patch.ResourceType == ResourceType.Branches
                || patch.ResourceType == ResourceType.PlantFiber
                || patch.ResourceType == ResourceType.SmallStone
                || patch.ResourceType == ResourceType.WildFood)
            {
                return;
            }
        }

        EnsureFoundingParcels();

        // Distribute EG-A0 types in declared order through deterministic
        // scatter. Each tuple is
        // (resource type, units-each). Bundles/clusters/patches of "×2"
        // in the proposal mean N entries of 2 units each.
        var plan = new (ResourceType Type, int UnitCount)[]
        {
            (ResourceType.Branches, 7),
            (ResourceType.PlantFiber, 3),
            (ResourceType.SmallStone, 3),
            (ResourceType.WildFood, 4),
        };
        foreach ((ResourceType type, int unitCount) in plan)
        {
            int patchId = NextGroundPatchId();
            var reserves = new int[unitCount];
            for (int i = 0; i < unitCount; i++)
            {
                reserves[i] = NaturalResourceRegrowth.UnitCapacity;
            }
            RegisterNaturalResourcePatch(CreateProceduralResourcePatch(
                patchId,
                type,
                reserves));
        }
    }

    public void EnsureStartingResourceExpeditionOpportunities()
    {
        if (_citizens.Count == 0) return;
        var foodId = new ResourceOpportunityId(1);
        var woodId = new ResourceOpportunityId(2);
        _resourceOpportunities.TryAdd(
            foodId,
            new ResourceOpportunity(foodId, ResourceOpportunityKind.NearbyFoodForage));
        _resourceOpportunities.TryAdd(
            woodId,
            new ResourceOpportunity(woodId, ResourceOpportunityKind.FallenWoodSearch));

        // The spirit trail opportunity only exists after the dawn has
        // carried the spirit away. `TryAdd` is idempotent: restoring a
        // save that already has the opportunity is a no-op, and a save
        // that already passed the night will pick it up here on the
        // next call.
        if (_log.Events.Any(evt => evt.Kind == WorldEventKind.SpiritDeparted))
        {
            var spiritId = new ResourceOpportunityId(3);
            _resourceOpportunities.TryAdd(
                spiritId,
                new ResourceOpportunity(spiritId, ResourceOpportunityKind.SpiritTrailSearch));
        }
    }

    private NaturalResourcePatch CreateProceduralResourcePatch(
        int patchId,
        ResourceType resourceType,
        IReadOnlyList<int> reserves,
        BuildingId? legacyStorageBuildingId = null)
    {
        int seed = Hero?.AppearanceSeed ?? 0;
        foreach (CityParcel parcel in _parcels.Values
                     .Where(candidate => candidate.IsUnlocked)
                     .OrderBy(candidate => NaturalResourceLayoutPlanner.ParcelScore(
                         seed,
                         patchId,
                         candidate.Id)))
        {
            HashSet<NaturalResourceUnitPosition> unavailable =
                UnavailableResourcePositions(parcel);
            IReadOnlyList<NaturalResourceUnitPosition>? positions =
                NaturalResourceLayoutPlanner.TryAllocate(
                    reserves.Count,
                    seed,
                    patchId,
                    unavailable);
            if (positions is null) continue;
            return new NaturalResourcePatch(
                patchId,
                parcel.Id,
                resourceType,
                reserves,
                legacyStorageBuildingId,
                positions);
        }
        throw new InvalidOperationException(
            $"No compact resource cells are available for patch {patchId}.");
    }

    private HashSet<NaturalResourceUnitPosition> UnavailableResourcePositions(
        CityParcel parcel)
    {
        var unavailable = new HashSet<NaturalResourceUnitPosition>();
        if (FoundingLayout.IsInitialParcel(parcel))
        {
            unavailable.Add(FoundingLayout.FounderLocalPosition);
        }
        foreach (NaturalResourcePatch patch in _naturalResourcePatches.Values)
        {
            if (patch.ParcelId != parcel.Id) continue;
            foreach (NaturalResourceUnitPosition position in patch.UnitPositions)
            {
                unavailable.Add(position);
            }
        }
        foreach (ParcelPlacement placement in _parcelPlacements.Values)
        {
            int parcelRow = placement.RowId.Value / ParcelGrid.ConstructionRowsPerParcel;
            if (parcelRow != parcel.LogicalRow) continue;
            int parcelStart = parcel.LogicalColumn * ParcelGrid.FrontageColumnsPerParcel;
            for (int column = placement.StartColumn;
                 column < placement.StartColumn + placement.FrontageColumns;
                 column++)
            {
                int localColumn = column - parcelStart;
                if (localColumn < 0 || localColumn >= ParcelGrid.FrontageColumnsPerParcel)
                {
                    continue;
                }
                unavailable.Add(new NaturalResourceUnitPosition(
                    placement.RowId.Value % ParcelGrid.ConstructionRowsPerParcel,
                    localColumn));
            }
        }
        foreach (CorridorReservation corridor in _corridorReservations.Values)
        {
            int parcelRow = corridor.RowId.Value / ParcelGrid.ConstructionRowsPerParcel;
            if (parcelRow != parcel.LogicalRow) continue;
            int parcelStart = parcel.LogicalColumn * ParcelGrid.FrontageColumnsPerParcel;
            for (int column = corridor.StartColumn;
                 column < corridor.EndColumnExclusive;
                 column++)
            {
                int localColumn = column - parcelStart;
                if (localColumn < 0 || localColumn >= ParcelGrid.FrontageColumnsPerParcel)
                {
                    continue;
                }
                unavailable.Add(new NaturalResourceUnitPosition(
                    corridor.RowId.Value % ParcelGrid.ConstructionRowsPerParcel,
                    localColumn));
            }
        }
        return unavailable;
    }

    private int NextGroundPatchId()
    {
        int max = 0;
        foreach (NaturalResourcePatch patch in _naturalResourcePatches.Values)
        {
            if (patch.Id > max) max = patch.Id;
        }
        // Keep clear of legacy Forest patch ids (100/101) and the
        // reserved range that <c>CityWorldController</c> uses for the
        // synthetic Forest ids. EG-1 ground patches start at 200.
        return Math.Max(max, 200) + 1;
    }

    internal void EnsureFoundingParcels()
    {
        // A fresh terrarium starts as one readable horizontal strip. Three
        // parcels provide 81 frontage cells: enough for the founding resources,
        // shelter and first cultivation site without presenting a mature city's
        // empty land on day one.
        const int columnCount = 3;
        const int rowCount = 1;
        for (int row = 0; row < rowCount; row++)
        {
            for (int column = 0; column < columnCount; column++)
            {
                var parcelId = new ParcelId(row * columnCount + column + 1);
                _parcels.TryAdd(
                    parcelId,
                    new CityParcel(parcelId, column, row, isUnlocked: true));
            }
        }
    }

    internal void RegisterNaturalResourcePatch(NaturalResourcePatch patch)
    {
        if (!_parcels.TryGetValue(patch.ParcelId, out CityParcel? parcel))
        {
            throw new InvalidOperationException(
                $"Natural resource patch {patch.Id} references unknown parcel {patch.ParcelId.Value}.");
        }
        for (int unitId = 0; unitId < patch.UnitPositions.Count; unitId++)
        {
            NaturalResourceUnitPosition position = patch.UnitPositions[unitId];
            ConstructionRowId rowId = position.GlobalRow(parcel);
            int column = position.GlobalFrontageColumn(parcel);
            foreach (NaturalResourcePatch existing in _naturalResourcePatches.Values)
            {
                if (!_parcels.TryGetValue(existing.ParcelId, out CityParcel? existingParcel))
                {
                    continue;
                }
                for (int existingUnitId = 0;
                     existingUnitId < existing.UnitPositions.Count;
                     existingUnitId++)
                {
                    NaturalResourceUnitPosition existingPosition =
                        existing.UnitPositions[existingUnitId];
                    if (existingPosition.GlobalRow(existingParcel) == rowId
                        && existingPosition.GlobalFrontageColumn(existingParcel) == column)
                    {
                        throw new InvalidOperationException(
                            $"Natural resource patch {patch.Id} overlaps patch {existing.Id}.");
                    }
                }
            }
        }
        if (!_naturalResourcePatches.TryAdd(patch.Id, patch))
        {
            throw new InvalidOperationException($"Natural resource patch id {patch.Id} already exists.");
        }
    }

    internal void RegisterParcelPlacement(ParcelPlacement placement)
    {
        if (!_parcels.TryGetValue(placement.ParcelId, out CityParcel? parcel)
            || !parcel.IsUnlocked)
        {
            throw new InvalidOperationException(
                $"Placement {placement.EntityId.Value} requires an unlocked parcel.");
        }
        for (int column = placement.StartColumn;
             column < placement.StartColumn + placement.FrontageColumns;
             column++)
        {
            if (!TryGetAvailableParcelForFrontageCell(placement.RowId, column, out _))
            {
                throw new InvalidOperationException(
                    $"Placement {placement.EntityId.Value} crosses unavailable territory.");
            }
            if (NaturalResourceOccupiesFrontageCell(placement.RowId, column))
            {
                throw new InvalidOperationException(
                    $"Placement {placement.EntityId.Value} overlaps a natural resource.");
            }
            foreach (CorridorReservation corridor in _corridorReservations.Values)
            {
                if (corridor.RowId == placement.RowId && corridor.ContainsColumn(column))
                {
                    throw new InvalidOperationException(
                        $"Placement {placement.EntityId.Value} overlaps protected corridor {corridor.Id}.");
                }
            }
        }
        foreach (ParcelPlacement existing in _parcelPlacements.Values)
        {
            if (placement.Overlaps(existing))
            {
                throw new InvalidOperationException(
                    $"Placement {placement.EntityId.Value} overlaps {existing.EntityId.Value}.");
            }
        }
        if (!_parcelPlacements.TryAdd(placement.EntityId, placement))
        {
            throw new InvalidOperationException(
                $"Placement for entity {placement.EntityId.Value} already exists.");
        }
    }

    internal ParcelPlacement? FindFirstAvailablePlacement(
        BuildingId entityId,
        string footprintProfileId)
    {
        IReadOnlyList<ConstructionLot> lots = AvailableConstructionLots();
        if (lots.Count == 0) return null;
        ConstructionLot lot = lots[0];
        return CreatePlacement(entityId, lot, footprintProfileId);
    }

    public IReadOnlyList<ConstructionLot> AvailableConstructionLots()
    {
        var lots = new List<ConstructionLot>();
        foreach (CityParcel parcel in _parcels.Values
                     .OrderBy(candidate => candidate.LogicalRow)
                     .ThenBy(candidate => candidate.LogicalColumn))
        {
            if (!parcel.IsUnlocked) continue;
            for (int lotRow = 0; lotRow < ParcelGrid.ConstructionRowsPerParcel; lotRow++)
            {
                ConstructionRowId rowId = ParcelGrid.ConstructionRow(
                    parcel.LogicalRow,
                    lotRow);
                int parcelStart = checked(
                    parcel.LogicalColumn * ParcelGrid.FrontageColumnsPerParcel);
                for (int localStart = 0;
                     localStart < ParcelGrid.FrontageColumnsPerParcel;
                     localStart++)
                {
                    int startColumn = checked(parcelStart + localStart);
                    var lot = new ConstructionLot(
                        parcel.Id,
                        parcel.LogicalColumn,
                        parcel.LogicalRow,
                        rowId,
                        startColumn,
                        BuildingReservation.MinimumFrontageColumns);
                    if (ConstructionLotState(lot) == FrontageCellState.Available)
                    {
                        lots.Add(lot);
                    }
                }
            }
        }
        return lots;
    }

    public FrontageCellState FrontageState(ConstructionRowId rowId, int frontageColumn)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(frontageColumn);
        if (!TryGetAvailableParcelForFrontageCell(rowId, frontageColumn, out _))
        {
            return FrontageCellState.Unavailable;
        }
        foreach (ParcelPlacement placement in _parcelPlacements.Values)
        {
            if (placement.RowId == rowId
                && placement.Reservation.ContainsColumn(frontageColumn))
            {
                return FrontageCellState.ReservedByBuilding;
            }
        }
        foreach (CorridorReservation corridor in _corridorReservations.Values)
        {
            if (corridor.RowId == rowId && corridor.ContainsColumn(frontageColumn))
            {
                return FrontageCellState.ReservedAsCorridor;
            }
        }
        return NaturalResourceOccupiesFrontageCell(rowId, frontageColumn)
            ? FrontageCellState.NaturalResource
            : FrontageCellState.Available;
    }

    public CorridorReservation? TryReserveCorridor(
        ConstructionRowId rowId,
        int startColumn,
        int frontageColumns = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(startColumn);
        if (frontageColumns <= 0) throw new ArgumentOutOfRangeException(nameof(frontageColumns));
        for (int column = startColumn; column < startColumn + frontageColumns; column++)
        {
            if (FrontageState(rowId, column) is not FrontageCellState.Available) return null;
        }
        var reservation = new CorridorReservation(
            _nextCorridorReservationId++,
            rowId,
            startColumn,
            frontageColumns);
        _corridorReservations.Add(reservation.Id, reservation);
        return reservation;
    }

    public bool ReleaseCorridor(int reservationId) =>
        _corridorReservations.Remove(reservationId);

    internal void RegisterCorridorReservation(CorridorReservation reservation)
    {
        for (int column = reservation.StartColumn;
             column < reservation.EndColumnExclusive;
             column++)
        {
            if (FrontageState(reservation.RowId, column) is not FrontageCellState.Available)
            {
                throw new InvalidOperationException(
                    $"Corridor reservation {reservation.Id} overlaps unavailable frontage.");
            }
        }
        if (!_corridorReservations.TryAdd(reservation.Id, reservation))
        {
            throw new InvalidOperationException(
                $"Corridor reservation {reservation.Id} already exists.");
        }
        _nextCorridorReservationId = Math.Max(
            _nextCorridorReservationId,
            reservation.Id + 1);
    }

    /// <summary>
    /// Returns Available only when every frontage cell in the candidate
    /// window can be reserved. Otherwise returns the first blocking state in
    /// deterministic column order so presentation can preview the same reason
    /// before the player confirms.
    /// </summary>
    public FrontageCellState ConstructionLotState(ConstructionLot lot)
    {
        for (int column = lot.StartColumn;
             column < lot.StartColumn + lot.FrontageColumns;
             column++)
        {
            FrontageCellState state = FrontageState(lot.RowId, column);
            if (state is not FrontageCellState.Available)
            {
                return state;
            }
        }
        return FrontageCellState.Available;
    }

    private bool TryGetAvailableParcelForFrontageCell(
        ConstructionRowId rowId,
        int frontageColumn,
        out CityParcel? parcel)
    {
        int parcelRow = rowId.Value / ParcelGrid.ConstructionRowsPerParcel;
        int parcelColumn = frontageColumn / ParcelGrid.FrontageColumnsPerParcel;
        parcel = _parcels.Values.FirstOrDefault(candidate =>
            candidate.LogicalRow == parcelRow
            && candidate.LogicalColumn == parcelColumn
            && candidate.IsUnlocked);
        return parcel is not null;
    }

    private ParcelPlacement CreatePlacement(
        BuildingId entityId,
        ConstructionLot lot,
        string footprintProfileId) =>
        new(
            entityId,
            lot.ParcelId,
            lot.RowId,
            lot.StartColumn,
            lot.FrontageColumns,
            BuildingReservation.RequiredDepthRows,
            BuildingReservation.MinimumFrontageColumns,
            leftExpansionColumns: 0,
            rightExpansionColumns: 0,
            lot.LotColumn,
            lot.LotRow,
            lotWidth: 1,
            lotHeight: 1,
            footprintProfileId,
            BuildingOrientation.South);

    // Architecture Hardening A6: these private helpers are `internal`
    // so the persistence assembly can replay a restore without
    // duplicating the city's mobilisation and placement logic. Domain
    // does not depend on Persistence; Persistence reaches them via
    // InternalsVisibleTo. They remain hidden from Presentation.
    internal bool NaturalResourceOccupiesFrontageCell(
        ConstructionRowId rowId,
        int frontageColumn)
    {
        foreach (NaturalResourcePatch patch in _naturalResourcePatches.Values)
        {
            if (!_parcels.TryGetValue(patch.ParcelId, out CityParcel? parcel)) continue;
            for (int unitId = 0; unitId < patch.UnitReserves.Count; unitId++)
            {
                if (patch.UnitReserves[unitId] <= 0) continue;
                NaturalResourceUnitPosition position = patch.UnitPositions[unitId];
                if (position.GlobalRow(parcel) == rowId
                    && position.GlobalFrontageColumn(parcel) == frontageColumn)
                {
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>
    /// Drains every natural resource patch to empty. The visual-regression
    /// fixture for the depleted world needs a city whose forests are gone; the
    /// patches themselves survive, because the macro view still indexes them
    /// spatially to lay out the parcel slots.
    ///
    /// <para>Lives here rather than in the controller because
    /// <see cref="NaturalResourcePatch.Gather"/> is <c>internal</c> on
    /// purpose — "no caller outside the domain can drain a patch directly".
    /// The controller used to loop over
    /// <see cref="NaturalResourcePatches"/> and call it anyway. Now the loop
    /// is on the inside, where that rule holds.</para>
    ///
    /// <para>Architecture Hardening A10 made this seam <c>internal</c>. The
    /// only legitimate callers are the visual-regression harness (via the
    /// controller's <c>DrainAllForestsForFixture</c> fixture method, which
    /// reaches here through the Godot assembly's
    /// <c>InternalsVisibleTo</c> grant) and the test assembly. Production
    /// scenes cannot drain the world just to take a screenshot.</para>
    /// </summary>
    internal void DrainAllNaturalResourcesForFixtures()
    {
        foreach (NaturalResourcePatch patch in _naturalResourcePatches.Values)
        {
            patch.Gather(int.MaxValue);
        }
    }

    /// <summary>Adds an already-constructed citizen to the city.</summary>
    /// <remarks>Public because admitting a citizen is a genuine domain
    /// command — onboarding, migration and the save migrations all issue it.
    /// It validates the id is free and throws otherwise, so the invariant is
    /// enforced by the method, not by its accessibility.</remarks>
    public void RegisterCitizen(Citizen citizen)
    {
        ArgumentNullException.ThrowIfNull(citizen);
        if (!_citizens.TryAdd(citizen.Id, citizen))
        {
            throw new InvalidOperationException($"Citizen id {citizen.Id.Value} already exists.");
        }
    }

    internal void RegisterBuilding(Building building, bool placeIfMissing = true)
    {
        ArgumentNullException.ThrowIfNull(building);
        if (!_buildings.TryAdd(building.Id, building))
        {
            throw new InvalidOperationException($"Building id {building.Id.Value} already exists.");
        }
        if (placeIfMissing
            && building.Kind != BuildingKind.Forest
            && !_parcelPlacements.ContainsKey(building.Id))
        {
            if (_parcels.Count == 0)
            {
                var parcelId = new ParcelId(1);
                _parcels.Add(parcelId, new CityParcel(parcelId, 0, 0, true));
            }
            ParcelPlacement? placement = FindFirstAvailablePlacement(
                building.Id,
                BuildingFootprintCatalog.ProfileIdFor(building.Kind));
            if (placement is null)
            {
                _buildings.Remove(building.Id);
                throw new InvalidOperationException(
                    $"No available parcel lot for building {building.Id.Value}.");
            }
            RegisterParcelPlacement(placement);
        }
    }

    internal void RegisterProject(ConstructionProject project)
    {
        ArgumentNullException.ThrowIfNull(project);
        if (_buildings.ContainsKey(project.Id) || _cultivationSites.ContainsKey(project.Id))
        {
            throw new InvalidOperationException(
                $"Project id {project.Id.Value} collides with an existing building.");
        }
        if (!_projects.TryAdd(project.Id, project))
        {
            throw new InvalidOperationException(
                $"Project id {project.Id.Value} already exists.");
        }
    }

    public ConstructionProject? GetProject(BuildingId projectId) =>
        _projects.TryGetValue(projectId, out var project) ? project : null;

    public CultivationSite? GetCultivationSite(BuildingId siteId) =>
        _cultivationSites.TryGetValue(siteId, out CultivationSite? site) ? site : null;

    internal void RegisterCultivationSite(CultivationSite site)
    {
        ArgumentNullException.ThrowIfNull(site);
        if (_buildings.ContainsKey(site.Id) || _projects.ContainsKey(site.Id)
            || !_cultivationSites.TryAdd(site.Id, site))
        {
            throw new InvalidOperationException(
                $"Cultivation Site id {site.Id.Value} collides with another entity.");
        }
    }

    /// <summary>True when at least one citizen is assigned to a project or building as a worker.</summary>
    internal bool HasAnyWorkAssignment()
    {
        foreach (var citizen in _citizens.Values)
        {
            if (citizen.CurrentAssignment.HasValue) return true;
        }
        return false;
    }

    /// <summary>
    /// True once at least one Basic Shelter (BuildingKind.Home) has been
    /// completed. The configured workday
    /// (<see cref="GameClock.WorkdayStartTick"/>–<see cref="GameClock.WorkdayEndTick"/>)
    /// is suspended until the founding camp consolidates into a permanent
    /// shelter: solo-survival construction and gathering proceed at any time
    /// of day, and only after the first Home registers does the 08:00–16:00
    /// labour window apply to subsequent buildings and projects. See
    /// docs/systems/city-and-territory.md — the founding
    /// camp is manual survival labour, not city labour, so a freshly authored
    /// city whose clock starts at midnight can still build its first shelter
    /// before the first dawn.
    /// </summary>
    internal bool HasCompletedFirstShelter()
    {
        foreach (var building in _buildings.Values)
        {
            if (building.Kind == BuildingKind.Home) return true;
        }
        return false;
    }

    /// <summary>
    /// Founding camp bypass: while no Basic Shelter exists, every tick is a
    /// labour tick regardless of <see cref="GameClock.IsDaytime"/>. The
    /// configured workday (08:00–16:00) only governs the city phase that begins
    /// once the founder has built the first Home.
    ///
    /// <para>
    /// Every labour gate must read this, not <see cref="GameClock.IsDaytime"/>
    /// directly. The rule used to live only in the per-tick simulation while
    /// mobilisation and arrival kept their own daytime checks, so authorising the
    /// founding site after 16:00 assigned the founder and then parked them at
    /// home: the project sat on <see cref="ConstructionStopCause.WorkersInTransit"/>
    /// and never progressed.
    /// </para>
    /// </summary>
    /// <remarks>Public because it is a pure query the city status panel
    /// displays ("Labor: Active"). Reading whether the city is working
    /// changes nothing; there is no invariant for <c>internal</c> to protect
    /// here, and it only looked protected while the domain and the HUD shared
    /// one assembly.</remarks>
    public bool IsLaborTime() => GameClock.IsDaytime(_tick) || !HasCompletedFirstShelter();

    private static bool ContainsControlCharacter(string value)
    {
        foreach (char character in value)
        {
            if (char.IsControl(character)) return true;
        }
        return false;
    }

    private static int StableAppearanceSeed(string name, LineageId lineage)
    {
        uint hash = 2166136261;
        foreach (char character in name)
        {
            hash = (hash ^ character) * 16777619;
        }
        foreach (char character in lineage.Value)
        {
            hash = (hash ^ character) * 16777619;
        }
        return (int)(hash & int.MaxValue);
    }

    public Citizen? GetCitizen(CitizenId id) =>
        _citizens.TryGetValue(id, out var citizen) ? citizen : null;

    public Building? GetBuilding(BuildingId id) =>
        _buildings.TryGetValue(id, out var building) ? building : null;

    /// <summary>
    /// Edible stock available to the opening: stored Food plus gathered Wild
    /// Food. The latter is intentionally edible and seed-capable; otherwise
    /// the proposal's eight-unit starting horizon would be decorative.
    /// </summary>
    public int FoodStock
    {
        get
        {
            return _resources.Total(ResourceType.Food)
                + _resources.Total(ResourceType.WildFood);
        }
    }

    /// <summary>Aggregate food capacity across every Farm-kind building.</summary>
    public int MaxFoodStock
    {
        get
        {
            int total = 0;
            foreach (var b in _buildings.Values)
            {
                if (b.Kind == BuildingKind.Farm) total += b.StorageCapacity;
            }
            return total;
        }
    }

    /// <summary>
    /// Total wood available across every Forest-kind building.
    /// Wood lives on each Forest's <see cref="Building.Stock"/>
    /// after the hero gathers it from the Forest's
    /// <see cref="Building.WoodReserve"/>.
    /// </summary>
    public int TotalWood
    {
        get
        {
            return _resources.Total(ResourceType.Wood);
        }
    }

    /// <summary>
    /// Total wood still waiting to be gathered across every Forest.
    /// </summary>
    public int TotalWoodReserve
    {
        get
        {
            int total = 0;
            foreach (NaturalResourcePatch patch in _naturalResourcePatches.Values)
            {
                if (patch.ResourceType == ResourceType.Wood) total += patch.TotalReserve;
            }
            return total;
        }
    }

    /// <summary>
    /// Adds food across Farm-kind buildings in deterministic insertion
    /// order until capacity absorbs the request. Returns the amount
    /// actually deposited.
    /// </summary>
    public int DepositFood(int amount)
    {
        return _resources.Deposit(ResourceType.Food, amount);
    }

    /// <summary>
    /// Atomically removes <paramref name="amount"/> edible stock. Stored Food
    /// is used first, then gathered Wild Food; a failed request changes
    /// neither pool.
    /// </summary>
    public bool TryConsumeFood(int amount)
    {
        int edibleAvailable = _resources.Available(ResourceType.Food)
            + _resources.Available(ResourceType.WildFood);
        if (amount < 0 || edibleAvailable < amount) return false;
        int storedFood = _resources.Available(ResourceType.Food);
        int foodTake = Math.Min(amount, storedFood);
        if (foodTake > 0 && !_resources.TryConsume(ResourceType.Food, foodTake))
        {
            return false;
        }
        int wildTake = amount - foodTake;
        return wildTake <= 0 || _resources.TryConsume(ResourceType.WildFood, wildTake);
    }

    public int DailyFoodRation => Upkeep.FoodPerResidentPerDay(_citizens.Count);

    public int? TicksUntilFirstHarvest
    {
        get
        {
            foreach (CultivationSite site in _cultivationSites.Values)
            {
                return site.State switch
                {
                    CultivationPlotState.Prepared => CultivationRules.GrowthTicks,
                    CultivationPlotState.Sown or CultivationPlotState.Growing =>
                        Math.Max(0, site.ReadyAtTick.GetValueOrDefault() - _tick),
                    CultivationPlotState.Ready => 0,
                    _ => null,
                };
            }
            return null;
        }
    }

    public int FoodHorizonDays => DailyFoodRation <= 0
        ? 0
        : FoodStock / DailyFoodRation;

    public int ProtectedFoodTarget
    {
        get
        {
            int daysUntilHarvest = TicksUntilFirstHarvest is int ticks
                ? (int)Math.Ceiling(ticks / (double)GameClock.TicksPerInGameDay)
                : 0;
            int expeditionFood = 0;
            foreach (ResourceReservation reservation in _resources.Reservations)
            {
                if (reservation.Owner.Kind == ResourceReservationOwnerKind.Expedition
                    && reservation.Resource is ResourceType.Food or ResourceType.WildFood)
                {
                    expeditionFood += reservation.Amount;
                }
            }
            int plannedExpeditionFood = TicksUntilFirstHarvest.HasValue
                ? CultivationRules.PlannedWoodExpeditionFoodSupply
                : 0;
            return DailyFoodRation * (daysUntilHarvest + 1)
                + Math.Max(expeditionFood, plannedExpeditionFood);
        }
    }

    /// <summary>
    /// Returns the first building in the world. Convenience helper
    /// for the prototype: presentation code can default to it when
    /// only one building is in focus.
    /// </summary>
    public Building PrimaryBuilding
    {
        get
        {
            foreach (var building in _buildings.Values)
            {
                return building;
            }
            throw new InvalidOperationException("City world has no building.");
        }
    }

    /// <summary>
    /// Total stock of the given resource across every building that
    /// produces it. Used by the recipe drawdown path to gate
    /// construction authorisation and operating consumption. Iron
    /// is summed from the dedicated <see cref="Building.IronStock"/>
    /// reserve, not from the produced-resource <see cref="Building.Stock"/>.
    /// </summary>
    public int TotalStockOf(ResourceType type)
    {
        return _resources.Total(type);
    }

    /// <summary>
    /// Consumes the requested amount of the resource across every
    /// building that produces it, in insertion order, draining each
    /// up to its stock. Returns <c>false</c> when the city does not
    /// hold enough to satisfy the request; the city is left untouched
    /// on failure (transactional).
    /// </summary>
    public bool TryConsumeResource(ResourceType type, int amount)
    {
        return _resources.TryConsume(type, amount);
    }

    /// <summary>
    /// Consumes the per-tick operating recipe inputs for the given
    /// building. Returns the first missing <see cref="ResourceType"/>
    /// on failure (transactional: no partial drawdown is left
    /// applied). Returns <c>null</c> on success.
    /// </summary>
    private ResourceType? TryConsumeOperatingInputs(Building building, Recipe recipe)
    {
        return _resources.TryConsume(recipe.RequiredInputs, out ResourceType? missing)
            ? null
            : missing;
    }

    /// <summary>
    /// Returns the most recent <see cref="WorldEvent"/> whose
    /// typed subject matches the building identity, or <c>null</c> when none
    /// exists. Used to wire
    /// <see cref="WorldEvent.CauseEventId"/> for causal chains; the
    /// resource filter is intentionally unused here so a blocked
    /// event can still reference the last successful production tick.
    /// </summary>
    public WorldEvent? FindCauseEvent(Building? building = null, ResourceType? resource = null)
    {
        _ = resource; // accepted for future use; not consulted today.
        var events = _log.Events;
        for (int i = events.Count - 1; i >= 0; i--)
        {
            var evt = events[i];
            if (building is not null
                && (evt.Subject.Kind != WorldEventSubjectKind.Building
                    || evt.Subject.EntityId != building.Id.Value)) continue;
            return evt;
        }
        return null;
    }

    /// <summary>
    /// Drains wood from a Forest's remaining reserve and credits it
    /// to the forest's Stock (which the construction recipe gate then
    /// consumes). Returns the amount actually gathered, which may be
    /// less than <paramref name="amount"/> when the reserve runs dry
    /// or the storage capacity is full. Records a
    /// <see cref="WorldEventKind.StockProduced"/> event so the offline
    /// report can surface the gathering activity.
    ///
    /// <para><b>Fixture seam, not a gameplay path.</b> This predates the
    /// forestry gate and does <em>not</em> check
    /// <see cref="ToolKind.PrimitiveAxe"/>, so it can drain mature-tree Wood
    /// that <see cref="TryGatherFromPatch"/> would refuse — contradicting the
    /// cross-domain invariant that mature-tree Wood requires a persisted
    /// forestry capability. It is deliberately <c>internal</c> so no scene,
    /// panel or controller can reach it; the assembly exposes internals to the
    /// test project, which uses this as the cheap way to stock a fixture world.
    /// Gameplay must go through <see cref="TryGatherFromPatch"/>.</para>
    /// </summary>
    internal int GatherWood(BuildingId forestId, int amount)
    {
        return GatherWood(forestId, unitId: null, amount: amount);
    }

    /// <inheritdoc cref="GatherWood(BuildingId, int)"/>
    internal int GatherWood(BuildingId forestId, int? unitId, int amount)
    {
        if (amount <= 0) return 0;
        Citizen? hero = Hero;
        if (hero is null || !hero.IsAvailable)
        {
            return 0;
        }
        if (!_buildings.TryGetValue(forestId, out var forest)) return 0;
        if (forest.Kind != BuildingKind.Forest) return 0;
        int gathered;
        if (_naturalResourcePatches.TryGetValue(
            forestId.Value,
            out NaturalResourcePatch? patch))
        {
            int drained = unitId.HasValue
                ? patch.GatherUnit(unitId.Value, amount)
                : patch.Gather(amount);
            forest.RestoreWoodUnits(patch.UnitReserves);
            gathered = _resources.DepositToCityInventory(
                ResourceType.Wood,
                drained);
        }
        else
        {
            gathered = unitId.HasValue
                ? forest.GatherWoodUnit(unitId.Value, amount)
                : forest.GatherWood(amount);
        }
        if (gathered > 0)
        {
            if (unitId.HasValue)
            {
                hero.VisitResource(
                    forestId,
                    unitId.Value,
                    ResourcePositionIndex(forestId, unitId.Value));
            }
            WorldEventId? cause = FindCauseEvent(forest)?.Id;
            _log.Record(_tick, WorldEventKind.StockProduced,
                WorldEventSubject.Building(forest.Id, forest.DisplayName), gathered, cause);
            RaiseBuildingChanged(forestId);
            EnsureFoundingShelterContributor();
        }
        return gathered;
    }


    /// <summary>
    /// Who is doing this piece of work — gathering it, sowing it, harvesting it. A named
    /// citizen wins; with nobody named the
    /// founder answers.
    /// </summary>
    /// <remarks>
    /// The fallback is a convenience a city of one is entitled to — when there is only
    /// one pair of hands, asking which pair is noise — and it is deliberately not a
    /// privilege: DEC-0037 settles that the founder is authorial, not special. Once the
    /// city holds more than one person, selection is meant to come before the action
    /// rather than the founder being assumed (issue #90), and this parameter is what
    /// lets the caller say so. A citizen who is not in this city resolves to nothing
    /// rather than silently falling back to the founder: acting as somebody else
    /// because the person asked for was unknown is worse than refusing.
    /// </remarks>
    private Citizen? ResolveWorker(CitizenId? worker) =>
        worker is CitizenId requested
            ? (_citizens.TryGetValue(requested, out Citizen? named) ? named : null)
            : Hero;

    /// <summary>
    /// EG-1 generalised gather. Drains up to <paramref name="amount"/>
    /// units from the named <see cref="NaturalResourcePatch"/> and
    /// credits them to the city inventory under the patch's own
    /// <see cref="NaturalResourcePatch.ResourceType"/>. Returns the
    /// amount actually gathered (0 if the patch is depleted, the hero
    /// is unavailable, or the city inventory is full under the
    /// carrying cap). When the patch is the legacy Forest
    /// (<see cref="NaturalResourcePatch.LegacyStorageBuildingId"/>
    /// pointing at a <see cref="BuildingKind.Forest"/>), the Forest's
    /// mirrored WoodUnitReserves stay in sync with the patch so the
    /// legacy building entity never lies about its remaining wood.
    /// </summary>
    public NaturalResourceGatherResult NaturalResourceGatherAvailability(
        int patchId,
        int? unitId,
        CitizenId? gatherer = null)
    {
        Citizen? hero = ResolveWorker(gatherer);
        if (hero is null || !hero.IsAvailable)
        {
            return new NaturalResourceGatherResult(
                NaturalResourceGatherOutcome.WorkerUnavailable);
        }
        if (!_naturalResourcePatches.TryGetValue(patchId, out NaturalResourcePatch? patch))
        {
            return new NaturalResourceGatherResult(
                NaturalResourceGatherOutcome.NodeUnavailable);
        }
        if (unitId is int requestedUnit
            && (requestedUnit < 0
                || requestedUnit >= patch.UnitReserves.Count
                || patch.UnitReserves[requestedUnit] <= 0))
        {
            return new NaturalResourceGatherResult(
                NaturalResourceGatherOutcome.NodeUnavailable);
        }
        if (patch.TotalReserve <= 0)
        {
            return new NaturalResourceGatherResult(
                NaturalResourceGatherOutcome.NodeUnavailable);
        }
        if (patch.ResourceType == ResourceType.Wood
            && !HasTool(ToolKind.PrimitiveAxe))
        {
            return new NaturalResourceGatherResult(
                NaturalResourceGatherOutcome.MissingRequiredTool,
                RequiredTool: ToolKind.PrimitiveAxe);
        }

        if (IsCarriedGroundResource(patch.ResourceType))
        {
            int headroom = AvailableGroundGatherCapacity();
            if (headroom <= 0)
            {
                return new NaturalResourceGatherResult(
                    NaturalResourceGatherOutcome.StorageFull);
            }
        }

        return new NaturalResourceGatherResult(NaturalResourceGatherOutcome.Available);
    }

    /// <summary>
    /// The gather the hero is working on right now, if any. Read by the surfaces that
    /// draw progress; nothing in the domain consults it to decide anything.
    /// </summary>
    public GatheringTask? GatheringTaskFor(CitizenId citizenId) =>
        _gatheringTasks.TryGetValue(citizenId, out GatheringTask? task) ? task : null;

    /// <summary>Every gather in progress. Ordered by citizen id so a save is stable.</summary>
    public IReadOnlyCollection<GatheringTask> GatheringTasks => _gatheringTasks.Values;

    /// <summary>Raised when a gather starts, advances a step, finishes or is called off.</summary>
    public event EventHandler<GatheringChangedEventArgs>? GatheringChanged;

    /// <summary>
    /// Orders the hero to work a resource unit. The order is accepted or refused here
    /// and nowhere else: the view used to call the gather itself, on arrival, with the
    /// amount written at the call site.
    /// </summary>
    /// <remarks>
    /// Everything that would refuse the gather is checked now rather than on
    /// completion, so a citizen never spends half an hour of work to be told the store
    /// was full — with one honest exception, which is that the store can fill while
    /// they work. That case is reported when it happens, and the work is not silently
    /// discarded: the unit keeps what was never taken.
    /// </remarks>
    public GatheringStartResult TryStartGathering(
        int patchId,
        int unitId,
        int amount,
        CitizenId? gatherer = null)
    {
        if (amount <= 0 || amount > GatheringRules.MaximumAmountPerOrder)
        {
            return new GatheringStartResult(GatheringStartOutcome.AmountRefused);
        }
        if (ResolveWorker(gatherer) is not Citizen hero)
        {
            return new GatheringStartResult(GatheringStartOutcome.CitizenUnavailable);
        }
        if (_gatheringTasks.ContainsKey(hero.Id))
        {
            return new GatheringStartResult(GatheringStartOutcome.CitizenCommitted);
        }
        NaturalResourceGatherResult availability =
            NaturalResourceGatherAvailability(patchId, unitId, gatherer);
        if (!availability.CanGather)
        {
            // The refusal keeps its reason. Collapsing every one of them into "that node
            // is unavailable" told a player who was only missing an axe to go and look at
            // the tree.
            return new GatheringStartResult(
                availability.Outcome switch
                {
                    NaturalResourceGatherOutcome.StorageFull =>
                        GatheringStartOutcome.StorageFull,
                    NaturalResourceGatherOutcome.MissingRequiredTool =>
                        GatheringStartOutcome.MissingTool,
                    NaturalResourceGatherOutcome.WorkerUnavailable =>
                        GatheringStartOutcome.CitizenUnavailable,
                    _ => GatheringStartOutcome.NodeUnavailable,
                },
                TargetAmount: 0,
                availability.RequiredTool);
        }
        if (!hero.TryCommitToGathering(patchId))
        {
            return new GatheringStartResult(GatheringStartOutcome.CitizenCommitted);
        }

        var task = new GatheringTask(hero.Id, patchId, unitId, amount, _tick);
        _gatheringTasks[hero.Id] = task;
        RaiseGatheringChanged(task, GatheringChangeKind.Started);
        return new GatheringStartResult(GatheringStartOutcome.Started, amount);
    }

    /// <summary>Calls off a gather in progress. The work done is simply lost.</summary>
    public bool TryCancelGathering(CitizenId citizenId)
    {
        if (!_gatheringTasks.TryGetValue(citizenId, out GatheringTask? task)) return false;
        _gatheringTasks.Remove(citizenId);
        if (_citizens.TryGetValue(citizenId, out Citizen? citizen))
        {
            citizen.ReleaseGathering(task.PatchId);
        }
        RaiseGatheringChanged(task, GatheringChangeKind.Cancelled);
        return true;
    }

    /// <summary>
    /// Ends the gather of someone who has just left through the gate (#92).
    /// </summary>
    /// <remarks>
    /// Cancelled, not frozen: a gather is a single visit, and nobody is at the tree
    /// any more. The work done is lost, exactly as when the player calls it off, and
    /// the chronicle says so because the player did not ask for it in so many words.
    /// A construction contributor is the opposite case and keeps their place: the
    /// project only counts people at the worksite, so it simply has one hand less
    /// until they are back and their standing order sends them there again.
    /// </remarks>
    private void AbandonGatheringToDepart(Citizen member)
    {
        if (!_gatheringTasks.TryGetValue(member.Id, out GatheringTask? task)) return;
        ResourceType resource = _naturalResourcePatches.TryGetValue(
            task.PatchId,
            out NaturalResourcePatch? patch)
            ? patch.ResourceType
            : ResourceType.Wood;
        if (!TryCancelGathering(member.Id)) return;
        _log.Record(
            _tick,
            WorldEventKind.GatheringAbandoned,
            WorldEventSubject.Citizen(member.Id, member.Name),
            (int)resource);
    }

    /// <summary>
    /// Charges work to every gather in progress and resolves the ones that finish.
    /// </summary>
    /// <remarks>
    /// Takes a batch for the same reason the expedition walk does: a world caught up
    /// offline has to finish exactly the gathers a live session would have finished,
    /// and in the same order.
    /// </remarks>
    private void AdvanceGathering(int tickCount = 1)
    {
        if (_gatheringTasks.Count == 0 || tickCount <= 0) return;
        List<GatheringTask>? finished = null;
        List<GatheringTask>? orphaned = null;
        foreach (GatheringTask task in _gatheringTasks.Values)
        {
            // Work is something a person does. A task whose gatherer is gone, or is
            // committed to something else, has nobody doing it and must not finish on
            // its own (#92). Departure already cancels it; this keeps any other path
            // — a restored save, a future command — from crediting the store anyway.
            if (!_citizens.TryGetValue(task.CitizenId, out Citizen? gatherer)
                || gatherer.Commitment.Kind != CitizenCommitmentKind.Gathering
                || gatherer.Commitment.EntityId != task.PatchId)
            {
                (orphaned ??= new List<GatheringTask>()).Add(task);
                continue;
            }
            task.AddWork(tickCount);
            if (task.IsComplete) (finished ??= new List<GatheringTask>()).Add(task);
            else RaiseGatheringChanged(task, GatheringChangeKind.Advanced);
        }
        if (orphaned is not null)
        {
            foreach (GatheringTask task in orphaned) TryCancelGathering(task.CitizenId);
        }
        if (finished is null) return;
        foreach (GatheringTask task in finished)
        {
            _gatheringTasks.Remove(task.CitizenId);
            if (_citizens.TryGetValue(task.CitizenId, out Citizen? citizen))
            {
                citizen.ReleaseGathering(task.PatchId);
            }
            // The work is done, so now the unit is drained and the store credited. The
            // amount is a consequence of the work, not a number the caller chose.
            NaturalResourceGatherResult result =
                TryGatherFromPatch(task.PatchId, task.UnitId, task.TargetAmount);
            RaiseGatheringChanged(
                task,
                result.IsSuccess
                    ? GatheringChangeKind.Completed
                    : GatheringChangeKind.Refused,
                result);
        }
    }

    private void RaiseGatheringChanged(
        GatheringTask task,
        GatheringChangeKind change,
        NaturalResourceGatherResult? result = null) =>
        GatheringChanged?.Invoke(
            this,
            new GatheringChangedEventArgs(task, change, result));

    public NaturalResourceGatherResult TryGatherFromPatch(
        int patchId,
        int? unitId,
        int amount,
        CitizenId? gatherer = null)
    {
        if (amount <= 0)
        {
            return new NaturalResourceGatherResult(
                NaturalResourceGatherOutcome.NodeUnavailable);
        }
        NaturalResourceGatherResult availability =
            NaturalResourceGatherAvailability(patchId, unitId, gatherer);
        if (!availability.CanGather) return availability;
        NaturalResourcePatch patch = _naturalResourcePatches[patchId];
        Citizen hero = ResolveWorker(gatherer)!;

        int requested = amount;
        if (IsCarriedGroundResource(patch.ResourceType))
        {
            int headroom = AvailableGroundGatherCapacity();
            requested = Math.Min(requested, headroom);
        }

        int drained = unitId.HasValue
            ? patch.GatherUnit(unitId.Value, requested)
            : patch.Gather(requested);

        if (drained <= 0)
        {
            return new NaturalResourceGatherResult(
                NaturalResourceGatherOutcome.NodeUnavailable);
        }

        // Legacy mirror: the Forest building keeps WoodUnitReserves for
        // any caller that still reads it (recipe gate, visual regressions).
        if (patch.LegacyStorageBuildingId is BuildingId buildingId
            && _buildings.TryGetValue(buildingId, out var legacyBuilding)
            && legacyBuilding.Kind == BuildingKind.Forest)
        {
            legacyBuilding.RestoreWoodUnits(patch.UnitReserves);
        }

        int gathered = _resources.DepositToCityInventory(patch.ResourceType, drained);

        if (gathered > 0)
        {
            if (unitId.HasValue)
            {
                hero.VisitResource(
                    patchId,
                    unitId.Value,
                    GroundResourcePositionIndex(patchId, unitId.Value));
            }
            _log.Record(_tick, WorldEventKind.StockProduced,
                WorldEventSubject.Patch(patch.Id, patch.ResourceType.ToString()),
                gathered);
            RaisePatchChanged(patchId);
        }
        return gathered > 0
            ? new NaturalResourceGatherResult(
                NaturalResourceGatherOutcome.Gathered,
                gathered)
            : new NaturalResourceGatherResult(
                NaturalResourceGatherOutcome.StorageFull);
    }

    public int GatherFromPatch(int patchId, int? unitId, int amount) =>
        TryGatherFromPatch(patchId, unitId, amount).GatheredAmount;

    private static bool IsCarriedGroundResource(ResourceType type)
    {
        foreach (ResourceType carried in CarriedGroundResourceTypes)
        {
            if (carried == type) return true;
        }
        return false;
    }

    private int GroundResourcePositionIndex(int patchId, int unitId)
    {
        // Linear index over ground patches by their natural-order id,
        // independent of Forest-specific bookkeeping. The macro view
        // uses this to remember where the hero last picked from; the
        // exact pixel offset is recovered from the snapshot.
        int positionIndex = 0;
        foreach (NaturalResourcePatch patch in _naturalResourcePatches.Values)
        {
            if (patch.Id == patchId)
            {
                return positionIndex + unitId;
            }
            positionIndex += patch.UnitReserves.Count;
        }
        return Math.Max(0, unitId);
    }

    private void RaisePatchChanged(int patchId)
    {
        PatchChanged?.Invoke(this, new PatchChangedEventArgs(patchId));
    }

    /// <summary>
    /// Raised whenever a <see cref="NaturalResourcePatch"/>'s
    /// <see cref="NaturalResourcePatch.UnitReserves"/> change so the
    /// presentation layer can refresh the ground-resource overlay.
    /// </summary>
    public event EventHandler<PatchChangedEventArgs>? PatchChanged;

    internal int ResourcePositionIndex(BuildingId forestId, int unitId)
    {
        int positionIndex = 0;
        foreach (Building building in _buildings.Values)
        {
            if (building.Kind != BuildingKind.Forest) continue;
            if (building.Id == forestId)
            {
                return positionIndex + unitId;
            }
            positionIndex += building.WoodUnitReserves.Count;
        }
        return Math.Max(0, unitId);
    }

    /// <summary>
    /// Returns the citizens that are not currently assigned to any
    /// building, in deterministic insertion order. The presentation
    /// layer uses this to populate the assignment panel.
    /// </summary>
    public IReadOnlyList<Citizen> AvailableCitizens()
    {
        var list = new List<Citizen>();
        foreach (var citizen in _citizens.Values)
        {
            if (citizen.IsAvailable)
            {
                list.Add(citizen);
            }
        }
        return list;
    }

    /// <summary>
    /// Same set as <see cref="AvailableCitizens"/>, sorted by
    /// <see cref="Citizen.Name"/> ascending so the assignment panel
    /// has a stable, deterministic order. The named "by priority"
    /// variant that previously lived here read
    /// <see cref="Building.Priority"/> but discarded the value and
    /// sorted by name anyway; both the field and the misleading
    /// method have been retired in #53.
    /// </summary>
    public IReadOnlyList<Citizen> AvailableCitizensSortedByName()
    {
        var list = new List<Citizen>(AvailableCitizens());
        list.Sort((a, b) => string.Compare(a.Name, b.Name, System.StringComparison.Ordinal));
        return list;
    }

    /// <summary>
    /// Attempts to assign a citizen to a building. The domain
    /// validates the operation end-to-end: the building must exist,
    /// the citizen must exist, the citizen must not already be
    /// assigned elsewhere, and the building must have spare worker
    /// capacity.
    /// </summary>
    public AssignmentResult TryAssignCitizen(BuildingId buildingId, CitizenId citizenId)
        => _assignments.AssignToBuilding(buildingId, citizenId, _tick);

    /// <summary>
    /// Attempts to remove a citizen from a building.
    /// </summary>
    public AssignmentResult TryUnassignCitizen(BuildingId buildingId, CitizenId citizenId)
        => _assignments.UnassignFromBuilding(buildingId, citizenId);

    /// <summary>
    /// Unassigns the citizens who have physically arrived at the building. Used
    /// by the auto-release watch when a building has been at max stock
    /// long enough to rule out a brief production peak. Citizens still
    /// travelling retain their commitment until they arrive; another
    /// worker finishing a batch must not cancel their journey.
    /// </summary>
    private void ReleaseAssignedWorkers(Building building) =>
        _assignments.PauseArrivedWorkers(building, _tick);

    /// <summary>
    /// Attempts to assign a citizen to a worksite. The id is shared
    /// with the future building so <see cref="Citizen.CurrentAssignment"/>
    /// remains a plain <see cref="BuildingId"/>?>.
    /// </summary>
    public AssignmentResult TryAssignToProject(BuildingId projectId, CitizenId citizenId)
        => _assignments.AssignToProject(projectId, citizenId, _tick);

    public AssignmentResult TryUnassignFromProject(BuildingId projectId, CitizenId citizenId)
        => _assignments.UnassignFromProject(projectId, citizenId);

    /// <summary>
    /// Authorises the first worksite — the Basic Shelter. The id is
    /// the next reserved <see cref="BuildingId"/>, distinct from any
    /// existing building or citizen.
    /// </summary>
    public ConstructionAuthorizationResult TryAuthorizeBasicShelter()
        => TryAuthorizeConstruction(ConstructionKind.BasicShelter);

    /// <summary>
    /// Authorises one worksite at a time. Productive buildings become
    /// available after the founding shelter exists; every kind uses
    /// the same phased progress model with its own work requirement.
    /// Material cost is debited up-front as a deposit; the remainder
    /// is drained one unit per work interval while the project is
    /// active. On cancellation, inputs already consumed remain spent;
    /// the recorded remainder was never debited and is simply discarded.
    /// </summary>
    public ConstructionAuthorizationResult TryAuthorizeConstruction(
        ConstructionKind kind,
        ConstructionLot? selectedLot = null)
    {
        if (Hero is null)
        {
            return ConstructionAuthorizationResult.Fail(ConstructionAuthorizationOutcome.NoHero);
        }
        if (_projects.Count > 0)
        {
            return ConstructionAuthorizationResult.Fail(ConstructionAuthorizationOutcome.AlreadyAuthorized);
        }
        bool hasHome = false;
        bool isFoundingConstruction = kind is ConstructionKind.BasicShelter or ConstructionKind.FoundingSite;
        foreach (var building in _buildings.Values)
        {
            if (kind == ConstructionKind.TownHall && building.Kind == BuildingKind.TownHall)
            {
                return ConstructionAuthorizationResult.Fail(
                    ConstructionAuthorizationOutcome.BuildingAlreadyBuilt);
            }
            if (building.Kind == BuildingKind.Home)
            {
                hasHome = true;
                if (isFoundingConstruction)
                {
                    return ConstructionAuthorizationResult.Fail(ConstructionAuthorizationOutcome.HomeAlreadyBuilt);
                }
            }
        }
        if (kind == ConstructionKind.CultivationSite
            && _cultivationSites.Count > 0)
        {
            return ConstructionAuthorizationResult.Fail(
                ConstructionAuthorizationOutcome.BuildingAlreadyBuilt);
        }
        if (isFoundingConstruction && _citizens.Count > 1)
        {
            return ConstructionAuthorizationResult.Fail(ConstructionAuthorizationOutcome.WorldNotEmpty);
        }
        if (!isFoundingConstruction && !hasHome)
        {
            return ConstructionAuthorizationResult.Fail(ConstructionAuthorizationOutcome.HomeRequired);
        }

        var projectId = NextAvailableProjectId();
        string footprintProfileId = BuildingFootprintCatalog.ProfileIdFor(kind);
        ParcelPlacement? placement = selectedLot.HasValue
            && AvailableConstructionLots().Contains(selectedLot.Value)
                ? CreatePlacement(projectId, selectedLot.Value, footprintProfileId)
                : selectedLot.HasValue
                    ? null
                    : FindFirstAvailablePlacement(projectId, footprintProfileId);
        if (placement is null)
        {
            return ConstructionAuthorizationResult.Fail(
                ConstructionAuthorizationOutcome.NoAvailableLot);
        }

        // Recipe gate: Founding Site modules pay their full bounded cost before
        // labour begins so the sole founder is never committed to a phase while
        // still needing to gather its inputs. Legacy buildings retain the 25%
        // deposit plus interval drawdown.
        // (deposit = ceil(total * 0.25)) or the authorisation fails
        // and the city state is unchanged.
        var recipe = Recipes.ConstructionRecipeFor(kind);
        if (recipe is not null && recipe.RequiredInputs.Count > 0)
        {
            var deposits = new List<RecipeInput>();
            foreach (var input in recipe.RequiredInputs)
            {
                int deposit = kind is ConstructionKind.FoundingSite
                    or ConstructionKind.CultivationSite
                    ? input.Amount
                    : ConstructionRules.DepositOf(input.Amount);
                if (deposit > 0) deposits.Add(new RecipeInput(input.Resource, deposit));
            }
            if (TryConsumeResources(deposits) is not null)
            {
                return ConstructionAuthorizationResult.Fail(ConstructionAuthorizationOutcome.MissingMaterials);
            }
        }

        var project = new ConstructionProject(
            id: projectId,
            kind: kind,
            displayName: ConstructionRules.DisplayNameFor(kind),
            requiredWork: ConstructionRules.RequiredWorkFor(kind),
            workerCapacity: kind == ConstructionKind.CultivationSite
                ? CultivationRules.WorkerCapacity
                : ConstructionRules.WorkerCapacity,
            enabled: true)
        {
            StopCause = ConstructionStopCause.NoWorkers,
        };
        if (kind == ConstructionKind.FoundingSite)
        {
            project.BeginFoundingModule(
                FoundingSiteModule.Campfire,
                _tick,
                FoundingSiteRules.InputsFor(FoundingSiteModule.Campfire));
        }
        // Seed the remaining-inputs list from the recipe. Each entry
        // starts at the post-deposit remainder; the simulation drains
        // it 1 unit per work interval.
        if (kind is not (ConstructionKind.FoundingSite or ConstructionKind.CultivationSite)
            && recipe is not null && recipe.RequiredInputs.Count > 0)
        {
            var remaining = new List<RecipeInput>();
            foreach (var input in recipe.RequiredInputs)
            {
                int after = ConstructionRules.RemainderAfterDeposit(input.Amount);
                if (after > 0)
                {
                    remaining.Add(new RecipeInput(input.Resource, after));
                }
            }
            project.SetRemainingInputs(remaining);
        }
        RegisterProject(project);
        RegisterParcelPlacement(placement);
        if (isFoundingConstruction)
        {
            EnsureFoundingShelterContributor();
        }
        RaiseProjectChanged(projectId);
        return ConstructionAuthorizationResult.Success(projectId);
    }

    /// <summary>Starts the next valid phase on the existing Founding Site.</summary>
    public ConstructionAuthorizationResult TryAuthorizeFoundingSiteModule(
        BuildingId projectId,
        FoundingSiteModule module)
    {
        if (!_projects.TryGetValue(projectId, out ConstructionProject? project)
            || project.Kind != ConstructionKind.FoundingSite)
        {
            return ConstructionAuthorizationResult.Fail(
                ConstructionAuthorizationOutcome.InvalidModule);
        }
        if (!project.CanStartFoundingModule(module))
        {
            return ConstructionAuthorizationResult.Fail(
                ConstructionAuthorizationOutcome.PrerequisitesNotMet);
        }

        IReadOnlyList<RecipeInput> inputs = FoundingSiteRules.InputsFor(module);
        if (TryConsumeResources(inputs) is not null)
        {
            return ConstructionAuthorizationResult.Fail(
                ConstructionAuthorizationOutcome.MissingMaterials);
        }
        if (!project.BeginFoundingModule(module, _tick, inputs))
        {
            return ConstructionAuthorizationResult.Fail(
                ConstructionAuthorizationOutcome.InvalidModule);
        }
        // The previous module released its contributors on completion, so the
        // founder has to be re-mobilised here exactly as
        // TryAuthorizeConstruction does for the Campfire. Without this the
        // authorised module would sit on NoWorkers and the player would have to
        // assign themselves through the panel between every module.
        EnsureFoundingShelterContributor();
        RaiseProjectChanged(projectId);
        return ConstructionAuthorizationResult.Success(projectId);
    }

    /// <summary>
    /// Assigns the lone available founder to an in-flight Basic Shelter.
    /// Used on authorisation and once after loading older stalled saves.
    /// It never overrides an existing assignment or a deliberate contributor.
    /// </summary>
    public bool EnsureFoundingShelterContributor()
    {
        Citizen? hero = Hero;
        if (hero is null || !hero.IsAvailable) return false;
        foreach (ConstructionProject project in _projects.Values)
        {
            if (project.Kind is not (ConstructionKind.BasicShelter or ConstructionKind.FoundingSite)
                || project.AssignedCount > 0
                || project.Progress >= project.RequiredWork
                || !project.HasActiveWork
                || !HasRemainingInputsAvailable(project))
            {
                continue;
            }
            return _assignments.AssignToProject(project.Id, hero.Id, _tick).IsSuccess;
        }
        return false;
    }

    private bool HasRemainingInputsAvailable(ConstructionProject project)
    {
        foreach (RecipeInput input in project.RemainingInputs)
        {
            if (_resources.Available(input.Resource) < input.Amount) return false;
        }
        return true;
    }

    /// <summary>
    /// Cancels an in-flight project. Inputs already consumed by the
    /// deposit or subsequent work intervals remain spent. RemainingInputs
    /// represent amounts not yet debited, so cancellation must not deposit
    /// them or it would create resources.
    /// </summary>
    public bool CancelProject(BuildingId projectId)
    {
        if (!_projects.TryGetValue(projectId, out var project)) return false;
        if (project.Kind == ConstructionKind.FoundingSite
            && project.CompletedFoundingModules.Count > 0)
        {
            return false;
        }
        foreach (var cid in project.AssignedCitizenIds)
        {
            if (_citizens.TryGetValue(cid, out var citizen))
            {
                citizen.ReleaseCommitment(
                    CitizenCommitmentKind.Construction,
                    projectId.Value);
            }
        }
        _projects.Remove(projectId);
        _parcelPlacements.Remove(projectId);
        RaiseProjectChanged(projectId);
        return true;
    }

    /// <summary>
    /// Adds the given amount of resource to the city aggregate.
    /// Used by explicit deposit paths such as test setup and future
    /// rewards or expeditions returning with goods.
    /// Iron flows to <see cref="Building.IronStock"/>; everything
    /// else flows to the produced-resource <see cref="Building.Stock"/>.
    /// </summary>
    public void DepositResource(ResourceType type, int amount)
    {
        _resources.Deposit(type, amount);
    }

    private ResourceType? TryConsumeResources(IReadOnlyList<RecipeInput> inputs) =>
        _resources.TryConsume(inputs, out ResourceType? missing) ? null : missing;

    private BuildingId NextAvailableProjectId()
    {
        var candidate = new BuildingId(_nextProjectId);
        while (_buildings.ContainsKey(candidate)
            || _projects.ContainsKey(candidate)
            || _cultivationSites.ContainsKey(candidate))
        {
            candidate = new BuildingId(++_nextProjectId);
        }
        _nextProjectId++;
        return candidate;
    }

    /// <summary>Toggles whether the project continues to accumulate work.</summary>
    public void SetProjectEnabled(BuildingId projectId, bool enabled)
    {
        if (!_projects.TryGetValue(projectId, out var project)) return;
        project.Enabled = enabled;
        RaiseProjectChanged(projectId);
    }

    /// <summary>
    /// Advances the world by one tick and credits the building
    /// with its current production. Returns the amount of stock
    /// actually added (storage capacity can absorb less than
    /// produced when stock is near full). Day/night agnostic —
    /// callers that want the full world tick should use
    /// <see cref="AdvanceWorldTick"/>.
    /// </summary>
    public int AdvanceProduction(BuildingId buildingId)
    {
        if (!_buildings.TryGetValue(buildingId, out var building))
        {
            return 0;
        }
        _tick++;
        int added = SimulateBuildingTick(building);
        if (added > 0
            || building.StopCause == ProductionStopCause.WorkersExhausted)
        {
            RaiseBuildingChanged(building.Id);
        }
        return added;
    }

    /// <summary>
    /// One world tick. Canonical order: clock advance → mobilisation
    /// at day/night boundary → per-building behavior (day: produce;
    /// night: rest) → per-project behaviour (day: contribute at
    /// work intervals; night: rest) → buffs. Upkeep was previously
    /// drained here; that placeholder is dormant until real
    /// building-driven demand exists. Project completion is deferred
    /// to the end of the tick so the project dictionary is not
    /// mutated while iterating.
    ///
    /// <para>
    /// There is exactly one tick. Live play and offline catch-up run this same
    /// method, so a journey ends because world time says so and never because a
    /// sprite did or did not reach an anchor. See <c>DEC-0023</c>.
    /// </para>
    /// </summary>
    public void AdvanceWorldTick()
    {
        int previousTick = _tick;
        _tick++;
        bool dayChanged = DetectAndApplyMobilisation(previousTick, _tick);
        // The authored first night holds the calendar. Its milestones, not the
        // clock, decide when dawn happens, so a player who reads slowly can
        // still be at the campfire when the tick crosses 08:00. Charging a Food
        // ration and announcing daybreak underneath the narration would
        // contradict what the game is showing them, and the ration is the only
        // consequence that can fire inside the night's window at all.
        if (dayChanged && !IsFirstNightActive)
        {
            if (GameClock.IsDaytime(_tick))
            {
                _log.Record(_tick, WorldEventKind.DayBegan, WorldEventSubject.World("Sun"));
                ApplyResidentFoodRation();
            }
            else _log.Record(_tick, WorldEventKind.NightBegan, WorldEventSubject.World("Sun"));
        }
        ProcessCitizenNeedsAndStandingOrders();
        AdvanceWoundRecoveries();
        bool isLaborTime = IsLaborTime();
        foreach (var building in _buildings.Values)
        {
            building.LastTickProduction = 0;
            if (isLaborTime)
            {
                ProductionStopCause previousStopCause = building.StopCause;
                // Reactive resume: a building whose stock has fallen
                // to or below its MinStock since the last MaxStock cap
                // is unblocked and can produce again next tick.
                if (building.Stock <= building.MinStock)
                {
                    building.ResumeIfBelowMin();
                }

                int added = SimulateBuildingTick(building);
                if (added > 0)
                {
                    WorldEventId? cause = FindCauseEvent(building)?.Id;
                    _log.Record(_tick, WorldEventKind.StockProduced,
                        WorldEventSubject.Building(building.Id, building.DisplayName), added, cause);
                }
                if (building.StopCause == ProductionStopCause.WorkersExhausted)
                {
                    _log.Record(_tick, WorldEventKind.WorkersExhausted,
                        WorldEventSubject.Building(building.Id, building.DisplayName));
                }
                if (building.StopCause == ProductionStopCause.TargetReached
                    && previousStopCause != ProductionStopCause.TargetReached)
                {
                    _log.Record(_tick, WorldEventKind.StockCapped,
                        WorldEventSubject.Building(building.Id, building.DisplayName));
                }
                if (added > 0
                    || building.StopCause == ProductionStopCause.WorkersExhausted)
                {
                    RaiseBuildingChanged(building.Id);
                }

                // Auto-release workers after the building has been at
                // max stock long enough to rule out a brief production
                // peak. Any consumption that drops the stock below the
                // cap resets the watch.
                if (building.AssignedCount > 0
                    && HasWorkerAtBuilding(building)
                    && building.TickMaxStockWatch())
                {
                    ReleaseAssignedWorkers(building);
                }
            }
            else
            {
                ApplyNightRest(building);
            }
        }
        bool isWorkInterval = _tick > 0
            && (_tick % ConstructionRules.WorkIntervalTicks == 0);
        int completed = 0;
        foreach (var project in _projects.Values)
        {
            int previousProgress = project.Progress;
            ConstructionStopCause previousStopCause = project.StopCause;
            project.LastTickProgressAdded = 0;
            if (isLaborTime)
            {
                _construction.SimulateTick(project, isWorkInterval);
                if (project.LastTickProgressAdded > 0)
                {
                    _log.Record(_tick, WorldEventKind.ProjectProgressed,
                        WorldEventSubject.ConstructionProject(project.Id, project.DisplayName),
                        project.LastTickProgressAdded);
                }
                if (project.Progress != previousProgress
                    || project.StopCause != previousStopCause)
                {
                    RaiseProjectChanged(project.Id);
                }
            }
            else
            {
                _construction.ApplyNightRest(project);
            }
            if (project.Progress >= project.RequiredWork) completed++;
        }
        for (int i = 0; i < completed; i++)
        {
            // We cannot iterate _projects here, but the deferred
            // completion list would be heavier than two passes;
            // instead we re-query the dictionary of project ids
            // that crossed the threshold this tick. A second pass
            // over the dictionary is O(n) and avoids the iterator
            // mutation hazard.
        }
        InterruptCitizensRequiringRecovery();
        CompleteFinishedProjects();
        AdvanceCultivationSites();
        DemolishDepletedForests();
        DecrementAllWellFed();
        AdvanceGathering();
        AdvanceExpeditionPhases();
        CompleteFinishedExpeditions();
    }

    private void CompleteFinishedExpeditions()
    {
        if (_expeditions.Count == 0) return;
        ExpeditionId? completed = null;
        foreach (Expedition expedition in _expeditions.Values)
        {
            if (CanCompleteExpedition(expedition))
            {
                completed = expedition.Id;
                break;
            }
        }
        if (completed is null) return;

        foreach (Expedition expedition in _expeditions.Values)
        {
            if (!CanCompleteExpedition(expedition))
            {
                continue;
            }
            ExpeditionEncounterOutcome outcome =
                expedition.EncounterOutcome ?? ExpeditionEncounterOutcome.Setback;
            // What the party did not eat comes home by never having left: the meals it
            // took were drained at each jornada boundary, and releasing the rest hands
            // the hold back to the store. Committing the whole reservation here is what
            // used to make a sortie cost the same whether it was out one jornada or
            // five, and it wasted food that was only ever a precaution.
            // Releasing cannot fail: a hold either exists and is handed back, or was
            // already spent to the last ration. That is why there is no longer a
            // completion that fails on bookkeeping — the old branch marked a party
            // `Failed` when committing the whole reservation found the stock gone,
            // and nothing can find it gone when the meals were drained as they were
            // eaten.
            if (expedition.ReservationId is ResourceReservationId reservationId)
            {
                _resources.Release(reservationId);
            }
            TryMeetFirstCitizenOnTheRoad(expedition);
            // The encounter always resolves before completion (see
            // AdvanceExpeditionPhases), but a defensively-missing
            // outcome (e.g. a DurationTicks=0 edge no validation should
            // allow) must not silently grant the full reward.
            if (expedition.RetreatTriggered)
            {
                ReleaseResourceOpportunity(expedition);
                expedition.MarkRetreated();
                ReturnMembersFromExpedition(expedition, outcome);
                _log.Record(
                    _tick,
                    WorldEventKind.ExpeditionRetreated,
                    WorldEventSubject.Expedition(
                        expedition.Id.Value,
                        expedition.DisplayName),
                    causeEventId: expedition.DispatchEventId);
            }
            else if (expedition.RewardKind == ExpeditionRewardKind.Migrant)
            {
                MigrantOutcome prospect = outcome == ExpeditionEncounterOutcome.Setback
                    ? MigrantOutcome.NoProspect
                    : TryHostExpeditionProspect();
                if (prospect == MigrantOutcome.Success)
                {
                    expedition.MarkReturnedProspect();
                    ReturnMembersFromExpedition(expedition, outcome);
                    _log.Record(
                        _tick,
                        WorldEventKind.ExpeditionReturned,
                        WorldEventSubject.Expedition(
                            expedition.Id.Value,
                            expedition.DisplayName),
                        0,
                        expedition.DispatchEventId);
                }
                else
                {
                    expedition.MarkFailed();
                    ReturnMembersFromExpedition(expedition, outcome);
                    _log.Record(
                        _tick,
                        WorldEventKind.ExpeditionFailed,
                        WorldEventSubject.Expedition(
                            expedition.Id.Value,
                            expedition.DisplayName),
                        causeEventId: expedition.DispatchEventId);
                }
            }
            else if (expedition.RewardKind == ExpeditionRewardKind.Discovery)
            {
                DepleteResourceOpportunity(expedition);
                expedition.MarkReturnedDiscovery();
                ReturnMembersFromExpedition(expedition, outcome);
                _log.Record(
                    _tick,
                    WorldEventKind.ExpeditionReturned,
                    WorldEventSubject.Expedition(
                        expedition.Id.Value,
                        expedition.DisplayName),
                    0,
                    expedition.DispatchEventId);
            }
            else
            {
                int reward = expedition.ReturnFor(outcome);
                if (reward > 0)
                {
                    reward = expedition.ResourceOpportunityId.HasValue
                        ? DepositToFoundingStorage(
                            expedition.RewardResource!.Value,
                            reward,
                            expedition.Id)
                        : _resources.DepositToCityInventory(
                            expedition.RewardResource!.Value,
                            reward);
                }
                DepleteResourceOpportunity(expedition);
                expedition.MarkReturnedSupplies(reward);
                AdvanceTerritoryFromExpedition(expedition, outcome);
                ReturnMembersFromExpedition(expedition, outcome);
                _log.Record(
                    _tick,
                    WorldEventKind.ExpeditionReturned,
                    WorldEventSubject.Expedition(
                        expedition.Id.Value,
                        expedition.DisplayName),
                    reward,
                    expedition.DispatchEventId);
            }
            ExpeditionChanged?.Invoke(
                this,
                new ExpeditionChangedEventArgs(expedition.Id, expedition.Status));
            _combatSessions.Remove(expedition.Id);
        }
    }

    /// <summary>
    /// A sortie is over when the journey is over and nobody is still fighting. The second
    /// clause used to name the one route whose fight was real; every fight is real now, so
    /// it names the state instead of the route.
    /// </summary>
    private bool CanCompleteExpedition(Expedition expedition) =>
        expedition.Status == ExpeditionStatus.Active
        && expedition.IsComplete(_tick)
        && (expedition.Phase != ExpeditionPhase.Encounter
            || expedition.EncounterOutcome.HasValue);

    private void ReleaseResourceOpportunity(Expedition expedition)
    {
        if (expedition.ResourceOpportunityId is ResourceOpportunityId opportunityId
            && _resourceOpportunities.TryGetValue(
                opportunityId,
                out ResourceOpportunity? opportunity))
        {
            opportunity.Release(expedition.Id);
        }
    }

    /// <summary>
    /// How many material sources the city can still be sent to.
    /// </summary>
    /// <remarks>
    /// The authored trail is not one of them. It is a story beat that sits available
    /// until it is walked, so counting it would spend a quarter of the city's
    /// recognition bound on something recognition can never replace.
    /// </remarks>
    private int AvailableMaterialOpportunityCount() =>
        _resourceOpportunities.Values.Count(opportunity =>
            opportunity.State == ResourceOpportunityState.Available
            && ResourceExpeditionRules.Definition(opportunity.Kind).Reward.IsMaterial);

    /// <summary>
    /// A city is never left with nowhere to go: the party that spends the last source
    /// comes home knowing where another one is.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Measured, the probabilistic road was not enough on its own. Raising the
    /// discovery chance until sources opened faster than they were spent stopped the
    /// loop dying <em>eventually</em>, but never moved the worst case: with two
    /// material sources to start from, two unlucky sorties ended a city at any rate,
    /// and the player had done nothing wrong. That is a floor problem and no number
    /// fixes it — the chance governs the drift, the starting pool governs the ruin.
    /// </para>
    /// <para>
    /// So the floor is explicit and the rate stays low, which is the combination the
    /// pillar wants: the pool trends down towards one, so there is always somewhere to
    /// go and rarely a choice of where. Depth buys the choice. What it does not buy is
    /// survival, because a settlement that can see the horizon can always name the next
    /// stand of trees.
    /// </para>
    /// <para>
    /// Still finite, still not a farm: the source this reveals is as exhaustible as the
    /// one it replaces and costs its own journey, and nothing refills a spent one
    /// (<c>DEC-0029</c>).
    /// </para>
    /// </remarks>
    private void EnsureSomewhereToGo(Expedition expedition)
    {
        if (AvailableMaterialOpportunityCount() > 0) return;
        // One stretch further than the party actually got: a real index from this
        // expedition's own stream, never one it already rolled, so the reveal is
        // reproducible from the save and identical after an offline catch-up.
        TryRevealResourceOpportunity(expedition, expedition.LastRolledStretchIndex + 1);
    }

    private void DepleteResourceOpportunity(Expedition expedition)
    {
        if (expedition.ResourceOpportunityId is ResourceOpportunityId opportunityId
            && _resourceOpportunities.TryGetValue(
                opportunityId,
                out ResourceOpportunity? opportunity))
        {
            opportunity.Deplete(expedition.Id);
            _metrics.RecordOpportunityExhausted();
        }
        EnsureSomewhereToGo(expedition);
    }

    private void AdvanceTerritoryFromExpedition(
        Expedition expedition,
        ExpeditionEncounterOutcome outcome)
    {
        if (outcome == ExpeditionEncounterOutcome.Setback
            || expedition.TargetParcelId is not ParcelId parcelId
            || !_parcels.TryGetValue(parcelId, out CityParcel? parcel))
        {
            return;
        }
        while (parcel.AdvanceTerritory())
        {
            _log.Record(
                _tick,
                WorldEventKind.TerritoryAdvanced,
                WorldEventSubject.Parcel(parcel.Id, $"Parcel {parcel.Id.Value}"),
                (int)parcel.TerritoryState,
                expedition.DispatchEventId);
        }
    }

    /// <summary>
    /// Reduces (or zeroes) a Supplies-kind reward by the encounter outcome.
    /// A Migrant-kind reward is handled separately in
    /// <see cref="CompleteFinishedExpeditions"/> (a prospect is binary —
    /// there is no "half a prospect").
    /// </summary>
    internal static int ApplyEncounterOutcomeToReward(int baseAmount, ExpeditionEncounterOutcome outcome) =>
        outcome switch
        {
            ExpeditionEncounterOutcome.FullSuccess => baseAmount,
            ExpeditionEncounterOutcome.PartialSuccess => Math.Max(1, baseAmount / 2),
            _ => 0,
        };

    /// <summary>
    /// Steps every active expedition through its phase quarters once per tick,
    /// live and offline equivalently, and resolves the encounter exactly once.
    /// The phase chain — Outbound → Encounter → Objective or Retreating →
    /// Returning → Resolved — is documented in <c>ExpeditionPhase</c> and is
    /// the contract the EG-4 resource sorties will build on.
    /// offline alike (called from the single shared tick body). Uses
    /// sequential ifs re-checking the just-updated phase, not a switch, so
    /// a large offline catch-up jump that lands past more than one boundary
    /// in a single call still cascades through all of them in order rather
    /// than getting stuck one phase behind.
    /// </summary>
    private void AdvanceExpeditionPhases(
        int tickCount = 1,
        IReadOnlyDictionary<ExpeditionId, int>? ticksSpentFighting = null)
    {
        if (_expeditions.Count == 0) return;
        foreach (Expedition expedition in _expeditions.Values)
        {
            if (expedition.Status != ExpeditionStatus.Active) continue;
            // Walk first, then ask where that put the party. Displacement is the
            // only thing that moves an expedition, and a leg boundary is a place on
            // the road: a party standing still fighting does not get closer to the
            // next one, which is why the walk is skipped outright rather than
            // discounted from a clock afterwards. A batched offline jump spends the
            // whole batch — the same pixels either way, which is what makes an
            // offline journey land where a live one does.
            //
            // The gate is the *unresolved* encounter, not the presence of a combat
            // session: the session outlives the fight (it is kept for replay until
            // the expedition resolves), so keying on it left the party standing at
            // the encounter site for the rest of the game.
            // The fight goes first, because it is what the party is doing. A batch of
            // ticks is spent standing for as long as the fight lasts and walking with
            // whatever is left: a fight that ends four ticks into a hundred-tick batch
            // does not cost the party the other ninety-six. This is the whole reason the
            // batcher may now skip through a fight at all — the model is advanced for
            // real, one step per tick, rather than approximated.
            int fightTicks = AdvanceExpeditionFight(
                expedition,
                tickCount,
                ticksSpentFighting is not null
                    && ticksSpentFighting.TryGetValue(expedition.Id, out int preAdvanced)
                        ? preAdvanced
                        : null);
            int walkTicks = tickCount - fightTicks;
            bool standingStill = expedition.Phase == ExpeditionPhase.Encounter
                && !expedition.EncounterOutcome.HasValue;
            if (!standingStill && walkTicks > 0)
            {
                expedition.AdvanceWalk(walkTicks * CityTravel.WalkPixelsPerTick);
            }
            // Being away costs food whether the party walks, fights or waits, so the
            // ration is charged before anything else asks how it is doing.
            expedition.ConsumeSupplies(tickCount);

            // Re-derived every tick from what is left to walk, for the surfaces
            // that show an estimate. Nothing here consults it.
            expedition.ProjectArrival(
                _tick,
                ExpeditionTiming.RemainingJourneyPx(expedition));

            // The squadron's own judgement, asked every tick and against the depth it
            // is at right now: if what is left would not feed the walk home, going one
            // stretch further is not a risk, it is a plan to starve. It is the only
            // turnaround that is a decision rather than a limit.
            // No event of its own: the return is logged where every return is, and
            // *why* it turned back is persisted on the expedition
            // (`TurnaroundReason`) for the summary that reads it — #59. Inventing a
            // second "retreated" event here would double-log the same journey.
            if (!expedition.HasTurnedAround && !expedition.CanStillReturnFed(_tick))
            {
                expedition.ReachObjectiveAndBeginReturn(
                    _tick,
                    ExpeditionTiming.WaypointDistancePx(expedition),
                    ExpeditionTurnaroundReason.SuppliesLow);
            }

            // A gathering route's road is diced, not authored: every stretch it has
            // newly crossed is rolled, in order, so a batched offline jump meets the
            // same things a live session would have met on the way.
            if (expedition.Objective.Kind == ExpeditionObjectiveKind.Gather
                && !expedition.HasTurnedAround)
            {
                RollExploredStretches(expedition);
            }

            if (expedition.Objective.Kind == ExpeditionObjectiveKind.ReachWaypoint
                && expedition.Phase == ExpeditionPhase.Outbound
                && expedition.PositionX >= ExpeditionTiming.EncounterDistancePx(expedition))
            {
                // The authored route's meeting is a meeting like any other now: it opens
                // a fight and the fight decides how long the party stands there. What is
                // authored about it is where it happens and what it means, not that it
                // resolves by a different rule (DEC-0037).
                BeginExpeditionFight(expedition);
            }
            if (expedition.Phase == ExpeditionPhase.Encounter
                && expedition.RetreatTriggered)
            {
                // Turning around here is the whole decision: the party walks
                // home from where it stands, so the distance it owes is the
                // distance it covered. There is no second gate afterwards —
                // Retreating *is* the homeward walk.
                expedition.BeginRetreat();
            }
            if (expedition.Phase == ExpeditionPhase.Encounter
                && expedition.EncounterOutcome.HasValue)
            {
                // A resolved encounter releases the road immediately. It used to
                // wait for the halfway tick, which held the party standing at the
                // encounter site for a quarter of the trip after a fight that had
                // already ended — time nothing charged and distance nobody walked.
                expedition.TryAdvancePhase(ExpeditionPhase.Objective);
            }
            // The condition ends the exploring, whatever it is: the waypoint reached,
            // the amount collected, or the route's depth spent. Then, and only then,
            // the party turns around.
            if (!expedition.HasTurnedAround
                && expedition.Phase is ExpeditionPhase.Outbound or ExpeditionPhase.Objective
                && expedition.IsObjectiveMet)
            {
                expedition.ReachObjectiveAndBeginReturn(
                    _tick,
                    ExpeditionTiming.WaypointDistancePx(expedition),
                    ExpeditionTurnaroundReason.ObjectiveMet);
            }
        }
    }

    /// <summary>
    /// Dices every stretch of road the party has newly crossed and applies what it
    /// held. Rolls are deterministic from the expedition's own seed and the
    /// stretch's index, so the road survives a save and an offline catch-up meets
    /// the same things in the same order.
    /// </summary>
    private void RollExploredStretches(Expedition expedition)
    {
        int reached = ExpeditionExploration.StretchIndexAt(expedition.PositionX);
        int seed = StableExpeditionSeed(expedition.Id.Value, expedition.StartTick);
        for (int index = expedition.LastRolledStretchIndex + 1; index <= reached; index++)
        {
            if (!expedition.TryClaimStretch(index)) continue;
            ExpeditionStretchOutcome held = ExpeditionExploration.Roll(
                seed,
                index,
                index * ExpeditionExplorationConfig.Default.StretchPx);
            switch (held)
            {
                case ExpeditionStretchOutcome.Find
                    when expedition.Objective.CountsAsFindAt(
                        index * ExpeditionExplorationConfig.Default.StretchPx):
                    // Picked up in passing: a find costs no time, because walking
                    // past something and bending down for it is the same walk.
                    expedition.RecordFind(1);
                    break;
                case ExpeditionStretchOutcome.Find:
                    // Something, but not this. The source is further out, so the road
                    // up to it holds nothing for this errand — which is what makes the
                    // party keep walking into the deep end of the curves instead of
                    // filling its bag by the gate.
                    break;
                case ExpeditionStretchOutcome.Discovery:
                    TryRevealResourceOpportunity(expedition, index);
                    break;
                case ExpeditionStretchOutcome.Encounter:
                    // Begun here, resolved by the fight: the party stands for as long as
                    // the fight takes, and the standing still is what the encounter costs.
                    // Resolving it in the same tick would have made a dangerous road
                    // exactly as fast as an empty one.
                    if (expedition.Phase is not (ExpeditionPhase.Outbound
                        or ExpeditionPhase.Objective))
                    {
                        break;
                    }
                    BeginExpeditionFight(expedition);
                    return;
            }
            // Stop diving into the road once the party has what it came for: the
            // stretches beyond are ones it never walked.
            if (expedition.IsObjectiveMet) break;
        }
    }

    /// <summary>
    /// Turns a stretch that held a discovery into a resource opportunity the city can
    /// send a sortie against, and writes it into the chronicle.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This is what keeps the pillar from running exactly twice. Every source is
    /// finite by design — repeating them cannot sustain growth — but nothing opened
    /// new ones, so after the two the city starts with and the authored trail, the
    /// expedition panel was dead for the rest of the game. Recognition is the first
    /// door the canon names, and walking further is how a party earns it.
    /// </para>
    /// <para>
    /// A discovery reveals another instance of a resource the city already knows how
    /// to work, not a new kind: no invented content, and the finite-source rule holds
    /// because the new one is finite too. The cap is a bound against a lucky deep
    /// march handing the player a list they could never work through.
    /// </para>
    /// </remarks>
    private void TryRevealResourceOpportunity(Expedition expedition, int stretchIndex)
    {
        // Only material sources count against the bound. The cap exists to stop a
        // lucky deep march handing the player a list of sorties they could never work
        // through, and the authored trail is not one of those: it is a story beat that
        // sits available until it is walked. Counting it spent a quarter of the city's
        // recognition on something recognition can never replace — measured, a city
        // that had not yet walked its trail was one slot from discarding every
        // discovery it made.
        int available = AvailableMaterialOpportunityCount();
        if (available >= ExpeditionExplorationConfig.Default.MaximumAvailableOpportunities)
        {
            // Counted, not swallowed. Now that a deep sortie walks the far end of the
            // discovery curve it can meet more sources in one road than the city may
            // hold, and a bound that drops them silently reads as a rate that never
            // rose. The report says how many the road offered and nobody could take.
            _metrics.RecordOpportunityMissedForLackOfRoom();
            return;
        }

        var random = new DeterministicRandom(unchecked((ulong)(uint)(
            StableExpeditionSeed(expedition.Id.Value, expedition.StartTick) + stretchIndex)));
        ResourceOpportunityKind kind = random.NextInt(2) == 0
            ? ResourceOpportunityKind.NearbyFoodForage
            : ResourceOpportunityKind.FallenWoodSearch;

        int nextId = 1;
        foreach (ResourceOpportunityId existing in _resourceOpportunities.Keys)
        {
            if (existing.Value >= nextId) nextId = existing.Value + 1;
        }
        var id = new ResourceOpportunityId(nextId);
        // The source keeps the place it was found in. A sortie sent against it walks
        // out here before it can work it, so recognition pushes the frontier outward
        // instead of handing out another errand next door.
        double distancePx = stretchIndex * ExpeditionExplorationConfig.Default.StretchPx;
        if (!_resourceOpportunities.TryAdd(
                id,
                new ResourceOpportunity(id, kind, distancePx: distancePx)))
        {
            return;
        }

        _metrics.RecordOpportunityDiscovered();
        _log.Record(
            _tick,
            WorldEventKind.ResourceOpportunityDiscovered,
            WorldEventSubject.Expedition(expedition.Id.Value, expedition.DisplayName),
            (int)kind,
            expedition.DispatchEventId);
    }

    /// <summary>
    /// What ends this route's exploring. A sortie against a material resource
    /// opportunity is out for an <em>amount</em> of it; everything else still walks
    /// to a place.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The depth bound and the waypoint are both derived from the length the request
    /// was dispatched with — half of it out, half of it back — so converting a route
    /// to a condition does not silently change how far a party is willing to go. A
    /// gathering route may of course come home sooner, and that is the point:
    /// distance and time became consequences of finding the thing.
    /// </para>
    /// <para>
    /// Only opportunity-backed sorties gather, and that boundary is deliberate.
    /// A reconnaissance and a migrant contact are not out for a quantity of anything:
    /// giving them the amount stored in their reward turned "one stone" into a trip
    /// that ended on the first lucky stretch, which is not a shorter route — it is a
    /// different route. The authored Spirit Trail keeps a waypoint for its own reason
    /// (DEC-0022): its purpose is a story beat at a known place.
    /// </para>
    /// </remarks>
    private static ExpeditionObjective ObjectiveFor(
        ExpeditionRequest request,
        int carryCapacity,
        double sourceDistancePx)
    {
        double outboundLengthPx =
            Math.Max(1, request.DurationTicks / 2.0) * CityTravel.WalkPixelsPerTick;
        return request.ResourceOpportunityId.HasValue
            && request.RewardKind == ExpeditionRewardKind.Supplies
            && request.Reward.Resource is ResourceType resource
            && request.Reward.Amount > 0
                ? ExpeditionObjective.Gather(
                    resource,
                    // Never sent for more than it could carry home. With no distance
                    // ceiling, a party asked for eight while the store only has room
                    // for two would keep walking outward for six it can never deliver.
                    carryCapacity > 0
                        ? Math.Min(request.Reward.Amount, carryCapacity)
                        : request.Reward.Amount,
                    // Where the source is. Still not a ceiling: the party walks until
                    // it has its amount, and what this says is only that the near
                    // country does not hold it.
                    sourceDistancePx)
                : ExpeditionObjective.Waypoint(outboundLengthPx);
    }

    /// <summary>
    /// Stops the party and opens the fight it stopped for. One entry point, whatever the
    /// road: an authored waypoint and a diced stretch both arrive here.
    /// </summary>
    /// <remarks>
    /// There used to be two kinds of meeting. One built a <see cref="CombatSession"/> and
    /// was fought; the other stood still for a flat count of ticks and was settled by a
    /// dice roll over team competency. `DEC-0037` says a fight is one fight whether or not
    /// anybody is watching, so the session is built here for every party — and the session
    /// is built <em>after</em> `BeginEncounter`, because the fight's dice are seeded from
    /// the tick the party stopped, which is what makes two meetings on one road two
    /// different fights.
    /// </remarks>
    private void BeginExpeditionFight(Expedition expedition)
    {
        if (!expedition.BeginEncounter(_tick)) return;
        _combatSessions[expedition.Id] =
            ExpeditionCombatSessionFactory.Create(expedition, _citizens);
        ExpeditionChanged?.Invoke(
            this,
            new ExpeditionChangedEventArgs(expedition.Id, expedition.Status));
    }

    /// <summary>
    /// Advances an open fight by up to <paramref name="tickCount"/> steps and answers how
    /// many of them the fight actually took. Zero when the party is not fighting.
    /// </summary>
    /// <remarks>
    /// <para>
    /// One step per world tick, live and offline alike. The session's own loop stops at the
    /// terminal outcome, so asking for a hundred steps of a fight that ends in nine
    /// advances nine — and the difference is what the caller then spends on walking.
    /// </para>
    /// <para>
    /// This is what lets offline catch-up batch through a fight without approximating it.
    /// `DEC-0036` refused an approximation for the migrant roll and the same refusal
    /// applies here: a batched fight is the same fight, resolved by the same engine over
    /// the same steps, not an estimate of one.
    /// </para>
    /// </remarks>
    private int AdvanceExpeditionFight(
        Expedition expedition,
        int tickCount,
        int? stepsAlreadyTaken = null)
    {
        if (tickCount <= 0
            || expedition.Phase != ExpeditionPhase.Encounter
            || expedition.EncounterOutcome.HasValue
            || !_combatSessions.TryGetValue(expedition.Id, out CombatSession? session))
        {
            return 0;
        }
        int stepsTaken;
        if (stepsAlreadyTaken is int preAdvanced)
        {
            // A batch settles its fights before it moves the clock, so the steps are
            // already spent by the time this runs. Advancing again here would fight the
            // same ticks twice.
            stepsTaken = preAdvanced;
        }
        else
        {
            int stepsBefore = session.Step;
            session.Advance(tickCount);
            stepsTaken = session.Step - stepsBefore;
        }
        if (session.IsActive) return stepsTaken;
        // The road is charged for the ticks the fight took, not for the batch it was
        // resolved inside: the encounter closes on the tick the last step landed on.
        CompleteExpeditionEncounter(
            expedition,
            ToExpeditionOutcome(session.Outcome),
            fightEndedAtTick: _tick - (tickCount - stepsTaken));
        return stepsTaken;
    }

    /// <summary>
    /// Spends a batch's ticks on the fights that are open, one step per tick, and answers
    /// how many ticks the batch may now cover: the whole budget when no fight ended inside
    /// it, and otherwise the tick the first one ended on.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The fights are advanced for real — the same engine, the same steps, in the same
    /// order — so a week caught up offline meets the same fights a played week would, and
    /// the rest of the world is still batched around them. `DEC-0036` refused an
    /// approximation for the migrant roll and the same refusal holds here.
    /// </para>
    /// <para>
    /// The batch is <strong>truncated</strong> at the tick a fight ends, and that is not a
    /// detail: a fight's end can turn the party around, so ticks spent walking after it
    /// have to be walked in the direction the fight left them facing. Spending the
    /// leftover inside the same batch walked a retreating party further out — measured, a
    /// live session retreated where the same catch-up was still marching.
    /// </para>
    /// <para>
    /// Lockstep, one step at a time, because two parties can be fighting at once and a
    /// session cannot be rewound: advancing each fight by the whole budget would
    /// over-advance the one that was still going when the other ended.
    /// </para>
    /// </remarks>
    private int SettleOpenFightsWithinBatch(
        int maxTicks,
        out Dictionary<ExpeditionId, int>? ticksSpentFighting)
    {
        ticksSpentFighting = null;
        if (maxTicks <= 0 || _combatSessions.Count == 0) return maxTicks;
        List<(Expedition Expedition, CombatSession Session)>? fighting = null;
        foreach (Expedition expedition in _expeditions.Values)
        {
            if (expedition.Status != ExpeditionStatus.Active
                || expedition.Phase != ExpeditionPhase.Encounter
                || expedition.EncounterOutcome.HasValue
                || !_combatSessions.TryGetValue(expedition.Id, out CombatSession? session)
                || !session.IsActive)
            {
                continue;
            }
            (fighting ??= new List<(Expedition, CombatSession)>()).Add((expedition, session));
        }
        if (fighting is null) return maxTicks;

        var spent = new Dictionary<ExpeditionId, int>(fighting.Count);
        for (int tick = 1; tick <= maxTicks; tick++)
        {
            bool oneEnded = false;
            foreach ((Expedition expedition, CombatSession session) in fighting)
            {
                if (!session.IsActive) continue;
                session.Advance();
                spent[expedition.Id] = tick;
                if (!session.IsActive) oneEnded = true;
            }
            if (!oneEnded) continue;
            ticksSpentFighting = spent;
            return tick;
        }
        ticksSpentFighting = spent;
        return maxTicks;
    }

    private void CompleteExpeditionEncounter(
        Expedition expedition,
        ExpeditionEncounterOutcome outcome,
        int? fightEndedAtTick = null)
    {
        if (!expedition.CompleteEncounter(outcome, fightEndedAtTick ?? _tick)) return;
        // What the fight did to the people in it, written back now rather than at the end
        // of the sortie. A road that holds three meetings used to report one: the session
        // of the last fight was the only one still around when the party came home, so the
        // first two cost nobody anything and the third started against an untouched party.
        ApplyEncounterConsequences(expedition);
        _log.Record(
            _tick,
            WorldEventKind.ExpeditionEncounterResolved,
            WorldEventSubject.Expedition(expedition.Id.Value, expedition.DisplayName),
            (int)outcome,
            expedition.DispatchEventId);
        ExpeditionChanged?.Invoke(
            this,
            new ExpeditionChangedEventArgs(expedition.Id, expedition.Status));
    }

    internal static ExpeditionEncounterOutcome ToExpeditionOutcome(CombatOutcome outcome) =>
        outcome switch
        {
            CombatOutcome.PartyVictory => ExpeditionEncounterOutcome.FullSuccess,
            CombatOutcome.Exhausted => ExpeditionEncounterOutcome.PartialSuccess,
            CombatOutcome.PartyDefeated or CombatOutcome.PartyRetreated =>
                ExpeditionEncounterOutcome.Setback,
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, null),
        };

    /// <summary>
    /// The expedition's single deterministic encounter. Deterministic from
    /// purely persisted inputs — team condition (average stamina fraction),
    /// each member's single best competency (whichever one they have actually
    /// practiced, "already earned in Farm/Quarry" per §11.2), supplies
    /// committed, and a seed derived from the expedition's own persisted id
    /// and start tick — so re-evaluating it after a save/load reload always
    /// reaches the same result (it never actually re-evaluates: see
    /// <see cref="Expedition.CompleteEncounter"/>, which stores it once).
    /// A healthy, fully-rested team can never roll a Setback; a tired team
    /// can. This keeps the very first expedition from being able to punish
    /// a new player outright while still making team condition matter.
    /// </summary>
    internal static int StableExpeditionSeed(int expeditionId, int startTick)
    {
        unchecked
        {
            uint value = (uint)expeditionId * 0x9E3779B9u;
            value ^= (uint)startTick + 0x85EBCA6Bu + (value << 6) + (value >> 2);
            value ^= value >> 16;
            value *= 0x7FEB352Du;
            value ^= value >> 15;
            return (int)value;
        }
    }

    /// <summary>
    /// Removes Forests only after both their natural reserve and their
    /// gathered stock are empty. The Forest remains as the owning
    /// storage location while gathered wood is waiting to be consumed;
    /// deleting it when only the reserve reaches zero would destroy
    /// player-owned stock. Other building kinds never trigger this path.
    /// </summary>
    private void DemolishDepletedForests()
    {
        List<BuildingId>? depleted = null;
        foreach (var pair in _buildings)
        {
            if (pair.Value.Kind != BuildingKind.Forest) continue;
            if (_naturalResourcePatches.ContainsKey(pair.Key.Value)) continue;
            if (pair.Value.WoodReserve > 0) continue;
            if (pair.Value.Stock > 0) continue;
            depleted ??= new List<BuildingId>();
            depleted.Add(pair.Key);
        }
        if (depleted is null) return;

        foreach (var id in depleted)
        {
            Building building = _buildings[id];
            RemoveBuildingInternal(id);
            _log.Record(_tick, WorldEventKind.ForestDemolished,
                WorldEventSubject.Building(id, building.DisplayName));
        }
        if (depleted.Count > 0)
        {
            RaiseBuildingChanged(depleted[0]);
        }
    }

    /// <summary>
    /// Once-per-day "mouths to feed" pressure. Every resident, working or idle,
    /// costs one Food at dawn — recruiting a citizen is never free
    /// upkeep-wise, even while they are unassigned. A shortfall never blocks
    /// or hurts anyone directly (that consequence stays owned by the existing
    /// stamina/vital
    /// status path in <see cref="ProcessCitizenNeedsAndStandingOrders"/>);
    /// it only records a causal, visible event so the player can see Food
    /// reserves are not keeping up with the population.
    /// </summary>
    private void ApplyResidentFoodRation()
    {
        SampleEarlyGameDawn();
        RegrowNaturalResources();
        ApplyExpeditionJornadaRations();
        // Only the mouths that are here. A citizen away eats what their party
        // carried, at this same boundary, so counting them again would feed one
        // person twice for one appetite — the double consumption the unified model
        // exists to prevent. Location decides which rule feeds them; there is still
        // one eater, one meal, one jornada.
        int ration = Upkeep.FoodPerResidentPerDay(CitizensInTheCity());
        if (ration <= 0) return;
        if (TryConsumeFood(ration)) return;
        _log.Record(
            _tick,
            WorldEventKind.FoodRationShortfall,
            WorldEventSubject.World("City"),
            amount: CitizensInTheCity());
    }

    /// <summary>How many citizens are here to be fed by the store.</summary>
    private int CitizensInTheCity()
    {
        int present = 0;
        foreach (Citizen citizen in _citizens.Values)
        {
            if (citizen.Commitment.Kind != CitizenCommitmentKind.Expedition) present++;
        }
        return present;
    }

    /// <summary>
    /// The jornada's meal for everyone who is not here to eat it. One ration per
    /// member, out of what their party shouldered at the gate.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Charged at the city's own daybreak and nowhere else: food is a need that
    /// arrives with the day, not a toll on the road, so a party home before the day
    /// turns over eats nothing and what it did not eat was never taken out of the
    /// store. The offline catch-up needs no rule of its own — a batch never crosses
    /// this boundary (see the workday clamp in the batch advance), so every jornada is
    /// charged by a stepped tick whether the player was watching or not.
    /// </para>
    /// <para>
    /// A jornada nobody could pay for is recorded and turns the party for home. That
    /// is the order losing priority to survival, and it is the case the squadron's own
    /// judgement is meant to prevent: reaching it means something unforeseen — a fight,
    /// most likely — spent the margin the posture was keeping.
    /// </para>
    /// </remarks>
    private void ApplyExpeditionJornadaRations()
    {
        foreach (Expedition expedition in _expeditions.Values)
        {
            if (expedition.Status != ExpeditionStatus.Active) continue;
            if (expedition.Objective.Kind != ExpeditionObjectiveKind.Gather) continue;
            int owed = expedition.RationsOwedPerJornada;
            int eaten = Math.Min(owed, expedition.RationsRemaining);
            if (eaten > 0
                && expedition.ReservationId is ResourceReservationId reservationId
                && _resources.ConsumeReserved(reservationId, eaten))
            {
                expedition.RecordJornadaMeal(eaten);
            }
            else
            {
                eaten = 0;
            }
            if (eaten >= owed) continue;
            _log.Record(
                _tick,
                WorldEventKind.ExpeditionRationShortfall,
                WorldEventSubject.Expedition(
                    expedition.Id.Value,
                    expedition.DisplayName),
                amount: owed - eaten);
            if (!expedition.HasTurnedAround)
            {
                expedition.ReachObjectiveAndBeginReturn(
                    _tick,
                    ExpeditionTiming.WaypointDistancePx(expedition),
                    ExpeditionTurnaroundReason.SuppliesLow);
            }
        }
    }

    /// <summary>
    /// Ground regrowth at the day boundary: what grows, grows back.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A recovery floor and not an income. A regrown unit is a place a citizen can
    /// walk to and gather from again; nothing reaches the store without the walk. The
    /// state it prevents is the one a player can reach in the opening having done
    /// nothing wrong except lose an expedition once: no food, no supplies, no dispatch,
    /// no food.
    /// </para>
    /// <para>
    /// Deliberately narrow. Only <see cref="NaturalResourceRegrowth.Renews"/> types
    /// recover, so the wood inside a felled tree and the stone that was picked up stay
    /// gone, and an exhausted expedition opportunity still never returns. A unit whose
    /// cell is now under a building or a corridor does not grow either — the same
    /// question the return path already asks, asked the same way.
    /// </para>
    /// </remarks>
    private void RegrowNaturalResources()
    {
        if (!NaturalResourceRegrowth.IsRegrowthDay(_tick)) return;
        foreach (NaturalResourcePatch patch in _naturalResourcePatches.Values)
        {
            if (!NaturalResourceRegrowth.Renews(patch.ResourceType)) continue;
            if (!_parcels.TryGetValue(patch.ParcelId, out CityParcel? parcel)) continue;
            NaturalResourcePatch target = patch;
            bool CanGrowAtUnit(int unitId)
            {
                NaturalResourceUnitPosition position = target.UnitPositions[unitId];
                return FrontageState(
                    position.GlobalRow(parcel),
                    position.GlobalFrontageColumn(parcel))
                    is not (FrontageCellState.ReservedByBuilding
                        or FrontageCellState.ReservedAsCorridor);
            }
            int grown = patch.Regenerate(
                NaturalResourceRegrowth.AmountPerUnit,
                NaturalResourceRegrowth.UnitCapacity,
                CanGrowAtUnit);
            if (grown <= 0) continue;
            RaisePatchChanged(patch.Id);
            // The resource travels in the amount, the way the discovery event carries
            // its opportunity kind: a typed enum crossing the boundary, so Presentation
            // picks the translation key and the domain never learns one.
            _log.Record(
                _tick,
                WorldEventKind.NaturalResourceRegrew,
                WorldEventSubject.World("Ground"),
                (int)patch.ResourceType);
        }
    }

    /// <summary>
    /// EG-0 dawn sample. Taken immediately before the ration is charged, so
    /// the Food horizon reports what the player woke up owning rather than
    /// what was left after breakfast — the former is the number the player
    /// actually plans against.
    ///
    /// <para>Dawn is the only honest sampling point for a per-day quantity:
    /// <see cref="WorldTimeAdvance"/> batches quiescent stretches, so anything
    /// counted per tick would under-report precisely the idle periods this
    /// measurement exists to expose.</para>
    /// </summary>
    private void SampleEarlyGameDawn()
    {
        int idle = 0;
        foreach (Citizen citizen in _citizens.Values)
        {
            if (citizen.Commitment.Kind == CitizenCommitmentKind.None) idle++;
        }
        _metrics.SampleDawn(
            foodStock: _resources.Available(ResourceType.Food),
            residentCount: _citizens.Count,
            idleCitizenCount: idle);
    }

    private void CompleteFinishedProjects()
    {
        if (_projects.Count == 0) return;
        List<BuildingId>? completed = null;
        foreach (var pair in _projects)
        {
            if (pair.Value.Progress >= pair.Value.RequiredWork)
            {
                completed ??= new List<BuildingId>();
                completed.Add(pair.Key);
            }
        }
        if (completed is null) return;
        for (int i = 0; i < completed.Count; i++)
        {
            BuildingId projectId = completed[i];
            if (_projects.TryGetValue(projectId, out ConstructionProject? project)
                && project.Kind == ConstructionKind.FoundingSite)
            {
                FoundingSiteModule? completedModule = project.CompleteActiveFoundingModule();
                if (completedModule == FoundingSiteModule.Canopy)
                {
                    CompleteProject(projectId);
                }
                else if (completedModule.HasValue)
                {
                    ReleaseFoundingModuleContributors(projectId, project);
                    NotifyFirstNightModuleCompleted(completedModule.Value);
                    RaiseProjectChanged(projectId);
                }
                continue;
            }
            if (_projects.TryGetValue(projectId, out project)
                && project.Kind == ConstructionKind.CultivationSite)
            {
                CompleteCultivationSiteProject(projectId);
                continue;
            }
            CompleteProject(projectId);
        }
    }

    /// <summary>
    /// Opens the main-dialogue node the spirit is currently speaking. The id is
    /// persisted, so a save taken mid-conversation resumes on the same line.
    /// </summary>
    public bool TryOpenFirstNightDialogue(string nodeId)
    {
        if (_firstNight is not { IsActive: true } night) return false;
        night.OpenDialogueNode(nodeId);
        return true;
    }

    /// <summary>
    /// Closes the current main-dialogue node and moves the night on. Only the
    /// stages the spirit drives advance this way; the build stages wait on a
    /// finished module instead, which is why this refuses them.
    /// </summary>
    public bool TryCloseFirstNightDialogue()
    {
        if (_firstNight is not { IsActive: true } night) return false;
        if (!FirstNightRules.WaitsForDialogue(night.Stage)
            && night.Stage is not (FirstNightStage.Manifested
                or FirstNightStage.OtherLightTold
                or FirstNightStage.Sleeping))
        {
            return false;
        }
        // The founder cannot fall asleep without somewhere to sleep. This is the
        // Bedroll's first mechanical meaning: until now it was only a cost, a
        // work total and a Canopy prerequisite, and CitizenLocation.AtHome is a
        // citizen's default value rather than proof that a shelter exists.
        if (night.Stage == FirstNightStage.OtherLightTold && !HasRestingPlace())
        {
            return false;
        }
        return AdvanceFirstNight();
    }

    /// <summary>
    /// Ends the authored first night without walking its stages.
    ///
    /// <b>Fixture seam.</b> Production reaches <see cref="FirstNightStage.Concluded"/>
    /// only through the sequence itself, or by restoring a pre-v31 save that the
    /// migration already marked concluded. Tests, however, mostly describe a
    /// city past its opening — rations at dawn, production cycles, expeditions —
    /// and those rules are not about the first night. Without this they would all
    /// run with the calendar held and quietly assert the wrong thing.
    /// No scene or panel may skip the sequence in real play. A10 moved this
    /// seam from <c>public</c> to <c>internal</c>: the only legitimate callers
    /// are the visual-regression harness (it routes through the controller's
    /// fixture seam, which itself reaches this method via the test assembly's
    /// <c>InternalsVisibleTo</c> grant) and the test assembly. The
    /// architecture guard
    /// <c>ArchitectureBoundaryTests.Presentation_ConcludesFirstNightOnlyInFixtures</c>
    /// pins the call sites, and the <c>ForFixtures</c> suffix keeps the intent
    /// unmissable at every one of them.
    /// </summary>
    internal void ConcludeFirstNightForFixtures()
    {
        if (_firstNight is not { IsActive: true } night) return;
        while (night.IsActive) night.TryAdvance(_tick);
    }

    /// <summary>
    /// Whether the city offers anywhere to sleep. A finished Home does, and so
    /// does a Bedroll inside an unfinished Founding Site — the deliberately
    /// rudimentary shelter of the first night, which exists long before the
    /// Canopy consolidates the site into a building.
    /// </summary>
    public bool HasRestingPlace() =>
        HasCompletedFirstShelter() || HasFoundingSiteModule(FoundingSiteModule.Bedroll);

    /// <summary>
    /// Advances the night one stage and records the fact. Kept private so the
    /// only ways forward are a closed dialogue node or a completed module —
    /// never a timer, which is what invariant 8 of the design doc protects.
    /// </summary>
    private bool AdvanceFirstNight()
    {
        if (_firstNight is not { } night) return false;
        FirstNightStage previous = night.Stage;
        if (!night.TryAdvance(_tick)) return false;
        if (night.Stage == FirstNightStage.Concluded)
        {
            // The spirit departs once per night, at the Sleeping → Concluded
            // boundary. Persisted as a significant event so the expedition
            // panel can gate the SpiritTrailSearch opportunity on its
            // presence and the chronicle can show the moment.
            _log.Record(
                _tick,
                WorldEventKind.SpiritDeparted,
                WorldEventSubject.World("FireSpirit"));
            _log.Record(_tick, WorldEventKind.DayBegan, WorldEventSubject.World("Sun"));
            // Surface the spirit-trail opportunity on the same tick so the
            // player can dispatch it immediately after the dawn — without
            // waiting for a subsequent Ensure call.
            EnsureStartingResourceExpeditionOpportunities();
        }
        return night.Stage != previous;
    }

    /// <summary>
    /// Lets a finished Founding Site module carry the night forward. Called
    /// after module completion so the sequence tracks the real worksite rather
    /// than a parallel counter that could disagree with it.
    /// </summary>
    private void NotifyFirstNightModuleCompleted(FoundingSiteModule module)
    {
        if (_firstNight is not { IsActive: true } night) return;
        if (!FirstNightRules.WaitsForModule(night.Stage)) return;
        if (FirstNightRules.ModuleFor(night.Stage) != module) return;
        AdvanceFirstNight();
    }

    /// <summary>
    /// Stop cause for a project the batched quiescent path skipped over. It
    /// keeps <see cref="ConstructionSimulation.SimulateTick"/>'s precedence so
    /// the batch cannot report a cause the per-tick path would never produce:
    /// a Founding Site waiting between modules stays
    /// <see cref="ConstructionStopCause.AwaitingModule"/> instead of being
    /// relabelled <see cref="ConstructionStopCause.NoWorkers"/> just because no
    /// one is assigned while it waits.
    /// </summary>
    private static ConstructionStopCause ResolveQuiescentProjectStopCause(
        ConstructionProject project,
        bool isLaborTime)
    {
        if (!project.Enabled) return ConstructionStopCause.Paused;
        if (!project.HasActiveWork) return ConstructionStopCause.AwaitingModule;
        if (project.Progress >= project.RequiredWork) return ConstructionStopCause.Completed;
        return isLaborTime
            ? ConstructionStopCause.NoWorkers
            : ConstructionStopCause.Night;
    }

    /// <summary>
    /// Whether a citizen is outside the city on an expedition. A project that
    /// finishes while one of its contributors is away clears their standing order
    /// and nothing else: sending them "home" from a worksite they are not at would
    /// stamp a city journey on someone who is on the road, and its arrival would set
    /// them down at home halfway through the expedition (#92).
    /// </summary>
    private static bool IsAwayFromCity(Citizen citizen) =>
        citizen.Commitment.Kind == CitizenCommitmentKind.Expedition;

    /// <summary>
    /// Frees the contributors of a Founding Site module that just finished
    /// while the site itself is still under way.
    ///
    /// Only the Canopy turns the site into a building, so only the Canopy used
    /// to run <see cref="CompleteProject"/>'s release loop. Campfire, Bedroll
    /// and Cache left every contributor committed to a worksite that had no
    /// active work, which made <see cref="Citizen.IsAvailable"/> false and
    /// therefore made <see cref="NaturalResourceGatherAvailability"/> answer
    /// <see cref="NaturalResourceGatherOutcome.WorkerUnavailable"/>. A lone
    /// founder could finish the Campfire and then find the gather action
    /// disabled with no way to reach the next module's materials short of
    /// unassigning themselves through the construction panel.
    ///
    /// The founder is placed at home rather than sent travelling: until the
    /// Canopy there is no Home building to walk to, and
    /// <see cref="CitizenLocation.AtHome"/> is exactly the location gathering
    /// already runs from.
    /// </summary>
    private void ReleaseFoundingModuleContributors(
        BuildingId projectId,
        ConstructionProject project)
    {
        var contributorIds = new List<CitizenId>(project.AssignedCitizenIds);
        foreach (CitizenId citizenId in contributorIds)
        {
            project.TryUnassign(citizenId);
            if (!_citizens.TryGetValue(citizenId, out Citizen? citizen)) continue;
            bool released = citizen.ReleaseCommitment(
                CitizenCommitmentKind.Construction,
                projectId.Value);
            if (!released || citizen.CurrentLocation == CitizenLocation.AtHome || IsAwayFromCity(citizen)) continue;
            if (HasCompletedFirstShelter())
            {
                citizen.BeginTravelHome(_tick, TravelTicksFor(citizen, returningHome: true));
            }
            else
            {
                citizen.SetLocation(CitizenLocation.AtHome);
            }
        }
    }

    private void CompleteCultivationSiteProject(BuildingId projectId)
    {
        if (!_projects.TryGetValue(projectId, out ConstructionProject? project)) return;
        var contributorIds = new List<CitizenId>(project.AssignedCitizenIds);
        _projects.Remove(projectId);
        RegisterCultivationSite(new CultivationSite(projectId));
        _log.Record(
            _tick,
            WorldEventKind.ProjectCompleted,
            WorldEventSubject.ConstructionProject(projectId, project.DisplayName));
        foreach (CitizenId citizenId in contributorIds)
        {
            project.TryUnassign(citizenId);
            if (_citizens.TryGetValue(citizenId, out Citizen? citizen))
            {
                bool released = citizen.ReleaseCommitment(
                    CitizenCommitmentKind.Construction,
                    projectId.Value);
                if (released && citizen.CurrentLocation != CitizenLocation.AtHome && !IsAwayFromCity(citizen))
                {
                    citizen.BeginTravelHome(_tick, TravelTicksFor(citizen, returningHome: true));
                }
            }
        }
        RaiseProjectChanged(projectId);
        RaiseCultivationSiteChanged(projectId);
    }

    public CultivationActionResult TrySowCultivationSite(
        BuildingId siteId,
        CitizenId? worker = null)
    {
        if (!_cultivationSites.TryGetValue(siteId, out CultivationSite? site))
        {
            return CultivationActionResult.Fail(CultivationActionOutcome.SiteNotFound);
        }
        if (ResolveWorker(worker) is not Citizen hand || !hand.IsAvailable)
        {
            return CultivationActionResult.Fail(CultivationActionOutcome.WorkerUnavailable);
        }
        if (site.State != CultivationPlotState.Prepared)
        {
            return CultivationActionResult.Fail(CultivationActionOutcome.WrongState);
        }
        if (!TryConsumeFood(CultivationRules.SeedFoodCost))
        {
            return CultivationActionResult.Fail(CultivationActionOutcome.MissingFood);
        }
        if (!site.TrySow(_tick))
        {
            return CultivationActionResult.Fail(CultivationActionOutcome.WrongState);
        }
        RaiseCultivationSiteChanged(siteId);
        return CultivationActionResult.Success(-CultivationRules.SeedFoodCost);
    }

    public CultivationActionResult TryHarvestCultivationSite(
        BuildingId siteId,
        CitizenId? worker = null)
    {
        if (!_cultivationSites.TryGetValue(siteId, out CultivationSite? site))
        {
            return CultivationActionResult.Fail(CultivationActionOutcome.SiteNotFound);
        }
        if (ResolveWorker(worker) is not Citizen hand || !hand.IsAvailable)
        {
            return CultivationActionResult.Fail(CultivationActionOutcome.WorkerUnavailable);
        }
        if (!site.TryHarvest())
        {
            return CultivationActionResult.Fail(CultivationActionOutcome.WrongState);
        }
        int harvested = _resources.DepositToCityInventory(
            ResourceType.Food,
            CultivationRules.HarvestFoodYield);
        _log.Record(
            _tick,
            WorldEventKind.CropHarvested,
            WorldEventSubject.CultivationSite(siteId, "Cultivation Site"),
            harvested);
        RaiseCultivationSiteChanged(siteId);
        return CultivationActionResult.Success(harvested);
    }

    private void AdvanceCultivationSites()
    {
        foreach (CultivationSite site in _cultivationSites.Values)
        {
            if (!site.AdvanceTo(_tick)) continue;
            _log.Record(
                _tick,
                WorldEventKind.CropReady,
                WorldEventSubject.CultivationSite(site.Id, "Cultivation Site"));
            RaiseCultivationSiteChanged(site.Id);
        }
    }

    private void RaiseCultivationSiteChanged(BuildingId siteId) =>
        CultivationSiteChanged?.Invoke(this, new CityWorldChangedEventArgs(siteId));

    /// <summary>
    /// Compares day/night state before and after the tick and
    /// moves citizens to the right place when the boundary
    /// crosses. Called once per world tick from
    /// <see cref="AdvanceWorldTick"/>. Returns <c>true</c> when the
    /// day/night state actually changed so the caller can emit the
    /// corresponding log event without re-deriving the comparison.
    /// </summary>
    private bool DetectAndApplyMobilisation(int previousTick, int currentTick)
    {
        bool wasDay = GameClock.IsDaytime(previousTick);
        bool isDay = GameClock.IsDaytime(currentTick);
        if (wasDay == isDay) return false;
        // Founding camp: there is no Home to return to and IsLaborTime() holds
        // at every hour, so neither boundary may pull the founder off the
        // worksite. The crossing is still reported so the sunrise/sunset event
        // fires and the clock reads correctly.
        if (!HasCompletedFirstShelter()) return true;
        if (wasDay) MobiliseForNight();
        else MobiliseForDay();
        return true;
    }

    /// <summary>
    /// All citizens go to the Home at night — assigned workers
    /// leave their production building to rest; idle citizens stay
    /// at home (they never left). Called on the day→night boundary.
    /// </summary>
    internal void MobiliseForNight()
    {
        foreach (var citizen in _citizens.Values)
        {
            if (citizen.Commitment.Kind != CitizenCommitmentKind.Expedition
                && citizen.CurrentLocation != CitizenLocation.AtHome)
            {
                citizen.BeginTravelHome(_tick, TravelTicksFor(citizen, returningHome: true));
            }
        }
        // The Home building's slot rendering reads CitizenLocation
        // directly; nothing else needs to fire here. UI listeners
        // re-render via the regular BuildingChanged signals that
        // follow in this tick.
    }

    /// <summary>
    /// Assigned citizens return to their production building;
    /// unassigned citizens stay at home. Called on the night→day
    /// boundary.
    /// </summary>
    internal void MobiliseForDay()
    {
        foreach (var citizen in _citizens.Values)
        {
            // Mirrors MobiliseForNight: someone on the road is not in the city to be
            // woken. Setting them at home ate the city's food and restored their stamina
            // every night of a long expedition (#92).
            if (IsAwayFromCity(citizen)) continue;
            citizen.SetLocation(CitizenLocation.AtHome);
        }
    }

    private void ProcessCitizenNeedsAndStandingOrders()
    {
        bool isDaytime = GameClock.IsDaytime(_tick);
        foreach (Citizen citizen in _citizens.Values)
        {
            CompleteDueTravel(citizen);
            if (citizen.CurrentLocation == CitizenLocation.AtHome)
            {
                if (citizen.VitalStatus != CitizenVitalStatus.Stable)
                {
                    if (citizen.WellFedRemainingTicks <= 0)
                    {
                        if (TryConsumeFood(StaminaRules.FoodConsumedPerRegen))
                        {
                            citizen.RestoreStamina(StaminaRules.RegenFromFood(
                                StaminaRules.FoodConsumedPerRegen,
                                citizen));
                            citizen.RefreshWellFedBuff();
                            citizen.MarkFoodReceived();
                        }
                        else
                        {
                            citizen.MarkFoodBlocked();
                        }
                    }
                    citizen.RestoreStamina(citizen.RegenPerTick());
                    citizen.CompleteVitalRecovery();
                }
                else if (!isDaytime)
                {
                    if (CityEconomyRules.IsMealTick(_tick)
                        && citizen.CurrentStamina < citizen.MaxStamina
                        && TryConsumeFood(StaminaRules.FoodConsumedPerRegen))
                    {
                        citizen.RestoreStamina(StaminaRules.RegenFromFood(
                            StaminaRules.FoodConsumedPerRegen,
                            citizen));
                        citizen.RefreshWellFedBuff();
                    }
                    citizen.RestoreStamina(citizen.RegenPerTick());
                }
            }

            // IsLaborTime, not isDaytime: the meal and rest rules above stay on
            // the clock, but re-dispatching a standing order must honour the
            // founding-camp bypass. Otherwise a founder who ends up at home
            // after 16:00 is never sent back to the worksite.
            if (!IsLaborTime()
                || citizen.VitalStatus != CitizenVitalStatus.Stable
                || citizen.IsWounded
                || citizen.Commitment.Kind is CitizenCommitmentKind.Expedition
                    or CitizenCommitmentKind.Recovery
                || citizen.CurrentLocation != CitizenLocation.AtHome
                || _tick < citizen.ResumeWorkNotBeforeTick
                || citizen.WorkOrder is not { } order
                || !IsStandingOrderEligible(order))
            {
                continue;
            }
            citizen.BeginTravelToAssignment(_tick, TravelTicksFor(citizen, returningHome: false));
        }
    }

    private void AdvanceWoundRecoveries(int tickCount = 1)
    {
        foreach (Citizen citizen in _citizens.Values)
        {
            if (citizen.Wound is not { } wound
                || citizen.Commitment.Kind != CitizenCommitmentKind.Recovery)
            {
                continue;
            }
            WorldEventId originatingEventId = wound.OriginatingEventId;
            if (!citizen.AdvanceWoundRecoveryTicks(tickCount)) continue;
            _log.Record(
                _tick,
                WorldEventKind.WoundRecoveryCompleted,
                WorldEventSubject.Citizen(citizen.Id, citizen.Name),
                causeEventId: originatingEventId);
        }
    }

    private bool IsStandingOrderEligible(CitizenWorkOrder order)
    {
        if (order.Kind == CitizenCommitmentKind.BuildingWork
            && _buildings.TryGetValue(order.TargetId, out Building? building))
        {
            return building.ProductionEnabled && building.Stock < building.MaxStock;
        }
        if (order.Kind == CitizenCommitmentKind.Construction
            && _projects.TryGetValue(order.TargetId, out ConstructionProject? project))
        {
            return project.Enabled && project.Progress < project.RequiredWork;
        }
        return false;
    }

    private void InterruptCitizensRequiringRecovery()
    {
        foreach (Citizen citizen in _citizens.Values)
        {
            if (citizen.CurrentLocation == CitizenLocation.AtWork
                && CitizenNeedsRules.RequiresRecovery(citizen))
            {
                citizen.BeginVitalRecovery(_tick, TravelTicksFor(citizen, returningHome: true));
            }
        }
    }

    /// <summary>
    /// Citizens physically visible at this building right now.
    /// For production buildings: assigned citizens whose
    /// <see cref="Citizen.CurrentLocation"/> is
    /// <see cref="CitizenLocation.AtWork"/>. For Home: every
    /// citizen whose location is
    /// <see cref="CitizenLocation.AtHome"/>.
    /// </summary>
    public IReadOnlyList<CitizenId> GetCurrentlyVisibleOccupants(Building building)
    {
        var ids = new List<CitizenId>();
        if (building.Kind == BuildingKind.Home)
        {
            foreach (var citizen in _citizens.Values)
            {
                if (citizen.CurrentLocation == CitizenLocation.AtHome)
                {
                    ids.Add(citizen.Id);
                }
            }
        }
        else
        {
            foreach (var citizenId in building.AssignedCitizenIds)
            {
                if (_citizens.TryGetValue(citizenId, out var citizen)
                    && citizen.CurrentLocation == CitizenLocation.AtWork)
                {
                    ids.Add(citizen.Id);
                }
            }
        }
        return ids;
    }

    /// <summary>
    /// Ends a journey whose arrival tick has passed. This is the only place a
    /// citizen stops being <see cref="CitizenLocation.InTransit"/> by travelling,
    /// and it runs inside the one canonical tick — so live play and offline
    /// catch-up reach the same state from the same world time. Presentation
    /// draws the journey and has no vote (<c>DEC-0023</c>).
    ///
    /// <para>
    /// Expedition travel is excluded for free: <see cref="Citizen.DispatchOnExpedition"/>
    /// enters <c>InTransit</c> without a start tick, so it has no arrival tick to
    /// be due. Every other in-transit citizen qualifies, including one with no
    /// commitment left — the previous commitment whitelist stranded exactly those
    /// citizens forever once <see cref="MobiliseForNight"/> had sent them home.
    /// </para>
    /// </summary>
    /// <summary>
    /// How long this citizen's next journey takes, from the geometry the city
    /// already stores and the citizen's own pace.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Replaces <see cref="CityEconomyRules.AbstractTravelTicks"/> at the point
    /// a journey starts. That constant applied one duration to every distance,
    /// which is why the same citizen looked slow walking to a nearby tree and
    /// fast walking to a distant worksite.
    /// </para>
    /// <para>
    /// A citizen with no home or no workplace gets the floor rather than zero:
    /// an unknown endpoint is a real state and must not mean instant arrival.
    /// </para>
    /// </remarks>
    internal int TravelTicksFor(Citizen citizen, bool returningHome)
    {
        ArgumentNullException.ThrowIfNull(citizen);
        BuildingId? home = PrimaryHome?.Id;
        BuildingId? workplace = citizen.WorkOrder?.TargetId;
        BuildingId? from = returningHome ? workplace : home;
        BuildingId? to = returningHome ? home : workplace;

        return CityTravel.TravelTicks(
            PlacementOf(from),
            PlacementOf(to),
            MovementSpeedOf(citizen));
    }

    /// <summary>
    /// Restamps every in-flight journey after a restore.
    /// </summary>
    /// <remarks>
    /// A journey's duration is a cached derivation, not a durable fact: the save
    /// records that a citizen is in transit and when they left, and the length
    /// of the trip is recomputed from the geometry that produced it. Without
    /// this, a save reloaded mid-journey would fall back to the flat default and
    /// arrive at a different tick than the session that wrote it — which is the
    /// offline/live equivalence the whole travel model rests on.
    /// <para>
    /// Must run after buildings, placements, work orders and citizen locations
    /// are all restored; it reads every one of them.
    /// </para>
    /// </remarks>
    internal void RestampTravelDurations()
    {
        foreach (Citizen citizen in _citizens.Values)
        {
            if (citizen.CurrentLocation != CitizenLocation.InTransit) continue;
            citizen.RestampTravelDuration(
                TravelTicksFor(citizen, citizen.IsReturningHome));
        }
    }

    private ParcelPlacement? PlacementOf(BuildingId? buildingId) =>
        buildingId is BuildingId id
            && _parcelPlacements.TryGetValue(id, out ParcelPlacement? placement)
                ? placement
                : null;

    /// <summary>
    /// The citizen's own walking pace, as the derived multiplier the statistics
    /// system already produces.
    /// </summary>
    /// <remarks>
    /// <c>MovementSpeed</c> existed and was read only by combat, so a citizen
    /// built for <c>Reach</c> moved faster in a fight and at everyone else's
    /// speed through their own city. Only the tempo family is computed here;
    /// the offensive and defensive ones cost work this does not need.
    /// </remarks>
    private static double MovementSpeedOf(Citizen citizen) =>
        TempoCalculator.Calculate(
            citizen.CubeProfile,
            citizen.EquipmentLoadout,
            new StatCalculationContext(
                StatisticsBalanceConfig.Default.MinimumSkillLevel,
                StatisticsBalanceConfig.Default.NeutralConditionFactor,
                citySupportFactor: 1.0,
                StatisticsBalanceConfig.Default)).MovementSpeed.Value;

    private static readonly TempoStatisticsCalculator TempoCalculator =
        new(StatisticsBalanceConfig.Default);

    private void CompleteDueTravel(Citizen citizen)
    {
        if (!citizen.AbstractTravelHasCompleted(_tick)) return;

        if (citizen.IsReturningHome)
        {
            citizen.SetLocation(CitizenLocation.AtHome);
            return;
        }

        BuildingId? assignmentId = citizen.CurrentAssignment;
        if (assignmentId is null)
        {
            // Travelling to work with no standing order left to arrive at. Settle
            // at home rather than leaving an unreachable destination in transit.
            citizen.SetLocation(CitizenLocation.AtHome);
            return;
        }

        if (!IsLaborTime())
        {
            // A journey can come due just after the workday boundary. Do not
            // leave the citizen idle at the threshold: preserve the standing
            // order and reverse the physical journey.
            citizen.BeginTravelHome(_tick, TravelTicksFor(citizen, returningHome: true));
            RaiseAssignmentChanged(assignmentId.Value);
            return;
        }

        citizen.SetLocation(CitizenLocation.AtWork);
        RaiseAssignmentChanged(assignmentId.Value);
    }

    /// <summary>
    /// An assignment target is either a building or a construction project;
    /// arrival changes what the corresponding panel shows either way.
    /// </summary>
    private void RaiseAssignmentChanged(BuildingId assignmentId)
    {
        if (_buildings.ContainsKey(assignmentId)) RaiseBuildingChanged(assignmentId);
        else if (_projects.ContainsKey(assignmentId)) RaiseProjectChanged(assignmentId);
    }

    private bool HasWorkerAtBuilding(Building building)
    {
        foreach (CitizenId citizenId in building.AssignedCitizenIds)
        {
            if (_citizens.TryGetValue(citizenId, out Citizen? citizen)
                && citizen.CurrentLocation == CitizenLocation.AtWork)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// First Home building in the world, or null if the city has
    /// none. Citizens are mobilised here at night; the UI uses it
    /// as the resting location. Seam: future slices with multiple
    /// homes may return the closest or the one with capacity.
    /// </summary>
    public Building? PrimaryHome
    {
        get
        {
            foreach (var building in _buildings.Values)
            {
                if (building.Kind == BuildingKind.Home) return building;
            }
            return null;
        }
    }

    /// <summary>
    /// Projects the citizen's durable context into one explainable current
    /// routine. This is safe to query with no Godot scene instantiated and is
    /// therefore shared by live UI, diagnostics and post-offline reconstruction.
    /// </summary>
    public CitizenRoutineSnapshot? GetCitizenRoutine(CitizenId citizenId)
    {
        if (!_citizens.TryGetValue(citizenId, out Citizen? citizen)) return null;

        BuildingId? shelterId = PrimaryHome?.Id;
        CitizenWorkOrder? order = citizen.WorkOrder;
        BuildingId? workplaceId = order?.TargetId;
        CitizenRoutineActivity activity;
        CitizenRoutineBlockReason blockReason = CitizenRoutineBlockReason.None;
        int? startedAt = null;
        int? expectedAt = null;
        int? nextTransition = null;
        BuildingId? originId = null;
        BuildingId? destinationId = null;
        CitizenContextLocation contextLocation;
        BuildingId? contextBuildingId;

        if (IsCitizenOnActiveExpedition(citizenId))
        {
            activity = CitizenRoutineActivity.OnExpedition;
            contextLocation = CitizenContextLocation.Unavailable;
            contextBuildingId = null;
        }
        else if (citizen.CurrentLocation == CitizenLocation.InTransit)
        {
            activity = citizen.IsReturningHome
                ? CitizenRoutineActivity.TravellingHome
                : CitizenRoutineActivity.TravellingToWork;
            contextLocation = CitizenContextLocation.InTransit;
            contextBuildingId = null;
            startedAt = citizen.TransitStartedAtTick;
            expectedAt = startedAt + citizen.TransitDurationTicks;
            nextTransition = expectedAt;
            originId = citizen.IsReturningHome ? workplaceId : shelterId;
            destinationId = citizen.IsReturningHome ? shelterId : workplaceId;
        }
        else if (citizen.Commitment.Kind == CitizenCommitmentKind.Recovery
            || citizen.VitalStatus != CitizenVitalStatus.Stable
            || citizen.IsWounded)
        {
            activity = CitizenRoutineActivity.Recovering;
            contextLocation = CitizenContextLocation.AtShelter;
            contextBuildingId = shelterId;
            blockReason = citizen.VitalStatus == CitizenVitalStatus.BlockedNoFood
                ? CitizenRoutineBlockReason.NoFood
                : citizen.IsWounded
                    ? CitizenRoutineBlockReason.Wounded
                    : CitizenRoutineBlockReason.Recovering;
            nextTransition = citizen.Wound is { } wound
                ? _tick + wound.RecoveryTicksRemaining
                : null;
        }
        else if (_gatheringTasks.TryGetValue(citizenId, out GatheringTask? gathering))
        {
            // The city counts it as work, because it is. A citizen out on the ground
            // taking branches is no more idle than one standing in a workshop, and
            // leaving them off the count made gathering look free.
            activity = CitizenRoutineActivity.Gathering;
            contextLocation = CitizenContextLocation.InTransit;
            contextBuildingId = null;
            startedAt = gathering.StartedAtTick;
            expectedAt = gathering.StartedAtTick + gathering.RequiredWork;
            nextTransition = expectedAt;
        }
        else if (citizen.CurrentLocation == CitizenLocation.AtWork)
        {
            contextLocation = CitizenContextLocation.AtWorkplace;
            contextBuildingId = workplaceId;
            nextTransition = GameClock.NextWorkdayEnd(_tick);
            (activity, blockReason) = ResolveWorkplaceActivity(order);
        }
        else
        {
            contextLocation = CitizenContextLocation.AtShelter;
            contextBuildingId = shelterId;
            (activity, blockReason) = ResolveAtHomeActivity(order);
            if (!GameClock.IsWorkday(_tick)) nextTransition = GameClock.NextWorkdayStart(_tick);
        }

        return new CitizenRoutineSnapshot(
            citizen.Id,
            activity,
            contextLocation,
            contextBuildingId,
            shelterId,
            originId,
            destinationId,
            startedAt,
            expectedAt,
            nextTransition,
            blockReason,
            citizen.CurrentLocation,
            order);
    }

    private (CitizenRoutineActivity Activity, CitizenRoutineBlockReason BlockReason)
        ResolveAtHomeActivity(CitizenWorkOrder? order)
    {
        if (order is null)
        {
            return GameClock.IsWorkday(_tick)
                ? (CitizenRoutineActivity.Leisure, CitizenRoutineBlockReason.NoAssignment)
                : (CitizenRoutineActivity.Resting, CitizenRoutineBlockReason.None);
        }
        if (!GameClock.IsWorkday(_tick))
        {
            return (CitizenRoutineActivity.OffDuty, CitizenRoutineBlockReason.OutsideWorkHours);
        }
        return ResolveWorkplaceActivity(order);
    }

    private (CitizenRoutineActivity Activity, CitizenRoutineBlockReason BlockReason)
        ResolveWorkplaceActivity(CitizenWorkOrder? order)
    {
        if (order is null)
        {
            return (CitizenRoutineActivity.Leisure, CitizenRoutineBlockReason.NoAssignment);
        }
        if (!GameClock.IsWorkday(_tick))
        {
            return (CitizenRoutineActivity.OffDuty, CitizenRoutineBlockReason.OutsideWorkHours);
        }
        if (order.Value.Kind == CitizenCommitmentKind.BuildingWork
            && _buildings.TryGetValue(order.Value.TargetId, out Building? building))
        {
            if (!building.ProductionEnabled)
            {
                return (CitizenRoutineActivity.WorkplaceIdle, CitizenRoutineBlockReason.WorkplacePaused);
            }
            if (building.Stock >= building.MaxStock)
            {
                return (CitizenRoutineActivity.WaitingForStorage, CitizenRoutineBlockReason.StorageFull);
            }
            if (building.StopCause == ProductionStopCause.MissingInputs)
            {
                return (CitizenRoutineActivity.WaitingForResources, CitizenRoutineBlockReason.MissingInputs);
            }
            return (CitizenRoutineActivity.Working, CitizenRoutineBlockReason.None);
        }
        if (order.Value.Kind == CitizenCommitmentKind.Construction
            && _projects.TryGetValue(order.Value.TargetId, out ConstructionProject? project))
        {
            if (!project.Enabled)
            {
                return (CitizenRoutineActivity.WorkplaceIdle, CitizenRoutineBlockReason.WorkplacePaused);
            }
            if (project.StopCause == ConstructionStopCause.MissingMaterials)
            {
                return (CitizenRoutineActivity.WaitingForResources, CitizenRoutineBlockReason.MissingInputs);
            }
            return (CitizenRoutineActivity.Working, CitizenRoutineBlockReason.None);
        }
        return (CitizenRoutineActivity.Unavailable, CitizenRoutineBlockReason.NoAssignment);
    }

    private void ApplyUpkeep()
    {
        // Upkeep is dormant. The seam remains so a future slice can
        // reactivate building-driven demand (e.g. Smithy tool wear,
        // depot maintenance) without re-introducing the placeholder
        // "abstract city upkeep" that previously drained Quarry stone
        // for no playable reason. Re-enable here AND in
        // TryAdvanceQuiescentTicks when real demand exists.
        // Until then the dormant seam cannot accidentally regain a
        // passive consumer — invoking ApplyUpkeep fails loudly so a
        // regression that routes through it cannot stay green in
        // CI for long. Activation lands with EG-5C (#32).
        throw new InvalidOperationException(
            "Upkeep is dormant. Activate the seam with the building-driven demand landing in EG-5C (#32).");
    }

    private void ApplyNightRest(Building building)
    {
        building.StopCause = ProductionStopCause.Night;
        RaiseBuildingChanged(building.Id);
    }

    private void DecrementAllWellFed()
    {
        foreach (var citizen in _citizens.Values)
        {
            citizen.AdvanceWellFedTick();
        }
    }

    /// <summary>
    /// One building tick in isolation. Performs eat / passive
    /// regen (buff-aware) / cost / contributing / produce /
    /// experience, sets the building's
    /// <see cref="Building.StopCause"/>, and returns the stock
    /// added. Does not raise <see cref="BuildingChanged"/> —
    /// callers decide whether to notify the UI.
    /// </summary>
    internal int SimulateBuildingTick(Building building)
        => _production.SimulateTick(building);

    private void CompleteProject(BuildingId projectId)
    {
        if (!_projects.TryGetValue(projectId, out var project)) return;
        var contributorIds = new List<CitizenId>(project.AssignedCitizenIds);

        var building = CreateCompletedBuilding(project);

        RegisterBuilding(building);
        RaiseBuildingChanged(building.Id);
        // EG-0: "time to first shelter" is the headline opening measurement.
        // Recorded here rather than from the event log because retention is
        // bounded to 128 events and a long run would drop the very event the
        // measurement depends on.
        if (building.Kind == BuildingKind.Home)
        {
            _metrics.RecordFirstShelterCompleted(_tick);
        }
        _log.Record(_tick, WorldEventKind.ProjectCompleted,
            WorldEventSubject.ConstructionProject(project.Id, project.DisplayName));
        _log.Record(_tick, WorldEventKind.BuildingCreated,
            WorldEventSubject.Building(building.Id, building.DisplayName));

        foreach (var cid in contributorIds)
        {
            project.TryUnassign(cid);
            if (_citizens.TryGetValue(cid, out var c))
            {
                bool released = c.ReleaseCommitment(
                    CitizenCommitmentKind.Construction,
                    projectId.Value);
                if (released && c.CurrentLocation != CitizenLocation.AtHome && !IsAwayFromCity(c))
                {
                    c.BeginTravelHome(_tick, TravelTicksFor(c, returningHome: true));
                }
            }
        }

        _projects.Remove(projectId);
        RaiseProjectChanged(projectId);
    }

    private static Building CreateCompletedBuilding(ConstructionProject project)
    {
        Building building = project.Kind switch
        {
        ConstructionKind.Farm => new Building(
            id: project.Id,
            displayName: project.DisplayName,
            kind: BuildingKind.Farm,
            producedResourceType: ResourceType.Food,
            producedCompetencyId: CompetencyId.Farming,
            workerCapacity: 5,
            visualCapacity: 5,
            baseProductionPerWorker: 1,
            storageCapacity: CityEconomyRules.FarmStorageCapacity,
            resourceLabel: "Food",
            resourceUnit: "food"),
        ConstructionKind.Quarry => new Building(
            id: project.Id,
            displayName: project.DisplayName,
            kind: BuildingKind.Quarry,
            producedResourceType: ResourceType.Stone,
            producedCompetencyId: CompetencyId.Mining,
            workerCapacity: 6,
            visualCapacity: 3,
            baseProductionPerWorker: 1,
            storageCapacity: CityEconomyRules.QuarryStorageCapacity,
            resourceLabel: "Stone",
            resourceUnit: "stone"),
        ConstructionKind.TownHall => new Building(
            id: project.Id,
            displayName: project.DisplayName,
            kind: BuildingKind.TownHall,
            producedResourceType: ResourceType.Stone,
            producedCompetencyId: CompetencyId.Construction,
            workerCapacity: 0,
            visualCapacity: 0,
            baseProductionPerWorker: 0,
            storageCapacity: 0,
            resourceLabel: "Prospect",
            resourceUnit: "prospect",
            productionEnabled: false),
        _ => new Building(
            id: project.Id,
            displayName: project.DisplayName,
            kind: BuildingKind.Home,
            producedResourceType: ResourceType.Stone,
            producedCompetencyId: CompetencyId.Mining,
            workerCapacity: 5,
            visualCapacity: 5,
            baseProductionPerWorker: 0,
            storageCapacity: 0,
            resourceLabel: "Rest",
            resourceUnit: "rest",
            productionEnabled: false),
        };
        if (project.Kind == ConstructionKind.FoundingSite)
        {
            building.RestoreFoundingSiteOriginModules(project.CompletedFoundingModules);
        }
        return building;
    }

    public void ConfigureProductionPolicy(BuildingId buildingId, bool enabled, int minStock, int maxStock)
    {
        if (!_buildings.TryGetValue(buildingId, out var building))
        {
            return;
        }

        building.ConfigureProductionPolicy(enabled, minStock, maxStock);
        RaiseBuildingChanged(buildingId);
    }

    /// <summary>
    /// Flips a building's <see cref="Building.ProductionEnabled"/>
    /// flag without touching its reactive <c>MinStock</c>/
    /// <c>MaxStock</c> pair. The presentation layer uses this when the
    /// player toggles the simple on/off button. Future slices that
    /// expose the pair as a UI again will revert to
    /// <see cref="ConfigureProductionPolicy"/>.
    /// </summary>
    public void SetProductionEnabled(BuildingId buildingId, bool enabled)
    {
        if (!_buildings.TryGetValue(buildingId, out var building))
        {
            return;
        }

        building.ConfigureProductionPolicy(
            enabled,
            building.MinStock,
            building.MaxStock);
        RaiseBuildingChanged(buildingId);
    }

    internal void AdvanceWorldClock(int tickCount)
    {
        if (tickCount > 0) _tick += tickCount;
    }

    /// <summary>
    /// Fast-forwards a world that has no buildings and no
    /// construction projects. Otherwise the caller must step the
    /// world tick by tick so the worksite can advance.
    /// </summary>
    internal void AdvanceIdleTicks(int tickCount)
    {
        if (tickCount <= 0) return;
        if (_buildings.Count != 0
            || _projects.Count != 0
            || _cultivationSites.Count != 0
            || _expeditions.Values.Any(expedition =>
                expedition.Status == ExpeditionStatus.Active))
        {
            throw new InvalidOperationException(
                "Idle fast-forward requires a world with no buildings, projects, or active expeditions.");
        }

        _tick += tickCount;
        foreach (var citizen in _citizens.Values)
        {
            citizen.AdvanceWellFedTicks(tickCount);
        }
        // Same founding-camp exemption as the stepped boundary above.
        if (HasCompletedFirstShelter())
        {
            if (GameClock.IsDaytime(_tick)) MobiliseForDay();
            else MobiliseForNight();
        }
    }

    /// <summary>
    /// Advances a same-phase range for a city that has structures but no work
    /// assignments. Returns the number of ticks consumed, or zero when the
    /// canonical per-tick path is required. Day/night boundaries are excluded
    /// so mobilisation and its causal event remain canonical stepped ticks.
    /// </summary>
    internal int TryAdvanceQuiescentTicks(int maxTickCount)
    {
        // No combat clause any more. An open fight used to stop the batcher outright,
        // which was affordable while one game held about one real fight; with every
        // encounter fought there are several per sortie, and refusing to batch through
        // them would turn an offline week into a week of stepped ticks. The fight is
        // advanced for real inside the batch instead — see AdvanceExpeditionFight.
        if (maxTickCount <= 0
            || HasAnyWorkAssignment()
            || _citizens.Values.Any(citizen =>
                citizen.Commitment.Kind == CitizenCommitmentKind.Recovery
                && citizen.CurrentLocation != CitizenLocation.AtHome))
        {
            return 0;
        }

        foreach (var building in _buildings.Values)
        {
            if (building.Kind == BuildingKind.Forest
                && building.WoodReserve <= 0
                && building.Stock <= 0)
            {
                return 0;
            }
        }
        foreach (var project in _projects.Values)
        {
            if (project.AssignedCount > 0 || project.Progress >= project.RequiredWork)
            {
                return 0;
            }
        }

        int dayTick = ((_tick % GameClock.TicksPerInGameDay)
            + GameClock.TicksPerInGameDay) % GameClock.TicksPerInGameDay;
        // The configured workday is no longer the whole "first half" of
        // the in-game day. The original formula assumed day = [0, DayTicks),
        // which broke once WorkdayStartTick moved to 1200. Compute the
        // ticks-until-boundary against the ABSOLUTE tick (the helpers
        // return absolute ticks) — subtracting the relative `dayTick`
        // would silently walk past a dawn boundary when _tick straddles
        // the day wrap (e.g. _tick = 4799 has dayTick = 1199 but the
        // next dawn is at absolute tick 4800).
        int lastTickInPhase = GameClock.IsDaytime(_tick)
            ? GameClock.NextWorkdayEnd(_tick) - 1
            : GameClock.NextWorkdayStart(_tick) - 1;
        int ticksBeforeBoundary = lastTickInPhase - _tick;
        int tickCount = Math.Min(maxTickCount, ticksBeforeBoundary);
        int recoveryBoundary = _citizens.Values
            .Where(citizen => citizen.Commitment.Kind == CitizenCommitmentKind.Recovery)
            .Select(citizen => citizen.Wound?.RecoveryTicksRemaining ?? 0)
            .Where(remaining => remaining > 0)
            .DefaultIfEmpty(int.MaxValue)
            .Min();
        tickCount = Math.Min(tickCount, recoveryBoundary);
        // Zero means "stop here", not "no boundary", so it cannot be filtered out like a
        // quiescent subsystem's. A party standing on the stretch edge it has just crossed,
        // or in an abstract fight due to resolve on this very tick, is asking for a
        // stepped tick — and dropping that answer let the batch swallow the whole
        // remaining span: measured with two parties in flight, a live session walked one
        // of them 512 px while the catch-up walked it 7,680, because every stretch after
        // the first edge was jumped instead of rolled. The travel boundary below already
        // had this shape; the expeditions did not.
        int expeditionBoundary = int.MaxValue;
        foreach (Expedition expedition in _expeditions.Values)
        {
            if (expedition.Status != ExpeditionStatus.Active) continue;
            int untilBoundary = ExpeditionTicksUntilNextBoundary(expedition);
            if (untilBoundary <= 0) return 0;
            expeditionBoundary = Math.Min(expeditionBoundary, untilBoundary);
        }
        tickCount = Math.Min(tickCount, expeditionBoundary);
        int cropBoundary = _cultivationSites.Values
            .Where(site => site.State is CultivationPlotState.Sown
                or CultivationPlotState.Growing)
            .Select(site => site.ReadyAtTick.HasValue
                ? site.ReadyAtTick.Value - _tick
                : int.MaxValue)
            .Where(remaining => remaining > 0)
            .DefaultIfEmpty(int.MaxValue)
            .Min();
        tickCount = Math.Min(tickCount, cropBoundary);
        // A gather in progress is a scheduled state change like a crop or a journey: the
        // batch stops on the tick it finishes, so a world caught up offline books the
        // resource on the same tick a live session would have.
        int gatheringBoundary = _gatheringTasks.Values
            .Select(task => task.RequiredWork - task.Progress)
            .Where(remaining => remaining > 0)
            .DefaultIfEmpty(int.MaxValue)
            .Min();
        tickCount = Math.Min(tickCount, gatheringBoundary);
        // A journey in flight is a scheduled state change like any other. The
        // guards above (no work assignment, no travelling patient) cover most
        // travellers, but not one who was sent home after losing their
        // commitment — batching straight over their arrival tick would leave
        // them InTransit for the whole catch-up.
        //
        // Stops one tick *short* of the arrival, unlike the boundaries above:
        // batching moves the clock without running the per-tick rules, so the
        // arrival tick itself has to be reached by a canonical stepped tick or
        // nothing would complete the journey. Landing the batch exactly on the
        // arrival would consume it silently and leave the citizen walking.
        int travelBoundary = int.MaxValue;
        foreach (Citizen citizen in _citizens.Values)
        {
            if (citizen.TravelArrivalTick is not int arrivesAt) continue;
            travelBoundary = Math.Min(travelBoundary, arrivesAt - _tick - 1);
        }
        if (travelBoundary <= 0) return 0;
        tickCount = Math.Min(tickCount, travelBoundary);
        if (tickCount <= 0) return 0;
        // The fights come first and may shorten the batch: a fight that ends inside it is
        // where the batch has to stop, because what the party does with the ticks after it
        // depends on how the fight went.
        tickCount = SettleOpenFightsWithinBatch(
            tickCount,
            out Dictionary<ExpeditionId, int>? ticksSpentFighting);
        if (tickCount <= 0) return 0;

        ApplyUpkeepBatch(tickCount);
        bool isDaytime = GameClock.IsDaytime(_tick);
        // Stop causes are labour facts, so they read IsLaborTime() exactly like
        // the per-tick loop does. Reading GameClock.IsDaytime directly here used
        // to report `night` for a founding camp that the bypass keeps working at
        // any hour. The citizen meal/rest branch below deliberately stays on the
        // raw clock, mirroring ProcessCitizenNeedsAndStandingOrders.
        bool isLaborTime = IsLaborTime();
        foreach (var building in _buildings.Values)
        {
            building.LastTickProduction = 0;
            building.StopCause = isLaborTime
                ? BuildingProductionSimulation.ResolveStopCauseWhenNotProducing(building)
                : ProductionStopCause.Night;
        }
        foreach (var project in _projects.Values)
        {
            project.LastTickProgressAdded = 0;
            project.StopCause = ResolveQuiescentProjectStopCause(project, isLaborTime);
        }
        foreach (var citizen in _citizens.Values)
        {
            if (!isDaytime
                && citizen.Commitment.Kind != CitizenCommitmentKind.Expedition)
            {
                int fedTicks = Math.Min(tickCount, citizen.WellFedRemainingTicks);
                citizen.RestoreStamina(
                    StaminaRules.BaseRegenPerTick * tickCount
                    + StaminaRules.WellFedRegenBonus * fedTicks);
            }
            citizen.AdvanceWellFedTicks(tickCount);
        }
        _tick += tickCount;
        AdvanceCultivationSites();
        AdvanceWoundRecoveries(tickCount);
        AdvanceGathering(tickCount);
        AdvanceExpeditionPhases(tickCount, ticksSpentFighting);
        CompleteFinishedExpeditions();
        return tickCount;
    }

    /// <summary>
    /// The next tick this expedition needs the world to stop skipping on.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Offline catch-up batches over quiescent stretches, so a boundary this
    /// misses is a boundary that gets stamped late — and a live run and an
    /// offline run then disagree about when the objective was reached.
    /// </para>
    /// <para>
    /// Every boundary is now a <em>distance</em> away, so the question is how many
    /// ticks of walking separate the party from it. Asked fresh each time and never
    /// stored: if the pace changes the answer changes, and the per-tick walk is
    /// what actually decides the boundary either way. The old version added the
    /// road's charge back onto tick offsets to land on the right wall-clock tick;
    /// there is nothing to add back once the batcher measures the gap in pixels.
    /// </para>
    /// </remarks>
    private int ExpeditionTicksUntilNextBoundary(Expedition expedition)
    {
        // A diced road makes every stretch edge a boundary. Batching past one would
        // roll it late: the find would land at the end of the jump instead of where
        // the party met it, and a fight would start after the party had already
        // walked past it — so an offline catch-up would arrive at a different tick
        // than a live run with the same road. This is the whole reason the batcher
        // asks.
        if (expedition.Objective.Kind == ExpeditionObjectiveKind.Gather
            && !expedition.HasTurnedAround)
        {
            double nextStretchEdge =
                (expedition.LastRolledStretchIndex + 1)
                * ExpeditionExplorationConfig.Default.StretchPx;
            return CityTravel.WalkTicksFor(nextStretchEdge - expedition.PositionX);
        }

        double distanceToBoundary = expedition.Phase switch
        {
            ExpeditionPhase.Outbound =>
                ExpeditionTiming.EncounterDistancePx(expedition) - expedition.PositionX,
            ExpeditionPhase.Objective =>
                ExpeditionTiming.WaypointDistancePx(expedition) - expedition.PositionX,
            // Both homeward phases end at the city gate.
            ExpeditionPhase.Returning or ExpeditionPhase.Retreating => expedition.PositionX,
            // A fight is not a place, and a party standing in one is not getting closer
            // to anything: it asks for no boundary of its own. The batch is bounded by
            // everything else the world has scheduled, and the fight takes as many of
            // those ticks as it needs — the rest are walked. Returning zero here, as this
            // did, meant every fight was resolved one stepped tick at a time.
            _ => double.PositiveInfinity,
        };
        if (double.IsPositiveInfinity(distanceToBoundary)) return int.MaxValue;
        return CityTravel.WalkTicksFor(distanceToBoundary);
    }

    private void ApplyUpkeepBatch(int tickCount)
    {
        // Upkeep is dormant. See ApplyUpkeep above for the rationale.
        _ = tickCount;
    }

    /// <summary>
    /// Current production amount per economic cycle for the given building.
    /// </summary>
    public int CurrentProductionRate(BuildingId buildingId)
    {
        if (!_buildings.TryGetValue(buildingId, out var building))
        {
            return 0;
        }

        var presentWorkers = new List<Citizen>();
        foreach (CitizenId citizenId in building.AssignedCitizenIds)
        {
            if (_citizens.TryGetValue(citizenId, out Citizen? citizen)
                && citizen.CurrentLocation == CitizenLocation.AtWork)
            {
                presentWorkers.Add(citizen);
            }
        }
        return BuildingProductionCalculator.ProductionPerTick(presentWorkers, building);
    }

    private void RaiseBuildingChanged(BuildingId buildingId)
    {
        BuildingChanged?.Invoke(this, new CityWorldChangedEventArgs(buildingId));
    }

    /// <summary>
    /// Removes a building from the world without raising an event.
    /// Used by the per-tick depletion sweep that might demolish
    /// several forests in one pass; the caller emits one
    /// <see cref="RaiseBuildingChanged"/> for the batch when needed.
    /// Free any assigned citizens via
    /// <see cref="TryUnassignCitizen"/> first so the world state
    /// stays consistent.
    /// </summary>
    private void RemoveBuildingInternal(BuildingId buildingId)
    {
        if (!_buildings.TryGetValue(buildingId, out var building)) return;

        // Free assigned citizens so they can be re-assigned elsewhere.
        var assignedCopy = new List<CitizenId>(building.AssignedCitizenIds);
        foreach (var citizenId in assignedCopy)
        {
            TryUnassignCitizen(buildingId, citizenId);
        }
        _buildings.Remove(buildingId);
        _parcelPlacements.Remove(buildingId);
    }

    /// <summary>
    /// Public demolition path: removes a building immediately and
    /// notifies subscribers. Used when the player explicitly tears
    /// down a building (future slice). Today's <see cref="DemolishDepletedForests"/>
    /// sweep batches internally to avoid per-building event spam.
    /// </summary>
    public bool RemoveBuilding(BuildingId buildingId)
    {
        if (!_buildings.ContainsKey(buildingId)) return false;
        RemoveBuildingInternal(buildingId);
        RaiseBuildingChanged(buildingId);
        return true;
    }

    private void RaiseProjectChanged(BuildingId projectId)
    {
        ProjectChanged?.Invoke(this, new CityWorldChangedEventArgs(projectId));
    }
}
