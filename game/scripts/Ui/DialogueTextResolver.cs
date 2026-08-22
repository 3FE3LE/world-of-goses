#nullable enable
using System;
using Godot;
using WorldofGoses.Domain;

namespace WorldofGoses.Ui;

/// <summary>
/// Turns a <see cref="DialogueText"/> tree into what a surface shows: the words,
/// with the model's own values marked up in the colours the theme gives them.
/// </summary>
/// <remarks>
/// The one place that knows how a beat's parts become text. Sentences resolve
/// through the catalogue, a quantity is the model's number and a material is
/// named by <see cref="ResourceTypeLocalizer"/> rather than by an enum name.
/// Translation happens here, at display, never inside a domain record — a
/// snapshot carrying translated text cannot be built by a test with no Godot.
///
/// <para>
/// Markup is *generated*, never stored. Putting <c>[color=…]</c> in a
/// <c>msgstr</c> hands markup to translators and makes the copy fragile, and the
/// usual alternative — splitting a sentence into coloured pieces and
/// concatenating them — breaks in every language whose word order differs. So a
/// sentence stays one key with placeholders and the colour attaches to the values
/// substituted into it. The colours themselves come from the theme
/// (<c>DialogQuantity</c>, <c>DialogMaterial</c>): a literal here would be the
/// same defect the balloon had, one layer along.
/// </para>
///
/// <para>
/// Anything that arrives from the catalogue is escaped before our own tags go in,
/// so a stray <c>[</c> in a translation is a bracket the player reads and not a
/// tag the renderer obeys.
/// </para>
/// </remarks>
public static class DialogueTextResolver
{
    /// <summary>The colours a surface gives the model's values, read from its theme.</summary>
    public readonly record struct Palette(Color Quantity, Color Material)
    {
        /// <summary>Reads the palette off <paramref name="host"/>'s theme.</summary>
        public static Palette From(Control host)
        {
            ArgumentNullException.ThrowIfNull(host);
            return new Palette(
                host.GetThemeColor("font_color", "DialogQuantity"),
                host.GetThemeColor("font_color", "DialogMaterial"));
        }
    }

    /// <summary>BBCode for <paramref name="text"/>, ready for a RichTextLabel.</summary>
    public static string Resolve(DialogueText text, Palette palette)
    {
        ArgumentNullException.ThrowIfNull(text);
        switch (text)
        {
            case DialogueText.Sentence sentence:
                string template = Escape(UiText.Get(sentence.Key));
                if (sentence.Values.Count == 0) return template;
                var values = new object?[sentence.Values.Count];
                for (int index = 0; index < sentence.Values.Count; index++)
                {
                    values[index] = Resolve(sentence.Values[index], palette);
                }
                return string.Format(
                    System.Globalization.CultureInfo.CurrentCulture, template, values);
            case DialogueText.Quantity quantity:
                return Tint(
                    quantity.Value.ToString(System.Globalization.CultureInfo.CurrentCulture),
                    palette.Quantity);
            case DialogueText.Material material:
                return Tint(Escape(ResourceTypeLocalizer.Label(material.Resource)), palette.Material);
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(text), text.GetType().Name, "Unknown dialogue text kind.");
        }
    }

    /// <summary>Plain words, no markup. For surfaces that cannot render BBCode.</summary>
    public static string ResolvePlain(DialogueText text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text switch
        {
            DialogueText.Sentence { Values.Count: 0 } sentence => UiText.Get(sentence.Key),
            DialogueText.Sentence sentence => string.Format(
                System.Globalization.CultureInfo.CurrentCulture,
                UiText.Get(sentence.Key),
                Plain(sentence)),
            DialogueText.Quantity quantity =>
                quantity.Value.ToString(System.Globalization.CultureInfo.CurrentCulture),
            DialogueText.Material material => ResourceTypeLocalizer.Label(material.Resource),
            _ => throw new ArgumentOutOfRangeException(
                nameof(text), text.GetType().Name, "Unknown dialogue text kind."),
        };
    }

    private static object?[] Plain(DialogueText.Sentence sentence)
    {
        var values = new object?[sentence.Values.Count];
        for (int index = 0; index < sentence.Values.Count; index++)
        {
            values[index] = ResolvePlain(sentence.Values[index]);
        }
        return values;
    }

    private static string Tint(string value, Color color) =>
        $"[color=#{color.ToHtml(false)}]{value}[/color]";

    /// <summary>
    /// Neutralises the one character BBCode reads as an instruction. Only the
    /// opening bracket needs it; a lone <c>]</c> is just a bracket.
    /// </summary>
    private static string Escape(string text) => text.Replace("[", "[lb]", StringComparison.Ordinal);
}
