using System.IO;
using System.Linq;
using WorldofGoses.Domain;
using WorldofGoses.Domain.Combat;
using WorldofGoses.Presentation;
using Xunit;
using Xunit.Abstractions;

namespace WorldofGoses.Tests.Combat;

/// <summary>
/// Proves the mandatory telemetry is complete and comes from the domain. Also
/// writes the two required textual captures to the test output so a reviewer can
/// read a real technique breakdown and a real expedition result.
///
/// <para>
/// Both captures now come from an expedition the player could actually dispatch
/// (#61). While a second orchestration existed, this file printed numbers produced
/// by a model no player ever reached, which is the one thing an audit must not do.
/// </para>
/// </summary>
public sealed class CombatTelemetryTests
{
    private readonly ITestOutputHelper _output;

    public CombatTelemetryTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void TechniqueTelemetry_NamesEveryMandatoryField()
    {
        ExpeditionResult result = RunASortie();

        TechniqueResolution resolution = result.CombatLog
            .Where(entry => entry.Resolution is not null)
            .Select(entry => entry.Resolution!)
            .First();
        string text = CombatTelemetryText.Describe(resolution);
        _output.WriteLine(text);

        foreach (string field in new[]
        {
            "PhysicalChannelPower",
            "ElementalChannelPower",
            "PhysicalCoefficient",
            "ElementalCoefficient",
            "PhysicalContribution",
            "ElementalContribution",
            "RawTechniqueResult",
            "PhysicalMitigation",
            "ElementalMitigation",
            "CriticalResult",
            "FinalResult",
            "AppliedStatuses",
        })
        {
            Assert.Contains(field, text);
        }
        // Channel power is a capacity, never labelled as damage.
        Assert.DoesNotContain("PhysicalDamage", text);
        Assert.DoesNotContain("ElementalDamage", text);
    }

    [Fact]
    public void ExpeditionTelemetry_NamesEveryMandatoryField()
    {
        ExpeditionResult result = RunASortie();

        string text = CombatTelemetryText.Describe(result);
        _output.WriteLine(text);

        foreach (string field in new[]
        {
            "turnedBackBecause",
            "depthReachedPx",
            "elapsedTicks",
            "rationsConsumed",
            "collected",
            "delivered",
            "encounterOutcome",
            "injuries",
            "weaponExperience",
            "survivalExperience",
            "fatigue",
        })
        {
            Assert.Contains(field, text);
        }
        Assert.NotEmpty(result.Members);
    }

    [Fact]
    public void ConditionTelemetry_ExplainsItsCauses()
    {
        ConditionFactorBreakdown condition = CombatConditionFactor.Derive(
            currentHealth: 40,
            maxHealth: 100,
            fatigue: 25,
            injuries: new[] { InjuryKind.OpenWound });

        string text = CombatTelemetryText.Describe(condition);
        _output.WriteLine(text);

        Assert.Contains("health", text);
        Assert.Contains("fatigue", text);
        Assert.Contains("injury OpenWound", text);
        Assert.True(condition.Value < 1.0);
    }

    /// <summary>
    /// Writes the two required captures next to the test assembly so they can be
    /// pasted into a report without re-running the game.
    /// </summary>
    [Fact]
    public void WritesTheTextualCapturesForReview()
    {
        ExpeditionResult result = RunASortie();

        var text = new System.Text.StringBuilder();
        text.AppendLine("=== TECHNIQUE TELEMETRY (first resolution) ===");
        TechniqueResolution first = result.CombatLog
            .Where(entry => entry.Resolution is not null)
            .Select(entry => entry.Resolution!)
            .First();
        text.AppendLine(CombatTelemetryText.Describe(first));
        text.AppendLine("=== EXPEDITION RESULT ===");
        text.AppendLine(CombatTelemetryText.Describe(result));

        string path = Path.Combine(Path.GetTempPath(), "wog-combat-telemetry.txt");
        File.WriteAllText(path, text.ToString());
        _output.WriteLine(path);
        _output.WriteLine(text.ToString());

        Assert.True(File.Exists(path));
    }

    /// <summary>
    /// One real sortie, dispatched and walked home. Deterministic from the world's
    /// own seed, so every capture in this file is reproducible.
    /// </summary>
    private static ExpeditionResult RunASortie()
    {
        CityWorld world = CombatExpeditionSliceTests.NewArmedFounderWorld();
        ExpeditionId id = CombatExpeditionSliceTests.DispatchSpiritTrail(world);
        TestHelpers.AdvanceUntilExpeditionSettles(world, id, safetyTicks: 40000);
        return world.RecentExpeditionResults.Single(result => result.Id == id);
    }
}
