#nullable enable
using System.Collections.Generic;
using System.Linq;
using WorldofGoses.Domain;

namespace WorldofGoses;

/// <summary>
/// Bundled read-only projection of the aggregate facts the expedition
/// planning panel reads. Replaces the previous direct
/// <c>_controller.World.X</c> accesses in <c>ExpeditionPanel</c>.
/// </summary>
public sealed record ExpeditionPanelState(
    int CurrentTick,
    bool HasTownHall,
    bool HasPendingProspect,
    IReadOnlyList<ExpeditionPanelState.ActiveExpeditionItem> ActiveExpeditions,
    IReadOnlyList<ExpeditionPanelState.TerritoryParcelItem> TerritoryTargets,
    IReadOnlyList<ExpeditionPanelState.ExpeditionMemberItem> Members,
    IReadOnlyDictionary<BuildingId, string> BuildingDisplayNames,
    IReadOnlyDictionary<BuildingId, string> ProjectDisplayNames)
{
    /// <summary>
    /// The expedition in flight, as the rail sees it plus what the panel adds.
    /// </summary>
    /// <remarks>
    /// <see cref="Detail"/> is the rail's own item rather than a copy of its fields, so
    /// the panel and the card cannot disagree about one party. They used to: the card
    /// showed objective, depth and supply from the new model while the panel still
    /// described the old one in prose.
    /// </remarks>
    public sealed record ActiveExpeditionItem(
        ExpeditionRailSnapshot.Item Detail,
        ExpeditionRetreatPosture RetreatPosture,
        ExpeditionEncounterOutcome? EncounterOutcome,
        IReadOnlyList<CitizenId> MemberIds)
    {
        public ExpeditionId Id => Detail.Id;
        public string DisplayName => Detail.DisplayName;
        public ExpeditionPhase Phase => Detail.Phase;
        public int StartTick => Detail.StartTick;
        public int EstimatedArrivalTick => Detail.EstimatedArrivalTick;
        public IReadOnlyList<string> MemberNames => Detail.MemberNames;
    }

    public sealed record TerritoryParcelItem(
        ParcelId ParcelId,
        ParcelTerritoryState TerritoryState);

    public sealed record ExpeditionMemberItem(
        CitizenId Id,
        string Name,
        bool IsHero,
        bool CanJoinExpedition,
        bool IsOnActiveExpedition,
        bool IsWounded,
        WoundSeverity? WoundSeverity,
        int WoundRecoveryTicksRemaining,
        bool IsInRecoveryCommitment,
        CitizenCommitmentKind CommitmentKind,
        CitizenAvailabilityReason AvailabilityReason,
        BuildingId? CommitmentTargetId);

    public static ExpeditionPanelState From(CityWorld world)
    {
        bool hasTownHall = false;
        foreach (var building in world.Buildings.Values)
        {
            if (building.Kind == BuildingKind.TownHall)
            {
                hasTownHall = true;
                break;
            }
        }

        // Every party out, not the first one found. A city holds as many journeys as it
        // has people to send (#84), and a surface that reported one of three would be
        // wrong about the two it did not mention.
        var active = new List<ActiveExpeditionItem>();
        foreach (Expedition expedition in world.Expeditions.Values)
        {
            if (expedition.Status != ExpeditionStatus.Active) continue;
            active.Add(new ActiveExpeditionItem(
                ExpeditionRailSnapshot.ItemFor(world, expedition),
                expedition.RetreatPosture,
                expedition.EncounterOutcome,
                expedition.MemberIds.ToArray()));
        }

        var territory = new List<TerritoryParcelItem>();
        CityParcel? target = world.NextTerritoryTarget;
        if (target is not null)
        {
            territory.Add(new TerritoryParcelItem(target.Id, target.TerritoryState));
        }

        var members = new List<ExpeditionMemberItem>();
        foreach (Citizen citizen in world.Citizens.Values)
        {
            BuildingId? commitmentTargetId = citizen.Commitment.EntityId is int id
                ? new BuildingId(id)
                : null;
            members.Add(new ExpeditionMemberItem(
                citizen.Id,
                citizen.Name,
                citizen.IsHero,
                citizen.CanJoinExpedition,
                world.IsCitizenOnActiveExpedition(citizen.Id),
                citizen.IsWounded,
                citizen.Wound?.Severity,
                citizen.Wound?.RecoveryTicksRemaining ?? 0,
                citizen.Commitment.Kind == CitizenCommitmentKind.Recovery,
                citizen.Commitment.Kind,
                citizen.AvailabilityReason,
                commitmentTargetId));
        }

        var buildingDisplayNames = new Dictionary<BuildingId, string>();
        foreach (var building in world.Buildings.Values)
        {
            buildingDisplayNames[building.Id] = building.DisplayName;
        }
        var projectDisplayNames = new Dictionary<BuildingId, string>();
        foreach (var project in world.Projects.Values)
        {
            projectDisplayNames[project.Id] = project.DisplayName;
        }

        return new ExpeditionPanelState(
            world.CurrentTick,
            hasTownHall,
            world.PendingProspect is not null,
            active,
            territory,
            members,
            buildingDisplayNames,
            projectDisplayNames);
    }
}