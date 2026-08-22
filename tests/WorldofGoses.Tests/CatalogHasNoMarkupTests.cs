using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// No translated string carries markup.
/// </summary>
/// <remarks>
/// The dialogue box renders BBCode, and the tempting way to colour a word is to
/// write <c>[color=#…]</c> into the <c>msgstr</c>. That hands markup to whoever
/// translates the game, makes every colour change a copy change, and turns a
/// typo in a tag into a sentence with visible brackets. Colour is applied instead
/// from the typed fragments a beat is made of (<c>DialogueText</c>), resolved
/// against the theme at display time — so this guard exists to keep the shortcut
/// closed rather than to catch a mistake anyone has made yet.
///
/// <para>
/// It reads the catalogues directly with the same minimal parser the other
/// localisation tests use, because <c>tools/Test-LocalizationCatalog.ps1</c>
/// checks that keys exist and says nothing about what the values contain.
/// </para>
/// </remarks>
public sealed class CatalogHasNoMarkupTests
{
    // The tags a RichTextLabel would obey. Deliberately not "any bracket": a
    // sentence is allowed to contain [ as punctuation, and the resolver escapes
    // it before rendering.
    private static readonly Regex Markup = new(
        @"\[/?(b|i|u|s|color|bgcolor|fgcolor|font|font_size|img|url|center|right|fill|indent|code|p|wave|tornado|shake|fade|rainbow|pulse)\b[^\]]*\]",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    [Theory]
    [InlineData("en.po")]
    [InlineData("es.po")]
    public void NoTranslationContainsMarkup(string catalog)
    {
        var offending = new List<string>();
        foreach (KeyValuePair<string, string> entry in ReadCatalog(catalog))
        {
            Match match = Markup.Match(entry.Value);
            if (match.Success) offending.Add($"{entry.Key} contains '{match.Value}'");
        }

        Assert.True(
            offending.Count == 0,
            $"{catalog} carries markup a RichTextLabel would obey:\n  " + string.Join("\n  ", offending));
    }

    [Fact]
    public void TheGuardWouldNoticeMarkupIfItArrived()
    {
        // Guards the guard: a regex that matches nothing makes the test above
        // pass for the wrong reason.
        Assert.Matches(Markup, "[color=#ff0000]3[/color] ramas");
        Assert.Matches(Markup, "[wave amp=20]temblor[/wave]");
        Assert.DoesNotMatch(Markup, "Elige de 1 a 2 habitantes disponibles [sin marcado]");
    }

    private static Dictionary<string, string> ReadCatalog(string fileName)
    {
        var entries = new Dictionary<string, string>(StringComparer.Ordinal);
        string path = Path.Combine(FindRepositoryRoot(), "game", "locale", fileName);
        string? pendingId = null;
        foreach (string line in File.ReadAllLines(path))
        {
            string trimmed = line.Trim();
            if (trimmed.StartsWith("msgid \"", StringComparison.Ordinal))
            {
                pendingId = trimmed.Substring("msgid ".Length).Trim('"');
            }
            else if (trimmed.StartsWith("msgstr \"", StringComparison.Ordinal) && pendingId is not null)
            {
                if (pendingId.Length > 0)
                {
                    entries[pendingId] = trimmed.Substring("msgstr ".Length).Trim('"');
                }
                pendingId = null;
            }
        }
        return entries;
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
        throw new InvalidOperationException("Could not find the repository root.");
    }
}
