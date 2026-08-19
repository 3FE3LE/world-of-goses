#nullable enable

namespace WorldofGoses.Persistence;

/// <summary>
/// Serializable form of a gather in progress.
/// </summary>
/// <remarks>
/// Schema v40. Gathering used to be instantaneous and to live in the view, so there
/// was nothing to store: closing the game halfway through one lost it, and the world
/// could not tell you a citizen was busy. Now the activity has a duration, so the
/// duration has to survive the save — and an offline catch-up finishes the same
/// gathers a live session would have.
/// </remarks>
public sealed class GatheringTaskSave
{
    public int CitizenId { get; set; }

    public int PatchId { get; set; }

    public int UnitId { get; set; }

    /// <summary>Units the order set out to take.</summary>
    public int TargetAmount { get; set; }

    /// <summary>Work ticks already done.</summary>
    public int Progress { get; set; }

    public int StartedAtTick { get; set; }
}
