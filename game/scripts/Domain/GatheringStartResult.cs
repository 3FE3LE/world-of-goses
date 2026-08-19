#nullable enable

namespace WorldofGoses.Domain;

/// <summary>Why an order to gather was accepted or refused.</summary>
public enum GatheringStartOutcome
{
    Started = 0,

    /// <summary>No hero, or the named citizen is not in this city.</summary>
    CitizenUnavailable = 1,

    /// <summary>
    /// They are already doing something else. A citizen does one thing at a time, and
    /// gathering goes through the same exclusive commitment as every other activity
    /// rather than living in the gap between two.
    /// </summary>
    CitizenCommitted = 2,

    /// <summary>The unit is gone, spent, or not there.</summary>
    NodeUnavailable = 3,

    /// <summary>Nowhere to put what would be taken.</summary>
    StorageFull = 4,

    /// <summary>The order asked for nothing, or for more than one visit can carry.</summary>
    AmountRefused = 5,

    /// <summary>They do not have the tool the resource needs.</summary>
    MissingTool = 6,
}

/// <summary>The answer to an order to gather.</summary>
public readonly record struct GatheringStartResult(
    GatheringStartOutcome Outcome,
    int TargetAmount = 0,
    ToolKind? RequiredTool = null)
{
    public bool IsSuccess => Outcome == GatheringStartOutcome.Started;
}
