using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using WorldofGoses.Domain;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// Every key <see cref="Tr.FirstNight"/> names must exist in both catalogues.
/// </summary>
/// <remarks>
/// This guard exists because of a coverage hole the dialogue model opened.
/// <c>tools/Test-LocalizationCatalog.ps1</c> finds runtime keys by scanning
/// source for literal arguments to <c>UiText</c>, so it saw
/// <c>UiText.Format("firstnight.directive.amount", …)</c> while that call sat in
/// the scene. The build directive is now composed in the domain out of
/// <see cref="DialogueText"/> nodes carrying <see cref="Tr"/> constants, and the
/// key reaches <c>UiText</c> as a variable — invisible to that scan. Moving a
/// string out of the validator's sight without replacing the guard is how a
/// typo'd key ships and renders as itself.
///
/// <para>
/// Reflection over the constants rather than a hand-listed set: a key added to
/// <see cref="Tr.FirstNight"/> and forgotten in the catalogues is exactly the
/// mistake worth catching, and a list I have to remember to extend would not
/// catch it.
/// </para>
/// </remarks>
public sealed class FirstNightTranslationKeyContractTests
{
    [Theory]
    [InlineData("en.po")]
    [InlineData("es.po")]
    public void EveryFirstNightConstantHasAnEntry(string catalog)
    {
        HashSet<string> msgids = ReadMsgids(catalog);
        var missing = new List<string>();
        foreach ((string name, string key) in FirstNightKeys())
        {
            if (!msgids.Contains(key)) missing.Add($"{name} = \"{key}\"");
        }

        Assert.True(
            missing.Count == 0,
            $"{catalog} has no entry for:\n  " + string.Join("\n  ", missing));
    }

    [Fact]
    public void TheConstantsAreActuallyThere()
    {
        // Guards the guard: reflection finding nothing would make the test above
        // pass vacuously, which is the failure mode of every reflection test.
        // The named keys are the ones this model moved out of the localisation
        // validator's sight, so they are the ones whose absence must be loud.
        List<string> keys = FirstNightKeys().Select(entry => entry.Key).ToList();
        Assert.NotEmpty(keys);
        Assert.Contains(Tr.FirstNight.DirectiveCampfire, keys);
        Assert.Contains(Tr.FirstNight.DirectiveBedroll, keys);
        Assert.Contains(Tr.FirstNight.DirectiveAmount, keys);
        Assert.Contains(Tr.FirstNight.DirectiveJoin, keys);
        // Not every constant here is a firstnight.* key — SpiritTrailLockedTooltip
        // is a ui.expedition.* one that happens to be grouped with the night.
        // Asserting the prefix would fail on a fact about naming, not about
        // translation, so the check that matters is that each key resolves.
        Assert.All(keys, key => Assert.False(string.IsNullOrWhiteSpace(key)));
    }

    private static IEnumerable<(string Name, string Key)> FirstNightKeys() =>
        typeof(Tr.FirstNight)
            .GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => (field.Name, (string)field.GetRawConstantValue()!));

    private static HashSet<string> ReadMsgids(string fileName)
    {
        var msgids = new HashSet<string>(StringComparer.Ordinal);
        string path = Path.Combine(FindRepositoryRoot(), "game", "locale", fileName);
        foreach (string line in File.ReadAllLines(path))
        {
            string trimmed = line.Trim();
            if (!trimmed.StartsWith("msgid \"", StringComparison.Ordinal)) continue;
            string id = trimmed.Substring("msgid ".Length).Trim('"');
            if (id.Length > 0) msgids.Add(id);
        }
        return msgids;
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "game", "locale")))
            {
                return directory.FullName;
            }
            directory = directory.Parent;
        }
        throw new InvalidOperationException("Could not find the repository root from the test base directory.");
    }
}
