#nullable enable

namespace WorldofGoses.Domain;

/// <summary>
/// Whether a beat is somebody talking or the world describing what happens.
/// </summary>
/// <remarks>
/// A field, because it used to be a judgement each surface made for itself.
/// The authored night is mostly narration written in the third person *about*
/// the fire spirit — "el espíritu se detiene, sorprendido" — and it used to be
/// classified by a hand-kept set of ids, with the criterion living in a comment
/// ("a body that refers to el espíritu in the third person is narration").
/// A second render path did not consult it at all and drew a speech tail
/// regardless, which presented narration about the spirit as the spirit
/// narrating itself.
/// </remarks>
public enum DialogueVoice
{
    /// <summary>Somebody says this out loud. It has a speaker who can be pointed at.</summary>
    Speech,

    /// <summary>The world says this. Nobody in the scene utters it.</summary>
    Narration,
}
