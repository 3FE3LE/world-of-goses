#nullable enable
using WorldofGoses.Domain;

namespace WorldofGoses.Ui;

/// <summary>
/// Turns a recorded onboarding decision into the question and answer a player
/// can read.
/// </summary>
/// <remarks>
/// This is what storing ids buys. The ledger holds <c>"word" → "ember"</c> and
/// nothing else; the words come from the questionnaire's own catalogue at display
/// time, so rewriting the copy of a question never touches a save, and an answer
/// recorded before this class existed renders through it anyway.
/// </remarks>
public static class NarrativeAnswerText
{
    /// <summary>
    /// The question and the chosen answer, both localised, or null when the
    /// decision does not belong to the founder's questionnaire — a save can name
    /// a conversation this catalogue never heard of, and that is not a crash.
    /// </summary>
    public static (string Question, string Answer)? Describe(DecisionRecord record)
    {
        if (record is null) return null;
        if (record.ConversationId != FounderNarrativeCatalog.ConversationId) return null;
        foreach (FounderNarrativeQuestion question in FounderNarrativeCatalog.Questions)
        {
            if (question.Id != record.DecisionId) continue;
            foreach (FounderNarrativeChoice choice in question.Choices)
            {
                if (choice.Id != record.AnswerId) continue;
                return (UiText.Get(question.Title), UiText.Get(choice.Text));
            }
            return null;
        }
        return null;
    }
}
