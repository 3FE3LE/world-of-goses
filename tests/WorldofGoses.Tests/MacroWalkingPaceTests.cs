using System.Collections.Generic;
using WorldofGoses.Domain;
using WorldofGoses.Prototypes;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// One walking pace, whatever the citizen is walking towards. Movement owns the
/// speed and the activity owns its own duration, so a route's drawn rate may not
/// depend on what waits at the end of it (#74).
/// </summary>
public sealed class MacroWalkingPaceTests
{
    /// <summary>
    /// A street change is 96 px of depth at 4 px a step. The paced budget used to
    /// charge it one step — the same as a sidestep — so any journey that crossed a
    /// street was drawn slower than its own gait, in proportion to how much of it was
    /// street changes. Walking to a worksite crawled; walking to a tree on the same
    /// row did not.
    /// </summary>
    [Fact]
    public void AStreetChangeCostsWhatItsDepthCostsAtWalkingPace()
    {
        Assert.Equal(
            (int)(CityTravel.RowPx / PixelMotion.StepPixels),
            MacroStreetLiveView.StepsPerStreetChange);
    }

    /// <summary>
    /// The invariant, stated as the acceptance criterion: two routes the domain
    /// charges the same time for must cost the same number of walking steps, whether
    /// that time is spent sideways or across streets. Steps and ticks stay
    /// proportional, so the drawn pace is one pace.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void CrossingStreetsAndWalkingSidewaysCostTheSamePerTick(int streets)
    {
        // Sideways: the same depth, walked laterally.
        var lateralRoute = new List<StreetRoutePlanner.Waypoint>
        {
            new(0, (float)(streets * CityTravel.RowPx)),
        };
        var streetRoute = new List<StreetRoutePlanner.Waypoint>();
        for (int street = 1; street <= streets; street++)
        {
            streetRoute.Add(new StreetRoutePlanner.Waypoint(street, 0f));
        }

        int lateralSteps = MacroStreetLiveView.CountRouteSteps(lateralRoute, 0, 0f);
        int streetSteps = MacroStreetLiveView.CountRouteSteps(streetRoute, 0, 0f);

        Assert.Equal(lateralSteps, streetSteps);
        // And both agree with the domain: a tick of walking is 4 px sixteen times.
        double ticks = streets * CityTravel.RowPx / CityTravel.WalkPixelsPerTick;
        Assert.Equal(
            (int)(ticks * CityTravel.WalkPixelsPerTick / PixelMotion.StepPixels),
            streetSteps);
    }
    /// <summary>
    /// And the crossing takes on screen exactly what the budget charges for it. The
    /// depth transition used to borrow the camera's ten steps at the shared cadence —
    /// about 0.42 s — so a walker appeared on the next street in under half a second
    /// and then stood there while the budget ran down, and an unpaced walk (a gather)
    /// crossed streets more than three times faster than a paced one. That gap is the
    /// perceptible difference that survived the first fix.
    /// </summary>
    [Fact]
    public void ACrossingTakesOnScreenWhatTheBudgetChargesForIt()
    {
        float anchor = 0f;
        float? target = 1f;
        float accumulator = 0f;
        int steps = 0;
        while (target.HasValue && steps < 1000)
        {
            SteppedDepthTransition.Advance(
                ref anchor,
                ref target,
                ref accumulator,
                PixelMotion.WalkCadenceSeconds,
                stepSize: 1f / MacroStreetLiveView.StepsPerStreetChange,
                cadenceSeconds: PixelMotion.WalkCadenceSeconds);
            steps++;
        }

        Assert.Equal(MacroStreetLiveView.StepsPerStreetChange, steps);
        Assert.Equal(1f, anchor, 3);
        // Which is the domain's own price for a street, in seconds of walking.
        Assert.Equal(
            CityTravel.TicksPerRow,
            steps * PixelMotion.WalkCadenceSeconds,
            3);
    }
}
