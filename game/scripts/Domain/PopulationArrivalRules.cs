#nullable enable

namespace WorldofGoses.Domain;

/// <summary>
/// When the city gains its first neighbour. The first two layers of the population
/// contract are deterministic on purpose (DEC-0036): the opening's own expedition, and
/// then one directed event placed inside a sortie that is otherwise diced.
/// </summary>
/// <remarks>
/// <para>
/// A directed event does not contradict the procedural road. The road decided where the
/// party went and how long it took; what the milestone decides is that at the far end of
/// that particular journey there is someone. Everything it asks is persisted state, so a
/// city rebuilt from its save meets the same person on the same sortie.
/// </para>
/// <para>
/// Why the fire has to be lit for it to happen at all: the founder does not build a house
/// first, he builds a signal (<c>docs/systems/onboarding-and-founder.md</c>), and nobody
/// walks into a camp in the middle of nowhere for the accommodation. The fire is the reason
/// there is anything to walk towards.
/// </para>
/// </remarks>
public static class PopulationArrivalRules
{
    /// <summary>
    /// How many finished sorties come before the meeting. PROVISIONAL.
    /// </summary>
    /// <remarks>
    /// The shape is what the design fixes: enough journeys that the player has seen the
    /// road work and felt the founder be alone on it, and few enough that being alone does
    /// not become the whole game. The tuned figure belongs to a measured run.
    /// </remarks>
    public const int SortiesBeforeFirstCitizen = 3;

    /// <summary>
    /// Whether this returning sortie is the one that brings the first neighbour home.
    /// </summary>
    /// <param name="objectiveKind">
    /// Only an errand counts. The authored trail is a story beat at a fixed place
    /// (DEC-0022) and putting a second beat inside it would talk over the first.
    /// </param>
    /// <param name="sortiesMeasured">Finished sorties the measurement has watched.</param>
    /// <param name="hasSignalFire">Whether the founding site's fire is lit.</param>
    /// <param name="isFirstNightActive">
    /// The authored night holds the calendar and the screen; nothing else may happen inside
    /// it.
    /// </param>
    /// <param name="alreadyMet">Whether the milestone is already behind this city.</param>
    /// <param name="prospectWaiting">
    /// Someone is already standing in the camp waiting for an answer, and a second arrival
    /// would overwrite them.
    /// </param>
    /// <param name="hasRoomToStay">
    /// Whether the camp could actually take someone in. It is asked here rather than at the
    /// answer because a meeting nobody can accept is a dead end: measured, a camp with only
    /// a fire and a cache houses nobody, so the first neighbour arrived and could not be
    /// let in. It is also the truer fiction — the reason to stay is that there is food, a
    /// roof and other people, and a lone fire is a signal rather than a place.
    /// </param>
    public static bool FirstCitizenIsDue(
        ExpeditionObjectiveKind objectiveKind,
        int sortiesMeasured,
        bool hasSignalFire,
        bool isFirstNightActive,
        bool alreadyMet,
        bool prospectWaiting,
        bool hasRoomToStay) =>
        objectiveKind == ExpeditionObjectiveKind.Gather
        && !alreadyMet
        && !prospectWaiting
        && hasSignalFire
        && hasRoomToStay
        && !isFirstNightActive
        && sortiesMeasured >= SortiesBeforeFirstCitizen;
}
