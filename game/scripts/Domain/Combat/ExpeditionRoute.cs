#nullable enable

namespace WorldofGoses.Domain.Combat;

/// <summary>
/// A branching choice of road. Predictable risk against better reward.
/// </summary>
/// <remarks>
/// Deliberately without a caller. This is the surviving seed of the branching
/// route system (issue #64): the second expedition orchestration that used to
/// consume it is gone, but the shape it proved — a road that changes several
/// things at once rather than one number — is the shape that system wants. It is
/// kept as data, not as behaviour; nothing dispatches against it today.
/// </remarks>
public enum ExpeditionRoute
{
    /// <summary>Predictable risk and predictable reward.</summary>
    SafeRoute,

    /// <summary>Higher risk, better reward, more fatigue and more supplies spent.</summary>
    ShortRoute,
}
