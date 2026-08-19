#nullable enable
using System.Collections.Generic;

namespace WorldofGoses.Domain.Combat;

/// <summary>
/// What an expedition did to one of the people who went on it.
/// </summary>
/// <remarks>
/// The shape of a personal consequence, hung off the world's own expedition since
/// the second orchestration was absorbed (issue #61). It is produced by
/// <see cref="ExpeditionConsequences"/> and applied by
/// <see cref="CombatExpeditionService.ApplyResult"/>, which stays the only writer
/// on a persistent <see cref="Citizen"/>. Read by the debug telemetry, so what the
/// city writes back and what a reviewer reads are the same numbers.
/// </remarks>
public sealed record ExpeditionMemberResult(
    CitizenId CitizenId,
    string DisplayName,
    bool Survived,
    bool Incapacitated,
    double RemainingHealth,
    double MaxHealth,
    double Fatigue,
    IReadOnlyList<InjuryKind> Injuries,
    WeaponFamily? WeaponFamily,
    double WeaponExperience,
    double SurvivalExperience);
