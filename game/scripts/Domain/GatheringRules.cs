#nullable enable

namespace WorldofGoses.Domain;

/// <summary>
/// What gathering costs in work. Picking something up is an activity with a duration,
/// not a moment.
/// </summary>
/// <remarks>
/// <para>
/// It used to be instantaneous: the view played one swing animation and the resource
/// was in the store on the same tick. Building, meanwhile, has real progress over
/// ticks, so the two activities read as different kinds of thing and the walk got
/// blamed for a cost the activity was not paying.
/// </para>
/// <para>
/// The rate is PROVISIONAL and stated as a fraction of an in-game hour rather than a
/// bare number of ticks, so it stays legible if the clock ever changes: a quarter of
/// an hour per unit, which makes the usual two-unit haul about half an in-game hour —
/// long enough to read as work next to a street crossing, short enough that gathering
/// twice is not a chore.
/// </para>
/// </remarks>
public static class GatheringRules
{
    /// <summary>Work ticks one unit of a resource costs to take. PROVISIONAL.</summary>
    public const int WorkTicksPerUnit = GameClock.TicksPerInGameHour / 4;

    /// <summary>The most a single order may ask for, so one order is one visit.</summary>
    public const int MaximumAmountPerOrder = 4;

    /// <summary>Work an order for <paramref name="amount"/> units costs in total.</summary>
    public static int RequiredWorkFor(int amount) =>
        amount <= 0 ? 0 : amount * WorkTicksPerUnit;
}
