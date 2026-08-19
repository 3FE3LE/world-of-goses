#nullable enable
using System;
using System.Collections.Generic;

namespace WorldofGoses.Domain.Combat;

/// <summary>
/// What choosing one road instead of another changes. PROVISIONAL BALANCE.
/// </summary>
/// <remarks>
/// <para>
/// Kept, like <see cref="ExpeditionRoute"/>, as the seed of the branching route
/// system (issue #64) and without a caller. The numbers are provisional; the
/// <em>form</em> is what matters and is why this survived the absorption of the
/// second orchestration: a different road changes enemy composition, fatigue,
/// supply cost and reward together, so the decision is legible in the result
/// instead of being a single slider with a different label.
/// </para>
/// </remarks>
public sealed record ExpeditionRouteProfile(
    IReadOnlyList<EnemyArchetype> SecondEncounter,
    double FatigueMultiplier,
    int SupplyCost,
    int RewardUnits)
{
    public static ExpeditionRouteProfile For(ExpeditionRoute route) => route switch
    {
        ExpeditionRoute.SafeRoute => new ExpeditionRouteProfile(
            new[] { EnemyArchetype.MeleeEnemy, EnemyArchetype.RangedEnemy },
            FatigueMultiplier: 1.0,
            SupplyCost: 2,
            RewardUnits: 4),
        ExpeditionRoute.ShortRoute => new ExpeditionRouteProfile(
            new[] { EnemyArchetype.ResistantEnemy, EnemyArchetype.SupportEnemy, EnemyArchetype.MeleeEnemy },
            FatigueMultiplier: 1.6,
            SupplyCost: 4,
            RewardUnits: 9),
        _ => throw new ArgumentOutOfRangeException(nameof(route), route, null),
    };
}
