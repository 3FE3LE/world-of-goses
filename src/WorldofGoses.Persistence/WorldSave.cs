#nullable enable
using System.Collections.Generic;

using WorldofGoses.Domain;
namespace WorldofGoses.Persistence;

/// <summary>
/// Plain-data transfer object describing a serializable snapshot of
/// the domain state. Kept deliberately separate from
/// <see cref="CityWorld"/> so the persistence layer can evolve
/// without forcing domain refactors.
///
/// All fields are public properties with getters and setters so
/// that <c>System.Text.Json</c> can populate them during
/// deserialization. The shape is intentionally explicit (no records
/// / init-only properties) to make version migrations tractable
/// later: adding a property to <see cref="WorldSave"/> is
/// non-breaking for older saves that omit it.
/// </summary>
public sealed class WorldSave
{
    /// <summary>
    /// Current save schema version. Bumped on backwards-incompatible
    /// changes. Retired versions are rejected before restore so the
    /// controller can start a new onboarding flow without mutation.
    ///
    /// <para>Version history:</para>
    /// <list type="bullet">
    ///   <item><description>v1 — retired founding prototype (5 citizens, 3 buildings seeded).</description></item>
    ///   <item><description>v2 — founding-hero slice with single-target production policy.</description></item>
    ///   <item><description>v3 — recipes + min/max stock range + priority + CauseEventId wiring.</description></item>
    ///   <item><description>v4 — explicit gender identity stored on CitizenProfile.</description></item>
    ///   <item><description>v5 — bounded, selective causal-event history.</description></item>
    ///   <item><description>v6 — durable resource reservations and building input stock.</description></item>
    ///   <item><description>v7 — stable natural-resource units and citizen resource visits.</description></item>
    ///   <item><description>v8 — persistent parcels and natural-resource patches.</description></item>
    ///   <item><description>v9 — persistent building/project parcel placements.</description></item>
    ///   <item><description>v10 — one bounded natural-resource unit per parcel lot.</description></item>
    ///   <item><description>v11 — city-owned gathered inventory.</description></item>
    ///   <item><description>v12 — cosmetic appearance variant per citizen.</description></item>
    ///   <item><description>v13 — persisted abstract reconnaissance expeditions.</description></item>
    ///   <item><description>v14 — retired the `BuildingKind.Forest` compatibility adapter. Wood lives in `NaturalResourcePatches` and `CityInventory`; the Forest building entity no longer exists.</description></item>
    ///   <item><description>v15 — expeditions carry a real 1-2 citizen team (`ExpeditionSave.MemberCitizenIds`) instead of a single `LeadCitizenId`.</description></item>
    ///   <item><description>v16 — expeditions carry a persisted phase (`ExpeditionSave.Phase`) and a resolved encounter outcome (`ExpeditionSave.EncounterOutcome`).</description></item>
    ///   <item><description>v17 — every expedition member is an explicitly incorporated hero; legacy participants receive the existing hero role during migration.</description></item>
    ///   <item><description>v18 — expedition plans persist a retreat posture and their causal dispatch event; retreat is distinct from pre-travel cancellation.</description></item>
    ///   <item><description>v19 — citizens persist durable wounds and treatment progress independently from stamina; parcels persist an expedition-driven territorial state and expeditions retain their target parcel.</description></item>
    ///   <item><description>v20 — EG-0 opening measurement (`EarlyGameMetrics`). Purely observational: no rule reads it, so migrated cities start with an empty measurement rather than a reconstructed one. A city that predates the instrumentation genuinely has no measured opening, and inventing one would corrupt the very numbers EG-0 exists to gather.</description></item>
    ///   <item><description>v21 — EG-1 resource seam. Adds <c>Branches</c>, <c>PlantFiber</c>, <c>SmallStone</c> and <c>WildFood</c> to natural-resource patches.</description></item>
    ///   <item><description>v22 — EG-2 Founding Site modules and origin facts.</description></item>
    ///   <item><description>v23 — proportionally rescales legacy founding forests from 16 trees × 40 Wood to the proposal's 6 trees × 8 Wood.</description></item>
    ///   <item><description>v24 — EG-3 persists the first Cultivation Site plot lifecycle and exact crop boundaries.</description></item>
    ///   <item><description>v25 — replaces fixed parcel lots with continuous three-tile-deep frontage reservations while retaining legacy anchors for migration diagnostics.</description></item>
    ///   <item><description>v26 — persists compact per-unit natural-resource positions, allowing mixed resource rows without reserving whole building lots.</description></item>
    ///   <item><description>v27 — EG-4 persists finite Food/Wood opportunities and each resource expedition's reserved return capacity.</description></item>
    ///   <item><description>v28 — persists durable city tools; fresh terrain contracts to three horizontal founding parcels while legacy topology remains valid.</description></item>
    ///   <item><description>v29 — persists the founder's canonical cube profile and narrative memory; None/Neutral elemental affinity migrates to Silence.</description></item>
    ///   <item><description>v30 — every citizen persists a cube profile, equipment loadout, weapon-family competencies, and current health/condition; combat expression is derived immutably from affinity.</description></item>
    ///   <item><description>v31 — persists the authored first night's stage and open dialogue node so the sequence resumes exactly; existing cities migrate as already concluded.</description></item>
    ///   <item><description>v32 — renames the third cube face from <c>Mastery</c> to <c>Domain</c> on disk to free the name for weapon-family mastery tiers. The legacy field is preserved one schema bump as a nullable bridge so a v31 save loads without losing the founder's cube.</description></item>
    ///   <item><description>v33 — active observable expedition combat persists its logical step and replayable AUTO/manual command history.</description></item>
    ///   <item><description>v34 — expeditions persist optional supply/reward resources and objective arrival; the active Spirit Trail migrates to no supply, Discovery outcome and a four-hour route without persisting placeholder equipment.</description></item>
    ///   <item><description>v35 — founder's equipped weapon gains an item-backed identity: every existing EquipmentLoadout.Weapon migrates to a WeaponItemInstance registered under an ItemInstanceId; founders without a weapon stay weaponless (they reach the opening baseline through the legacy compatibility path). Legacy saves therefore never lose a weapon, but neither can they retroactively grow one.</description></item>
    ///   <item><description>v36 — a hosted prospect persists the tick it arrived on. The profile is still regenerated rather than stored, but it is now drawn from the founder, the arrival tick and the citizen id together, so the id alone no longer identifies the person. A pre-v36 save has no arrival tick and regenerates its pending prospect against tick zero: the prospect stays a valid person of the same lineage family, but is not guaranteed to be the exact one that was on screen when the save was written. Only an unaccepted prospect is affected, and only once.</description></item>
    ///   <item><description>v38 — an expedition persists its position in pixels from the city (<c>PositionX</c>), whether it is already walking home (<c>HasTurnedAround</c>) and the depth it reached at the turn (<c>TurnaroundPositionX</c>), plus the condition that ends its exploring (<c>ObjectiveKind</c>, <c>ObjectiveMaximumDepthPx</c>, <c>ObjectiveResource</c>, <c>ObjectiveAmount</c>), how much it has collected (<c>CollectedAmount</c>) and the last stretch of road already diced (<c>LastRolledStretchIndex</c>). Position was previously not stored at all: it was interpolated from fractions of the expedition's duration on demand, phase boundaries were tick offsets, and the arrival was a tick fixed at dispatch. Now displacement is the fact and the arrival is whatever tick the last pixel falls on. <c>MigrateV37ToV38</c> reconstructs the position of every in-flight journey through <c>ExpeditionTiming.LegacyPositionAt</c> — the old formula itself — because writing nothing would put those parties back at the city gate. It also persists the rations it has eaten as member-ticks (<c>MemberTicksAway</c>, an integer so a batched offline catch-up eats exactly what a live session eats) and why it turned for home (<c>TurnaroundReason</c>)</description></item>
    ///   <item><description>v39 — the EG-0 measurement books the expedition loop: how many finished sorties it watched (<c>SortiesMeasured</c>), why each turned for home (<c>SortiesTurnedOnObjective</c> / <c>SortiesTurnedOnSupplies</c>), the depth they reached (<c>DepthReachedPxTotal</c>), what they picked up against what reached the store (<c>CollectedTotal</c> / <c>DeliveredTotal</c>), and sources opened against sources spent (<c>OpportunitiesDiscovered</c> / <c>OpportunitiesExhausted</c>). Purely observational, like the rest of the measurement, so a pre-v39 save needs no migration: every counter restores at zero. That makes <c>SortiesMeasured</c> legitimately smaller than <c>ExpeditionsDispatched</c> on a migrated city — the difference is sorties that finished before the instrument existed, and back-filling plausible numbers would corrupt the dataset the counters exist to gather. Rations are deliberately absent: they are <c>ExpeditionAbsenceTicks</c> over a day of ticks, and a second copy of one appetite would drift from the first.</description></item>
    ///   <item><description>v40 — gathering becomes an activity with a duration and is persisted (<c>GatheringTasks</c>): the citizen working a resource unit, the unit, how much the order set out to take, and the work done so far. It used to be instantaneous and to live in the presentation layer, which called the gather itself on arrival with the amount written at the call site — so closing the game halfway through lost the gather, the world could not tell anyone the citizen was busy, and an offline catch-up finished nothing. A pre-v40 save carries no tasks, which is correct rather than lossy: there was no such thing as a gather in progress to lose. The commitment is exclusive like every other, so a restored task re-commits its citizen.</description></item>
    ///   <item><description>v41 — the ConditionFactor stops being persisted. It was stored on the citizen beside the very causes it is derived from — health, stamina and a carried wound — which made it a second authority: nothing recomputed it, so a save written before a derivation rule changed loaded with a factor those causes no longer produce, and that had already happened once (see the v30 note below). It is now derived on demand by <c>CitizenStatisticsService.ConditionFactorFor</c> and stored nowhere, so there is nothing to migrate and nothing to lose; an older save that still carries the property has it ignored. Tiredness is read from stamina rather than from a combat fatigue number, because stamina is the half that persists and recovers, and an expedition's toll is charged against it.</description></item>
    ///   <item><description>v42 — food stops being charged per member-tick and is eaten by the jornada (DEC-0034). An expedition persists the meals it has taken (<c>RationsEaten</c>) because consumption is now an event at the city's own daybreak rather than a fraction derived from <c>MemberTicksAway</c>, and <c>SupplyResource</c>/<c>SupplyAmount</c> are repurposed: they used to name the material a route <em>required</em> to be dispatched at all — a unit of Branches for a food forage, which the consumption code then ate as a ration — and now name the food the party set out carrying. <c>MigrateV41ToV42</c> hands an in-flight party's hold back to the store and clears its reservation: there is no honest way to turn a unit of Branches into provisions, so the party keeps walking on the jornada it already ate at home and turns for the gate at the next daybreak, which is what a party with empty packs does under the new rule.</description></item>
    ///   <item><description>v43 — a source has a place (<c>ResourceOpportunitySave.DistancePx</c>) and a gathering objective demands it (<c>ObjectiveFoundBeyondPx</c>), so the road closer in than the source holds nothing for that errand (#81). The measurement gains the sources a full list had to refuse (<c>OpportunitiesMissedForRoom</c>). <c>MigrateV42ToV43</c> writes zero into both distances, and that is the truth rather than a compromise: the two sources a city starts with are the ground by the gate, and a discovered one had no place to record because nothing recorded one. Back-filling a plausible depth would move sources the player has already been shown.</description></item>
    ///   <item><description>v44 — the city remembers whether it has already met its first neighbour (<c>FirstCitizenMetAtTick</c>, <c>DEC-0036</c>). A milestone rather than a derived fact: the directed meeting happens once, at the far end of an ordinary errand and with no Town Hall involved, so a save that forgot it would hand out a free neighbour again on every reload. <c>MigrateV43ToV44</c> stamps a city that already holds more than one citizen as met at the tick the save was written — it is plainly past the milestone, and back-dating it to a journey nobody recorded would invent history — and leaves a city still alone at null, which is the truth about it.</description></item>
    ///   <item><description>v45 — the story's decisions become city state (<c>Decisions</c>): what conversation asked, what was answered, and when, as ids and never as a conclusion about what the answer means. A boolean like <c>SpiritTrusted</c> in a save freezes one reading of a choice into every existing file, so a second consequence would need a migration and a changed mind a rewrite; ids let a consequence added years later read the same recorded answer. The founder's onboarding answers already existed — scored, persisted and carried all the way into <c>HeroProfileSnapshot</c> inside <c>CitizenProfileSave.NarrativeMemory</c>, where nothing rendered them — so <c>MigrateV44ToV45</c> inherits them into the ledger rather than starting empty: the data was there, and moving where it lives is exactly what a migration is for. A city that answered nothing migrates to an empty ledger, which is a valid city and not a lossy one.</description></item>
    /// </list>
    /// <para>
    /// The v30 note above described the combat expression as derived from the
    /// affinity. That rule was corrected on 2026-08-07 (DEC-0018): it derives
    /// from the persisted cube profile instead. No schema version was needed —
    /// the expression was never a stored field — but a save written before that
    /// date loads with a different expression than it used to.
    /// </para>
    /// </summary>
    public const int CurrentVersion = 45;

    public int Version { get; set; } = CurrentVersion;

    /// <summary>
    /// Additive tuning revision. Zero identifies snapshots written before
    /// production batching and the first Farm/Quarry storage rebalance.
    /// </summary>
    public int EconomicBalanceVersion { get; set; }

    /// <summary>
    /// UTC timestamp of the moment the save was written, in Unix
    /// milliseconds. 0 means "no timestamp recorded" — the loader
    /// treats that as zero elapsed so legacy saves never
    /// accidentally apply years of catch-up.
    /// </summary>
    public long LastSeenAtUnixMillis { get; set; }

    public int CurrentTick { get; set; }
    public List<BuildingSave> Buildings { get; set; } = new();
    public List<CitizenSave> Citizens { get; set; } = new();
    public List<ConstructionProjectSave> Projects { get; set; } = new();
    public List<CultivationSiteSave> CultivationSites { get; set; } = new();
    public List<WorldEventSave> Events { get; set; } = new();
    public List<ResourceReservationSave> ResourceReservations { get; set; } = new();
    public List<ParcelSave> Parcels { get; set; } = new();
    public List<NaturalResourcePatchSave> NaturalResourcePatches { get; set; } = new();
    public List<ParcelPlacementSave> ParcelPlacements { get; set; } = new();
    public List<CorridorReservationSave> CorridorReservations { get; set; } = new();
    public Dictionary<string, int> CityInventory { get; set; } = new();
    public List<string> Tools { get; set; } = new();

    /// <summary>
    /// EG-0 opening measurement (schema v20). Nullable so a partially written
    /// or hand-edited save restores as an empty measurement rather than
    /// throwing: no rule reads these numbers, so their absence can never make
    /// the city inconsistent. See <see cref="EarlyGameMetricsSave"/>.
    /// </summary>
    public EarlyGameMetricsSave? EarlyGameMetrics { get; set; }
    public List<ExpeditionSave> Expeditions { get; set; } = new();

    /// <summary>Gathers in progress. Empty on a pre-v40 save, which had none to lose.</summary>
    public List<GatheringTaskSave> GatheringTasks { get; set; } = new();

    /// <summary>
    /// Decisions the story has taken, oldest first. Empty in a save written
    /// before v45; a city with no decisions is a valid city.
    /// </summary>
    public List<DecisionRecordSave> Decisions { get; set; } = new();
    public List<ResourceOpportunitySave> ResourceOpportunities { get; set; } = new();
    public int? PendingProspectSeed { get; set; }
    public string? PendingProspectName { get; set; }

    /// <summary>
    /// Tick the pending prospect was hosted on (schema v36). Null in older
    /// saves, which regenerate their prospect against tick zero.
    /// </summary>
    /// <remarks>
    /// The prospect's profile is regenerated on load rather than stored, so
    /// every input the generator reads has to be here. The seed alone stopped
    /// being enough once a migrant's identity started depending on the city and
    /// the moment they arrived — which is the entire point of the change, since
    /// the seed of the first migrant of any city is always 2.
    /// </remarks>
    public int? PendingProspectArrivalTick { get; set; }

    /// <summary>
    /// When this city met its first neighbour on the road, or null while it still has not
    /// (schema v44, <c>DEC-0036</c>). A milestone, so it is persisted rather than derived:
    /// the directed meeting happens once, and a save that forgot it would hand out a second
    /// free neighbour on every reload.
    /// </summary>
    public int? FirstCitizenMetAtTick { get; set; }

    /// <summary>
    /// The authored first night (schema v31). Nullable because a world without a
    /// founder has no night yet, and because a pre-v31 save legitimately has
    /// none — the migration writes a concluded night rather than leaving this
    /// null, so the sequence cannot re-open on a city that is long past it.
    /// </summary>
    public FirstNightSave? FirstNight { get; set; }
}
