#nullable enable
using System;

namespace WorldofGoses.Domain;

/// <summary>
/// The health a citizen currently has, or the explicit absence of a measurement.
/// </summary>
/// <remarks>
/// <para>
/// It used to carry the ConditionFactor too, stored beside the very causes the factor is
/// derived from — health, tiredness and a carried wound. That made it a second authority:
/// nothing recomputed it, so a save written before a rule changed loaded with a factor its
/// own causes no longer produce, and it had already happened once (<c>DEC-0018</c>). The
/// factor is now derived on demand by
/// <see cref="CitizenStatisticsService.ConditionFactorFor"/> and stored nowhere.
/// </para>
/// <para>
/// The type name is now wider than what it holds. Renaming it touches sixty-odd call sites
/// and nothing else, so it is deliberately left for its own change rather than mixed into
/// this one, where it would hide the part that matters.
/// </para>
/// </remarks>
public sealed record CurrentHealthAndCondition
{
    private CurrentHealthAndCondition()
    {
    }

    /// <summary>
    /// No health has been measured for this citizen yet. Distinguishable from zero
    /// health, which is a measurement and a very different situation.
    /// </summary>
    public static CurrentHealthAndCondition Unresolved { get; } = new();

    public CurrentHealthAndCondition(
        double currentHealth,
        StatisticsBalanceConfig? balance = null)
    {
        StatisticsBalanceConfig config = balance ?? StatisticsBalanceConfig.Default;
        config.Validate();
        if (!double.IsFinite(currentHealth) || currentHealth < 0)
            throw new ArgumentOutOfRangeException(nameof(currentHealth));
        CurrentHealth = currentHealth;
    }

    public double? CurrentHealth { get; }

    public bool IsResolved => CurrentHealth.HasValue;
}
