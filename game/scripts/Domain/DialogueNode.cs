#nullable enable

namespace WorldofGoses.Domain;

/// <summary>
/// One beat of authored dialogue: a stable id, who it belongs to, whether it is
/// spoken or narrated, and what it says.
/// </summary>
/// <remarks>
/// Everything a surface needs to render a beat correctly is here, which is the
/// point: attribution used to be recomputed per surface from a set of ids, and
/// one render path skipped it entirely.
///
/// <para>
/// There are still no choices, and that is on purpose — a node grows a choice
/// list when a conversation actually branches (#44), not before. The constraint
/// that outlives this note: the authored night's route is linear, and persisting
/// a choice target or a follow-up node *there* would break the stage-driven
/// advance from <c>CityWorld.TryAdvance</c> and contradict invariant 11 of doc 19
/// (no permanent mission list). A branching conversation elsewhere is free to
/// carry both.
/// </para>
/// </remarks>
public sealed record DialogueNode(
    string Id,
    DialogueSpeakerId Speaker,
    DialogueVoice Voice,
    DialogueText Body);
