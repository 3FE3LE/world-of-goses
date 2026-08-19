#nullable enable

namespace WorldofGoses.Domain;

/// <summary>
/// What grows back on the ground around the city, and how fast.
/// </summary>
/// <remarks>
/// <para>
/// The rule is what a person would expect of the thing itself: <strong>what grows,
/// grows back; what is felled or mined does not</strong>. Berries, wild food, plant
/// fibre and the branches a tree keeps dropping return on their own. The wood inside
/// a mature tree does not, and neither does stone — cutting one down or picking one
/// up removes something the world is not making more of nearby.
/// </para>
/// <para>
/// This is a recovery floor, not an income. A regrown unit is somewhere a citizen can
/// walk to and gather from again; nothing arrives in the store without the walk and
/// the work. What it buys is that a city that lost an expedition, ate its stores and
/// has nothing left is never <em>permanently</em> stuck — which was reachable in the
/// opening with the player having done nothing wrong except lose once.
/// </para>
/// <para>
/// It does not contradict the finite outside. An exhausted expedition opportunity
/// still never comes back, and what sustains a growing city is still walking further.
/// Berries by the wall keep a lone founder alive; they do not build anything.
/// </para>
/// <para>
/// The three numbers are PROVISIONAL and there is now an instrument to tune them
/// against: <see cref="EarlyGameMetrics"/> books sources opened against sources spent.
/// </para>
/// </remarks>
public static class NaturalResourceRegrowth
{
    /// <summary>
    /// In-game days between one regrowth boundary and the next. Slow on purpose: fast
    /// enough that a stranded city has a way back, slow enough that waiting is never
    /// a better plan than going somewhere.
    /// </summary>
    public const int PeriodDays = 3;

    /// <summary>How much a single eligible unit recovers at a boundary.</summary>
    public const int AmountPerUnit = 1;

    /// <summary>
    /// The ceiling a unit regrows towards, and the same number the world seeds a
    /// ground unit with. One constant rather than two: regrowth that could exceed
    /// what the world seeded would be growth, not recovery.
    /// </summary>
    public const int UnitCapacity = 2;

    /// <summary>Whether this resource is something that grows back where it stood.</summary>
    public static bool Renews(ResourceType resource) => resource
        is ResourceType.WildFood
        or ResourceType.Branches
        or ResourceType.PlantFiber;

    /// <summary>
    /// Whether the day starting at <paramref name="tick"/> is a regrowth boundary.
    /// </summary>
    /// <remarks>
    /// Derived from the day number rather than counted, so a batched offline
    /// catch-up that crosses several boundaries at once lands on the same answer a
    /// live session does.
    /// </remarks>
    public static bool IsRegrowthDay(int tick)
    {
        int day = GameClock.DayNumber(tick);
        return day >= PeriodDays && day % PeriodDays == 0;
    }
}
