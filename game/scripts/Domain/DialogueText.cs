#nullable enable
using System;
using System.Collections.Generic;

namespace WorldofGoses.Domain;

/// <summary>
/// What a beat says, as a small tree the domain can build and any surface can
/// render: whole sentences with their substituted values named for what they
/// are.
/// </summary>
/// <remarks>
/// Not a string, and deliberately not a string with markup. Markup inside a
/// translatable body hands <c>[color=…]</c> to translators and makes the copy
/// fragile, and the alternative usually tried — splitting a sentence into
/// coloured pieces and concatenating them — breaks in every language whose word
/// order differs. So a sentence stays one key with placeholders, and emphasis
/// attaches to the values substituted into it. There is no emphasis enum: the
/// case *is* the role, so #99 maps <see cref="Quantity"/> and
/// <see cref="Material"/> to theme colours without any surface parsing text.
///
/// <para>
/// This types a nesting that already existed imperatively: the first night's
/// build directive was three <c>UiText.Format</c> calls inside each other, in
/// presentation, and its numbers come from the real recipe because a
/// hand-written quantity in the copy is forbidden (DEC-0014 §4, guarded by
/// <c>FirstNightDialogueNoLiteralDigitsTests</c>).
/// </para>
/// </remarks>
public abstract record DialogueText
{
    private DialogueText() { }

    /// <summary>A translatable sentence, with the values its placeholders take.</summary>
    public sealed record Sentence : DialogueText
    {
        public Sentence(string key, IReadOnlyList<DialogueText>? values = null)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("A sentence needs a translation key.", nameof(key));
            }
            Key = key;
            Values = values is null
                ? Array.Empty<DialogueText>()
                : Array.AsReadOnly(System.Linq.Enumerable.ToArray(values));
        }

        public string Key { get; }
        public IReadOnlyList<DialogueText> Values { get; }
    }

    /// <summary>A number that came from the model, never from the copy.</summary>
    public sealed record Quantity(int Value) : DialogueText;

    /// <summary>A resource, named by whoever renders it.</summary>
    public sealed record Material(ResourceType Resource) : DialogueText;
}
