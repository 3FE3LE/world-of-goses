#nullable enable
using System.Collections.Generic;
using WorldofGoses.Domain;

namespace WorldofGoses;

/// <summary>
/// Who the player has picked to act. An ordered set of citizens: the first one is the
/// primary — the one a camera follows, a profile opens on, and an action that only one
/// person can perform falls to — and the rest are the company they were picked with.
///
/// <para>The order is the order they were picked in, kept stable on purpose: a capture
/// taken twice has to route the same people to the same places, and "the primary" cannot
/// mean a different person between two frames that were told the same thing.</para>
///
/// <para>This type is deliberately engine-free and holds no domain rules. It answers
/// *who was chosen*; whether any of them may actually do the work is the domain's
/// answer, asked per person at the moment of the order (DEC-0037: what stops a citizen
/// is a wound, a commitment or their vitals, never who they are).</para>
/// </summary>
internal sealed class CitizenSelection
{
    private readonly List<CitizenId> _members = new();

    /// <summary>Everybody currently picked, in pick order.</summary>
    public IReadOnlyList<CitizenId> Members => _members;

    /// <summary>The first pick, or <c>null</c> when nobody is picked.</summary>
    public CitizenId? Primary => _members.Count > 0 ? _members[0] : null;

    public int Count => _members.Count;

    public bool Contains(CitizenId id) => _members.Contains(id);

    /// <summary>
    /// Replaces the whole selection with one person. This is what a plain click means,
    /// and what every surface that only ever picked one person kept doing.
    /// </summary>
    /// <returns>Whether the selection changed.</returns>
    public bool SelectOnly(CitizenId id)
    {
        if (_members.Count == 1 && _members[0] == id) return false;
        _members.Clear();
        _members.Add(id);
        return true;
    }

    /// <summary>
    /// Adds a person to the selection, or takes them out if they were already in it.
    /// This is the additive gesture — a modified click on the map, or on a roster row.
    /// </summary>
    /// <returns>Whether the selection changed. Only a removal that would empty the
    /// selection is refused, so the party never becomes nobody by accident: an order
    /// with nobody picked falls back to the founder, and a player toggling their last
    /// pick off did not mean "send the founder instead".</returns>
    public bool Toggle(CitizenId id)
    {
        int index = _members.IndexOf(id);
        if (index < 0)
        {
            _members.Add(id);
            return true;
        }
        if (_members.Count == 1) return false;
        _members.RemoveAt(index);
        return true;
    }
}
