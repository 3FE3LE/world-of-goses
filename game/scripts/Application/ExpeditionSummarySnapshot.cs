#nullable enable
using System.Collections.Generic;
using WorldofGoses.Domain;
using WorldofGoses.Domain.Combat;

namespace WorldofGoses;

/// <summary>
/// What one finished expedition turned out to be, projected for the return summary
/// (#59): how far it went, how long it took against what it was projected to take,
/// what moved that, what it brought home, and who came back in what state.
/// </summary>
/// <remarks>
/// <para>
/// Every number here is read from <see cref="ExpeditionResult"/>, which the domain
/// derives from persisted state. Nothing is computed in presentation and nothing is
/// inferred from the final state: the road is the list that was written while the party
/// walked, in the order it was written, so a summary cannot tell a story the journey
/// did not have.
/// </para>
/// <para>
/// It carries no localized text on purpose. A snapshot that formatted its own strings
/// could not be constructed by a Godot-free test, and the translation would happen
/// where the facts are rather than where they are shown.
/// </para>
/// </remarks>
public sealed record ExpeditionSummarySnapshot(
    ExpeditionId Id,
    string DisplayName,
    ExpeditionStatus Status,
    ExpeditionTurnaroundReason TurnaroundReason,
    int DepthMetres,
    int WalkedMetres,
    int EstimatedTicks,
    int ElapsedTicks,
    IReadOnlyList<ExpeditionTimeEvent> Road,
    ResourceType? Resource,
    int Collected,
    int Delivered,
    int RationsEaten,
    IReadOnlyList<ExpeditionSummarySnapshot.MemberItem> Members)
{
    /// <summary>One person as they came back.</summary>
    /// <remarks>
    /// The wounded count was the piece the issue named as missing from every snapshot.
    /// It is read from the injuries the member actually carries, never from whether the
    /// fight was won: a party can win and come home hurt.
    /// </remarks>
    public sealed record MemberItem(
        CitizenId Id,
        string DisplayName,
        bool Survived,
        bool Incapacitated,
        int InjuryCount,
        int HealthPercent)
    {
        public bool IsWounded => InjuryCount > 0 || Incapacitated;
    }

    /// <summary>How far off the projection the journey landed. Signed, on purpose.</summary>
    public int DeltaTicks => ElapsedTicks - EstimatedTicks;

    /// <summary>What the recorded events account for, out of that delta.</summary>
    public int RoadTicks
    {
        get
        {
            int total = 0;
            foreach (ExpeditionTimeEvent moved in Road) total += moved.Ticks;
            return total;
        }
    }

    /// <summary>
    /// The rest of the delta: the search itself running longer or shorter than the
    /// projection it was dispatched with.
    /// </summary>
    /// <remarks>
    /// Not a leftover to hide. A gathering estimate is projected from the chances the
    /// road is rolled with, so a party that had to walk further than expected to fill
    /// its bag is late for a reason no event will ever carry — the reason is the road
    /// being a road. Measured on a real sortie: two encounters accounted for sixteen
    /// minutes of a ninety-two minute delay, and a summary that listed only those left
    /// the reader doing arithmetic that did not add up.
    /// </remarks>
    public int SearchTicks => DeltaTicks - RoadTicks;

    /// <summary>
    /// True when the party came home with less than it was sent for. Not a failure:
    /// what comes home is what was picked up (DEC-0026), and saying so is the point.
    /// </summary>
    public bool FellShort => Resource is not null && Delivered < Collected;

    public int WoundedCount
    {
        get
        {
            int wounded = 0;
            foreach (MemberItem member in Members)
            {
                if (member.IsWounded) wounded++;
            }
            return wounded;
        }
    }

    /// <summary>
    /// The newest finished sortie the world still remembers, or null when there is
    /// none. The domain keeps a bounded few and does not persist them — a description
    /// of what just happened, not a record to restore — so a reopened save has no
    /// summary to show, which is honest rather than empty.
    /// </summary>
    public static ExpeditionSummarySnapshot? Latest(CityWorld world)
    {
        System.ArgumentNullException.ThrowIfNull(world);
        IReadOnlyList<ExpeditionResult> results = world.RecentExpeditionResults;
        return results.Count == 0 ? null : From(results[^1]);
    }

    public static ExpeditionSummarySnapshot From(ExpeditionResult result)
    {
        System.ArgumentNullException.ThrowIfNull(result);
        var members = new List<MemberItem>(result.Members.Count);
        foreach (ExpeditionMemberResult member in result.Members)
        {
            members.Add(new MemberItem(
                member.CitizenId,
                member.DisplayName,
                member.Survived,
                member.Incapacitated,
                member.Injuries.Count,
                member.MaxHealth <= 0
                    ? 0
                    : (int)System.Math.Round(member.RemainingHealth / member.MaxHealth * 100)));
        }
        return new ExpeditionSummarySnapshot(
            result.Id,
            result.DisplayName,
            result.Status,
            result.TurnaroundReason,
            Metres(result.DepthReachedPx),
            Metres(result.WalkedPx),
            result.EstimatedTicks,
            result.ElapsedTicks,
            result.Road,
            result.Resource,
            result.Collected,
            result.Delivered ?? 0,
            result.RationsConsumed,
            members);
    }

    /// <summary>
    /// The same unit the rail card shows depth in. Pixels are an implementation detail
    /// and a player has no use for them.
    /// </summary>
    private static int Metres(double pixels) =>
        (int)System.Math.Round(pixels / CityTravel.WalkPixelsPerTick);
}
