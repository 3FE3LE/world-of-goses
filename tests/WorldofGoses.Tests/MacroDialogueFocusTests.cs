using Godot;
using WorldofGoses.Prototypes;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// The camera leaning toward whoever is talking, and giving back exactly what it
/// borrowed (#98).
/// </summary>
public sealed class MacroDialogueFocusTests
{
    private const float Cadence = 1f / 24f;
    private static readonly Vector2 Speaker = new(320f, 180f);

    [Fact]
    public void TheLeanArrivesInDiscreteStepsAndNotBefore()
    {
        var focus = new MacroDialogueFocus(steps: 6, cadenceSeconds: Cadence);
        focus.Begin(Speaker, currentZoom: 2f, targetZoom: 3f);

        // Half a cadence is not a step. A camera that moved a little on every
        // frame would be the one continuous motion in a world built of steps.
        Assert.False(focus.TryStep(Cadence * 0.5f, out _));

        var landed = new System.Collections.Generic.List<float>();
        for (int frame = 0; frame < 6; frame++)
        {
            if (focus.TryStep(Cadence, out float zoom)) landed.Add(zoom);
        }

        Assert.Equal(6, landed.Count);
        Assert.Equal(3f, landed[^1], 3);
        // Strictly increasing: every step is a visible move, never a repeat.
        for (int index = 1; index < landed.Count; index++)
        {
            Assert.True(landed[index] > landed[index - 1]);
        }
        Assert.False(focus.IsMoving);
        Assert.True(focus.IsHeld);
    }

    [Fact]
    public void ReleasingReturnsTheZoomItBorrowedAndTheSamePivot()
    {
        var focus = new MacroDialogueFocus(steps: 3, cadenceSeconds: Cadence);
        focus.Begin(Speaker, currentZoom: 1f, targetZoom: 2f);
        while (focus.TryStep(Cadence, out _)) { }

        focus.Release();
        float last = 0f;
        while (focus.TryStep(Cadence, out float zoom)) last = zoom;

        Assert.Equal(1f, last, 3);
        Assert.Equal(Speaker, focus.PivotLocal);
        Assert.False(focus.IsHeld);
        Assert.False(focus.IsMoving);
    }

    /// <summary>
    /// A conversation borrows the camera once. Pushing per line would pump the
    /// view in and out of every sentence, and the authored night is six of them.
    /// </summary>
    [Fact]
    public void BeginningAgainWhileHeldChangesNothing()
    {
        var focus = new MacroDialogueFocus(steps: 4, cadenceSeconds: Cadence);
        focus.Begin(Speaker, currentZoom: 2f, targetZoom: 3f);
        while (focus.TryStep(Cadence, out _)) { }

        focus.Begin(new Vector2(10f, 10f), currentZoom: 3f, targetZoom: 3f);

        Assert.Equal(Speaker, focus.PivotLocal);
        Assert.Equal(2f, focus.ReturnZoom, 3);
        Assert.False(focus.IsMoving);
    }

    /// <summary>
    /// Cancelling is for when something else is about to take the transform — a
    /// building entry. It gives the camera back at once rather than stepping,
    /// because the entry's own steps start in the same frame.
    /// </summary>
    [Fact]
    public void CancellingHandsBackTheBorrowedZoomAtOnce()
    {
        var focus = new MacroDialogueFocus(steps: 6, cadenceSeconds: Cadence);
        focus.Begin(Speaker, currentZoom: 2f, targetZoom: 3f);
        Assert.True(focus.TryStep(Cadence, out _));

        Assert.True(focus.TryCancel(out float returned));

        Assert.Equal(2f, returned, 3);
        Assert.False(focus.IsHeld);
        Assert.False(focus.IsMoving);
        Assert.False(focus.TryStep(Cadence, out _));
    }

    [Fact]
    public void CancellingWhatWasNeverBorrowedReportsNothingToGiveBack()
    {
        var focus = new MacroDialogueFocus(steps: 6, cadenceSeconds: Cadence);

        Assert.False(focus.TryCancel(out _));
        Assert.False(focus.IsHeld);
    }

    /// <summary>
    /// Releasing a camera nobody borrowed must not move it. This is the shape a
    /// load mid-conversation takes: the night reopens its box and asks again, and
    /// nothing was held from before because the camera is presentation state that
    /// no save carries.
    /// </summary>
    [Fact]
    public void ReleasingWithoutHoldingIsNotAMove()
    {
        var focus = new MacroDialogueFocus(steps: 6, cadenceSeconds: Cadence);

        focus.Release();

        Assert.False(focus.IsMoving);
        Assert.False(focus.TryStep(Cadence, out _));
    }

    /// <summary>
    /// A player already at maximum zoom is not moved at all: the lean is one
    /// whole zoom step and there is nowhere further to go, so the conversation
    /// borrows nothing and gives nothing back.
    /// </summary>
    [Fact]
    public void AtTheCeilingThereIsNoLean()
    {
        var focus = new MacroDialogueFocus(steps: 6, cadenceSeconds: Cadence);
        focus.Begin(Speaker, currentZoom: 3f, targetZoom: 3f);

        Assert.False(focus.IsMoving);
        Assert.True(focus.IsHeld);
        focus.Release();
        Assert.False(focus.IsMoving);
    }
}
