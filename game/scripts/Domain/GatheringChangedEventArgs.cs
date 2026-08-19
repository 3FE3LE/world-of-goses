#nullable enable
using System;

namespace WorldofGoses.Domain;

/// <summary>What happened to a gather in progress.</summary>
public enum GatheringChangeKind
{
    Started = 0,
    Advanced = 1,
    Completed = 2,

    /// <summary>
    /// The work finished and the resource still could not be taken — the store filled
    /// while they worked. Reported rather than swallowed, and the unit keeps what was
    /// never taken from it.
    /// </summary>
    Refused = 3,

    Cancelled = 4,
}

/// <summary>
/// A gather changed state. Carries the task so a surface can draw progress without
/// asking the world again, and the gather's result on the tick it finishes.
/// </summary>
public sealed class GatheringChangedEventArgs : EventArgs
{
    public GatheringChangedEventArgs(
        GatheringTask task,
        GatheringChangeKind change,
        NaturalResourceGatherResult? result = null)
    {
        Task = task;
        Change = change;
        Result = result;
    }

    public GatheringTask Task { get; }

    public GatheringChangeKind Change { get; }

    /// <summary>What the ground gave up, on the tick the work finished. Null before.</summary>
    public NaturalResourceGatherResult? Result { get; }
}
