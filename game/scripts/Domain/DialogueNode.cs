#nullable enable

namespace WorldofGoses.Domain;

/// <summary>
/// One beat of authored dialogue: a stable id, who is saying it, and the
/// translation key of what is said. Whoever renders it resolves the key
/// through the active catalogue and the speaker into a name and a face.
/// </summary>
/// <remarks>
/// This replaces an <c>IDialogueNode</c> interface that carried two more
/// members, <c>Choices</c> and <c>Next</c>, both dead by construction in the
/// only implementation the game ever had — and the seam it belonged to
/// (an async <c>IDialogueRunner</c> plus its injected choice prompt) had no
/// production caller at all, because a runner that holds its position across
/// awaits cannot resume a save on the line it was interrupted on. A record
/// with the three fields that are actually read is the honest size of the
/// contract today. Choices, voice-vs-narration and typed text fragments land
/// with the model in #95; they are deliberately absent rather than declared
/// and unimplemented. When choices do arrive, the constraint the deleted test
/// guarded still holds for the authored night: its route is linear, and
/// persisting a choice target or a follow-up node there would break the
/// stage-driven advance from <c>CityWorld.TryAdvance</c> and contradict
/// invariant 11 of doc 19 (no permanent mission list).
/// </remarks>
public sealed record DialogueNode(string Id, string SpeakerId, string BodyKey);
