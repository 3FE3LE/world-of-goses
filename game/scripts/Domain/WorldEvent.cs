#nullable enable
namespace WorldofGoses.Domain;

/// <summary>
/// Categorical kind for a <see cref="WorldEvent"/>. Presentation may
/// map these semantic values to icons and colours, but the domain does
/// not carry asset paths or engine-specific data.
/// </summary>
public enum WorldEventKind
{
    StockProduced,
    StockCapped,
    WorkersExhausted,
    WorkerRecovered,
    DayBegan,
    NightBegan,
    ProjectProgressed,
    ProjectPaused,
    ProjectResumed,
    ProjectCompleted,
    BuildingCreated,
    WellFedExpired,
    ProductionBlocked,
    ForestDemolished,
    MigrantArrived,
    ExpeditionDispatched,
    ExpeditionReturned,
    ExpeditionFailed,
    ExpeditionCancelled,
    FoodRationShortfall,

    /// <summary>
    /// A party away from the city reached a jornada it could not feed. Its own kind and
    /// not the city's: the ones who went unfed are not residents and they are not at
    /// home, so the city's wording would have been false about both.
    /// </summary>
    ExpeditionRationShortfall,

    /// <summary>
    /// The road held someone. Not a resource and not a fight: a person met at the far end
    /// of an errand, who walked back with the party and is now waiting for an answer.
    /// </summary>
    CitizenMetOnTheRoad,

    /// <summary>The camp said no, or said nothing, and the person walked on.</summary>
    ProspectMovedOn,
    ExpeditionEncounterResolved,
    ExpeditionRetreated,
    WoundSustained,
    WoundRecoveryStarted,
    WoundRecoveryCompleted,
    TerritoryAdvanced,
    CropReady,
    CropHarvested,

    /// <summary>
    /// The fire spirit leaves the founder's camp at dawn
    /// (<c>docs/systems/first-night.md</c> §11). Marks the
    /// transition from the authored first night to the regular
    /// simulation; the spirit trail becomes readable in the chronicle
    /// and unlocks the <see cref="ResourceOpportunityKind.SpiritTrailSearch"/>
    /// expedition. Emitted once per night by
    /// <c>CityWorld.AdvanceFirstNight</c> when the stage crosses from
    /// <see cref="FirstNightStage.Sleeping"/> to
    /// <see cref="FirstNightStage.Concluded"/>.
    /// </summary>
    SpiritDeparted,

    /// <summary>
    /// An expedition found a place worth coming back to, and the city gained a new
    /// resource opportunity it can send a sortie against.
    /// </summary>
    /// <remarks>
    /// The one event that keeps the pillar alive: every source is finite, so without
    /// something that opens new ones the city runs out of anywhere to go. The canon
    /// names three doors — recognition, route safety, territorial access — and this is
    /// the first of them. Emitted by <c>CityWorld</c> when a stretch of road rolls
    /// <see cref="ExpeditionStretchOutcome.Discovery"/>.
    /// </remarks>
    ResourceOpportunityDiscovered,

    /// <summary>The ground grew back some of what was taken from it.</summary>
    /// <remarks>
    /// The counterpart to the finite outside, and it has to be visible: a player who
    /// lost an expedition and emptied the store needs to see that there is somewhere
    /// to start again, not discover it by walking there on a hunch. Emitted at the
    /// regrowth boundary by <c>CityWorld</c>, once per patch that actually recovered
    /// something — never for a patch that was already full.
    /// </remarks>
    NaturalResourceRegrew,

    /// <summary>
    /// Someone left through the gate with a gather unfinished, and the gather was
    /// called off (#92). The amount is the <see cref="ResourceType"/> they were
    /// gathering. Worth telling: the player chose the expedition, not the loss.
    /// </summary>
    GatheringAbandoned,
}

/// <summary>
/// Opaque identifier for an event in the log. Returned as a string
/// form via <see cref="ToString"/> so the offline report can carry
/// causal links back to earlier events without exposing the integer.
/// </summary>
public readonly record struct WorldEventId(int Value)
{
    public override string ToString() => $"evt-{Value:D4}";
}

public enum WorldEventSubjectKind
{
    World,
    Building,
    ConstructionProject,
    Citizen,
    Expedition,
    Parcel,
    /// <summary>
    /// A ground resource patch — i.e. a <see cref="NaturalResourcePatch"/>
    /// outside the Forest building. EG-1 introduces this subject kind so
    /// gathering from Branches / Plant Fiber / Small Stone / Wild Food
    /// patches can be recorded with their own causal context.
    /// </summary>
    Patch,
    CultivationSite,
}

/// <summary>
/// Durable identity of the entity an event concerns. <see cref="DisplayName"/>
/// is a captured label for presentation and is deliberately not used as identity.
/// </summary>
public readonly record struct WorldEventSubject(
    WorldEventSubjectKind Kind,
    int? EntityId,
    string DisplayName)
{
    public static WorldEventSubject World(string displayName) =>
        new(WorldEventSubjectKind.World, null, displayName);

    public static WorldEventSubject Building(BuildingId id, string displayName) =>
        new(WorldEventSubjectKind.Building, id.Value, displayName);

    public static WorldEventSubject ConstructionProject(BuildingId id, string displayName) =>
        new(WorldEventSubjectKind.ConstructionProject, id.Value, displayName);

    public static WorldEventSubject Citizen(CitizenId id, string displayName) =>
        new(WorldEventSubjectKind.Citizen, id.Value, displayName);

    public static WorldEventSubject Expedition(int id, string displayName) =>
        new(WorldEventSubjectKind.Expedition, id, displayName);

    public static WorldEventSubject Parcel(ParcelId id, string displayName) =>
        new(WorldEventSubjectKind.Parcel, id.Value, displayName);

    public static WorldEventSubject Patch(int patchId, string displayName) =>
        new(WorldEventSubjectKind.Patch, patchId, displayName);

    public static WorldEventSubject CultivationSite(BuildingId id, string displayName) =>
        new(WorldEventSubjectKind.CultivationSite, id.Value, displayName);
}

/// <summary>
/// One discrete fact the world produced at a specific tick. Events
/// are the source of truth for the offline report and the future
/// causal log; the aggregate counters in
/// <see cref="OfflineProgressionReport"/> are derived from this list
/// so the two never disagree.
///
/// Events are produced by <see cref="CityWorld.AdvanceWorldTick"/> as
/// side effects of the simulation; they are intentionally
/// immutable so consumers can sort, filter, and re-emit them
/// without coordinating with the producer.
/// </summary>
public sealed class WorldEvent
{
    public WorldEventId Id { get; }
    public int Tick { get; }
    public WorldEventKind Kind { get; }
    public WorldEventSubject Subject { get; }
    public string SubjectName => Subject.DisplayName;
    public int Amount { get; }
    public WorldEventId? CauseEventId { get; }

    public WorldEvent(
        WorldEventId id,
        int tick,
        WorldEventKind kind,
        WorldEventSubject subject,
        int amount,
        WorldEventId? causeEventId)
    {
        Id = id;
        Tick = tick;
        Kind = kind;
        Subject = subject;
        Amount = amount;
        CauseEventId = causeEventId;
    }

}
