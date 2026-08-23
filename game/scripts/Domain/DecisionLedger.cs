#nullable enable
using System;
using System.Collections.Generic;

namespace WorldofGoses.Domain;

/// <summary>
/// Every decision this city's story has taken, in the order they were taken.
/// </summary>
/// <remarks>
/// City-level, not per-person: a conversation with a spirit, a pact, or an
/// answer that shapes what the settlement becomes is not the property of whoever
/// happened to be standing there. The founder's onboarding answers already
/// existed before this ledger and lived inside <c>CitizenProfile</c>, which is
/// where they stopped being reachable by anything that was not looking at that
/// citizen.
///
/// <para>
/// Append-once by (conversation, decision): re-entering a conversation must not
/// rewrite what was already decided, so the first answer stands and a second one
/// is refused rather than silently overwriting. That is a domain rule and not a
/// UI courtesy — a surface that forgets to hide a resolved branch must not be
/// able to corrupt the story.
/// </para>
/// </remarks>
public sealed class DecisionLedger
{
    private readonly List<DecisionRecord> _records = new();
    private readonly Dictionary<(string Conversation, string Decision), DecisionRecord> _byKey = new();

    /// <summary>Every decision, oldest first.</summary>
    public IReadOnlyList<DecisionRecord> Records => _records;

    /// <summary>
    /// Records an answer. Returns false when that decision was already answered,
    /// leaving the original untouched.
    /// </summary>
    public bool TryRecord(DecisionRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        var key = (record.ConversationId, record.DecisionId);
        if (_byKey.ContainsKey(key)) return false;
        _byKey.Add(key, record);
        _records.Add(record);
        return true;
    }

    /// <summary>The answer given to one decision, or null when it is still open.</summary>
    public string? AnswerFor(string conversationId, string decisionId) =>
        _byKey.TryGetValue((conversationId, decisionId), out DecisionRecord? record)
            ? record.AnswerId
            : null;

    /// <summary>Whether that decision has been answered at all.</summary>
    public bool IsAnswered(string conversationId, string decisionId) =>
        _byKey.ContainsKey((conversationId, decisionId));

    /// <summary>Every decision taken in one conversation, oldest first.</summary>
    public IReadOnlyList<DecisionRecord> For(string conversationId)
    {
        var found = new List<DecisionRecord>();
        foreach (DecisionRecord record in _records)
        {
            if (string.Equals(record.ConversationId, conversationId, StringComparison.Ordinal))
            {
                found.Add(record);
            }
        }
        return found;
    }
}
