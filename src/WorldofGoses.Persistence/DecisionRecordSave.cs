namespace WorldofGoses.Persistence;

/// <summary>
/// One decision, as ids. See <c>WorldofGoses.Domain.DecisionRecord</c> for why
/// the save stores what was answered and never what it was taken to mean.
/// </summary>
public sealed class DecisionRecordSave
{
    public string ConversationId { get; set; } = string.Empty;
    public string DecisionId { get; set; } = string.Empty;
    public string AnswerId { get; set; } = string.Empty;
    public int Tick { get; set; }
}
