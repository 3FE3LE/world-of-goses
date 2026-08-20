using WorldofGoses.Domain;
namespace WorldofGoses.Persistence;

/// <summary>
/// The health a citizen currently has, as written to disk.
/// </summary>
/// <remarks>
/// Schema v41 dropped the ConditionFactor that used to sit here beside it. The factor is
/// derived from its own causes — health, stamina and a carried wound — and storing the
/// result next to them made it a second authority: nothing recomputed it, so a save
/// written before a rule changed loaded with a factor those causes no longer produce. An
/// older save still carrying the property simply has it ignored; nothing is lost, because
/// the value is recomputed from what is kept.
/// </remarks>
public sealed class CurrentHealthAndConditionSave
{
    public double? CurrentHealth { get; set; }
}
