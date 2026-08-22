#nullable enable
using System;
using System.Collections.Generic;
using WorldofGoses.Domain;

namespace WorldofGoses.Ui;

/// <summary>
/// Turns a <see cref="DialogueText"/> tree into the string a surface shows.
/// </summary>
/// <remarks>
/// The one place that knows how a beat's parts become words: sentences resolve
/// through the catalogue, quantities are the model's own numbers, and a material
/// is named by <see cref="ResourceTypeLocalizer"/> rather than by an enum name.
/// Translation happens here, at display, and never inside a domain record — a
/// snapshot that carries already-translated text cannot be constructed by a test
/// that has no Godot.
///
/// <para>
/// It returns a flat string on purpose. Nothing renders emphasis yet; #99 gives
/// the box coloured spans, and it changes this resolver's output shape rather
/// than asking any surface to parse markup back out of a sentence.
/// </para>
/// </remarks>
public static class DialogueTextResolver
{
    public static string Resolve(DialogueText text)
    {
        ArgumentNullException.ThrowIfNull(text);
        switch (text)
        {
            case DialogueText.Sentence sentence:
                if (sentence.Values.Count == 0) return UiText.Get(sentence.Key);
                var values = new object?[sentence.Values.Count];
                for (int index = 0; index < sentence.Values.Count; index++)
                {
                    values[index] = Resolve(sentence.Values[index]);
                }
                return UiText.Format(sentence.Key, values);
            case DialogueText.Quantity quantity:
                return quantity.Value.ToString(System.Globalization.CultureInfo.CurrentCulture);
            case DialogueText.Material material:
                return ResourceTypeLocalizer.Label(material.Resource);
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(text), text.GetType().Name, "Unknown dialogue text kind.");
        }
    }
}
