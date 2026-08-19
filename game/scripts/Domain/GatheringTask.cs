#nullable enable

namespace WorldofGoses.Domain;

/// <summary>
/// One citizen working a resource unit for a while. The gathering half of
/// <c>Movement → Arrival → Activity</c>: displacement gets them there, this is what
/// happens next, and the duration belongs here rather than to the walk.
/// </summary>
/// <remarks>
/// <para>
/// It is world state and not view state, for the same reason a construction site is:
/// a save written mid-gather has to resume it, and an offline catch-up has to finish
/// it. While this lived in the view, closing the game halfway through a gather lost
/// the gather — and the view was also choosing the amount at the call site.
/// </para>
/// <para>
/// Progress mirrors <see cref="ConstructionProject.Progress"/> deliberately: same
/// shape, same reading, so a surface that can draw one can draw the other.
/// </para>
/// </remarks>
public sealed class GatheringTask
{
    public GatheringTask(
        CitizenId citizenId,
        int patchId,
        int unitId,
        int targetAmount,
        int startedAtTick,
        int progress = 0)
    {
        CitizenId = citizenId;
        PatchId = patchId;
        UnitId = unitId;
        TargetAmount = targetAmount;
        StartedAtTick = startedAtTick;
        Progress = progress;
    }

    public CitizenId CitizenId { get; }

    public int PatchId { get; }

    public int UnitId { get; }

    /// <summary>Units this order set out to take.</summary>
    public int TargetAmount { get; }

    public int StartedAtTick { get; }

    /// <summary>Work ticks done so far.</summary>
    public int Progress { get; private set; }

    /// <summary>Work ticks the order costs in total.</summary>
    public int RequiredWork => GatheringRules.RequiredWorkFor(TargetAmount);

    /// <summary>Zero to one, for a surface that wants to draw a bar.</summary>
    public double ProgressFraction =>
        RequiredWork <= 0 ? 1 : System.Math.Clamp(Progress / (double)RequiredWork, 0, 1);

    public bool IsComplete => Progress >= RequiredWork;

    /// <summary>
    /// Charges <paramref name="ticks"/> of work. Accepts a batch so an offline
    /// catch-up finishes exactly what a live session would have.
    /// </summary>
    internal void AddWork(int ticks)
    {
        if (ticks <= 0) return;
        Progress = System.Math.Min(RequiredWork, checked(Progress + ticks));
    }
}
