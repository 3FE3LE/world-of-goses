#nullable enable
using System.Collections.Generic;

namespace WorldofGoses.Domain;

/// <summary>
/// EG-0 measurement. Accumulates the five quantities
/// the opening measurement contract asks for
/// before the EG-A0 balance numbers may be approved or revised: time to the
/// first shelter, resources collected and spent, idle time, the Food horizon,
/// and the opportunity cost of an expedition.
///
/// <para>This type observes; it never decides. Nothing here feeds back into a
/// rule, a cost, or an availability check, so instrumenting a run cannot
/// change what that run measures.</para>
///
/// <para><b>Why every counter is event- or boundary-driven.</b>
/// <see cref="WorldTimeAdvance"/> collapses quiescent stretches into a single
/// arithmetic batch, so a per-tick counter would silently under-count exactly
/// the idle periods this measurement exists to find. Every quantity here is
/// therefore recorded either when a domain event happens or when the world
/// crosses the dawn boundary — the same transitions live play and offline
/// catch-up both go through, which is what makes the two agree.</para>
///
/// <para>Idle time is deliberately reported in <b>citizen-days sampled at
/// dawn</b> rather than exact idle ticks. A batched world cannot honestly
/// produce the latter, and a number that looks more precise than its source
/// would invite conclusions the data cannot support.</para>
/// </summary>
public sealed class EarlyGameMetrics
{
    private readonly Dictionary<ResourceType, int> _gathered = new();
    private readonly Dictionary<ResourceType, int> _consumed = new();

    /// <summary>Tick at which the city's first shelter finished. Null until it
    /// does. Only the first is recorded; later shelters do not overwrite it.</summary>
    public int? FirstShelterCompletedAtTick { get; private set; }

    /// <summary>Tick of the first expedition ever dispatched. Null until one is.</summary>
    public int? FirstExpeditionDispatchedAtTick { get; private set; }

    /// <summary>How many expeditions have been dispatched in total.</summary>
    public int ExpeditionsDispatched { get; private set; }

    /// <summary>Citizen-ticks spent away on expeditions — the direct
    /// opportunity cost of a sortie, since an absent citizen is an exclusive
    /// commitment the city cannot use for anything else.</summary>
    public int ExpeditionAbsenceTicks { get; private set; }

    /// <summary>How many dawn boundaries have been sampled. The denominator
    /// for every "-days" figure below.</summary>
    public int DawnSamples { get; private set; }

    /// <summary>Citizen-days observed with no commitment at dawn.</summary>
    public int IdleCitizenDays { get; private set; }

    /// <summary>Citizen-days observed at dawn in total, idle or not. The
    /// denominator that turns <see cref="IdleCitizenDays"/> into a ratio.</summary>
    public int ObservedCitizenDays { get; private set; }

    /// <summary>Lowest Food horizon ever sampled, in tenths of a day of
    /// rations. Tenths rather than days because the interesting range for a
    /// lone founder is under three days, where whole days would round the
    /// entire measurement away. Null before the first sample.</summary>
    public int? MinFoodHorizonTenths { get; private set; }

    /// <summary>Food horizon at the dawn following the first shelter, in the
    /// same tenths. This is the number EG-A0 predicts should sit near five
    /// Food for a lone founder.</summary>
    public int? FoodHorizonTenthsAtFirstShelter { get; private set; }

    /// <summary>
    /// Finished sorties this measurement actually watched. Less than
    /// <see cref="ExpeditionsDispatched"/> means the difference happened before the
    /// instrument existed, which is information rather than a fault.
    /// </summary>
    public int SortiesMeasured { get; private set; }

    /// <summary>Sorties that turned for home holding what they were sent for.</summary>
    public int SortiesTurnedOnObjective { get; private set; }

    /// <summary>
    /// Sorties that turned because going further would have meant not walking home
    /// fed. The direct answer to whether the ration binds at all.
    /// </summary>
    public int SortiesTurnedOnSupplies { get; private set; }

    /// <summary>
    /// Depth reached, summed over every measured sortie, in whole pixels from the
    /// city. Whole pixels because a fraction of a pixel is not a place.
    /// </summary>
    public int DepthReachedPxTotal { get; private set; }

    /// <summary>Units picked up on the road, summed over measured sorties.</summary>
    public int CollectedTotal { get; private set; }

    /// <summary>
    /// Units that actually reached the store. The gap against
    /// <see cref="CollectedTotal"/> is what carrying capacity costs.
    /// </summary>
    public int DeliveredTotal { get; private set; }

    /// <summary>Sources the road opened. The only thing that renews the loop.</summary>
    public int OpportunitiesDiscovered { get; private set; }

    /// <summary>
    /// Sources spent. Losing to <see cref="OpportunitiesDiscovered"/> for long enough
    /// is the loop dying, and this is where it would be visible first.
    /// </summary>
    public int OpportunitiesExhausted { get; private set; }

    /// <summary>
    /// Sources the road offered while the city already held its cap of undepleted ones.
    /// The bound biting, made countable so it cannot be mistaken for a discovery rate
    /// that never rose.
    /// </summary>
    public int OpportunitiesMissedForRoom { get; private set; }

    /// <summary>Cumulative units of each resource that entered the city.</summary>
    public IReadOnlyDictionary<ResourceType, int> Gathered => _gathered;

    /// <summary>Cumulative units of each resource the city spent.</summary>
    public IReadOnlyDictionary<ResourceType, int> Consumed => _consumed;

    public void RecordGathered(ResourceType resource, int amount)
    {
        if (amount <= 0) return;
        _gathered.TryGetValue(resource, out int current);
        _gathered[resource] = current + amount;
    }

    public void RecordConsumed(ResourceType resource, int amount)
    {
        if (amount <= 0) return;
        _consumed.TryGetValue(resource, out int current);
        _consumed[resource] = current + amount;
    }

    /// <summary>
    /// Records the first shelter completion. Idempotent past the first call:
    /// "time to first shelter" is a property of the opening, so a second
    /// shelter built on day 20 must not overwrite it.
    /// </summary>
    public void RecordFirstShelterCompleted(int tick)
    {
        FirstShelterCompletedAtTick ??= tick;
    }

    public void RecordExpeditionDispatched(int tick)
    {
        FirstExpeditionDispatchedAtTick ??= tick;
        ExpeditionsDispatched++;
    }

    /// <summary>
    /// Adds the absence a returning expedition cost the city, counted per
    /// member because a two-person sortie removes twice the labour a
    /// one-person sortie does.
    /// </summary>
    public void RecordExpeditionAbsence(int ticksAway, int memberCount)
    {
        if (ticksAway <= 0 || memberCount <= 0) return;
        ExpeditionAbsenceTicks += ticksAway * memberCount;
    }

    /// <summary>
    /// Books one finished sortie: how deep it got, why it turned, what it picked up
    /// and what of that reached the store.
    /// </summary>
    /// <remarks>
    /// Recorded from the same description the telemetry prints, so the calibration
    /// report and the aggregate can never disagree about the same sortie. Rations are
    /// deliberately not stored again: they are <see cref="ExpeditionAbsenceTicks"/>
    /// divided by a day of ticks, and a second copy of one appetite would drift from
    /// the first.
    /// </remarks>
    public void RecordSortie(
        double depthReachedPx,
        ExpeditionTurnaroundReason turnaroundReason,
        int collected,
        int delivered)
    {
        SortiesMeasured++;
        switch (turnaroundReason)
        {
            case ExpeditionTurnaroundReason.ObjectiveMet:
                SortiesTurnedOnObjective++;
                break;
            case ExpeditionTurnaroundReason.SuppliesLow:
                SortiesTurnedOnSupplies++;
                break;
        }
        if (double.IsFinite(depthReachedPx) && depthReachedPx > 0)
        {
            DepthReachedPxTotal = checked(DepthReachedPxTotal + (int)depthReachedPx);
        }
        if (collected > 0) CollectedTotal += collected;
        if (delivered > 0) DeliveredTotal += delivered;
    }

    /// <summary>The road opened a source the city did not know about.</summary>
    public void RecordOpportunityDiscovered() => OpportunitiesDiscovered++;

    /// <summary>
    /// The road offered a source and the city had nowhere to put it. Not a discovery
    /// and not nothing: it is the bound biting, and a bound that bites in silence looks
    /// exactly like a rate that never rose.
    /// </summary>
    public void RecordOpportunityMissedForLackOfRoom() => OpportunitiesMissedForRoom++;

    /// <summary>A source was spent, and nothing brings it back.</summary>
    public void RecordOpportunityExhausted() => OpportunitiesExhausted++;

    /// <summary>
    /// Samples the once-per-day quantities at the dawn boundary, where the
    /// ration is charged and the population is stable for the day.
    /// </summary>
    /// <param name="foodStock">Food available to the city right now.</param>
    /// <param name="residentCount">Mouths the ration will feed.</param>
    /// <param name="idleCitizenCount">Residents holding no commitment.</param>
    public void SampleDawn(int foodStock, int residentCount, int idleCitizenCount)
    {
        DawnSamples++;
        ObservedCitizenDays += residentCount;
        IdleCitizenDays += idleCitizenCount;

        // A city with no residents has no ration to outlast, so it has no
        // horizon — recording zero there would report a starving city.
        if (residentCount <= 0) return;

        int horizonTenths = foodStock * 10 / residentCount;

        // The first dawn once a shelter exists is the snapshot EG-A0 predicts
        // against; every later dawn leaves it alone.
        if (FoodHorizonTenthsAtFirstShelter is null
            && FirstShelterCompletedAtTick is not null)
        {
            FoodHorizonTenthsAtFirstShelter = horizonTenths;
        }

        if (MinFoodHorizonTenths is null || horizonTenths < MinFoodHorizonTenths)
        {
            MinFoodHorizonTenths = horizonTenths;
        }
    }

    /// <summary>
    /// Rehydrates a persisted measurement. Used only by the persistence layer;
    /// gameplay never rewrites accumulated history.
    /// </summary>
    public void Restore(
        int? firstShelterCompletedAtTick,
        int? firstExpeditionDispatchedAtTick,
        int expeditionsDispatched,
        int expeditionAbsenceTicks,
        int dawnSamples,
        int idleCitizenDays,
        int observedCitizenDays,
        int? minFoodHorizonTenths,
        int? foodHorizonTenthsAtFirstShelter,
        int sortiesMeasured,
        int sortiesTurnedOnObjective,
        int sortiesTurnedOnSupplies,
        int depthReachedPxTotal,
        int collectedTotal,
        int deliveredTotal,
        int opportunitiesDiscovered,
        int opportunitiesExhausted,
        IReadOnlyDictionary<ResourceType, int>? gathered,
        IReadOnlyDictionary<ResourceType, int>? consumed,
        int opportunitiesMissedForRoom = 0)
    {
        FirstShelterCompletedAtTick = firstShelterCompletedAtTick;
        FirstExpeditionDispatchedAtTick = firstExpeditionDispatchedAtTick;
        ExpeditionsDispatched = expeditionsDispatched;
        ExpeditionAbsenceTicks = expeditionAbsenceTicks;
        DawnSamples = dawnSamples;
        IdleCitizenDays = idleCitizenDays;
        ObservedCitizenDays = observedCitizenDays;
        MinFoodHorizonTenths = minFoodHorizonTenths;
        FoodHorizonTenthsAtFirstShelter = foodHorizonTenthsAtFirstShelter;
        SortiesMeasured = sortiesMeasured;
        SortiesTurnedOnObjective = sortiesTurnedOnObjective;
        SortiesTurnedOnSupplies = sortiesTurnedOnSupplies;
        DepthReachedPxTotal = depthReachedPxTotal;
        CollectedTotal = collectedTotal;
        DeliveredTotal = deliveredTotal;
        OpportunitiesDiscovered = opportunitiesDiscovered;
        OpportunitiesExhausted = opportunitiesExhausted;
        OpportunitiesMissedForRoom = opportunitiesMissedForRoom;

        _gathered.Clear();
        if (gathered is not null)
        {
            foreach (KeyValuePair<ResourceType, int> entry in gathered)
            {
                _gathered[entry.Key] = entry.Value;
            }
        }

        _consumed.Clear();
        if (consumed is null) return;
        foreach (KeyValuePair<ResourceType, int> entry in consumed)
        {
            _consumed[entry.Key] = entry.Value;
        }
    }
}
