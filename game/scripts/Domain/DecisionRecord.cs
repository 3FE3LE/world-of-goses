#nullable enable
using System;

namespace WorldofGoses.Domain;

/// <summary>
/// One decision the player made, stored as the ids of what was asked and what
/// was answered — never as a conclusion about what it means.
/// </summary>
/// <remarks>
/// The distinction is the whole point. A record that said
/// <c>SpiritTrusted = true</c> would freeze one reading of an answer into the
/// save, so a second consequence added later would need a migration and a
/// changed mind would need a rewrite. Ids age better: what an answer means is
/// resolved by whoever reads it, when they read it, so the same recorded choice
/// can feed a line of chronicle today and an ending later without the save
/// shape moving.
/// </remarks>
public sealed record DecisionRecord
{
    public DecisionRecord(string conversationId, string decisionId, string answerId, int tick)
    {
        if (string.IsNullOrWhiteSpace(conversationId))
        {
            throw new ArgumentException("A decision belongs to a conversation.", nameof(conversationId));
        }
        if (string.IsNullOrWhiteSpace(decisionId))
        {
            throw new ArgumentException("A decision needs an id.", nameof(decisionId));
        }
        if (string.IsNullOrWhiteSpace(answerId))
        {
            throw new ArgumentException("A decision needs an answer.", nameof(answerId));
        }
        if (tick < 0) throw new ArgumentOutOfRangeException(nameof(tick), tick, "Ticks are not negative.");
        ConversationId = conversationId;
        DecisionId = decisionId;
        AnswerId = answerId;
        Tick = tick;
    }

    /// <summary>The conversation the decision was taken in.</summary>
    public string ConversationId { get; }

    /// <summary>What was asked, stable across copy rewrites.</summary>
    public string DecisionId { get; }

    /// <summary>What was answered, stable across copy rewrites.</summary>
    public string AnswerId { get; }

    /// <summary>When it was answered, in world ticks.</summary>
    public int Tick { get; }
}
