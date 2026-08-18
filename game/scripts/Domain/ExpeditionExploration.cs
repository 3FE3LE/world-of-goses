#nullable enable
using System;
using WorldofGoses.Domain.Combat;

namespace WorldofGoses.Domain;

/// <summary>What a stretch of road turned out to hold.</summary>
public enum ExpeditionStretchOutcome
{
    /// <summary>Nothing. Most of a road is nothing, and that has to be possible.</summary>
    ClearRoad = 0,

    /// <summary>A unit of the resource the party is out for.</summary>
    Find = 1,

    /// <summary>Something that has to be fought.</summary>
    Encounter = 2,

    /// <summary>
    /// A place worth coming back to: a new resource opportunity the city can send a
    /// sortie against.
    /// </summary>
    /// <remarks>
    /// This is what keeps the pillar alive past its opening. The city starts with two
    /// finite sources and the canon is deliberate that repeating them cannot sustain
    /// growth — but until now nothing ever opened another, so the whole system ran
    /// twice and stopped. Exploration is the door the canon names first
    /// (<em>reconocimiento</em>), and it is the one already built: a party that walks
    /// further finds what is further out.
    /// </remarks>
    Discovery = 3,
}

/// <summary>
/// Tuning for what the road holds. PROVISIONAL BALANCE — every number here is a
/// first guess and belongs in one place precisely so that retuning the model never
/// means rebuilding it.
/// </summary>
/// <remarks>
/// The shape, not the numbers, is what the design pins: both chances rise with
/// depth, and neither ever reaches certainty. A road where finds are guaranteed is a
/// resource button with extra steps; a road where danger is guaranteed is a toll.
/// </remarks>
public sealed record ExpeditionExplorationConfig
{
    public static readonly ExpeditionExplorationConfig Default = new();

    /// <summary>
    /// How much road one roll covers. Long enough that a party does not trip over
    /// something every tick, short enough that a short walk still has a story.
    /// </summary>
    public double StretchPx { get; init; } = 512;

    /// <summary>
    /// The distance at which a road counts as fully "deep": beyond it, the chances
    /// stay at their far values. PROVISIONAL.
    /// </summary>
    /// <remarks>
    /// Depth used to be measured as a fraction of the route's own maximum, which
    /// meant a short errand and a week-long march were "equally deep" at their
    /// respective ends and a route's danger depended on its paperwork rather than on
    /// where it went. It is now a distance in the world: half an in-game day of
    /// walking, which is far enough that the near country stays near country.
    /// </remarks>
    public double DeepDistancePx { get; init; } =
        0.5 * GameClock.TicksPerInGameDay * CityTravel.WalkPixelsPerTick;

    /// <summary>Chance of a find on the first stretch out of the city.</summary>
    public double FindChanceAtCity { get; init; } = 0.30;

    /// <summary>Chance of a find at <see cref="DeepDistancePx"/> and beyond.</summary>
    public double FindChanceWhenDeep { get; init; } = 0.55;

    /// <summary>Chance of an encounter on the first stretch out of the city.</summary>
    public double EncounterChanceAtCity { get; init; } = 0.06;

    /// <summary>Chance of an encounter at <see cref="DeepDistancePx"/> and beyond.</summary>
    public double EncounterChanceWhenDeep { get; init; } = 0.28;

    /// <summary>Chance of finding a new source on the first stretch out. PROVISIONAL.</summary>
    /// <remarks>
    /// Low near the city on purpose: the ground by the gate is the ground the city
    /// already knows. What opens the map is walking, which is what makes the risk of
    /// depth worth taking.
    /// </remarks>
    public double DiscoveryChanceAtCity { get; init; } = 0.02;

    /// <summary>Chance of finding a new source at <see cref="DeepDistancePx"/>. PROVISIONAL.</summary>
    public double DiscoveryChanceWhenDeep { get; init; } = 0.10;

    /// <summary>
    /// How many undepleted sources the city may hold at once. PROVISIONAL.
    /// </summary>
    /// <remarks>
    /// A bound, not a target. Each source is finite and each costs a journey, so the
    /// economy limits itself; this only stops a lucky deep march from handing the
    /// player a list they could never work through, which would read as noise rather
    /// than as opportunity.
    /// </remarks>
    public int MaximumAvailableOpportunities { get; init; } = 4;

    /// <summary>
    /// What a fight the player does not watch costs in time. PROVISIONAL.
    /// </summary>
    /// <remarks>
    /// It cannot be zero. An observable encounter charges the road for however long
    /// it actually ran, tick by tick, so it needs no number; an abstract one resolves
    /// within a single tick and would otherwise cost <em>nothing</em> — leaving
    /// danger-rises-with-depth with no consequence at all, which is the same as not
    /// having rolled for it. Twenty ticks is eight in-game minutes: enough that a
    /// dangerous road reads as a slower road on the way home.
    /// </remarks>
    public int AbstractEncounterTicks { get; init; } = 20;

    public void Validate()
    {
        if (StretchPx <= 0) throw new InvalidOperationException("StretchPx must be positive.");
        foreach (double chance in new[]
        {
            FindChanceAtCity,
            FindChanceWhenDeep,
            EncounterChanceAtCity,
            EncounterChanceWhenDeep,
            DiscoveryChanceAtCity,
            DiscoveryChanceWhenDeep,
        })
        {
            if (chance is < 0 or > 1)
            {
                throw new InvalidOperationException("Chances must be within [0, 1].");
            }
        }
        if (DeepDistancePx <= 0)
        {
            throw new InvalidOperationException("DeepDistancePx must be positive.");
        }
        if (FindChanceWhenDeep + EncounterChanceWhenDeep + DiscoveryChanceWhenDeep > 1)
        {
            throw new InvalidOperationException(
                "A stretch cannot be more than certain to hold something.");
        }
        if (MaximumAvailableOpportunities <= 0)
        {
            throw new InvalidOperationException(
                "A city that may hold no opportunities can never expedition again.");
        }
        if (AbstractEncounterTicks <= 0)
        {
            throw new InvalidOperationException(
                "A fight that costs nothing is a fight that did not happen.");
        }
    }
}

/// <summary>
/// Rolls what a stretch of road held. Deterministic from the expedition's own seed
/// and the stretch's index, so a save reopened mid-journey finds the same road, and
/// an offline catch-up walks the same one a live session would.
/// </summary>
/// <remarks>
/// <para>
/// Danger and reward both grow with depth, which is what makes going further a
/// decision instead of a slider: the resource that is not near the city is worth
/// walking for, and the walk is worth more than it costs only up to a point.
/// </para>
/// <para>
/// What this does <em>not</em> do is remember. Enemies do not learn a party's
/// routes, appearance rates do not react to how the player plays, and nothing
/// recalls where an expedition has been. Those consequences may exist later; they
/// are deliberately outside the first model.
/// </para>
/// </remarks>
public static class ExpeditionExploration
{
    /// <summary>
    /// Which stretch a position falls in. Crossing into a new index is what earns a
    /// roll, so the road is diced by distance and never by elapsed time.
    /// </summary>
    public static int StretchIndexAt(double positionX, ExpeditionExplorationConfig? config = null)
    {
        ExpeditionExplorationConfig tuning = config ?? ExpeditionExplorationConfig.Default;
        if (!double.IsFinite(positionX) || positionX <= 0) return 0;
        return (int)(positionX / tuning.StretchPx);
    }

    public static ExpeditionStretchOutcome Roll(
        int expeditionSeed,
        int stretchIndex,
        double positionX,
        ExpeditionExplorationConfig? config = null)
    {
        ExpeditionExplorationConfig tuning = config ?? ExpeditionExplorationConfig.Default;
        tuning.Validate();

        var random = new DeterministicRandom(StretchSeed(expeditionSeed, stretchIndex));
        double depth = Depth(positionX, tuning.DeepDistancePx);
        double encounterChance = Lerp(
            tuning.EncounterChanceAtCity,
            tuning.EncounterChanceWhenDeep,
            depth);
        double findChance = Lerp(
            tuning.FindChanceAtCity,
            tuning.FindChanceWhenDeep,
            depth);

        double discoveryChance = Lerp(
            tuning.DiscoveryChanceAtCity,
            tuning.DiscoveryChanceWhenDeep,
            depth);

        // One roll, three thresholds: a stretch holds at most one thing, so a fight,
        // a find and a discovery on the same stretch cannot all charge the party
        // for it.
        double roll = random.NextDouble();
        if (roll < encounterChance) return ExpeditionStretchOutcome.Encounter;
        if (roll < encounterChance + discoveryChance) return ExpeditionStretchOutcome.Discovery;
        if (roll < encounterChance + discoveryChance + findChance)
        {
            return ExpeditionStretchOutcome.Find;
        }
        return ExpeditionStretchOutcome.ClearRoad;
    }

    /// <summary>
    /// Mixes the stretch index into the expedition's seed. Golden-ratio odd
    /// multiplier so neighbouring stretches do not produce neighbouring streams —
    /// adding the index alone would make the road change smoothly instead of
    /// independently.
    /// </summary>
    private static ulong StretchSeed(int expeditionSeed, int stretchIndex) =>
        unchecked((ulong)(uint)expeditionSeed
            ^ ((ulong)(uint)stretchIndex * 0x9E3779B97F4A7C15UL));

    /// <summary>
    /// How deep this position counts as, from the city (0) to fully deep (1). Clamped
    /// rather than extrapolated: beyond the deep distance the road does not keep
    /// getting worse for ever, it is simply far country.
    /// </summary>
    private static double Depth(double positionX, double deepDistancePx) =>
        deepDistancePx <= 0 || !double.IsFinite(deepDistancePx)
            ? 0
            : Math.Clamp(positionX / deepDistancePx, 0, 1);

    /// <summary>
    /// How many stretches a party at <paramref name="positionX"/> should expect to
    /// walk to find <paramref name="unitsWanted"/> more of what it came for.
    /// </summary>
    /// <remarks>
    /// Used only to answer "about when?" — it is the honest projection behind the
    /// shown estimate, made from the same chances the road is rolled with, and it
    /// decides nothing. A party that has been unlucky will see the estimate slide,
    /// which is the truth of its situation rather than a promise being broken.
    /// </remarks>
    public static double ExpectedStretchesToFind(
        int unitsWanted,
        double positionX,
        ExpeditionExplorationConfig? config = null)
    {
        if (unitsWanted <= 0) return 0;
        ExpeditionExplorationConfig tuning = config ?? ExpeditionExplorationConfig.Default;
        double findChance = Lerp(
            tuning.FindChanceAtCity,
            tuning.FindChanceWhenDeep,
            Depth(positionX, tuning.DeepDistancePx));
        return findChance <= 0 ? 0 : unitsWanted / findChance;
    }

    private static double Lerp(double from, double to, double ratio) =>
        from + (to - from) * ratio;
}
