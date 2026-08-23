#nullable enable
using Godot;

namespace WorldofGoses.Ui;

/// <summary>
/// One option on one line: the action that takes it, and beside it what it costs
/// — or, when it cannot be taken, why.
/// </summary>
/// <remarks>
/// The composition this replaces put one option's information in three places.
/// The construction panel stated every price in a single centred paragraph, laid
/// the actions out in a footer underneath it, and kept the reason an action was
/// unavailable in a tooltip. A player had to read a paragraph, match a button to
/// a line of it, and hover to find out why the button was grey.
///
/// <para>
/// Three rules make this a pattern rather than one panel's layout, and they are
/// the ones to carry to any surface with the same shape: the price belongs beside
/// the action, not in a block above it; the blocker occupies the price's place
/// rather than a tooltip, because a reason only a hover reveals is a reason most
/// players never read; and a line costs less height than the prose it replaces,
/// so the panel gets shorter by saying more.
/// </para>
///
/// <para>
/// The action is adopted rather than authored: panels build their buttons in code
/// with their handlers already wired, and this row exists to hold one without
/// asking them to rebuild it.
/// </para>
/// </remarks>
[GlobalClass]
public partial class BuildOptionRow : HBoxContainer
{
    private Label _detail = null!;

    public override void _Ready() => _detail = GetNode<Label>("Detail");

    /// <summary>Takes ownership of the control that performs this option's action.</summary>
    public void Adopt(Control action)
    {
        ArgumentNullExceptionShim(action);
        AddChild(action);
        MoveChild(action, 0);
    }

    /// <summary>The price, or the reason the action is unavailable.</summary>
    public void SetDetail(string detail) => _detail.Text = detail;

    private static void ArgumentNullExceptionShim(Control action)
    {
        if (action is null) throw new System.ArgumentNullException(nameof(action));
    }
}
