using WorldofGoses.Ui;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>The reveal steps and can be skipped (#99).</summary>
public sealed class DialogueRevealTests
{
    private const float Cadence = 1f / 12f;

    [Fact]
    public void TextArrivesInStepsAndNotBetweenThem()
    {
        var reveal = new DialogueReveal(charactersPerStep: 3, cadenceSeconds: Cadence);
        reveal.Begin(10);

        Assert.False(reveal.TryStep(Cadence * 0.9f));
        Assert.Equal(0, reveal.Visible);

        Assert.True(reveal.TryStep(Cadence * 0.2f));
        Assert.Equal(3, reveal.Visible);
    }

    [Fact]
    public void TheRevealStopsAtTheEndOfTheLine()
    {
        var reveal = new DialogueReveal(charactersPerStep: 4, cadenceSeconds: Cadence);
        reveal.Begin(10);

        for (int step = 0; step < 10; step++) reveal.TryStep(Cadence);

        Assert.Equal(10, reveal.Visible);
        Assert.False(reveal.IsRevealing);
        Assert.False(reveal.TryStep(Cadence));
    }

    /// <summary>
    /// A reader faster than the reveal must not be made to wait, and the skip
    /// must not also advance the beat — that would eat the line it just finished.
    /// </summary>
    [Fact]
    public void SkippingShowsEverythingAtOnce()
    {
        var reveal = new DialogueReveal(charactersPerStep: 2, cadenceSeconds: Cadence);
        reveal.Begin(50);
        reveal.TryStep(Cadence);

        reveal.Complete();

        Assert.Equal(50, reveal.Visible);
        Assert.False(reveal.IsRevealing);
    }

    [Fact]
    public void AnEmptyLineIsAlreadyFullyRevealed()
    {
        var reveal = new DialogueReveal(charactersPerStep: 3, cadenceSeconds: Cadence);

        reveal.Begin(0);

        Assert.False(reveal.IsRevealing);
        Assert.False(reveal.TryStep(Cadence));
    }
}
