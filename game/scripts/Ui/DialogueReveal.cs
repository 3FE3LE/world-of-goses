#nullable enable

namespace WorldofGoses.Ui;

/// <summary>
/// How much of a line is on screen yet: a few characters per step, at the
/// project's own cadence, and skippable.
/// </summary>
/// <remarks>
/// A typewriter is the one place a game like this is tempted to tween, and the
/// temptation is worth naming: a smooth reveal is a continuous motion in a world
/// whose camera, locomotion and flicker are all quantised. So the reveal steps at
/// the 12 Hz the presentation already beats at (<c>FireSpiritVisual</c>'s flicker)
/// and moves several characters at a time rather than one, because one character
/// per beat would take seven seconds to say a sentence the player can read in two.
///
/// <para>
/// Skipping is not a courtesy either. A reader faster than the reveal must never
/// be forced to wait, and the click that skips must not also advance the beat —
/// that would eat the line it just finished showing. Plain class with no node so
/// the whole thing is steppable in a test.
/// </para>
/// </remarks>
public sealed class DialogueReveal
{
    private readonly int _charactersPerStep;
    private readonly float _cadenceSeconds;
    private float _accumulator;

    public DialogueReveal(int charactersPerStep, float cadenceSeconds)
    {
        _charactersPerStep = charactersPerStep < 1 ? 1 : charactersPerStep;
        _cadenceSeconds = cadenceSeconds <= 0f ? 1f / 12f : cadenceSeconds;
    }

    /// <summary>Characters of the current line that are visible.</summary>
    public int Visible { get; private set; }

    /// <summary>Characters the current line has in total.</summary>
    public int Total { get; private set; }

    /// <summary>True while there is still text to bring in.</summary>
    public bool IsRevealing => Visible < Total;

    /// <summary>Starts a new line, hidden.</summary>
    public void Begin(int totalCharacters)
    {
        Total = totalCharacters < 0 ? 0 : totalCharacters;
        Visible = 0;
        _accumulator = 0f;
    }

    /// <summary>Shows the whole line at once. What the skip does.</summary>
    public void Complete()
    {
        Visible = Total;
        _accumulator = 0f;
    }

    /// <summary>
    /// Advances the reveal. Returns true when a step fired, so the caller only
    /// touches the label when something actually changed.
    /// </summary>
    public bool TryStep(float delta)
    {
        if (!IsRevealing) return false;
        _accumulator += delta;
        bool stepped = false;
        while (_accumulator >= _cadenceSeconds && IsRevealing)
        {
            _accumulator -= _cadenceSeconds;
            Visible += _charactersPerStep;
            if (Visible > Total) Visible = Total;
            stepped = true;
        }
        return stepped;
    }
}
