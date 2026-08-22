#nullable enable

namespace WorldofGoses.Domain;

/// <summary>
/// Who a beat belongs to. A typed id rather than a bare string, so a surface
/// resolves it in one place instead of comparing string literals of its own.
/// </summary>
/// <remarks>
/// Resolution is deliberately still thin: today a speaker resolves to nothing
/// but itself, because nothing renders a name yet. #96 gives the dialogue box a
/// name row and a portrait frame, and #98 an anchor the camera can step toward;
/// both hang off this type rather than reinterpreting a string. Adding those
/// fields now would declare data no surface reads, which is the habit that left
/// an entire dialogue runner in the tree with no consumer.
/// </remarks>
public readonly record struct DialogueSpeakerId(string Value)
{
    /// <summary>The fire spirit of the authored first night.</summary>
    public static DialogueSpeakerId FireSpirit { get; } = new("fire_spirit");

    /// <summary>The night's narrating voice — the world, not a character.</summary>
    public static DialogueSpeakerId Narrator { get; } = new("narrator");

    public override string ToString() => Value;
}
