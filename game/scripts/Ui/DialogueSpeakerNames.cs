#nullable enable
using WorldofGoses.Domain;

namespace WorldofGoses.Ui;

/// <summary>
/// The one place a <see cref="DialogueSpeakerId"/> becomes something a player
/// can read.
/// </summary>
/// <remarks>
/// Attribution used to be a string each surface compared for itself. This is the
/// seam that replaces that: a speaker resolves here, so #96's name row, #98's
/// camera anchor and whatever art arrives later all extend one mapping instead of
/// reinterpreting an id. The narrator resolves to no name on purpose — narration
/// is the world talking, and giving the world a nameplate would turn every
/// third-person line into a character called "narrator".
/// </remarks>
public static class DialogueSpeakerNames
{
    /// <summary>Localised display name, or empty when the speaker has no name to show.</summary>
    public static string DisplayName(DialogueSpeakerId speaker)
    {
        if (speaker == DialogueSpeakerId.FireSpirit) return UiText.Get("dialogue.speaker.fire_spirit");
        return string.Empty;
    }
}
