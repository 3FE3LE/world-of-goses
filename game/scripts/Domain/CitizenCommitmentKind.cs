namespace WorldofGoses.Domain;

/// <summary>
/// The mutually-exclusive primary commitment that controls whether a citizen
/// can accept another city or expedition responsibility.
/// </summary>
public enum CitizenCommitmentKind
{
    None = 0,
    BuildingWork = 1,
    Construction = 2,
    Expedition = 3,
    Recovery = 4,

    /// <summary>
    /// Working a resource unit on the ground for a while. Exclusive like every other
    /// commitment: gathering is an activity a citizen does instead of something else,
    /// not a gap between two things they were already doing.
    /// </summary>
    Gathering = 5,
}
