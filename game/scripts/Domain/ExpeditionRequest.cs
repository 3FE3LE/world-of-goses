using System;
using System.Collections.Generic;

namespace WorldofGoses.Domain;

public enum ExpeditionRewardKind
{
    Supplies = 0,
    Migrant = 1,
    Discovery = 2,
}

public readonly record struct ExpeditionRequest(
    IReadOnlyList<CitizenId> MemberIds,
    int DurationTicks,
    ExpeditionReward Reward,
    string DisplayName,
    ExpeditionRetreatPosture RetreatPosture = ExpeditionRetreatPosture.ContinueAfterSetback,
    ResourceOpportunityId? ResourceOpportunityId = null,
    ResourceOpportunityKind? ResourceOpportunityKind = null,
    int SetbackReturn = 0,
    int PartialReturn = 0)
{
    /// <summary>
    /// docs/systems/expeditions.md: an expedition carries real citizen ids, today 1-2.
    /// One authoritative team-size ceiling so validation, UI, and tests
    /// never restate the number separately.
    /// </summary>
    public const int MaxTeamSize = 2;

    /// <summary>
    /// Duration of the two expedition templates used by the first playable
    /// loop. Four in-game hours remain long enough to expose every persisted
    /// phase and a mid-expedition relaunch, while keeping a normal-UI run
    /// practical: ten real minutes at 1x or two and a half at 4x.
    /// Later expeditions may define longer durations from route distance.
    /// </summary>
    public const int FirstLoopDurationTicks = ExpeditionTiming.SpiritTrailDurationTicks;

    public ResourceType? RewardResource => Reward.Resource;
    public int RewardAmount => Reward.Amount;
    public ExpeditionRewardKind RewardKind => Reward.Kind;

    public static ExpeditionRequest Reconnaissance(
        CitizenId soleMemberId,
        ExpeditionRetreatPosture retreatPosture = ExpeditionRetreatPosture.ContinueAfterSetback) =>
        Reconnaissance(new[] { soleMemberId }, retreatPosture);

    public static ExpeditionRequest Reconnaissance(
        IReadOnlyList<CitizenId> memberIds,
        ExpeditionRetreatPosture retreatPosture = ExpeditionRetreatPosture.ContinueAfterSetback) =>
        new(
            memberIds,
            DurationTicks: FirstLoopDurationTicks,
            Reward: ExpeditionReward.Supplies(ResourceType.Stone, 1),
            DisplayName: "Reconnaissance",
            RetreatPosture: retreatPosture);

    public static ExpeditionRequest SeekProspect(
        CitizenId soleMemberId,
        ExpeditionRetreatPosture retreatPosture = ExpeditionRetreatPosture.ContinueAfterSetback) =>
        SeekProspect(new[] { soleMemberId }, retreatPosture);

    public static ExpeditionRequest SeekProspect(
        IReadOnlyList<CitizenId> memberIds,
        ExpeditionRetreatPosture retreatPosture = ExpeditionRetreatPosture.ContinueAfterSetback) =>
        new(
            memberIds,
            DurationTicks: FirstLoopDurationTicks,
            Reward: ExpeditionReward.Migrant,
            DisplayName: "Community contact",
            RetreatPosture: retreatPosture);

    public static ExpeditionRequest ResourceSortie(
        ResourceOpportunity opportunity,
        IReadOnlyList<CitizenId> memberIds,
        ExpeditionRetreatPosture retreatPosture = ExpeditionRetreatPosture.ContinueAfterSetback) =>
        ResourceSortie(opportunity, memberIds, null, retreatPosture);

    /// <summary>
    /// The same sortie, for an amount the caller names instead of the amount the
    /// table holds. <paramref name="amount"/> null keeps the table's figure, which
    /// is what every caller written before the objective became configurable meant.
    /// </summary>
    public static ExpeditionRequest ResourceSortie(
        ResourceOpportunity opportunity,
        IReadOnlyList<CitizenId> memberIds,
        int? amount,
        ExpeditionRetreatPosture retreatPosture = ExpeditionRetreatPosture.ContinueAfterSetback)
    {
        ResourceExpeditionDefinition definition =
            ResourceExpeditionRules.Definition(opportunity.Kind);
        ExpeditionReward reward =
            amount is int wanted && definition.Reward.Resource is ResourceType resource
                ? ExpeditionReward.Supplies(resource, wanted)
                : definition.Reward;
        // The errand is the ceiling for everything it could come home with. A party
        // sent for three cannot have a consolation of six, and it does not shoulder a
        // bag for eight: the tiers are what the table would have returned, clamped to
        // what was actually asked for.
        int setback = Math.Min(definition.SetbackReturn, reward.Amount);
        int partial = Math.Min(definition.PartialReturn, reward.Amount);
        return new ExpeditionRequest(
            memberIds,
            definition.DurationTicks,
            reward,
            definition.DisplayName,
            retreatPosture,
            opportunity.Id,
            opportunity.Kind,
            setback,
            partial);
    }
}

public enum ExpeditionStartOutcome
{
    Success = 0,
    NoHero = 1,
    MemberNotFound = 2,
    MemberUnavailable = 3,
    InvalidRequest = 4,
    MissingSupplies = 5,
    TownHallUnavailable = 7,
    DuplicateMember = 8,
    ResourceSortiesUnavailable = 10,
    OpportunityNotFound = 11,
    OpportunityUnavailable = 12,
    InsufficientReturnCapacity = 13,

    /// <summary>
    /// The city cannot name a place that holds what the party was asked to bring.
    /// Not a refusal and not a bug: an errand for something nobody has ever found
    /// has no road to walk, and saying so is more honest than sending people out
    /// after a resource this world has never shown them.
    /// </summary>
    NoKnownSource = 14,
}

public readonly record struct ExpeditionStartResult(
    ExpeditionStartOutcome Outcome,
    ExpeditionId? ExpeditionId,
    CitizenAvailabilityReason? UnavailableReason = null)
{
    public bool IsSuccess => Outcome == ExpeditionStartOutcome.Success;

    public static ExpeditionStartResult Success(ExpeditionId id) =>
        new(ExpeditionStartOutcome.Success, id);

    public static ExpeditionStartResult Fail(
        ExpeditionStartOutcome outcome,
        CitizenAvailabilityReason? unavailableReason = null) =>
        new(outcome, null, unavailableReason);
}
