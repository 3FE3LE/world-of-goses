#nullable enable
#pragma warning disable CS0618 // v29 must read and rewrite DEC-0013 legacy profile fields.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using WorldofGoses.Domain;
using WorldofGoses.Domain.Combat;
using WorldofGoses.Persistence.Ids;

namespace WorldofGoses.Persistence;

/// <summary>
/// Reads and writes <see cref="WorldSave"/> snapshots to JSON and
/// translates between the live <see cref="CityWorld"/> and the
/// persisted shape. Pure logic — depends only on the domain and
/// the BCL, so it is fully testable without booting Godot.
///
/// All disk writes use a temp-file + atomic replace pattern. A
/// crash mid-write leaves the original file (if any) intact and
/// any previous version is preserved as a <c>.bak</c> sidecar.
///
/// The current loader accepts only the current schema. Retired v1
/// prototype saves are left for the controller to replace after the
/// player confirms a new hero profile.
/// </summary>
public static class WorldPersistence
{
    /// <summary>The single slot the controller uses to keep the world's canonical state.</summary>
    public const int PrimarySaveSlot = 0;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    public static string SerializeToJson(WorldSave save) =>
        JsonSerializer.Serialize(save, Options);

    public static WorldSave DeserializeFromJson(string json) =>
        JsonSerializer.Deserialize<WorldSave>(json, Options)
            ?? throw new InvalidOperationException("Empty or null save document.");

    public static WorldSave Capture(CityWorld world) =>
        Capture(world, DateTimeOffset.UtcNow);

    /// <summary>
    /// Replaces <paramref name="world"/>'s contents with the contents of
    /// <paramref name="save"/>. Architecture Hardening A6 relocated this
    /// orchestration from <c>CityWorld.Restore</c> into the persistence
    /// layer; this facade keeps every caller from having to know about
    /// <c>WorldSaveApplier</c> directly.
    /// </summary>
    public static void ApplyTo(CityWorld world, WorldSave save) =>
        WorldSaveApplier.ApplyTo(world, save);

    /// <summary>
    /// Builds a fresh <see cref="CityWorld"/> from a validated snapshot.
    /// A6 relocated the implementation from <c>CityWorld.FromSave</c>;
    /// the facade preserves the old entry point so Presentation and tests
    /// keep calling <c>WorldPersistence.FromSave(save)</c>.
    /// </summary>
    public static CityWorld FromSave(WorldSave save) =>
        WorldSaveApplier.FromSave(save);

    public static WorldSave Capture(CityWorld world, DateTimeOffset now)
    {
        var save = new WorldSave
        {
            Version = WorldSave.CurrentVersion,
            EconomicBalanceVersion = 1,
            CurrentTick = world.CurrentTick,
            LastSeenAtUnixMillis = now.ToUnixTimeMilliseconds(),
            PendingProspectSeed = world.PendingProspect?.Seed,
            PendingProspectName = world.PendingProspect?.Name,
            PendingProspectArrivalTick = world.PendingProspect?.ArrivalTick,
            FirstCitizenMetAtTick = world.FirstCitizenMetAtTick,
        };
        foreach ((ResourceType resource, int amount) in world.Resources.Entries()
            .Where(entry => entry.Location.Kind == ResourceLocationKind.CityInventory)
            .Select(entry => (entry.Resource, entry.Amount)))
        {
            save.CityInventory[ResourceTypeSaveIds.ToId(resource)] = amount;
        }
        foreach (ToolKind tool in world.Tools.OrderBy(tool => tool))
        {
            save.Tools.Add(ToolKindSaveIds.ToId(tool));
        }

        save.EarlyGameMetrics = CaptureEarlyGameMetrics(world.Metrics);

        if (world.FirstNight is { } firstNight)
        {
            save.FirstNight = new FirstNightSave
            {
                Stage = FirstNightStageSaveIds.ToId(firstNight.Stage),
                CurrentDialogueNodeId = firstNight.CurrentDialogueNodeId,
                StartedAtTick = firstNight.StartedAtTick,
                ConcludedAtTick = firstNight.ConcludedAtTick,
            };
        }

        foreach (var building in world.Buildings.Values)
        {
            var bs = new BuildingSave
            {
                Id = building.Id.Value,
                DisplayName = building.DisplayName,
                Kind = BuildingKindSaveIds.ToId(building.Kind),
                ProducedResourceType = ResourceTypeSaveIds.ToId(building.ProducedResourceType),
                ProducedCompetencyId = building.ProducedCompetencyId.Value,
                ResourceLabel = building.ResourceLabel,
                ResourceUnit = building.ResourceUnit,
                WorkerCapacity = building.WorkerCapacity,
                VisualCapacity = building.VisualCapacity,
                BaseProductionPerWorker = building.BaseProductionPerWorker,
                StorageCapacity = building.StorageCapacity,
                Stock = building.Stock,
                IronStock = building.IronStock,
                WoodReserve = building.WoodReserve,
                WoodUnitReserves = new List<int>(building.WoodUnitReserves),
                ProductionEnabled = building.ProductionEnabled,
                MinStock = building.MinStock,
                MaxStock = building.MaxStock,
                AssignedCitizenIds = new List<int>(building.AssignedCitizenIds.Count),
                FoundingSiteOriginModules = building.FoundingSiteOriginModules
                    .Select(FoundingSiteModuleSaveIds.ToId)
                    .ToList(),
            };
            foreach (var cid in building.AssignedCitizenIds)
            {
                bs.AssignedCitizenIds.Add(cid.Value);
            }
            save.Buildings.Add(bs);
        }

        foreach (CityParcel parcel in world.Parcels.Values)
        {
            save.Parcels.Add(new ParcelSave
            {
                Id = parcel.Id.Value,
                LogicalColumn = parcel.LogicalColumn,
                LogicalRow = parcel.LogicalRow,
                IsUnlocked = parcel.IsUnlocked,
                TerritoryState = ParcelTerritoryStateSaveIds.ToId(parcel.TerritoryState),
            });
        }
        foreach (NaturalResourcePatch patch in world.NaturalResourcePatches.Values)
        {
            var patchSave = new NaturalResourcePatchSave
            {
                Id = patch.Id,
                ParcelId = patch.ParcelId.Value,
                ResourceType = ResourceTypeSaveIds.ToId(patch.ResourceType),
                LegacyStorageBuildingId = patch.LegacyStorageBuildingId?.Value,
                UnitReserves = new List<int>(patch.UnitReserves),
            };
            foreach (NaturalResourceUnitPosition position in patch.UnitPositions)
            {
                patchSave.UnitPositions.Add(new NaturalResourceUnitPositionSave
                {
                    RowWithinParcel = position.RowWithinParcel,
                    FrontageColumnWithinParcel = position.FrontageColumnWithinParcel,
                });
            }
            save.NaturalResourcePatches.Add(patchSave);
        }
        foreach (ParcelPlacement placement in world.ParcelPlacements.Values)
        {
            save.ParcelPlacements.Add(new ParcelPlacementSave
            {
                EntityId = placement.EntityId.Value,
                ParcelId = placement.ParcelId.Value,
                LotColumn = placement.LotColumn,
                LotRow = placement.LotRow,
                LotWidth = placement.LotWidth,
                LotHeight = placement.LotHeight,
                RowId = placement.RowId.Value,
                StartColumn = placement.StartColumn,
                FrontageColumns = placement.FrontageColumns,
                DepthRows = placement.DepthRows,
                BaseFrontageColumns = placement.BaseFrontageColumns,
                LeftExpansionColumns = placement.LeftExpansionColumns,
                RightExpansionColumns = placement.RightExpansionColumns,
                FootprintProfileId = placement.FootprintProfileId,
                Orientation = BuildingOrientationSaveIds.ToId(placement.Orientation),
            });
        }
        foreach (CorridorReservation corridor in world.CorridorReservations.Values)
        {
            save.CorridorReservations.Add(new CorridorReservationSave
            {
                Id = corridor.Id,
                RowId = corridor.RowId.Value,
                StartColumn = corridor.StartColumn,
                FrontageColumns = corridor.FrontageColumns,
            });
        }

        foreach (var citizen in world.Citizens.Values)
        {
            var cs = new CitizenSave
            {
                Id = citizen.Id.Value,
                Name = citizen.Name,
                AppearanceSeed = citizen.AppearanceSeed,
                Origin = CitizenOriginSaveIds.ToId(citizen.Origin),
                AppearanceVariant = citizen.AppearanceVariant.Value,
                Profile = CaptureProfile(citizen.Profile),
                CurrentAssignment = citizen.CurrentAssignment?.Value,
                CommitmentKind = CitizenCommitmentKindSaveIds.ToId(citizen.Commitment.Kind),
                CommitmentEntityId = citizen.Commitment.EntityId,
                WorkOrderKind = citizen.WorkOrder is { } wo
                    ? CitizenCommitmentKindSaveIds.ToId(wo.Kind)
                    : null,
                WorkOrderEntityId = citizen.WorkOrder?.TargetId.Value,
                VitalStatus = CitizenVitalStatusSaveIds.ToId(citizen.VitalStatus),
                TransitStartedAtTick = citizen.TransitStartedAtTick,
                CurrentLocation = CitizenLocationSaveIds.ToId(citizen.CurrentLocation),
                ResumeWorkNotBeforeTick = citizen.ResumeWorkNotBeforeTick,
                IsReturningHome = citizen.IsReturningHome,
                WoundSeverity = citizen.Wound is { } w
                    ? WoundSeveritySaveIds.ToId(w.Severity)
                    : null,
                WoundOriginatingEventId = citizen.Wound?.OriginatingEventId.Value,
                WoundRecoveryTicksRemaining = citizen.Wound?.RecoveryTicksRemaining ?? 0,
                StaminaCurrent = citizen.CurrentStamina,
                StaminaMax = citizen.MaxStamina,
                WellFedRemainingTicks = citizen.WellFedRemainingTicks,
                EquipmentLoadout = CaptureEquipmentLoadout(citizen.EquipmentLoadout),
                PersonalEquipment = CapturePersonalEquipment(citizen.PersonalEquipment),
                CurrentHealthAndCondition = new CurrentHealthAndConditionSave
                {
                    CurrentHealth = citizen.CurrentHealthAndCondition.CurrentHealth,
                },
                LastVisitedResourceBuildingId =
                    citizen.LastVisitedResourceBuildingId?.Value,
                LastVisitedResourcePatchId = citizen.LastVisitedResourcePatchId,
                LastVisitedResourceUnitId = citizen.LastVisitedResourceUnitId,
                LastVisitedResourcePositionIndex =
                    citizen.LastVisitedResourcePositionIndex,
            };
            foreach (var entry in citizen.Competencies.Values)
            {
                cs.Competencies.Add(new CompetencySave
                {
                    Id = entry.Id.Value,
                    Experience = entry.Experience,
                });
            }
            foreach (CompetencyProgress progress in citizen.WeaponCompetencies.Values)
            {
                cs.WeaponCompetencies.Add(new WeaponCompetencySave
                {
                    Family = WeaponFamilySaveIds.ToId(progress.Family),
                    Level = progress.Level,
                    Experience = progress.Experience,
                });
            }
            foreach (var role in citizen.Roles)
            {
                cs.Roles.Add(new RoleSave
                {
                    Id = role.Id.Value,
                    GrantedAtTick = role.GrantedAtTick,
                });
            }
            save.Citizens.Add(cs);
        }

        foreach (var project in world.Projects.Values)
        {
            var ps = new ConstructionProjectSave
            {
                Id = project.Id.Value,
                Kind = ConstructionKindSaveIds.ToId(project.Kind),
                DisplayName = project.DisplayName,
                Progress = project.Progress,
                RequiredWork = project.RequiredWork,
                WorkerCapacity = project.WorkerCapacity,
                Enabled = project.Enabled,
                AssignedCitizenIds = new List<int>(project.AssignedCitizenIds.Count),
                ActiveFoundingModule = project.ActiveFoundingModule is { } am
                    ? FoundingSiteModuleSaveIds.ToId(am)
                    : null,
                CompletedFoundingModules = project.CompletedFoundingModules
                    .Select(FoundingSiteModuleSaveIds.ToId)
                    .ToList(),
                PhaseStartedAtTick = project.PhaseStartedAtTick,
            };
            foreach (var cid in project.AssignedCitizenIds)
            {
                ps.AssignedCitizenIds.Add(cid.Value);
            }
            foreach (RecipeInput input in project.DepositedInputs)
            {
                ps.DepositedInputs[ResourceTypeSaveIds.ToId(input.Resource)] = input.Amount;
            }
            foreach (RecipeInput input in project.RemainingInputs)
            {
                ps.RemainingInputs[ResourceTypeSaveIds.ToId(input.Resource)] = input.Amount;
            }
            save.Projects.Add(ps);
        }

        foreach (CultivationSite site in world.CultivationSites.Values)
        {
            save.CultivationSites.Add(new CultivationSiteSave
            {
                Id = site.Id.Value,
                State = CultivationPlotStateSaveIds.ToId(site.State),
                PlantedTick = site.PlantedTick,
                ReadyAtTick = site.ReadyAtTick,
            });
        }

        var pinnedEventIds = new HashSet<int>(world.Expeditions.Values
            .Where(expedition => expedition.Status == ExpeditionStatus.Active)
            .SelectMany(expedition => expedition.DispatchEventId is WorldEventId eventId
                ? new[] { eventId.Value }
                : Array.Empty<int>())
            .Concat(world.Citizens.Values
                .Where(citizen => citizen.Wound is not null)
                .Select(citizen => citizen.Wound!.OriginatingEventId.Value)));
        IReadOnlyList<WorldEvent> retained =
            WorldEventRetention.SelectForPersistence(world.Log.Events, pinnedEventIds);
        var retainedIds = new HashSet<int>(retained.Select(evt => evt.Id.Value));
        foreach (var evt in retained)
        {
            save.Events.Add(new WorldEventSave
            {
                Id = evt.Id.Value,
                Tick = evt.Tick,
                Kind = WorldEventKindSaveIds.ToId(evt.Kind),
                SubjectKind = WorldEventSubjectKindSaveIds.ToId(evt.Subject.Kind),
                SubjectEntityId = evt.Subject.EntityId,
                SubjectDisplayName = evt.Subject.DisplayName,
                Amount = evt.Amount,
                CauseEventId = evt.CauseEventId is WorldEventId cause
                    && retainedIds.Contains(cause.Value) ? cause.Value : null,
            });
        }

        foreach (ResourceReservation reservation in world.Resources.Reservations)
        {
            save.ResourceReservations.Add(new ResourceReservationSave
            {
                Id = reservation.Id.Value,
                Resource = ResourceTypeSaveIds.ToId(reservation.Resource),
                Amount = reservation.Amount,
                OwnerKind = ResourceReservationOwnerKindSaveIds.ToId(reservation.Owner.Kind),
                OwnerEntityId = reservation.Owner.EntityId,
            });
        }

        foreach (ResourceOpportunity opportunity in world.ResourceOpportunities.Values)
        {
            save.ResourceOpportunities.Add(new ResourceOpportunitySave
            {
                Id = opportunity.Id.Value,
                Kind = ResourceOpportunityKindSaveIds.ToId(opportunity.Kind),
                State = ResourceOpportunityStateSaveIds.ToId(opportunity.State),
                ReservedByExpeditionId = opportunity.ReservedByExpeditionId?.Value,
                DistancePx = opportunity.DistancePx,
            });
        }

        foreach (DecisionRecord decision in world.Decisions.Records)
        {
            save.Decisions.Add(new DecisionRecordSave
            {
                ConversationId = decision.ConversationId,
                DecisionId = decision.DecisionId,
                AnswerId = decision.AnswerId,
                Tick = decision.Tick,
            });
        }

        foreach (GatheringTask gathering in world.GatheringTasks)
        {
            save.GatheringTasks.Add(new GatheringTaskSave
            {
                CitizenId = gathering.CitizenId.Value,
                PatchId = gathering.PatchId,
                UnitId = gathering.UnitId,
                TargetAmount = gathering.TargetAmount,
                Progress = gathering.Progress,
                StartedAtTick = gathering.StartedAtTick,
            });
        }

        foreach (Expedition expedition in world.Expeditions.Values)
        {
            CombatSession? combatSession = world.GetCombatSession(expedition.Id);
            CombatSession? persistedCombatSession =
                combatSession is not null && combatSession.IsActive ? combatSession : null;
            save.Expeditions.Add(new ExpeditionSave
            {
                Id = expedition.Id.Value,
                DisplayName = expedition.DisplayName,
                MemberCitizenIds = expedition.MemberIds.Select(member => member.Value).ToList(),
                LeadCitizenId = expedition.LeadCitizenId.Value,
                StartTick = expedition.StartTick,
                EndTick = expedition.EstimatedArrivalTick,
                EstimatedEndTick = expedition.DispatchEstimateTick,
                EncounterStartedAtTick = expedition.EncounterStartedAtTick,
                TurnaroundPositionX = expedition.TurnaroundPositionX,
                PositionX = expedition.PositionX,
                HasTurnedAround = expedition.HasTurnedAround,
                ObjectiveKind = expedition.Objective.Kind.ToString(),
                ObjectiveWaypointDistancePx = expedition.Objective.WaypointDistancePx,
                ObjectiveResource = expedition.Objective.Resource is ResourceType objectiveResource
                    ? ResourceTypeSaveIds.ToId(objectiveResource)
                    : null,
                ObjectiveAmount = expedition.Objective.Amount,
                ObjectiveFoundBeyondPx = expedition.Objective.FoundBeyondPx,
                CollectedAmount = expedition.CollectedAmount,
                LastRolledStretchIndex = expedition.LastRolledStretchIndex,
                MemberTicksAway = expedition.MemberTicksAway,
                TurnaroundReason = expedition.TurnaroundReason.ToString(),
                TimeEvents = expedition.TimeEvents
                    .Select(entry => new ExpeditionTimeEventSave
                    {
                        Kind = entry.Kind.ToString(),
                        Ticks = entry.Ticks,
                        AtTick = entry.AtTick,
                    })
                    .ToList(),
                SupplyResource = expedition.ProvisionResource is { } sr
                    ? ResourceTypeSaveIds.ToId(sr)
                    : null,
                SupplyAmount = expedition.RationsCarried,
                RationsEaten = expedition.RationsEaten,
                RewardResource = expedition.RewardResource is { } rr
                    ? ResourceTypeSaveIds.ToId(rr)
                    : null,
                RewardAmount = expedition.RewardAmount,
                ReservationId = expedition.ReservationId?.Value,
                Status = ExpeditionStatusSaveIds.ToId(expedition.Status),
                ReturnedAmount = expedition.ReturnedAmount,
                RewardKind = ExpeditionRewardKindSaveIds.ToId(expedition.RewardKind),
                DeliveredMigrantId = expedition.DeliveredMigrantId?.Value,
                Phase = ExpeditionPhaseSaveIds.ToId(expedition.Phase),
                EncounterOutcome = expedition.EncounterOutcome is { } eo
                    ? ExpeditionEncounterOutcomeSaveIds.ToId(eo)
                    : null,
                RetreatPosture = ExpeditionRetreatPostureSaveIds.ToId(expedition.RetreatPosture),
                DispatchEventId = expedition.DispatchEventId is WorldEventId dispatchEventId
                    && retainedIds.Contains(dispatchEventId.Value)
                    ? dispatchEventId.Value
                    : null,
                TargetParcelId = expedition.TargetParcelId?.Value,
                ResourceOpportunityId = expedition.ResourceOpportunityId?.Value,
                ResourceOpportunityKind = expedition.ResourceOpportunityKind is { } rok
                    ? ResourceOpportunityKindSaveIds.ToId(rok)
                    : null,
                SetbackReturn = expedition.SetbackReturn,
                PartialReturn = expedition.PartialReturn,
                CarryCapacity = expedition.CarryCapacity,
                ObjectiveReachedAtTick = expedition.ObjectiveReachedAtTick,
                CombatRulesVersion = expedition.CombatRulesVersion,
                // Only a fight still going gets written. A resolved one is already fully
                // described by its outcome and by the ticks it charged the road, and
                // writing it down was actively harmful once a fight's damage reached the
                // party the moment it ended: the replay rebuilds its combatants from the
                // citizens, so a session saved after its own consequences had landed
                // replayed as a weaker party and ended sooner than the steps recorded
                // beside it. The in-memory session outlives the fight for the view; the
                // save does not need it to.
                HasCombatSession = persistedCombatSession is not null,
                CombatStepsAdvanced = persistedCombatSession?.Step ?? 0,
                CombatCommands = persistedCombatSession?.Commands
                    .Select(command => new CombatSessionCommandSave
                    {
                        BeforeStep = command.BeforeStep,
                        Kind = CombatSessionCommandKindSaveIds.ToId(command.Kind),
                        Value = command.Value,
                    })
                    .ToList() ?? new List<CombatSessionCommandSave>(),
            });
        }

        return save;
    }

    internal static EarlyGameMetricsSave CaptureEarlyGameMetrics(EarlyGameMetrics metrics)
    {
        var save = new EarlyGameMetricsSave
        {
            FirstShelterCompletedAtTick = metrics.FirstShelterCompletedAtTick,
            FirstExpeditionDispatchedAtTick = metrics.FirstExpeditionDispatchedAtTick,
            ExpeditionsDispatched = metrics.ExpeditionsDispatched,
            ExpeditionAbsenceTicks = metrics.ExpeditionAbsenceTicks,
            DawnSamples = metrics.DawnSamples,
            IdleCitizenDays = metrics.IdleCitizenDays,
            ObservedCitizenDays = metrics.ObservedCitizenDays,
            MinFoodHorizonTenths = metrics.MinFoodHorizonTenths,
            FoodHorizonTenthsAtFirstShelter = metrics.FoodHorizonTenthsAtFirstShelter,
            SortiesMeasured = metrics.SortiesMeasured,
            SortiesTurnedOnObjective = metrics.SortiesTurnedOnObjective,
            SortiesTurnedOnSupplies = metrics.SortiesTurnedOnSupplies,
            DepthReachedPxTotal = metrics.DepthReachedPxTotal,
            CollectedTotal = metrics.CollectedTotal,
            DeliveredTotal = metrics.DeliveredTotal,
            OpportunitiesDiscovered = metrics.OpportunitiesDiscovered,
            OpportunitiesExhausted = metrics.OpportunitiesExhausted,
            OpportunitiesMissedForRoom = metrics.OpportunitiesMissedForRoom,
        };
        foreach (KeyValuePair<ResourceType, int> entry in metrics.Gathered)
        {
            save.Gathered[ResourceTypeSaveIds.ToId(entry.Key)] = entry.Value;
        }
        foreach (KeyValuePair<ResourceType, int> entry in metrics.Consumed)
        {
            save.Consumed[ResourceTypeSaveIds.ToId(entry.Key)] = entry.Value;
        }
        return save;
    }

    /// <summary>
    /// Rehydrates the EG-0 measurement. A null save, or a resource name this
    /// build no longer knows, degrades to an empty/skipped entry rather than
    /// throwing: losing a measurement must never cost the player their city.
    /// </summary>
    internal static void RestoreEarlyGameMetrics(
        EarlyGameMetrics metrics,
        EarlyGameMetricsSave? save)
    {
        if (save is null) return;
        var gathered = new Dictionary<ResourceType, int>();
        foreach (KeyValuePair<string, int> entry in save.Gathered)
        {
            if (ResourceTypeSaveIds.TryParse(entry.Key, out ResourceType resource))
            {
                gathered[resource] = entry.Value;
            }
        }
        var consumed = new Dictionary<ResourceType, int>();
        foreach (KeyValuePair<string, int> entry in save.Consumed)
        {
            if (ResourceTypeSaveIds.TryParse(entry.Key, out ResourceType resource))
            {
                consumed[resource] = entry.Value;
            }
        }
        metrics.Restore(
            save.FirstShelterCompletedAtTick,
            save.FirstExpeditionDispatchedAtTick,
            save.ExpeditionsDispatched,
            save.ExpeditionAbsenceTicks,
            save.DawnSamples,
            save.IdleCitizenDays,
            save.ObservedCitizenDays,
            save.MinFoodHorizonTenths,
            save.FoodHorizonTenthsAtFirstShelter,
            save.SortiesMeasured,
            save.SortiesTurnedOnObjective,
            save.SortiesTurnedOnSupplies,
            save.DepthReachedPxTotal,
            save.CollectedTotal,
            save.DeliveredTotal,
            save.OpportunitiesDiscovered,
            save.OpportunitiesExhausted,
            gathered,
            consumed,
            save.OpportunitiesMissedForRoom);
    }

    internal static CitizenProfileSave CaptureProfile(CitizenProfile profile)
    {
        var save = new CitizenProfileSave
        {
            Lineage = profile.Lineage.Value,
            Gender = GenderIdSaveIds.ToId(profile.Gender),
            ElementalAffinity = profile.ElementalAffinity.Value,
            CombatStyle = profile.CombatStyle.Value,
            PoliticalOrientation = profile.PoliticalOrientation.Value,
            SpiritualPosture = profile.SpiritualPosture.Value,
        };
        save.Aptitudes.AddRange(profile.Aptitudes.Select(value => value.Value));
        save.ProfessionalAffinities.AddRange(profile.ProfessionalAffinities.Select(value => value.Value));
        save.WeaponPreferences.AddRange(profile.WeaponPreferences.Select(value => value.Value));
        save.PersonalityTraits.AddRange(profile.PersonalityTraits.Select(value => value.Value));
        save.CubeProfile = CaptureCubeProfile(profile.CubeProfile);
        if (profile.FounderOnboardingResult is { } onboarding)
        {
            save.ElementalAffinity = ElementalAffinityIdSaveIds.ToId(
                CitizenProfile.ToLegacyAffinity(onboarding.ElementalAffinity));
            save.NarrativeMemory = new FounderNarrativeMemorySave
            {
                AnswerIds = onboarding.NarrativeMemory.AnswerIds.ToList(),
                BelievedFinalWordId = onboarding.NarrativeMemory.BelievedFinalWordId,
                PreservedDetailId = onboarding.NarrativeMemory.PreservedDetailId,
                EchoIds = onboarding.NarrativeMemory.EchoIds.ToList(),
            };
        }
        return save;
    }

    internal static CitizenProfile RestoreProfile(CitizenProfileSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        // Pre-v4 saves omit Gender; default to Masculine so legacy
        // heroes still load and the simulation never deserializes a
        // missing enum.
        GenderId gender = GenderId.Masculine;
        if (!string.IsNullOrEmpty(save.Gender)
            && GenderIdSaveIds.TryParse(save.Gender, out GenderId parsed))
        {
            gender = parsed;
        }
        LineageId lineage = new(save.Lineage);
        FounderCubeProfileSave cubeSave = save.CubeProfile
            ?? throw new InvalidOperationException("Citizen cube profile is missing.");
        var cube = new FounderCubeProfile(
            cubeSave.Body,
            cubeSave.Bond,
            cubeSave.Stability,
            cubeSave.Impulse,
            cubeSave.Domain,
            cubeSave.Reach);
        FounderOnboardingResult? onboarding = null;
        if (save.NarrativeMemory is { } memory)
        {
            onboarding = new FounderOnboardingResult(
                lineage,
                CitizenProfile.ToCanonicalAffinity(new ElementalAffinityId(save.ElementalAffinity)),
                cube,
                new FounderNarrativeMemory(
                    memory.AnswerIds ?? new List<string>(),
                    memory.BelievedFinalWordId,
                    memory.PreservedDetailId,
                    memory.EchoIds ?? new List<string>()),
                // The aptitudes were already in the save as profile data; the
                // reconstructed onboarding result has to carry them too, or a
                // reloaded founder stops equalling the one that was stored.
                save.Aptitudes.Select(value => new AptitudeId(value)).ToArray());
        }

        return CitizenProfile.Restore(
            lineage,
            gender,
            save.Aptitudes.Select(value => new AptitudeId(value)),
            save.ProfessionalAffinities.Select(value => new ProfessionFamilyId(value)),
            new ElementalAffinityId(save.ElementalAffinity),
            new CombatStyleId(save.CombatStyle),
            save.WeaponPreferences.Select(value => new WeaponPreferenceId(value)),
            save.PersonalityTraits.Select(value => new PersonalityTraitId(value)),
            new PoliticalOrientationId(save.PoliticalOrientation),
            new SpiritualPostureId(save.SpiritualPosture),
            cube,
            onboarding);
    }

    private static FounderCubeProfileSave CaptureCubeProfile(FounderCubeProfile cube) => new()
    {
        Body = cube.Body,
        Bond = cube.Bond,
        Stability = cube.Stability,
        Impulse = cube.Impulse,
        Domain = cube.Domain,
        Reach = cube.Reach,
    };

    internal static PersonalEquipmentSave CapturePersonalEquipment(PersonalEquipment equipment)
    {
        var save = new PersonalEquipmentSave();
        foreach (WeaponItemInstance weapon in equipment.Items.Values)
        {
            save.Weapons.Add(new WeaponItemInstanceSave
            {
                Id = weapon.Id.PersistenceLabel,
                Family = weapon.Family.ToString(),
                Channels = WeaponChannelProfileSave.From(weapon.Channels),
                Origin = (int)weapon.Origin,
            });
        }
        save.EquippedWeaponId = equipment.EquippedWeaponId?.PersistenceLabel;
        return save;
    }

    /// <summary>
    /// Restores <see cref="PersonalEquipment"/> onto a freshly
    /// constructed citizen. The registry may be empty (older saves
    /// that did not own any item ids, or migrated legacy saves that
    /// came over without an equipped weapon).
    /// </summary>
    internal static void RestorePersonalEquipment(Citizen citizen, PersonalEquipmentSave? save)
    {
        if (citizen is null) throw new ArgumentNullException(nameof(citizen));
        citizen.PersonalEquipment.Items.Clear();
        citizen.PersonalEquipment.EquippedWeaponId = null;
        if (save is null) return;
        foreach (WeaponItemInstanceSave weapon in save.Weapons)
        {
            if (!WeaponFamilySaveIds.TryParse(
                weapon.Family, out Domain.WeaponFamily family))
            {
                continue;
            }
            var item = new Domain.WeaponItemInstance(
                Domain.ItemInstanceId.From(weapon.Id),
                family,
                RestoreWeaponChannelProfile(weapon.Channels),
                Enum.IsDefined(typeof(Domain.WeaponOrigin), weapon.Origin)
                    ? (Domain.WeaponOrigin)weapon.Origin
                    : Domain.WeaponOrigin.Loot);
            citizen.PersonalEquipment.Items[item.Id] = item;
            if (!string.IsNullOrEmpty(save.EquippedWeaponId)
                && save.EquippedWeaponId == weapon.Id)
            {
                citizen.PersonalEquipment.EquippedWeaponId = item.Id;
            }
        }
    }

    /// <summary>Stub helper for symmetry — actual channel restore is
    /// handled through the existing <c>WeaponChannelProfileSave</c>
    /// loader. Kept so the new code is self-contained.</summary>
    private static Domain.WeaponChannelProfile RestoreWeaponChannelProfile(
        WeaponChannelProfileSave save)
    {
        return WeaponChannelProfileSave.ToChannel(save);
    }

    internal static EquipmentLoadoutSave CaptureEquipmentLoadout(EquipmentLoadout loadout) => new()
    {
        Weapon = loadout.Weapon is null ? null : new WeaponChannelProfileSave
        {
            Family = WeaponFamilySaveIds.ToId(loadout.Weapon.Family),
            PhysicalTransfer = loadout.Weapon.PhysicalTransfer,
            ElementalResonance = loadout.Weapon.ElementalResonance,
        },
        Helmet = CaptureGearSupport(loadout.Helmet),
        Chest = CaptureGearSupport(loadout.Chest),
        Legs = CaptureGearSupport(loadout.Legs),
        Boots = CaptureGearSupport(loadout.Boots),
        Gloves = CaptureGearSupport(loadout.Gloves),
    };

    private static GearSupportProfileSave CaptureGearSupport(GearSupportProfile support) => new()
    {
        Body = support.Body,
        Bond = support.Bond,
        Stability = support.Stability,
        Impulse = support.Impulse,
        Domain = support.Domain,
        Reach = support.Reach,
    };

    internal static EquipmentLoadout RestoreEquipmentLoadout(EquipmentLoadoutSave? save)
    {
        if (save is null) return EquipmentLoadout.Empty;
        WeaponChannelProfile? weapon = save.Weapon is null
            ? null
            : new WeaponChannelProfile(
                Enum.Parse<WeaponFamily>(save.Weapon.Family, ignoreCase: true),
                save.Weapon.PhysicalTransfer,
                save.Weapon.ElementalResonance);
        return new EquipmentLoadout(
            weapon,
            RestoreGearSupport(save.Helmet),
            RestoreGearSupport(save.Chest),
            RestoreGearSupport(save.Legs),
            RestoreGearSupport(save.Boots),
            RestoreGearSupport(save.Gloves));
    }

    private static GearSupportProfile RestoreGearSupport(GearSupportProfileSave? save) => save is null
        ? GearSupportProfile.None
        : new GearSupportProfile(save.Body, save.Bond, save.Stability, save.Impulse, save.Domain, save.Reach);

    /// <summary>
    /// Validates the structural and cross-entity invariants of a
    /// save. Throws <see cref="InvalidOperationException"/> on
    /// failure so the loader can surface a structured error
    /// instead of letting <see cref="Building"/>'s constructor
    /// throw <see cref="ArgumentOutOfRangeException"/> with a
    /// misleading "bad parameter name" message.
    /// </summary>
    public static void Validate(WorldSave save)
    {
        if (save is null)
        {
            throw new InvalidOperationException("Save is null.");
        }
        if (save.Buildings is null)
        {
            throw new InvalidOperationException("Save.Buildings is null.");
        }
        if (save.Citizens is null)
        {
            throw new InvalidOperationException("Save.Citizens is null.");
        }
        if (save.Projects is null)
        {
            throw new InvalidOperationException("Save.Projects is null.");
        }
        if (save.CultivationSites is null)
        {
            throw new InvalidOperationException("Save.CultivationSites is null.");
        }
        if (save.Events is null)
        {
            throw new InvalidOperationException("Save.Events is null.");
        }
        if (save.ResourceReservations is null)
        {
            throw new InvalidOperationException("Save.ResourceReservations is null.");
        }
        if (save.Expeditions is null)
        {
            throw new InvalidOperationException("Save.Expeditions is null.");
        }
        if (save.ResourceOpportunities is null)
        {
            throw new InvalidOperationException("Save.ResourceOpportunities is null.");
        }
        if (save.Tools is null
            || save.Tools.Count != save.Tools.Distinct(StringComparer.OrdinalIgnoreCase).Count()
            || save.Tools.Any(tool => !ToolKindSaveIds.TryParse(tool, out ToolKind parsed)
                || !Enum.IsDefined(parsed)))
        {
            throw new InvalidOperationException("Save.Tools is invalid.");
        }
        if (save.FirstNight is { } firstNight)
        {
            if (!FirstNightStageSaveIds.TryParse(firstNight.Stage, out FirstNightStage stage)
                || !Enum.IsDefined(stage))
            {
                throw new InvalidOperationException(
                    $"Save.FirstNight has unknown stage '{firstNight.Stage}'.");
            }
            if (firstNight.StartedAtTick < 0)
            {
                throw new InvalidOperationException("Save.FirstNight starts before tick 0.");
            }
            // A concluding tick and the Concluded stage imply each other. Without
            // this, a hand-edited save could describe a night that ended without
            // ever reaching its last stage, and FirstNightState's constructor
            // would throw during restore instead of here where the message says
            // which section is wrong.
            if ((firstNight.ConcludedAtTick is not null)
                != (stage == FirstNightStage.Concluded))
            {
                throw new InvalidOperationException(
                    "Save.FirstNight must carry a concluding tick exactly when it is Concluded.");
            }
            if (firstNight.ConcludedAtTick is int concluded
                && concluded < firstNight.StartedAtTick)
            {
                throw new InvalidOperationException(
                    "Save.FirstNight concludes before it started.");
            }
        }
        if (save.Parcels is null)
        {
            throw new InvalidOperationException("Save.Parcels is null.");
        }
        if (save.NaturalResourcePatches is null)
        {
            throw new InvalidOperationException("Save.NaturalResourcePatches is null.");
        }
        if (save.ParcelPlacements is null)
        {
            throw new InvalidOperationException("Save.ParcelPlacements is null.");
        }
        if (save.CorridorReservations is null)
        {
            throw new InvalidOperationException("Save.CorridorReservations is null.");
        }
        if (save.CityInventory is null
            || save.CityInventory.Any(pair =>
                pair.Value < 0
                || !ResourceTypeSaveIds.TryParse(pair.Key, out ResourceType _)))
        {
            throw new InvalidOperationException("Save.CityInventory is invalid.");
        }
        if (save.Version != WorldSave.CurrentVersion)
        {
            throw new IncompatibleSaveVersionException(save.Version, WorldSave.CurrentVersion);
        }
        if (save.EconomicBalanceVersion < 0 || save.EconomicBalanceVersion > 1)
        {
            throw new InvalidOperationException("Save.EconomicBalanceVersion is unsupported.");
        }
        if (save.CurrentTick < 0)
        {
            throw new InvalidOperationException("Save.CurrentTick is negative.");
        }
        var parcelIds = new HashSet<int>();
        var parcelsById = new Dictionary<int, ParcelSave>();
        foreach (ParcelSave parcel in save.Parcels)
        {
            if (parcel is null
                || parcel.Id <= 0
                || parcel.LogicalColumn < 0
                || parcel.LogicalRow < 0
                || !ParcelTerritoryStateSaveIds.TryParse(
                    parcel.TerritoryState,
                    out ParcelTerritoryState parcelState)
                || parcel.IsUnlocked != (parcelState == ParcelTerritoryState.Available)
                || !parcelIds.Add(parcel.Id))
            {
                throw new InvalidOperationException("Save contains an invalid parcel.");
            }
            parcelsById.Add(parcel.Id, parcel);
        }
        var patchIds = new HashSet<int>();
        var resourceCells = new HashSet<(int ParcelId, int Row, int Column)>();
        var globalResourceCells = new HashSet<(int RowId, int Column)>();
        foreach (NaturalResourcePatchSave patch in save.NaturalResourcePatches)
        {
            if (patch is null
                || patch.Id <= 0
                || !patchIds.Add(patch.Id)
                || !parcelIds.Contains(patch.ParcelId)
                || !ResourceTypeSaveIds.TryParse(patch.ResourceType, out ResourceType _)
                || patch.UnitReserves is null
                || patch.UnitPositions is null
                || patch.UnitPositions.Count != patch.UnitReserves.Count
                || patch.UnitReserves.Any(value => value < 0)
                || patch.UnitReserves.Count > NaturalResourcePatch.MaximumUnits
                || (patch.ResourceType == ResourceTypeSaveIds.WoodId
                    && patch.UnitReserves.Any(
                        value => value > CityWorld.StartingTreeWoodReserve)))
            {
                throw new InvalidOperationException(
                    "Save contains an invalid natural-resource patch.");
            }
            for (int unitId = 0; unitId < patch.UnitPositions.Count; unitId++)
            {
                NaturalResourceUnitPositionSave position = patch.UnitPositions[unitId];
                if (position is null
                    || position.RowWithinParcel < 0
                    || position.RowWithinParcel >= ParcelGrid.ConstructionRowsPerParcel
                    || position.FrontageColumnWithinParcel < 0
                    || position.FrontageColumnWithinParcel
                        >= ParcelGrid.FrontageColumnsPerParcel
                    || !resourceCells.Add((
                        patch.ParcelId,
                        position.RowWithinParcel,
                        position.FrontageColumnWithinParcel)))
                {
                    throw new InvalidOperationException(
                        "Save contains overlapping or invalid natural-resource positions.");
                }
                // A depleted unit is free ground: its sprite is hidden and
                // CityWorld.NaturalResourceOccupiesFrontageCell already treats the cell
                // as available, so a placement over it must validate. The uniqueness
                // check above stays unfiltered — it guards the authored layout itself.
                if (patch.UnitReserves[unitId] <= 0) continue;
                ParcelSave resourceParcel = parcelsById[patch.ParcelId];
                globalResourceCells.Add((
                    resourceParcel.LogicalRow * ParcelGrid.ConstructionRowsPerParcel
                        + position.RowWithinParcel,
                    resourceParcel.LogicalColumn * ParcelGrid.FrontageColumnsPerParcel
                        + position.FrontageColumnWithinParcel));
            }
        }
        var placementEntityIds = new HashSet<int>();
        var restoredPlacements = new List<ParcelPlacement>();
        foreach (ParcelPlacementSave placement in save.ParcelPlacements)
        {
            if (placement is null
                || !placementEntityIds.Add(placement.EntityId)
                || !parcelIds.Contains(placement.ParcelId)
                || !BuildingOrientationSaveIds.TryParse(
                    placement.Orientation,
                    out BuildingOrientation orientation))
            {
                throw new InvalidOperationException("Save contains an invalid parcel placement.");
            }
            ParcelPlacement restored;
            try
            {
                restored = new ParcelPlacement(
                    new BuildingId(placement.EntityId),
                    new ParcelId(placement.ParcelId),
                    new ConstructionRowId(placement.RowId),
                    placement.StartColumn,
                    placement.FrontageColumns,
                    placement.DepthRows,
                    placement.BaseFrontageColumns,
                    placement.LeftExpansionColumns,
                    placement.RightExpansionColumns,
                    placement.LotColumn,
                    placement.LotRow,
                    placement.LotWidth,
                    placement.LotHeight,
                    placement.FootprintProfileId,
                    orientation);
            }
            catch (ArgumentException exception)
            {
                throw new InvalidOperationException(
                    "Save contains an invalid parcel placement.",
                    exception);
            }
            if (restoredPlacements.Any(existing => restored.Overlaps(existing)))
            {
                throw new InvalidOperationException("Save contains overlapping parcel placements.");
            }
            ParcelSave anchor = parcelsById[placement.ParcelId];
            if (placement.RowId / ParcelGrid.ConstructionRowsPerParcel != anchor.LogicalRow
                || placement.StartColumn / ParcelGrid.FrontageColumnsPerParcel
                    != anchor.LogicalColumn)
            {
                throw new InvalidOperationException(
                    "Save contains a parcel placement whose anchor disagrees with its frontage coordinates.");
            }
            for (int column = placement.StartColumn;
                 column < placement.StartColumn + placement.FrontageColumns;
                 column++)
            {
                int requiredParcelColumn = column / ParcelGrid.FrontageColumnsPerParcel;
                int requiredParcelRow = placement.RowId / ParcelGrid.ConstructionRowsPerParcel;
                bool available = save.Parcels.Any(candidate =>
                    candidate.LogicalColumn == requiredParcelColumn
                    && candidate.LogicalRow == requiredParcelRow
                    && candidate.IsUnlocked);
                if (!available)
                {
                    throw new InvalidOperationException(
                        "Save contains a frontage reservation across unavailable territory.");
                }
                if (globalResourceCells.Contains((placement.RowId, column)))
                {
                    throw new InvalidOperationException(
                        "Save contains a construction reservation over a natural resource.");
                }
            }
            restoredPlacements.Add(restored);
        }
        var corridorIds = new HashSet<int>();
        var restoredCorridors = new List<CorridorReservation>();
        foreach (CorridorReservationSave corridor in save.CorridorReservations)
        {
            if (corridor is null || !corridorIds.Add(corridor.Id))
            {
                throw new InvalidOperationException("Save contains an invalid corridor reservation.");
            }
            CorridorReservation restored;
            try
            {
                restored = new CorridorReservation(
                    corridor.Id,
                    new ConstructionRowId(corridor.RowId),
                    corridor.StartColumn,
                    corridor.FrontageColumns);
            }
            catch (ArgumentException exception)
            {
                throw new InvalidOperationException(
                    "Save contains an invalid corridor reservation.",
                    exception);
            }
            bool overlapsCorridor = restoredCorridors.Any(
                existing => restored.Overlaps(existing));
            bool overlapsPlacement = restoredPlacements.Any(placement =>
                placement.RowId == restored.RowId
                && Enumerable.Range(restored.StartColumn, restored.FrontageColumns)
                    .Any(placement.Reservation.ContainsColumn));
            bool overlapsResource = Enumerable.Range(
                    restored.StartColumn,
                    restored.FrontageColumns)
                .Any(column => globalResourceCells.Contains((corridor.RowId, column)));
            if (overlapsCorridor || overlapsPlacement || overlapsResource)
            {
                throw new InvalidOperationException(
                    "Save contains an overlapping corridor reservation.");
            }
            for (int column = restored.StartColumn;
                 column < restored.EndColumnExclusive;
                 column++)
            {
                int requiredParcelColumn = column / ParcelGrid.FrontageColumnsPerParcel;
                int requiredParcelRow = restored.RowId.Value / ParcelGrid.ConstructionRowsPerParcel;
                if (!save.Parcels.Any(parcel =>
                    parcel.LogicalColumn == requiredParcelColumn
                    && parcel.LogicalRow == requiredParcelRow
                    && parcel.IsUnlocked))
                {
                    throw new InvalidOperationException(
                        "Save contains a corridor across unavailable territory.");
                }
            }
            restoredCorridors.Add(restored);
        }
        if (save.Events.Count > WorldEventRetention.MaximumPersistedEvents)
        {
            throw new InvalidOperationException("Save.Events exceeds the retention limit.");
        }
        var eventIds = new HashSet<int>();
        foreach (var evt in save.Events)
        {
            if (evt is null) throw new InvalidOperationException("Save.Events contains a null entry.");
            if (evt.Id <= 0 || !eventIds.Add(evt.Id))
            {
                throw new InvalidOperationException($"Invalid or duplicate event id {evt.Id}.");
            }
            if (evt.Tick < 0 || evt.Tick > save.CurrentTick)
            {
                throw new InvalidOperationException($"Event {evt.Id}: tick is outside world time.");
            }
            if (!WorldEventKindSaveIds.TryParse(evt.Kind, out WorldEventKind kind)
                || !WorldEventRetention.IsSignificant(kind))
            {
                throw new InvalidOperationException($"Event {evt.Id}: kind is not persistible.");
            }
            if (!WorldEventSubjectKindSaveIds.TryParse(evt.SubjectKind, out WorldEventSubjectKind subjectKind)
                || string.IsNullOrWhiteSpace(evt.SubjectDisplayName))
            {
                throw new InvalidOperationException($"Event {evt.Id}: subject is invalid.");
            }
            bool needsEntityId = subjectKind != WorldEventSubjectKind.World;
            if (needsEntityId != evt.SubjectEntityId.HasValue)
            {
                throw new InvalidOperationException($"Event {evt.Id}: subject identity is incomplete.");
            }
        }
        var reservationIds = new HashSet<int>();
        var reservedByResource = new Dictionary<ResourceType, int>();
        foreach (ResourceReservationSave reservation in save.ResourceReservations)
        {
            if (reservation is null
                || reservation.Id <= 0
                || !reservationIds.Add(reservation.Id)
                || reservation.Amount <= 0
                || reservation.OwnerEntityId <= 0
                || !ResourceTypeSaveIds.TryParse(reservation.Resource, out ResourceType resource)
                || !ResourceReservationOwnerKindSaveIds.TryParse(reservation.OwnerKind, out ResourceReservationOwnerKind ownerKind))
            {
                throw new InvalidOperationException("Save contains an invalid resource reservation.");
            }
            if (ownerKind == ResourceReservationOwnerKind.ConstructionProject
                && !save.Projects.Any(project => project.Id == reservation.OwnerEntityId))
            {
                // Construction project reservations are not strictly
                // tied to a project entry in the persistence contract
                // (they are torn down with the project on cancellation
                // anyway). Skipping the check here keeps the validator
                // cheap while still rejecting orphan expedition
                // reservations, which DO need to be tied to a saved
                // expedition.
            }
            if (ownerKind == ResourceReservationOwnerKind.Expedition
                && !save.Expeditions.Any(expedition => expedition.Id == reservation.OwnerEntityId))
            {
                throw new InvalidOperationException(
                    $"Reservation {reservation.Id} references unknown expedition {reservation.OwnerEntityId}.");
            }
            reservedByResource.TryGetValue(resource, out int reserved);
            reservedByResource[resource] = checked(reserved + reservation.Amount);
        }
        var opportunityIds = new HashSet<int>();
        var opportunitiesById = new Dictionary<int, ResourceOpportunitySave>();
        foreach (ResourceOpportunitySave opportunity in save.ResourceOpportunities)
        {
            if (opportunity is null
                || opportunity.Id <= 0
                || !opportunityIds.Add(opportunity.Id)
                || !ResourceOpportunityKindSaveIds.TryParse(
                    opportunity.Kind,
                    out ResourceOpportunityKind _)
                || !ResourceOpportunityStateSaveIds.TryParse(
                    opportunity.State,
                    out ResourceOpportunityState state)
                || ((state == ResourceOpportunityState.Reserved)
                    != opportunity.ReservedByExpeditionId.HasValue)
                || (opportunity.ReservedByExpeditionId.HasValue
                    && opportunity.ReservedByExpeditionId.Value <= 0))
            {
                throw new InvalidOperationException(
                    "Save contains an invalid resource opportunity.");
            }
            opportunitiesById.Add(opportunity.Id, opportunity);
        }

        CitizenSave? principalFounder = save.Citizens.FirstOrDefault(citizen =>
                citizen.Id == 1
                && citizen.Roles.Any(role => role.Id == RoleId.Hero.Value))
            ?? save.Citizens.FirstOrDefault(citizen =>
                citizen.Roles.Any(role => role.Id == RoleId.Hero.Value));
        var expeditionIds = new HashSet<int>();
        foreach (ExpeditionSave expedition in save.Expeditions)
        {
            if (expedition is null)
            {
                throw new InvalidOperationException("Save contains an invalid expedition.");
            }
            bool rewardKindParsed = ExpeditionRewardKindSaveIds.TryParse(
                string.IsNullOrEmpty(expedition.RewardKind)
                    ? ExpeditionRewardKindSaveIds.SuppliesId
                    : expedition.RewardKind,
                out ExpeditionRewardKind savedRewardKind);
            // A party cannot have eaten what it never carried, and a hold that no
            // longer exists in the ledger is not an error: a party that ate its last
            // ration spent the reservation to nothing, which is exactly what the
            // reservation was for.
            bool supplyValid = expedition.RationsEaten >= 0
                && expedition.RationsEaten <= expedition.SupplyAmount
                && expedition.SupplyAmount switch
                {
                    0 => string.IsNullOrEmpty(expedition.SupplyResource)
                        && !expedition.ReservationId.HasValue,
                    > 0 => expedition.ReservationId is > 0
                        && ResourceTypeSaveIds.TryParse(
                            expedition.SupplyResource,
                            out ResourceType _),
                    _ => false,
                };
            bool rewardValid = rewardKindParsed && savedRewardKind switch
            {
                ExpeditionRewardKind.Supplies => expedition.RewardAmount > 0
                    && ResourceTypeSaveIds.TryParse(
                        expedition.RewardResource,
                        out ResourceType _),
                ExpeditionRewardKind.Migrant or ExpeditionRewardKind.Discovery =>
                    expedition.RewardAmount == 0
                    && string.IsNullOrEmpty(expedition.RewardResource),
                _ => false,
            };
            // A carry of at least one, not at least the old minimum tier. The store's
            // headroom sets the carry, so a sortie dispatched into a nearly-full store
            // carries less than `SetbackReturn` — legally, since DEC-0026 — and this
            // validator was the last place still enforcing the tier. It rejected the
            // save of an expedition the domain had just created, which is a mid-journey
            // save that cannot be written.
            bool resourceReturnValid = savedRewardKind == ExpeditionRewardKind.Supplies
                ? expedition.SetbackReturn > 0
                    && expedition.PartialReturn >= expedition.SetbackReturn
                    && expedition.RewardAmount >= expedition.PartialReturn
                    && expedition.CarryCapacity >= 1
                    && expedition.CarryCapacity <= expedition.RewardAmount
                : expedition.SetbackReturn == 0
                    && expedition.PartialReturn == 0
                    && expedition.CarryCapacity == 0;
            if (expedition.Id <= 0
                || !expeditionIds.Add(expedition.Id)
                || expedition.LeadCitizenId <= 0
                || expedition.MemberCitizenIds is null
                || expedition.MemberCitizenIds.Count == 0
                || expedition.MemberCitizenIds.Count > ExpeditionRequest.MaxTeamSize
                || expedition.MemberCitizenIds.Any(member => member <= 0)
                || expedition.MemberCitizenIds.Distinct().Count() != expedition.MemberCitizenIds.Count
                || expedition.StartTick < 0
                || expedition.EndTick < expedition.StartTick
                || !supplyValid
                || !rewardValid
                || (expedition.TargetParcelId.HasValue
                    && !parcelIds.Contains(expedition.TargetParcelId.Value))
                || !ExpeditionStatusSaveIds.TryParse(expedition.Status, out ExpeditionStatus _)
                || !ExpeditionPhaseSaveIds.TryParse(expedition.Phase, out ExpeditionPhase _)
                || !ExpeditionRetreatPostureSaveIds.TryParse(expedition.RetreatPosture, out ExpeditionRetreatPosture _)
                || (!string.IsNullOrEmpty(expedition.EncounterOutcome)
                    && !ExpeditionEncounterOutcomeSaveIds.TryParse(expedition.EncounterOutcome, out ExpeditionEncounterOutcome _))
                || (expedition.ResourceOpportunityId.HasValue
                    && (!opportunitiesById.ContainsKey(expedition.ResourceOpportunityId.Value)
                        || !ResourceOpportunityKindSaveIds.TryParse(
                            expedition.ResourceOpportunityKind,
                            out ResourceOpportunityKind _)
                        || !resourceReturnValid))
                || (!expedition.ResourceOpportunityId.HasValue
                    && (!string.IsNullOrEmpty(expedition.ResourceOpportunityKind)
                        || expedition.SetbackReturn != 0
                        || expedition.PartialReturn != 0
                        || expedition.CarryCapacity != 0))
                || expedition.CombatStepsAdvanced < 0
                || expedition.CombatStepsAdvanced > CombatBalanceConfig.Default.MaximumEncounterSteps
                || expedition.CombatRulesVersion < ExpeditionCombatSessionFactory.LegacyRulesVersion
                || expedition.CombatRulesVersion > ExpeditionCombatSessionFactory.CurrentRulesVersion
                || expedition.CombatCommands is null)
            {
                throw new InvalidOperationException("Save contains an invalid expedition.");
            }

            int previousCombatStep = -1;
            foreach (CombatSessionCommandSave command in expedition.CombatCommands)
            {
                if (command is null
                    || command.BeforeStep < previousCombatStep
                    || command.BeforeStep > expedition.CombatStepsAdvanced
                    || !CombatSessionCommandKindSaveIds.TryParse(command.Kind, out CombatSessionCommandKind kind)
                    || (kind == CombatSessionCommandKind.SetAutoSkills
                        && command.Value is not (0 or 1))
                    || (kind == CombatSessionCommandKind.ActivateMemberSkill
                        && command.Value is < 0 or > 3))
                {
                    throw new InvalidOperationException(
                        $"Expedition {expedition.Id} has invalid combat command history.");
                }
                previousCombatStep = command.BeforeStep;
            }
            if (!expedition.HasCombatSession
                && (expedition.CombatStepsAdvanced != 0 || expedition.CombatCommands.Count != 0))
            {
                throw new InvalidOperationException(
                    $"Expedition {expedition.Id} stores combat state without a session.");
            }
            _ = ExpeditionStatusSaveIds.TryParse(expedition.Status, out ExpeditionStatus status);
            _ = ExpeditionPhaseSaveIds.TryParse(expedition.Phase, out ExpeditionPhase phase);
            _ = ExpeditionRetreatPostureSaveIds.TryParse(
                expedition.RetreatPosture,
                out ExpeditionRetreatPosture retreatPosture);
            ExpeditionEncounterOutcome? encounterOutcome =
                !string.IsNullOrEmpty(expedition.EncounterOutcome)
                && ExpeditionEncounterOutcomeSaveIds.TryParse(
                    expedition.EncounterOutcome,
                    out ExpeditionEncounterOutcome parsedOutcome)
                    ? parsedOutcome
                    : null;
            bool terminal = status != ExpeditionStatus.Active;
            bool retreatTriggered =
                retreatPosture == ExpeditionRetreatPosture.RetreatAfterSetback
                && encounterOutcome == ExpeditionEncounterOutcome.Setback;
            bool isSpiritTrail = string.Equals(
                expedition.ResourceOpportunityKind,
                ResourceOpportunityKindSaveIds.SpiritTrailSearchId,
                StringComparison.OrdinalIgnoreCase);
            bool isFounderOnlySpiritTrail = isSpiritTrail
                && principalFounder is not null
                && expedition.MemberCitizenIds.Count == 1
                && expedition.MemberCitizenIds[0] == principalFounder.Id;
            if (status == ExpeditionStatus.Active
                && isFounderOnlySpiritTrail
                && (expedition.SupplyAmount != 0
                    || expedition.ReservationId.HasValue
                    || savedRewardKind != ExpeditionRewardKind.Discovery
                    // The estimate is the contract, not the arrival. It used to
                    // compare EndTick, which encoded "the duration is a
                    // constant" as a save invariant — so the first expedition
                    // delayed by a fight that ran long would have thrown here
                    // instead of loading. What must still hold is that the
                    // trail was dispatched with the trail's own projection.
                    || (expedition.EstimatedEndTick != 0
                        && expedition.EstimatedEndTick - expedition.StartTick
                            != ExpeditionTiming.SpiritTrailDurationTicks)
                    || expedition.EndTick < expedition.StartTick))
            {
                throw new InvalidOperationException(
                    $"Expedition {expedition.Id} has an invalid active Spirit Trail contract.");
            }
            bool phaseRequiresOutcome = status == ExpeditionStatus.Active
                && phase is ExpeditionPhase.Objective
                    or ExpeditionPhase.Retreating
                    or ExpeditionPhase.Returning;
            if (phaseRequiresOutcome && encounterOutcome is null)
            {
                throw new InvalidOperationException(
                    $"Expedition {expedition.Id} phase {phase} requires an encounter outcome.");
            }
            if (status == ExpeditionStatus.Active
                && phase == ExpeditionPhase.Outbound
                && encounterOutcome.HasValue)
            {
                throw new InvalidOperationException(
                    $"Expedition {expedition.Id} cannot have an encounter outcome before Encounter.");
            }
            // Any party standing in an unresolved fight owns a session, whatever route it
            // walks. These two invariants used to name the founder alone on the Spirit
            // Trail, which is how the save file came to encode the privilege `DEC-0037`
            // removed: a gathering party's fight was, by contract, not allowed to exist.
            // A session that was saved by rules older than this one is exempt from the
            // first: those saves genuinely had no session to write.
            bool unresolvedEncounter =
                status == ExpeditionStatus.Active
                && phase == ExpeditionPhase.Encounter
                && encounterOutcome is null;
            if (unresolvedEncounter
                && !expedition.HasCombatSession
                && expedition.CombatRulesVersion
                    >= ExpeditionCombatSessionFactory.RouteScopedEnemyRulesVersion)
            {
                throw new InvalidOperationException(
                    $"Expedition {expedition.Id} is missing its active combat session.");
            }
            // A written-down session means a fight still going. A resolved fight keeps its
            // session in memory for the view, and the save carries its outcome instead —
            // see the capture, which stopped writing resolved sessions because replaying
            // one after its damage had reached the party ends it early.
            if (expedition.HasCombatSession && !unresolvedEncounter)
            {
                throw new InvalidOperationException(
                    $"Expedition {expedition.Id} has a combat session outside an active encounter lifecycle.");
            }
            if ((status == ExpeditionStatus.Active && phase == ExpeditionPhase.Resolved)
                || (terminal && phase != ExpeditionPhase.Resolved)
                || (phase == ExpeditionPhase.Retreating && !retreatTriggered)
                || (status == ExpeditionStatus.Retreated
                    && (!retreatTriggered || expedition.ReturnedAmount != 0)))
            {
                throw new InvalidOperationException(
                    $"Expedition {expedition.Id} has an incoherent status, phase, or retreat result.");
            }
            if (expedition.ObjectiveReachedAtTick is int objectiveTick
                && (objectiveTick < expedition.StartTick
                    || objectiveTick > expedition.EndTick
                    || retreatTriggered
                    || phase is not (ExpeditionPhase.Returning or ExpeditionPhase.Resolved)))
            {
                throw new InvalidOperationException(
                    $"Expedition {expedition.Id} has an invalid objective arrival.");
            }
            if (status == ExpeditionStatus.Active
                && phase == ExpeditionPhase.Returning
                && !retreatTriggered
                && !expedition.ObjectiveReachedAtTick.HasValue)
            {
                throw new InvalidOperationException(
                    $"Expedition {expedition.Id} is returning before reaching its objective.");
            }
            if (expedition.DispatchEventId is int dispatchEventId
                && !eventIds.Contains(dispatchEventId))
            {
                throw new InvalidOperationException(
                    $"Expedition {expedition.Id} references unknown dispatch event {dispatchEventId}.");
            }
        }
        foreach (ResourceOpportunitySave opportunity in save.ResourceOpportunities)
        {
            if (opportunity.ReservedByExpeditionId is not int expeditionId) continue;
            ExpeditionSave? expedition = save.Expeditions.FirstOrDefault(
                candidate => candidate.Id == expeditionId);
            if (expedition is null
                || expedition.ResourceOpportunityId != opportunity.Id
                || !string.Equals(
                    expedition.Status,
                    ExpeditionStatusSaveIds.ActiveId,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"Resource opportunity {opportunity.Id} has an invalid reservation.");
            }
        }
        foreach (var evt in save.Events)
        {
            if (evt.CauseEventId is int causeId
                && (!eventIds.Contains(causeId) || causeId >= evt.Id))
            {
                throw new InvalidOperationException($"Event {evt.Id}: cause must reference an earlier retained event.");
            }
        }

        var buildingIds = new HashSet<int>();
        var projectIds = new HashSet<int>();
        var cultivationSiteIds = new HashSet<int>();
        foreach (var b in save.Buildings)
        {
            if (b is null)
            {
                throw new InvalidOperationException("Save.Buildings contains a null entry.");
            }
            if (b.WorkerCapacity < 0)
            {
                throw new InvalidOperationException($"Building {b.Id}: WorkerCapacity is negative.");
            }
            if (!buildingIds.Add(b.Id))
            {
                throw new InvalidOperationException($"Duplicate building id {b.Id}.");
            }
            if (b.VisualCapacity < 0 || b.VisualCapacity > b.WorkerCapacity)
            {
                throw new InvalidOperationException(
                    $"Building {b.Id}: VisualCapacity must be between 0 and WorkerCapacity.");
            }
            if (b.BaseProductionPerWorker < 0)
            {
                throw new InvalidOperationException(
                    $"Building {b.Id}: BaseProductionPerWorker is negative.");
            }
            if (b.StorageCapacity < 0)
            {
                throw new InvalidOperationException($"Building {b.Id}: StorageCapacity is negative.");
            }
            if (b.Stock < 0)
            {
                throw new InvalidOperationException($"Building {b.Id}: Stock is negative.");
            }
            if (b.IronStock < 0)
            {
                throw new InvalidOperationException($"Building {b.Id}: IronStock is negative.");
            }
            if (b.Stock > b.StorageCapacity)
            {
                throw new InvalidOperationException(
                    $"Building {b.Id}: Stock ({b.Stock}) exceeds StorageCapacity ({b.StorageCapacity}).");
            }
            if (b.TargetStock is int legacyTarget
                && (legacyTarget < 0 || legacyTarget > b.StorageCapacity))
            {
                throw new InvalidOperationException(
                    $"Building {b.Id}: legacy TargetStock must be between 0 and StorageCapacity.");
            }
            if (b.MinStock is int minStock
                && (minStock < 0 || minStock > b.StorageCapacity))
            {
                throw new InvalidOperationException(
                    $"Building {b.Id}: MinStock must be between 0 and StorageCapacity.");
            }
            if (b.MaxStock is int maxStock
                && (maxStock < 0 || maxStock > b.StorageCapacity))
            {
                throw new InvalidOperationException(
                    $"Building {b.Id}: MaxStock must be between 0 and StorageCapacity.");
            }
            if (b.MinStock is int minVal
                && b.MaxStock is int maxVal
                && minVal > maxVal)
            {
                throw new InvalidOperationException(
                    $"Building {b.Id}: MinStock ({minVal}) cannot exceed MaxStock ({maxVal}).");
            }
            if (b.AssignedCitizenIds is null)
            {
                throw new InvalidOperationException($"Building {b.Id}: AssignedCitizenIds is null.");
            }
            if (b.AssignedCitizenIds.Count > b.WorkerCapacity)
            {
                throw new InvalidOperationException($"Building {b.Id}: assigned citizens exceed capacity.");
            }
            if (b.AssignedCitizenIds.Count != b.AssignedCitizenIds.Distinct().Count())
            {
                throw new InvalidOperationException($"Building {b.Id}: duplicate assigned citizen id.");
            }
            if (b.WoodUnitReserves is null
                || b.WoodUnitReserves.Any(reserve => reserve < 0))
            {
                throw new InvalidOperationException(
                    $"Building {b.Id}: wood-unit reserves are invalid.");
            }
            if (b.WoodReserve != b.WoodUnitReserves.Sum())
            {
                throw new InvalidOperationException(
                    $"Building {b.Id}: aggregate wood reserve does not match its units.");
            }
            if (b.FoundingSiteOriginModules is null)
            {
                throw new InvalidOperationException(
                    $"Building {b.Id}: FoundingSiteOriginModules is null.");
            }
            if (b.FoundingSiteOriginModules.Count
                != b.FoundingSiteOriginModules.Distinct(StringComparer.OrdinalIgnoreCase).Count())
            {
                throw new InvalidOperationException(
                    $"Building {b.Id}: duplicate Founding Site origin module.");
            }
            foreach (string module in b.FoundingSiteOriginModules)
            {
                if (!FoundingSiteModuleSaveIds.TryParse(module, out FoundingSiteModule _))
                {
                    throw new InvalidOperationException(
                        $"Building {b.Id}: unknown Founding Site origin module '{module}'.");
                }
            }
            if (b.FoundingSiteOriginModules.Count > 0
                && !string.Equals(b.Kind, BuildingKindSaveIds.HomeId, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"Building {b.Id}: only a Home may retain Founding Site origin modules.");
            }
        }
        var citizenIds = new HashSet<int>();
        foreach (var c in save.Citizens)
        {
            if (c is null)
            {
                throw new InvalidOperationException("Save.Citizens contains a null entry.");
            }
            if (!citizenIds.Add(c.Id))
            {
                throw new InvalidOperationException($"Duplicate citizen id {c.Id}.");
            }
            if (c.Profile is null)
            {
                throw new InvalidOperationException($"Citizen {c.Id}: profile is missing.");
            }
            if (c.Profile.Aptitudes is null
                || c.Profile.ProfessionalAffinities is null
                || c.Profile.WeaponPreferences is null
                || c.Profile.PersonalityTraits is null)
            {
                throw new InvalidOperationException($"Citizen {c.Id}: profile collection is null.");
            }
            try
            {
                _ = RestoreProfile(c.Profile);
            }
            catch (Exception ex) when (ex is InvalidOperationException
                or ArgumentException)
            {
                throw new InvalidOperationException($"Citizen {c.Id}: {ex.Message}", ex);
            }
            if (c.Competencies is null
                || c.WeaponCompetencies is null
                || c.Roles is null
                || c.EquipmentLoadout is null
                || c.CurrentHealthAndCondition is null)
            {
                throw new InvalidOperationException($"Citizen {c.Id}: attachment collection is null.");
            }
            if (c.Competencies.Any(entry => entry is null
                || string.IsNullOrWhiteSpace(entry.Id)
                || entry.Experience < 0))
            {
                throw new InvalidOperationException($"Citizen {c.Id}: invalid competency entry.");
            }
            if (c.WeaponCompetencies.Any(entry => entry is null
                || string.IsNullOrWhiteSpace(entry.Family)
                || !double.IsFinite(entry.Experience)
                || entry.Experience < 0)
                || c.WeaponCompetencies
                    .Where(entry => entry is not null)
                    .GroupBy(entry => entry.Family, StringComparer.OrdinalIgnoreCase)
                    .Any(group => group.Count() > 1))
            {
                throw new InvalidOperationException($"Citizen {c.Id}: invalid weapon competency entry.");
            }
            if (c.EquipmentLoadout.Helmet is null
                || c.EquipmentLoadout.Chest is null
                || c.EquipmentLoadout.Legs is null
                || c.EquipmentLoadout.Boots is null
                || c.EquipmentLoadout.Gloves is null)
            {
                throw new InvalidOperationException($"Citizen {c.Id}: equipment loadout has a missing armor slot.");
            }
            try
            {
                _ = RestoreEquipmentLoadout(c.EquipmentLoadout);
                if (c.CurrentHealthAndCondition is { CurrentHealth: double currentHealth })
                {
                    _ = new CurrentHealthAndCondition(currentHealth);
                }
                foreach (WeaponCompetencySave entry in c.WeaponCompetencies)
                {
                    _ = new CompetencyProgress(
                        Enum.Parse<WeaponFamily>(entry.Family, ignoreCase: true),
                        entry.Level,
                        entry.Experience);
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException
                or ArgumentException)
            {
                throw new InvalidOperationException($"Citizen {c.Id}: invalid combat statistics state: {ex.Message}", ex);
            }
            if (c.Roles.Any(role => role is null || string.IsNullOrWhiteSpace(role.Id)))
            {
                throw new InvalidOperationException($"Citizen {c.Id}: invalid role entry.");
            }
            if (c.StaminaCurrent < 0)
            {
                throw new InvalidOperationException(
                    $"Citizen {c.Id}: StaminaCurrent is negative ({c.StaminaCurrent}).");
            }
            if (c.StaminaMax is int smax)
            {
                if (smax <= 0)
                {
                    throw new InvalidOperationException(
                        $"Citizen {c.Id}: StaminaMax must be positive (got {smax}).");
                }
                if (c.StaminaCurrent > smax)
                {
                    throw new InvalidOperationException(
                        $"Citizen {c.Id}: StaminaCurrent ({c.StaminaCurrent}) exceeds StaminaMax ({smax}).");
                }
            }
            if (c.WellFedRemainingTicks < 0)
            {
                throw new InvalidOperationException(
                    $"Citizen {c.Id}: WellFedRemainingTicks is negative ({c.WellFedRemainingTicks}).");
            }
            bool hasWoundSeverity = !string.IsNullOrWhiteSpace(c.WoundSeverity);
            bool hasWoundOrigin = c.WoundOriginatingEventId.HasValue;
            if (hasWoundSeverity != hasWoundOrigin
                || hasWoundSeverity != (c.WoundRecoveryTicksRemaining > 0))
            {
                throw new InvalidOperationException(
                    $"Citizen {c.Id}: wound identity and recovery state are incomplete.");
            }
            if (hasWoundSeverity)
            {
                if (!WoundSeveritySaveIds.TryParse(c.WoundSeverity, out WoundSeverity woundSeverity)
                    || c.WoundOriginatingEventId <= 0
                    || !eventIds.Contains(c.WoundOriginatingEventId.GetValueOrDefault())
                    || c.WoundRecoveryTicksRemaining > WoundRules.RecoveryTicksFor(woundSeverity)
                    || (c.StaminaMax is int woundStaminaMax
                        && c.StaminaCurrent > WoundRules.EffectiveStaminaCap(
                            woundStaminaMax,
                            woundSeverity)))
                {
                    throw new InvalidOperationException($"Citizen {c.Id}: wound state is invalid.");
                }
            }
            bool hasVisitedBuilding = c.LastVisitedResourceBuildingId.HasValue;
            bool hasVisitedPatch = c.LastVisitedResourcePatchId.HasValue;
            bool hasVisitedUnit = c.LastVisitedResourceUnitId.HasValue;
            bool hasVisitedPosition = c.LastVisitedResourcePositionIndex.HasValue;
            bool hasVisitedIdentity = hasVisitedBuilding || hasVisitedPatch;
            if ((hasVisitedBuilding && hasVisitedPatch)
                || hasVisitedIdentity != hasVisitedUnit
                || hasVisitedIdentity != hasVisitedPosition)
            {
                throw new InvalidOperationException(
                    $"Citizen {c.Id}: resource visit identity is incomplete.");
            }
            if (hasVisitedIdentity
                && (c.LastVisitedResourceUnitId < 0
                    || c.LastVisitedResourcePositionIndex < 0))
            {
                throw new InvalidOperationException(
                    $"Citizen {c.Id}: resource visit is invalid.");
            }
        }

        foreach (var pair in reservedByResource)
        {
            int cityStored = save.CityInventory
                .Where(entry => ResourceTypeSaveIds.TryParse(
                    entry.Key,
                    out ResourceType resource)
                    && resource == pair.Key)
                .Sum(entry => entry.Value);
            int buildingStored = pair.Key == ResourceType.Iron
                ? save.Buildings.Sum(building => building.IronStock)
                : save.Buildings
                    .Where(building => ResourceTypeSaveIds.TryParse(building.ProducedResourceType, out ResourceType produced)
                        && produced == pair.Key)
                    .Sum(building => building.Stock);
            int stored = checked(cityStored + buildingStored);
            if (pair.Value > stored)
            {
                throw new InvalidOperationException(
                    $"Reserved {pair.Key} ({pair.Value}) exceeds stored amount ({stored}).");
            }
        }

        int heroCount = save.Citizens.Count(c =>
            c.Roles.Any(role => role.Id == RoleId.Hero.Value));
        if (heroCount < 1)
        {
            throw new InvalidOperationException(
                "Save must contain at least one hero citizen.");
        }

        foreach (var p in save.Projects)
        {
            if (p is null)
            {
                throw new InvalidOperationException("Save.Projects contains a null entry.");
            }
            if (!projectIds.Add(p.Id))
            {
                throw new InvalidOperationException($"Duplicate project id {p.Id}.");
            }
            if (!ConstructionKindSaveIds.TryParse(p.Kind, out ConstructionKind projectKind))
            {
                throw new InvalidOperationException(
                    $"Project {p.Id}: unknown construction kind '{p.Kind}'.");
            }
            if (buildingIds.Contains(p.Id))
            {
                throw new InvalidOperationException(
                    $"Project id {p.Id} collides with an existing building.");
            }
            if (p.RequiredWork <= 0)
            {
                throw new InvalidOperationException(
                    $"Project {p.Id}: RequiredWork must be positive (got {p.RequiredWork}).");
            }
            if (p.WorkerCapacity < 0)
            {
                throw new InvalidOperationException(
                    $"Project {p.Id}: WorkerCapacity is negative.");
            }
            if (p.Progress < 0 || p.Progress > p.RequiredWork)
            {
                throw new InvalidOperationException(
                    $"Project {p.Id}: Progress ({p.Progress}) is out of [0, {p.RequiredWork}].");
            }
            if (p.AssignedCitizenIds is null)
            {
                throw new InvalidOperationException($"Project {p.Id}: AssignedCitizenIds is null.");
            }
            if (p.AssignedCitizenIds.Count > p.WorkerCapacity)
            {
                throw new InvalidOperationException(
                    $"Project {p.Id}: assigned citizens exceed capacity.");
            }
            if (p.AssignedCitizenIds.Count != p.AssignedCitizenIds.Distinct().Count())
            {
                throw new InvalidOperationException(
                    $"Project {p.Id}: duplicate assigned citizen id.");
            }
            foreach (var cid in p.AssignedCitizenIds)
            {
                if (!citizenIds.Contains(cid))
                {
                    throw new InvalidOperationException(
                        $"Project {p.Id} references unknown citizen {cid}.");
                }
            }
            if (p.CompletedFoundingModules is null)
            {
                throw new InvalidOperationException(
                    $"Project {p.Id}: CompletedFoundingModules is null.");
            }
            if (p.CompletedFoundingModules.Count
                != p.CompletedFoundingModules.Distinct(StringComparer.OrdinalIgnoreCase).Count())
            {
                throw new InvalidOperationException(
                    $"Project {p.Id}: duplicate completed Founding Site module.");
            }
            if (string.Equals(p.Kind, ConstructionKindSaveIds.FoundingSiteId, StringComparison.OrdinalIgnoreCase))
            {
                var completedModules = new HashSet<FoundingSiteModule>();
                foreach (string module in p.CompletedFoundingModules)
                {
                    if (!FoundingSiteModuleSaveIds.TryParse(module, out FoundingSiteModule parsedModule))
                    {
                        throw new InvalidOperationException(
                            $"Project {p.Id}: unknown Founding Site module '{module}'.");
                    }
                    completedModules.Add(parsedModule);
                }
                if (completedModules.Contains(FoundingSiteModule.Canopy))
                {
                    throw new InvalidOperationException(
                        $"Project {p.Id}: completed Canopy must already be a Home.");
                }
                if ((completedModules.Contains(FoundingSiteModule.Bedroll)
                        || completedModules.Contains(FoundingSiteModule.Cache))
                    && !completedModules.Contains(FoundingSiteModule.Campfire))
                {
                    throw new InvalidOperationException(
                        $"Project {p.Id}: Founding Site modules violate prerequisites.");
                }
                FoundingSiteModule? activeModule = null;
                if (p.ActiveFoundingModule is not null)
                {
                    if (!FoundingSiteModuleSaveIds.TryParse(p.ActiveFoundingModule, out FoundingSiteModule parsedActive))
                    {
                        throw new InvalidOperationException(
                            $"Project {p.Id}: unknown active Founding Site module '{p.ActiveFoundingModule}'.");
                    }
                    activeModule = parsedActive;
                    if (completedModules.Contains(parsedActive)
                        || !FoundingSiteRules.PrerequisitesMet(parsedActive, completedModules.Contains))
                    {
                        throw new InvalidOperationException(
                            $"Project {p.Id}: active Founding Site module violates prerequisites.");
                    }
                }
                if (activeModule is null && p.Progress != 0)
                {
                    throw new InvalidOperationException(
                        $"Project {p.Id}: an idle Founding Site cannot retain phase progress.");
                }
                if (p.RequiredWork != FoundingSiteRules.WorkPerModule)
                {
                    throw new InvalidOperationException(
                        $"Project {p.Id}: Founding Site work budget must be {FoundingSiteRules.WorkPerModule}.");
                }
                if (p.PhaseStartedAtTick < 0 || p.PhaseStartedAtTick > save.CurrentTick)
                {
                    throw new InvalidOperationException(
                        $"Project {p.Id}: PhaseStartedAtTick is outside world time.");
                }
            }
            if (projectKind == ConstructionKind.CultivationSite
                && (p.RequiredWork != CultivationRules.PreparationWork
                    || p.WorkerCapacity != CultivationRules.WorkerCapacity))
            {
                throw new InvalidOperationException(
                    $"Project {p.Id}: Cultivation Site preparation tuning is invalid.");
            }
        }
        if (save.CultivationSites.Count > 1)
        {
            throw new InvalidOperationException(
                "EG-3 supports exactly one Cultivation Site.");
        }
        foreach (CultivationSiteSave site in save.CultivationSites)
        {
            if (site is null)
            {
                throw new InvalidOperationException(
                    "Save.CultivationSites contains a null entry.");
            }
            bool hasTiming = site.PlantedTick.HasValue && site.ReadyAtTick.HasValue;
            bool hasAnyTiming = site.PlantedTick.HasValue || site.ReadyAtTick.HasValue;
            if (site.Id <= 0
                || !cultivationSiteIds.Add(site.Id)
                || buildingIds.Contains(site.Id)
                || projectIds.Contains(site.Id)
                || !CultivationPlotStateSaveIds.TryParse(site.State, out CultivationPlotState state)
                || !Enum.IsDefined(state)
                || (state == CultivationPlotState.Prepared && hasAnyTiming)
                || (state != CultivationPlotState.Prepared && !hasTiming)
                || (state == CultivationPlotState.Sown
                    && site.PlantedTick != save.CurrentTick)
                || (state == CultivationPlotState.Growing
                    && (site.PlantedTick >= save.CurrentTick
                        || site.ReadyAtTick <= save.CurrentTick))
                || (hasTiming && (site.PlantedTick < 0
                    || site.ReadyAtTick != site.PlantedTick + CultivationRules.GrowthTicks
                    || site.ReadyAtTick > save.CurrentTick
                        && state is CultivationPlotState.Ready or CultivationPlotState.Spent)))
            {
                throw new InvalidOperationException(
                    "Save contains an invalid Cultivation Site.");
            }
        }
        int cultivationProjectCount = save.Projects.Count(project =>
            ConstructionKindSaveIds.TryParse(project.Kind, out ConstructionKind kind)
            && kind == ConstructionKind.CultivationSite);
        if (cultivationProjectCount + save.CultivationSites.Count > 1)
        {
            throw new InvalidOperationException(
                "Save contains more than one active or completed Cultivation Site.");
        }
        foreach (int entityId in placementEntityIds)
        {
            if (!buildingIds.Contains(entityId)
                && !projectIds.Contains(entityId)
                && !cultivationSiteIds.Contains(entityId))
            {
                throw new InvalidOperationException(
                    $"Parcel placement references unknown entity {entityId}.");
            }
        }
        foreach (BuildingSave building in save.Buildings)
        {
            if (building.Kind != BuildingKindSaveIds.ForestId
                && !placementEntityIds.Contains(building.Id))
            {
                throw new InvalidOperationException(
                    $"Building {building.Id} has no parcel placement.");
            }
        }
        foreach (ConstructionProjectSave project in save.Projects)
        {
            if (!placementEntityIds.Contains(project.Id))
            {
                throw new InvalidOperationException(
                    $"Project {project.Id} has no parcel placement.");
            }
        }
        foreach (CultivationSiteSave site in save.CultivationSites)
        {
            if (!placementEntityIds.Contains(site.Id))
            {
                throw new InvalidOperationException(
                    $"Cultivation Site {site.Id} has no parcel placement.");
            }
        }

        // Cross-entity invariants: every AssignedCitizenId must exist
        // as a citizen; every CurrentAssignment must exist as a
        // building. Without these, Restore produces a building whose
        // assigned list and a citizen whose assignment point at
        // different sets — a silent inconsistency.
        foreach (var b in save.Buildings)
        {
            foreach (var cid in b.AssignedCitizenIds)
            {
                if (!citizenIds.Contains(cid))
                {
                    throw new InvalidOperationException(
                        $"Building {b.Id} references unknown citizen {cid}.");
                }
                var citizen = save.Citizens.Single(c => c.Id == cid);
                if (citizen.CurrentAssignment != b.Id)
                {
                    throw new InvalidOperationException(
                        $"Building {b.Id} and citizen {cid} disagree about the assignment.");
                }
            }
        }
        foreach (var c in save.Citizens)
        {
            if (c.CurrentAssignment.HasValue
                && !buildingIds.Contains(c.CurrentAssignment.Value)
                && !projectIds.Contains(c.CurrentAssignment.Value))
            {
                throw new InvalidOperationException(
                    $"Citizen {c.Id} references unknown assignment target {c.CurrentAssignment.Value}.");
            }
            if (c.CurrentAssignment.HasValue && buildingIds.Contains(c.CurrentAssignment.Value))
            {
                var building = save.Buildings.Single(b => b.Id == c.CurrentAssignment.Value);
                if (!building.AssignedCitizenIds.Contains(c.Id))
                {
                    throw new InvalidOperationException(
                        $"Citizen {c.Id} and building {building.Id} disagree about the assignment.");
                }
            }
            if (c.CurrentAssignment.HasValue && projectIds.Contains(c.CurrentAssignment.Value))
            {
                var project = save.Projects.Single(p => p.Id == c.CurrentAssignment.Value);
                if (!project.AssignedCitizenIds.Contains(c.Id))
                {
                    throw new InvalidOperationException(
                        $"Citizen {c.Id} and project {project.Id} disagree about the assignment.");
                }
            }

            List<ExpeditionSave> activeExpeditions = save.Expeditions
                .Where(expedition => expedition.MemberCitizenIds.Contains(c.Id)
                    && ExpeditionStatusSaveIds.TryParse(expedition.Status, out ExpeditionStatus status)
                    && status == ExpeditionStatus.Active)
                .ToList();
            if (activeExpeditions.Count > 1)
            {
                throw new InvalidOperationException(
                    $"Citizen {c.Id} belongs to more than one active expedition.");
            }
            bool hasCommitmentKind = !string.IsNullOrWhiteSpace(c.CommitmentKind);
            bool hasCommitmentEntity = c.CommitmentEntityId.HasValue;
            if (!hasCommitmentKind && !hasCommitmentEntity)
            {
                continue;
            }
            if (!hasCommitmentKind
                || !CitizenCommitmentKindSaveIds.TryParse(
                    c.CommitmentKind,
                    out CitizenCommitmentKind commitmentKind))
            {
                throw new InvalidOperationException(
                    $"Citizen {c.Id} has an invalid commitment kind.");
            }
            if (commitmentKind == CitizenCommitmentKind.None)
            {
                if (hasCommitmentEntity
                    || c.CurrentAssignment.HasValue
                    || activeExpeditions.Count != 0)
                {
                    throw new InvalidOperationException(
                        $"Citizen {c.Id} has an available commitment that conflicts with world state.");
                }
                continue;
            }
            if (!hasCommitmentEntity || c.CommitmentEntityId <= 0)
            {
                throw new InvalidOperationException(
                    $"Citizen {c.Id} has an incomplete commitment.");
            }

            int commitmentEntityId = c.CommitmentEntityId.GetValueOrDefault();
            bool commitmentMatches = commitmentKind switch
            {
                CitizenCommitmentKind.BuildingWork =>
                    buildingIds.Contains(commitmentEntityId)
                    && c.CurrentAssignment == commitmentEntityId,
                CitizenCommitmentKind.Construction =>
                    projectIds.Contains(commitmentEntityId)
                    && c.CurrentAssignment == commitmentEntityId,
                CitizenCommitmentKind.Expedition =>
                    activeExpeditions.Count == 1
                    && activeExpeditions[0].Id == commitmentEntityId,
                CitizenCommitmentKind.Recovery =>
                    c.WoundOriginatingEventId.HasValue
                    && save.Buildings.Any(building =>
                        building.Id == commitmentEntityId
                        && string.Equals(
                            building.Kind,
                            BuildingKindSaveIds.HomeId,
                            StringComparison.OrdinalIgnoreCase)),
                // The entity a gather commits to is the patch, and the task that made the
                // commitment has to be in the same save. A commitment with no task would
                // leave a citizen busy forever on work nothing was advancing.
                CitizenCommitmentKind.Gathering =>
                    save.GatheringTasks.Any(task =>
                        task.CitizenId == c.Id && task.PatchId == commitmentEntityId),
                _ => false,
            };
            if (!commitmentMatches)
            {
                throw new InvalidOperationException(
                    $"Citizen {c.Id} commitment disagrees with world state.");
            }
        }

        foreach (ExpeditionSave expedition in save.Expeditions)
        {
            foreach (int memberId in expedition.MemberCitizenIds)
            {
                CitizenSave? member = save.Citizens.FirstOrDefault(c => c.Id == memberId);
                if (member is null)
                {
                    throw new InvalidOperationException(
                        $"Expedition {expedition.Id} references unknown member citizen {memberId}.");
                }
                // No role check. Until DEC-0038 this demanded RoleId.Hero of every
                // member, which is the same privilege the domain had already dropped at
                // dispatch — and it sat in the one layer where a leftover is not
                // cosmetic: the first legitimately dispatched non-hero would have
                // written a save that refuses to load. What the save owes is that the
                // person exists; whether they were fit to go was decided when they went.
            }
        }
    }

    /// <summary>
    /// Writes the save as pretty-printed JSON. Atomic via temp-file +
    /// replace: a crash mid-write leaves the original file (if any)
    /// intact and preserves the previous version as a <c>.bak</c>.
    /// Uses <see cref="File.Replace(string, string, string?)"/> when
    /// the destination exists and <see cref="File.Move(string, string,
    /// bool)"/> with overwrite otherwise — the latter avoids a
    /// TOCTOU window where a concurrent writer could create the
    /// destination between the <see cref="File.Exists"/> check and
    /// the move call.
    /// </summary>
    public static void WriteToFile(WorldSave save, string path)
    {
        Validate(save);
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var tmpPath = path + ".tmp";
        var bakPath = path + ".bak";

        try
        {
            File.WriteAllText(tmpPath, SerializeToJson(save));

            if (File.Exists(path))
            {
                try
                {
                    File.Replace(tmpPath, path, bakPath);
                }
                catch (UnauthorizedAccessException)
                {
                    ReplaceWithPortableFallback(tmpPath, path, bakPath);
                }
                catch (PlatformNotSupportedException)
                {
                    ReplaceWithPortableFallback(tmpPath, path, bakPath);
                }
            }
            else
            {
                File.Move(tmpPath, path, overwrite: true);
            }
        }
        finally
        {
            if (File.Exists(tmpPath)) File.Delete(tmpPath);
        }
    }

    private static void ReplaceWithPortableFallback(string tmpPath, string path, string bakPath)
    {
        File.Copy(path, bakPath, overwrite: true);
        File.Move(tmpPath, path, overwrite: true);
    }

    public static WorldSave ReadFromFile(string path) =>
        DeserializeFromJson(File.ReadAllText(path));

    public static bool SaveFileExists(string path) => File.Exists(path);

    public static string SaveDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "World of Goses");

    public static string SlotsDirectory => Path.Combine(SaveDirectory, "slots");

    public static string SlotPath(int slot) =>
        Path.Combine(SlotsDirectory, $"save_slot_{slot}.json");

    public static bool SlotExists(int slot) => SlotExists(slot, SlotsDirectory);

    public static bool SlotExists(int slot, string slotsDirectory) =>
        File.Exists(Path.Combine(slotsDirectory, $"save_slot_{slot}.json"));

    public static bool DeleteSlot(int slot) => DeleteSlot(slot, SlotsDirectory);

    public static bool DeleteSlot(int slot, string slotsDirectory)
    {
        if (slot < 0) throw new ArgumentOutOfRangeException(nameof(slot));
        ArgumentException.ThrowIfNullOrWhiteSpace(slotsDirectory);

        string path = Path.Combine(slotsDirectory, $"save_slot_{slot}.json");
        bool existed = File.Exists(path);
        DeleteIfPresent(path);
        DeleteIfPresent(path + ".bak");
        DeleteIfPresent(path + ".tmp");
        return existed;
    }

    private static void DeleteIfPresent(string path)
    {
        if (File.Exists(path)) File.Delete(path);
    }

    public static void SaveToSlot(CityWorld world, int slot) =>
        SaveToSlot(world, slot, SlotsDirectory);

    public static void SaveToSlot(CityWorld world, int slot, string slotsDirectory)
    {
        var save = Capture(world);
        WriteToFile(save, Path.Combine(slotsDirectory, $"save_slot_{slot}.json"));
    }

    public static WorldSave LoadFromSlot(int slot) =>
        LoadFromSlot(slot, SlotsDirectory);

    public static WorldSave LoadFromSlot(int slot, string slotsDirectory)
    {
        var path = Path.Combine(slotsDirectory, $"save_slot_{slot}.json");
        var save = ReadFromFile(path);
        Validate(save);
        return save;
    }

    /// <summary>
    /// Upgrades a v2 save to v3 in-place. Missing
    /// <see cref="BuildingSave.MinStock"/>/<see cref="BuildingSave.MaxStock"/>
    /// fields default to <c>0</c>/<see cref="BuildingSave.StorageCapacity"/>.
    /// The legacy <see cref="BuildingSave.TargetStock"/> field is preserved for
    /// compatibility but no longer drives production. Returns the
    /// upgraded save so the caller can persist it before the next
    /// catch-up cycle.
    /// </summary>
    /// <summary>
    /// Walks a save through every known schema migration. Keeping this
    /// orchestration in the pure persistence layer lets the Godot controller
    /// and non-Godot tests use exactly the same migration path.
    /// </summary>
    public static WorldSave MigrateToCurrent(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        while (save.Version < WorldSave.CurrentVersion)
        {
            save = save.Version switch
            {
                2 => MigrateV2ToV3(save),
                3 => MigrateV3ToV4(save),
                4 => MigrateV4ToV5(save),
                5 => MigrateV5ToV6(save),
                6 => MigrateV6ToV7(save),
                7 => MigrateV7ToV8(save),
                8 => MigrateV8ToV9(save),
                9 => MigrateV9ToV10(save),
                10 => MigrateV10ToV11(save),
                11 => MigrateV11ToV12(save),
                12 => MigrateV12ToV13(save),
                13 => MigrateV13ToV14(save),
                14 => MigrateV14ToV15(save),
                15 => MigrateV15ToV16(save),
                16 => MigrateV16ToV17(save),
                17 => MigrateV17ToV18(save),
                18 => MigrateV18ToV19(save),
                19 => MigrateV19ToV20(save),
                20 => MigrateV20ToV21(save),
                21 => MigrateV21ToV22(save),
                22 => MigrateV22ToV23(save),
                23 => MigrateV23ToV24(save),
                24 => MigrateV24ToV25(save),
                25 => MigrateV25ToV26(save),
                26 => MigrateV26ToV27(save),
                27 => MigrateV27ToV28(save),
                28 => MigrateV28ToV29(save),
                29 => MigrateV29ToV30(save),
                30 => MigrateV30ToV31(save),
                31 => MigrateV31ToV32(save),
                32 => MigrateV32ToV33(save),
                33 => MigrateV33ToV34(save),
                34 => MigrateV34ToV35(save),
                35 => MigrateV35ToV36(save),
                36 => MigrateV36ToV37(save),
                37 => MigrateV37ToV38(save),
                38 => MigrateV38ToV39(save),
                39 => MigrateV39ToV40(save),
                40 => MigrateV40ToV41(save),
                41 => MigrateV41ToV42(save),
                42 => MigrateV42ToV43(save),
                43 => MigrateV43ToV44(save),
                44 => MigrateV44ToV45(save),
                _ => throw new IncompatibleSaveVersionException(
                    save.Version,
                    WorldSave.CurrentVersion),
            };
        }
        return save;
    }

    public static WorldSave MigrateV2ToV3(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 2)
        {
            throw new InvalidOperationException(
                $"MigrateV2ToV3 expects version 2 but found {save.Version}.");
        }

        foreach (var bs in save.Buildings)
        {
            if (bs is null) continue;
            // Prefer an explicit MaxStock if the v2 saver ever wrote
            // one; otherwise fall back to legacy TargetStock.
            if (bs.MaxStock is null && bs.TargetStock is int legacy)
            {
                bs.MaxStock = legacy;
            }
            bs.MinStock ??= 0;
        }

        save.Version = 3;
        return save;
    }

    /// <summary>
    /// Upgrades a v3 save to v4 by defaulting each citizen profile's
    /// <see cref="CitizenProfileSave.Gender"/> to Masculine when the
    /// field is absent. Pre-v4 saves were authored before gender was
    /// an explicit identity choice, so the visual registry picked a
    /// variant from <c>AppearanceSeed</c>; v4 keeps the legacy default
    /// so the same hero loads with the same sprite.
    /// </summary>
    public static WorldSave MigrateV3ToV4(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 3)
        {
            throw new InvalidOperationException(
                $"MigrateV3ToV4 expects version 3 but found {save.Version}.");
        }

        foreach (var cs in save.Citizens)
        {
            if (cs is null) continue;
            if (cs.Profile is not null && string.IsNullOrEmpty(cs.Profile.Gender))
            {
                cs.Profile.Gender = GenderIdSaveIds.MasculineId;
            }
        }

        save.Version = 4;
        return save;
    }

    /// <summary>Adds an empty durable history to a v4 snapshot.</summary>
    public static WorldSave MigrateV4ToV5(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 4)
        {
            throw new InvalidOperationException(
                $"MigrateV4ToV5 expects version 4 but found {save.Version}.");
        }
        save.Events ??= new List<WorldEventSave>();
        save.Version = 5;
        return save;
    }

    /// <summary>Adds durable reservation storage to a v5 snapshot.</summary>
    public static WorldSave MigrateV5ToV6(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 5)
        {
            throw new InvalidOperationException(
                $"MigrateV5ToV6 expects version 5 but found {save.Version}.");
        }
        save.ResourceReservations ??= new List<ResourceReservationSave>();
        save.Version = 6;
        return save;
    }

    public static WorldSave MigrateV6ToV7(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 6)
        {
            throw new InvalidOperationException(
                $"MigrateV6ToV7 expects version 6 but found {save.Version}.");
        }
        foreach (BuildingSave building in save.Buildings)
        {
            building.WoodUnitReserves ??= new List<int>();
            if (building.Kind == BuildingKindSaveIds.ForestId
                && building.WoodUnitReserves.Count == 0)
            {
                int reserve = Math.Max(0, building.WoodReserve ?? 0);
                for (int index = 0; index < reserve; index++)
                {
                    building.WoodUnitReserves.Add(1);
                }
            }
        }
        save.Version = 7;
        return save;
    }

    public static WorldSave MigrateV7ToV8(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 7)
        {
            throw new InvalidOperationException(
                $"MigrateV7ToV8 expects version 7 but found {save.Version}.");
        }
        save.Parcels ??= new List<ParcelSave>();
        save.NaturalResourcePatches ??= new List<NaturalResourcePatchSave>();
        save.Parcels.Clear();
        save.NaturalResourcePatches.Clear();
        int parcelId = 1;
        foreach (BuildingSave building in save.Buildings)
        {
            if (building.Kind != BuildingKindSaveIds.ForestId) continue;
            save.Parcels.Add(new ParcelSave
            {
                Id = parcelId,
                LogicalColumn = parcelId - 1,
                LogicalRow = 0,
                IsUnlocked = true,
            });
            save.NaturalResourcePatches.Add(new NaturalResourcePatchSave
            {
                Id = building.Id,
                ParcelId = parcelId,
                ResourceType = ResourceTypeSaveIds.WoodId,
                LegacyStorageBuildingId = building.Id,
                UnitReserves = new List<int>(building.WoodUnitReserves),
            });
            parcelId++;
        }
        save.Version = 8;
        return save;
    }

    public static WorldSave MigrateV8ToV9(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 8)
        {
            throw new InvalidOperationException(
                $"MigrateV8ToV9 expects version 8 but found {save.Version}.");
        }
        save.ParcelPlacements ??= new List<ParcelPlacementSave>();
        save.ParcelPlacements.Clear();

        var entities = new List<(int Id, string ProfileId)>();
        foreach (BuildingSave building in save.Buildings)
        {
            if (building.Kind == BuildingKindSaveIds.ForestId) continue;
            BuildingKind kind = BuildingKindSaveIds.TryParse(
                building.Kind,
                out BuildingKind parsedKind)
                ? parsedKind
                : BuildingKind.Home;
            entities.Add((building.Id, BuildingFootprintCatalog.ProfileIdFor(kind)));
        }
        foreach (ConstructionProjectSave project in save.Projects)
        {
            ConstructionKind kind = ConstructionKindSaveIds.TryParse(
                project.Kind,
                out ConstructionKind parsedKind)
                ? parsedKind
                : ConstructionKind.BasicShelter;
            entities.Add((project.Id, BuildingFootprintCatalog.ProfileIdFor(kind)));
        }

        int requiredParcels = Math.Max(
            1,
            (entities.Count + ParcelGrid.LotsPerAxis * ParcelGrid.LotsPerAxis - 1)
                / (ParcelGrid.LotsPerAxis * ParcelGrid.LotsPerAxis));
        int nextParcelId = save.Parcels.Count == 0
            ? 1
            : save.Parcels.Max(parcel => parcel.Id) + 1;
        while (save.Parcels.Count < requiredParcels)
        {
            save.Parcels.Add(new ParcelSave
            {
                Id = nextParcelId++,
                LogicalColumn = save.Parcels.Count,
                LogicalRow = 0,
                IsUnlocked = true,
            });
        }
        List<ParcelSave> unlocked = save.Parcels
            .Where(parcel => parcel.IsUnlocked)
            .OrderBy(parcel => parcel.Id)
            .ToList();
        while (unlocked.Count < requiredParcels)
        {
            var parcel = new ParcelSave
            {
                Id = nextParcelId++,
                LogicalColumn = save.Parcels.Count,
                LogicalRow = 0,
                IsUnlocked = true,
            };
            save.Parcels.Add(parcel);
            unlocked.Add(parcel);
        }

        for (int index = 0; index < entities.Count; index++)
        {
            int parcelIndex = index / 9;
            int lotIndex = index % 9;
            save.ParcelPlacements.Add(new ParcelPlacementSave
            {
                EntityId = entities[index].Id,
                ParcelId = unlocked[parcelIndex].Id,
                LotColumn = lotIndex % ParcelGrid.LotsPerAxis,
                LotRow = lotIndex / ParcelGrid.LotsPerAxis,
                LotWidth = 1,
                LotHeight = 1,
                FootprintProfileId = entities[index].ProfileId,
                Orientation = BuildingOrientationSaveIds.SouthId,
            });
        }
        save.Version = 9;
        return save;
    }

    public static WorldSave MigrateV9ToV10(WorldSave save)
    {
        const int LegacyTreeUnitCapacity = 40;
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 9)
        {
            throw new InvalidOperationException(
                $"MigrateV9ToV10 expects version 9 but found {save.Version}.");
        }
        foreach (NaturalResourcePatchSave patch in save.NaturalResourcePatches)
        {
            if (!string.Equals(
                patch.ResourceType,
                ResourceTypeSaveIds.WoodId,
                StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            int remaining = patch.UnitReserves.Sum();
            patch.UnitReserves.Clear();
            while (remaining > 0
                && patch.UnitReserves.Count < NaturalResourcePatch.MaximumUnits)
            {
                int reserve = Math.Min(remaining, LegacyTreeUnitCapacity);
                patch.UnitReserves.Add(reserve);
                remaining -= reserve;
            }
            if (remaining > 0)
            {
                throw new InvalidOperationException(
                    $"Natural-resource patch {patch.Id} exceeds its physical lot capacity.");
            }
            if (patch.LegacyStorageBuildingId is not int storageId) continue;
            BuildingSave? storage = save.Buildings.FirstOrDefault(
                building => building.Id == storageId);
            if (storage is null) continue;
            storage.WoodUnitReserves = new List<int>(patch.UnitReserves);
            storage.WoodReserve = patch.UnitReserves.Sum();
        }
        save.Version = 10;
        return save;
    }

    public static WorldSave MigrateV13ToV14(WorldSave save)
    {
        if (save.Version != 13)
        {
            throw new InvalidOperationException(
                $"MigrateV13ToV14 expects version 13 but found {save.Version}.");
        }
        // The Forest building entity is a compatibility adapter for
        // pre-v8 saves. Modern cities own wood through
        // NaturalResourcePatch + CityInventory; the building itself
        // only exists because legacy readers expect it. v14 removes
        // it. Patches keep their LegacyStorageBuildingId for a
        // release cycle so older saves still round-trip if a player
        // downgrades; the value is ignored at runtime.
        save.Buildings.RemoveAll(building =>
            string.Equals(building.Kind, BuildingKindSaveIds.ForestId,
                StringComparison.OrdinalIgnoreCase));
        save.Version = 14;
        return save;
    }

    /// <summary>
    /// Upgrades a v14 save to v15: expeditions gain a real 1-2 citizen team
    /// instead of a single lead. Every v14 expedition had exactly one
    /// dispatched citizen, so <see cref="ExpeditionSave.MemberCitizenIds"/>
    /// becomes a single-element list built from the legacy
    /// <see cref="ExpeditionSave.LeadCitizenId"/>, which is left in place
    /// (now redundant with the first member) for any tool still reading it.
    /// </summary>
    public static WorldSave MigrateV14ToV15(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 14)
        {
            throw new InvalidOperationException(
                $"MigrateV14ToV15 expects version 14 but found {save.Version}.");
        }
        foreach (ExpeditionSave expedition in save.Expeditions)
        {
            if (expedition is null) continue;
            if (expedition.MemberCitizenIds is null || expedition.MemberCitizenIds.Count == 0)
            {
                expedition.MemberCitizenIds = new List<int> { expedition.LeadCitizenId };
            }
        }
        save.Version = 15;
        return save;
    }

    /// <summary>
    /// Upgrades a v15 save to v16: expeditions gain a persisted phase and
    /// encounter outcome. Every v15 expedition still active defaults to
    /// <see cref="ExpeditionPhase.Outbound"/> — its encounter simply
    /// resolves (deterministically, from the expedition's own persisted id
    /// and start tick) the next time the world advances, however far along
    /// the journey actually was. An already-finished expedition (Returned/
    /// Failed/Cancelled) defaults to <see cref="ExpeditionPhase.Resolved"/>
    /// since nothing more will ever advance it.
    /// </summary>
    public static WorldSave MigrateV15ToV16(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 15)
        {
            throw new InvalidOperationException(
                $"MigrateV15ToV16 expects version 15 but found {save.Version}.");
        }
        foreach (ExpeditionSave expedition in save.Expeditions)
        {
            if (expedition is null) continue;
            if (string.IsNullOrEmpty(expedition.Phase))
            {
                bool stillActive = string.Equals(
                    expedition.Status, ExpeditionStatusSaveIds.ActiveId, StringComparison.OrdinalIgnoreCase);
                expedition.Phase = stillActive
                    ? ExpeditionPhaseSaveIds.OutboundId
                    : ExpeditionPhaseSaveIds.ResolvedId;
            }
        }
        save.Version = 16;
        return save;
    }

    /// <summary>
    /// Upgrades a v16 save to v17 by recognising every citizen previously
    /// dispatched on an expedition as a hero. Dispatch was already an
    /// explicit player command, so the migration preserves that authorization
    /// instead of invalidating the expedition or silently dropping members.
    /// The earliest retained expedition start tick becomes the role grant.
    /// </summary>
    public static WorldSave MigrateV16ToV17(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 16)
        {
            throw new InvalidOperationException(
                $"MigrateV16ToV17 expects version 16 but found {save.Version}.");
        }

        foreach (ExpeditionSave expedition in save.Expeditions.OrderBy(e => e.StartTick))
        {
            if (expedition?.MemberCitizenIds is null) continue;
            foreach (int memberId in expedition.MemberCitizenIds)
            {
                CitizenSave? citizen = save.Citizens.FirstOrDefault(c => c.Id == memberId);
                if (citizen is null
                    || citizen.Roles.Any(role => role.Id == RoleId.Hero.Value))
                {
                    continue;
                }
                citizen.Roles.Add(new RoleSave
                {
                    Id = RoleId.Hero.Value,
                    GrantedAtTick = Math.Max(0, expedition.StartTick),
                });
            }
        }

        save.Version = 17;
        return save;
    }

    public static WorldSave MigrateV17ToV18(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 17)
        {
            throw new InvalidOperationException(
                $"MigrateV17ToV18 expects version 17 but found {save.Version}.");
        }

        foreach (ExpeditionSave expedition in save.Expeditions)
        {
            if (expedition is null) continue;
            expedition.RetreatPosture =
                ExpeditionRetreatPostureSaveIds.ContinueAfterSetbackId;
            WorldEventSave? dispatch = save.Events.LastOrDefault(evt =>
                evt.Tick == expedition.StartTick
                && string.Equals(
                    evt.Kind,
                    WorldEventKindSaveIds.ExpeditionDispatchedId,
                    StringComparison.OrdinalIgnoreCase)
                && evt.SubjectEntityId == expedition.Id);
            expedition.DispatchEventId = dispatch?.Id;
        }
        save.Version = 18;
        return save;
    }

    /// <summary>
    /// Adds the EG-0 opening measurement. An existing city keeps playing
    /// exactly as before: the measurement starts empty because that city's
    /// opening was never instrumented, and inventing retroactive numbers would
    /// poison the dataset EG-0 exists to collect. Zero
    /// <see cref="EarlyGameMetricsSave.DawnSamples"/> is the marker that
    /// separates a migrated city from a measured one.
    /// </summary>
    public static WorldSave MigrateV19ToV20(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 19)
        {
            throw new InvalidOperationException(
                $"MigrateV19ToV20 expects version 19 but found {save.Version}.");
        }
        save.EarlyGameMetrics = new EarlyGameMetricsSave();
        save.Version = 20;
        return save;
    }

    /// <summary>
    /// EG-1 resource seam migration. v20 → v21 only bumps the version
    /// number; the four new resource kinds (Branches, Plant Fiber,
    /// Small Stone, Wild Food) live in the existing
    /// <see cref="ResourceType"/> enum and the existing
    /// <see cref="NaturalResourcePatch"/> already carries any of them
    /// after the v21 enum extension. New cities gain the four patches
    /// via <see cref="CityWorld.SeedStartingOpportunities"/> at
    /// load time; legacy cities gain them only if parcels 3–6 are
    /// free, which is the safe default. The carried cap of six units
    /// is enforced at gather time, not at save time, so an existing
    /// save with more than six carried units is honoured on load and
    /// only stopped from growing further.
    /// </summary>
    public static WorldSave MigrateV20ToV21(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 20)
        {
            throw new InvalidOperationException(
                $"MigrateV20ToV21 expects version 20 but found {save.Version}.");
        }
        save.Version = 21;
        return save;
    }

    /// <summary>
    /// EG-2 adds optional Founding Site phase fields. Existing projects and
    /// completed Homes remain legacy entities; the migration does not invent
    /// module history or replace an in-flight Basic Shelter.
    /// </summary>
    public static WorldSave MigrateV21ToV22(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 21)
        {
            throw new InvalidOperationException(
                $"MigrateV21ToV22 expects version 21 but found {save.Version}.");
        }
        save.Version = 22;
        return save;
    }

    /// <summary>
    /// Aligns legacy founding forests with proposal §4. Remaining Wood is
    /// scaled proportionally from the former 320-unit patch into the new
    /// 24-unit patch, preserving depletion progress without retaining the
    /// prototype's inflated absolute economy.
    /// </summary>
    public static WorldSave MigrateV22ToV23(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 22)
        {
            throw new InvalidOperationException(
                $"MigrateV22ToV23 expects version 22 but found {save.Version}.");
        }

        foreach (NaturalResourcePatchSave patch in save.NaturalResourcePatches)
        {
            if (!string.Equals(
                    patch.ResourceType,
                    ResourceTypeSaveIds.WoodId,
                    StringComparison.OrdinalIgnoreCase)
                || (patch.UnitReserves.Count == 3
                    && patch.UnitReserves.All(reserve => reserve <= 8)))
            {
                continue;
            }
            patch.UnitReserves = ScaleLegacyForest(patch.UnitReserves);
        }

        foreach (BuildingSave building in save.Buildings)
        {
            if (!string.Equals(
                    building.Kind,
                    BuildingKindSaveIds.ForestId,
                    StringComparison.OrdinalIgnoreCase)
                || (building.WoodUnitReserves.Count == 3
                    && building.WoodUnitReserves.All(reserve => reserve <= 8)))
            {
                continue;
            }
            building.WoodUnitReserves = ScaleLegacyForest(building.WoodUnitReserves);
            building.WoodReserve = building.WoodUnitReserves.Sum();
            building.StorageCapacity = 24;
            building.MinStock = Math.Min(building.MinStock ?? 0, 24);
            building.MaxStock = Math.Min(building.MaxStock ?? 24, 24);
            if (building.TargetStock.HasValue)
            {
                building.TargetStock = Math.Min(building.TargetStock.Value, 24);
            }
        }

        save.Version = 23;
        return save;

        static List<int> ScaleLegacyForest(IReadOnlyCollection<int> legacyReserves)
        {
            const int LegacyPatchCapacity = 8 * 40;
            const int CurrentPatchCapacity = 3 * 8;
            int legacyTotal = Math.Clamp(legacyReserves.Sum(), 0, LegacyPatchCapacity);
            int scaledTotal = (int)Math.Ceiling(
                legacyTotal * (double)CurrentPatchCapacity / LegacyPatchCapacity);
            var result = new List<int>(3);
            for (int unitId = 0; unitId < 3; unitId++)
            {
                int reserve = Math.Min(8, scaledTotal);
                result.Add(reserve);
                scaledTotal -= reserve;
            }
            return result;
        }
    }

    /// <summary>
    /// EG-3 adds an explicit Cultivation Site collection. Existing cities keep
    /// their history and receive no invented plot or crop.
    /// </summary>
    public static WorldSave MigrateV23ToV24(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 23)
        {
            throw new InvalidOperationException(
                $"MigrateV23ToV24 expects version 23 but found {save.Version}.");
        }
        save.CultivationSites ??= new List<CultivationSiteSave>();
        save.Version = 24;
        return save;
    }

    /// <summary>
    /// Re-expresses fixed 3×3 lot rectangles as intervals of one-tile frontage
    /// columns. The anchor parcel fields remain for diagnostics and old test
    /// fixtures, but v25 rules read RowId/StartColumn/FrontageColumns.
    /// </summary>
    public static WorldSave MigrateV24ToV25(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 24)
        {
            throw new InvalidOperationException(
                $"MigrateV24ToV25 expects version 24 but found {save.Version}.");
        }

        Dictionary<int, ParcelSave> parcels = save.Parcels.ToDictionary(parcel => parcel.Id);
        save.CorridorReservations ??= new List<CorridorReservationSave>();
        foreach (ParcelPlacementSave placement in save.ParcelPlacements)
        {
            if (!parcels.TryGetValue(placement.ParcelId, out ParcelSave? parcel))
            {
                throw new InvalidOperationException(
                    $"Placement {placement.EntityId} references missing parcel {placement.ParcelId}.");
            }
            if (placement.LotHeight != 1 || placement.LotWidth is < 1 or > 2)
            {
                throw new InvalidOperationException(
                    $"Placement {placement.EntityId} cannot migrate to fixed depth/frontage limits.");
            }

            placement.RowId = ParcelGrid.ConstructionRow(
                parcel.LogicalRow,
                placement.LotRow).Value;
            placement.StartColumn = ParcelGrid.GlobalFrontageColumn(
                parcel.LogicalColumn,
                placement.LotColumn);
            placement.FrontageColumns = checked(
                placement.LotWidth * ParcelGrid.TilesPerStandardLot);
            placement.DepthRows = BuildingReservation.RequiredDepthRows;
            placement.BaseFrontageColumns = BuildingReservation.MinimumFrontageColumns;
            placement.LeftExpansionColumns = 0;
            placement.RightExpansionColumns =
                placement.FrontageColumns - placement.BaseFrontageColumns;
        }

        save.Version = 25;
        return save;
    }

    /// <summary>
    /// Replaces the former unitId→3×3 lot derivation with explicit compact
    /// resource cells. Existing resources are deterministically reflowed around
    /// buildings, corridors and the founder's central arrival cell.
    /// </summary>
    public static WorldSave MigrateV25ToV26(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 25)
        {
            throw new InvalidOperationException(
                $"MigrateV25ToV26 expects version 25 but found {save.Version}.");
        }

        int seed = save.Citizens
            .OrderBy(citizen => citizen.Id)
            .Select(citizen => citizen.AppearanceSeed)
            .FirstOrDefault();
        var occupiedByParcel = new Dictionary<int, HashSet<NaturalResourceUnitPosition>>();
        foreach (NaturalResourcePatchSave patch in save.NaturalResourcePatches.OrderBy(p => p.Id))
        {
            IReadOnlyList<NaturalResourceUnitPosition>? allocated = null;
            ParcelSave? selectedParcel = null;
            foreach (ParcelSave parcel in save.Parcels
                         .Where(candidate => candidate.IsUnlocked)
                         .OrderBy(candidate => NaturalResourceLayoutPlanner.ParcelScore(
                             seed,
                             patch.Id,
                             new ParcelId(candidate.Id))))
            {
                if (!occupiedByParcel.TryGetValue(
                        parcel.Id,
                        out HashSet<NaturalResourceUnitPosition>? unavailable))
                {
                    unavailable = new HashSet<NaturalResourceUnitPosition>();
                    occupiedByParcel.Add(parcel.Id, unavailable);
                }
                var attemptUnavailable = new HashSet<NaturalResourceUnitPosition>(unavailable);
                if (parcel.LogicalColumn == FoundingLayout.InitialParcelColumn
                    && parcel.LogicalRow == FoundingLayout.InitialParcelRow)
                {
                    attemptUnavailable.Add(FoundingLayout.FounderLocalPosition);
                }
                AddPersistedReservationCells(save, parcel, attemptUnavailable);
                allocated = NaturalResourceLayoutPlanner.TryAllocate(
                    patch.UnitReserves.Count,
                    seed,
                    patch.Id,
                    attemptUnavailable);
                if (allocated is null) continue;
                selectedParcel = parcel;
                foreach (NaturalResourceUnitPosition position in allocated)
                {
                    unavailable.Add(position);
                }
                break;
            }
            if (allocated is null || selectedParcel is null)
            {
                throw new InvalidOperationException(
                    $"No compact cells are available while migrating resource patch {patch.Id}.");
            }
            patch.ParcelId = selectedParcel.Id;
            patch.UnitPositions = allocated.Select(position =>
                new NaturalResourceUnitPositionSave
                {
                    RowWithinParcel = position.RowWithinParcel,
                    FrontageColumnWithinParcel = position.FrontageColumnWithinParcel,
                }).ToList();
        }
        save.Version = 26;
        return save;
    }

    public static WorldSave MigrateV26ToV27(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 26)
        {
            throw new InvalidOperationException(
                $"MigrateV26ToV27 expects version 26 but found {save.Version}.");
        }
        save.ResourceOpportunities ??= new List<ResourceOpportunitySave>();
        if (save.Citizens.Count > 0)
        {
            AddMigratedResourceOpportunity(
                save,
                1,
                ResourceOpportunityKind.NearbyFoodForage);
            AddMigratedResourceOpportunity(
                save,
                2,
                ResourceOpportunityKind.FallenWoodSearch);
        }
        save.Version = 27;
        return save;
    }

    public static WorldSave MigrateV27ToV28(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 27)
        {
            throw new InvalidOperationException(
                $"MigrateV27ToV28 expects version 27 but found {save.Version}.");
        }
        save.Tools ??= new List<string>();
        save.Version = 28;
        return save;
    }

    public static WorldSave MigrateV28ToV29(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 28)
        {
            throw new InvalidOperationException(
                $"MigrateV28ToV29 expects version 28 but found {save.Version}.");
        }

        foreach (CitizenSave citizen in save.Citizens)
        {
            if (!string.Equals(
                    citizen.Origin,
                    CitizenOriginSaveIds.AstralFounderId,
                    StringComparison.OrdinalIgnoreCase)
                || citizen.Profile is not { } profile)
            {
                continue;
            }

            profile.ElementalAffinity = NormalizeAffinityForV29(profile.ElementalAffinity);
            if (profile.CubeProfile is null)
            {
                FounderCubeProfile cube = CubeScoring.ComputeCubeVertex(new LineageId(profile.Lineage));
                profile.CubeProfile = new FounderCubeProfileSave
                {
                    Body = cube.Body,
                    Bond = cube.Bond,
                    Stability = cube.Stability,
                    Impulse = cube.Impulse,
                    Domain = cube.Domain,
                    Reach = cube.Reach,
                };
            }
            profile.NarrativeMemory ??= new FounderNarrativeMemorySave();
        }

        save.Version = 29;
        return save;
    }

    /// <summary>
    /// Adds the authored first night, already concluded.
    ///
    /// A migrated city has been played: it may already have a Shelter, a Farm
    /// and a Town Hall. Starting the sequence there would ask it to complete
    /// Campfire and Bedroll milestones it passed long ago — or, on a city whose
    /// Founding Site is gone, milestones it can never satisfy again — and would
    /// hold the calendar for a night that never ends. A save with no founder yet
    /// legitimately keeps no night at all: <see cref="CityWorld.TryCreateHero"/>
    /// opens one when the founder manifests.
    /// </summary>
    public static WorldSave MigrateV30ToV31(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 30)
        {
            throw new InvalidOperationException(
                $"MigrateV30ToV31 expects version 30 but found {save.Version}.");
        }

        if (save.Citizens.Count > 0)
        {
            save.FirstNight ??= new FirstNightSave
            {
                Stage = FirstNightStageSaveIds.ConcludedId,
                CurrentDialogueNodeId = null,
                StartedAtTick = 0,
                ConcludedAtTick = Math.Max(0, save.CurrentTick),
            };
        }

        save.Version = 31;
        return save;
    }

    /// <summary>
    /// Renames the third cube face from <c>Mastery</c> to <c>Domain</c> on
    /// disk. The canonical field is now <c>Domain</c>; the legacy
    /// <c>Mastery</c> key is preserved as a nullable bridge
    /// (<see cref="FounderCubeProfileSave.Mastery"/>) for exactly one schema
    /// bump so a v31 save keeps its founder's cube. Anything written by the
    /// new code never populates the bridge; once this migration runs the
    /// bridge is cleared and the round-trip writes only the canonical key.
    /// </summary>
    public static WorldSave MigrateV31ToV32(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 31)
        {
            throw new InvalidOperationException(
                $"MigrateV31ToV32 expects version 31 but found {save.Version}.");
        }
#pragma warning disable CS0618 // Reading the legacy bridge exactly once per save.
        foreach (CitizenSave citizen in save.Citizens)
        {
            if (citizen?.Profile?.CubeProfile is not { } cube) continue;
            if (cube.Mastery is int legacy)
            {
                cube.Domain = legacy;
                cube.Mastery = null;
            }
        }
#pragma warning restore CS0618
        save.Version = 32;
        return save;
    }

    public static WorldSave MigrateV32ToV33(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 32)
        {
            throw new InvalidOperationException(
                $"MigrateV32ToV33 expects version 32 but found {save.Version}.");
        }
        CitizenSave? principalFounder = save.Citizens.FirstOrDefault(citizen =>
                citizen.Id == 1
                && citizen.Roles.Any(role => role.Id == RoleId.Hero.Value))
            ?? save.Citizens.FirstOrDefault(citizen =>
                citizen.Roles.Any(role => role.Id == RoleId.Hero.Value));
        foreach (ExpeditionSave expedition in save.Expeditions)
        {
            expedition.HasCombatSession = false;
            expedition.CombatStepsAdvanced = 0;
            expedition.CombatCommands = new List<CombatSessionCommandSave>();

            bool isActiveFounderSpiritTrail = string.Equals(
                    expedition.Status,
                    ExpeditionStatusSaveIds.ActiveId,
                    StringComparison.OrdinalIgnoreCase)
                && string.Equals(
                    expedition.ResourceOpportunityKind,
                    ResourceOpportunityKindSaveIds.SpiritTrailSearchId,
                    StringComparison.OrdinalIgnoreCase)
                && principalFounder is not null
                && expedition.MemberCitizenIds.Count == 1
                && expedition.MemberCitizenIds[0] == principalFounder.Id
                && (string.Equals(
                        expedition.Phase,
                        ExpeditionPhaseSaveIds.OutboundId,
                        StringComparison.OrdinalIgnoreCase)
                    || (string.Equals(
                            expedition.Phase,
                            ExpeditionPhaseSaveIds.EncounterId,
                            StringComparison.OrdinalIgnoreCase)
                        && string.IsNullOrEmpty(expedition.EncounterOutcome)));
            if (!isActiveFounderSpiritTrail) continue;

            CitizenSave? founder = principalFounder;
            if (founder is null)
            {
                continue;
            }
            founder.EquipmentLoadout ??= new EquipmentLoadoutSave();
            if (founder.EquipmentLoadout.Weapon is null)
            {
                WeaponChannelProfile weapon =
                    ExpeditionCombatSessionFactory.OpeningBaselineFor(
                        new ExpeditionId(expedition.Id),
                        expedition.StartTick);
                founder.EquipmentLoadout.Weapon = new WeaponChannelProfileSave
                {
                    Family = WeaponFamilySaveIds.ToId(weapon.Family),
                    PhysicalTransfer = weapon.PhysicalTransfer,
                    ElementalResonance = weapon.ElementalResonance,
                };
            }
            if (string.Equals(
                    expedition.Phase,
                    ExpeditionPhaseSaveIds.EncounterId,
                    StringComparison.OrdinalIgnoreCase)
                && string.IsNullOrEmpty(expedition.EncounterOutcome))
            {
                // V32 resolved encounters atomically and therefore had no
                // partial combat state to preserve. A defensively persisted
                // unresolved boundary starts the new deterministic session
                // at step zero instead of becoming stuck after migration.
                expedition.HasCombatSession = true;
            }
        }
        save.Version = 33;
        return save;
    }

    /// <summary>
    /// Replaces the active opening trail's legacy resource conversion with the
    /// v34 causal route. Reservations only reduced availability, so removing the
    /// matching reservation restores access without depositing or consuming any
    /// resource. The deterministic combat baseline reproduces from expedition
    /// identity after the synthetic weapon is removed from the Founder loadout.
    /// Completed v33 trails remain historical facts: already deposited resources
    /// cannot be inferred and clawed back safely.
    /// </summary>
    public static WorldSave MigrateV33ToV34(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 33)
        {
            throw new InvalidOperationException(
                $"MigrateV33ToV34 expects version 33 but found {save.Version}.");
        }

        CitizenSave? principalFounder = save.Citizens.FirstOrDefault(citizen =>
                citizen.Id == 1
                && citizen.Roles.Any(role => role.Id == RoleId.Hero.Value))
            ?? save.Citizens.FirstOrDefault(citizen =>
                citizen.Roles.Any(role => role.Id == RoleId.Hero.Value));

        foreach (ExpeditionSave expedition in save.Expeditions)
        {
            expedition.CombatRulesVersion = expedition.HasCombatSession
                ? ExpeditionCombatSessionFactory.LegacyRulesVersion
                : ExpeditionCombatSessionFactory.CurrentRulesVersion;
            bool isSpiritTrail = string.Equals(
                expedition.ResourceOpportunityKind,
                ResourceOpportunityKindSaveIds.SpiritTrailSearchId,
                StringComparison.OrdinalIgnoreCase);
            if (!isSpiritTrail) continue;

            if (principalFounder?.EquipmentLoadout?.Weapon is { } savedWeapon)
            {
                WeaponChannelProfile baseline =
                    ExpeditionCombatSessionFactory.OpeningBaselineFor(
                        new ExpeditionId(expedition.Id),
                        expedition.StartTick);
                if (string.Equals(
                        savedWeapon.Family,
                        WeaponFamilySaveIds.ToId(baseline.Family),
                        StringComparison.OrdinalIgnoreCase)
                    && savedWeapon.PhysicalTransfer == baseline.PhysicalTransfer
                    && savedWeapon.ElementalResonance == baseline.ElementalResonance)
                {
                    principalFounder.EquipmentLoadout.Weapon = null;
                }
            }

            if (!string.Equals(
                expedition.Status,
                ExpeditionStatusSaveIds.ActiveId,
                StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (expedition.ReservationId is int reservationId)
            {
                save.ResourceReservations.RemoveAll(reservation =>
                    reservation.Id == reservationId
                    && string.Equals(
                        reservation.OwnerKind,
                        ResourceReservationOwnerKindSaveIds.ToId(ResourceReservationOwnerKind.Expedition),
                        StringComparison.OrdinalIgnoreCase)
                    && reservation.OwnerEntityId == expedition.Id);
            }
            expedition.SupplyResource = null;
            expedition.SupplyAmount = 0;
            expedition.ReservationId = null;
            expedition.RewardKind = ExpeditionRewardKindSaveIds.DiscoveryId;
            expedition.RewardResource = null;
            expedition.RewardAmount = 0;
            expedition.SetbackReturn = 0;
            expedition.PartialReturn = 0;
            expedition.CarryCapacity = 0;
            expedition.EndTick = checked(
                expedition.StartTick + ExpeditionTiming.SpiritTrailDurationTicks);

            bool retreatTriggered = string.Equals(
                    expedition.RetreatPosture,
                    ExpeditionRetreatPostureSaveIds.ToId(ExpeditionRetreatPosture.RetreatAfterSetback),
                    StringComparison.OrdinalIgnoreCase)
                && string.Equals(
                    expedition.EncounterOutcome,
                    ExpeditionEncounterOutcomeSaveIds.ToId(ExpeditionEncounterOutcome.Setback),
                    StringComparison.OrdinalIgnoreCase);
            if (!retreatTriggered
                && string.Equals(
                    expedition.Phase,
                    ExpeditionPhaseSaveIds.ToId(ExpeditionPhase.Returning),
                    StringComparison.OrdinalIgnoreCase))
            {
                expedition.ObjectiveReachedAtTick = Math.Clamp(
                    save.CurrentTick,
                    expedition.StartTick,
                    expedition.EndTick);
            }
        }

        save.Version = 34;
        return save;
    }

    /// <summary>
    /// v34 → v35 migration introduced in issue #26. Founder weapons
    /// gain an item-backed identity so the inventory/equipment seam
    /// has a real anchor. The pre-existing
    /// <see cref="EquipmentLoadoutSave.Weapon"/> migrates into a
    /// single <see cref="WeaponItemInstanceSave"/> with a fresh
    /// <see cref="Domain.ItemInstanceId"/>. Founders without a real
    /// weapon keep <c>null</c> equipment — the legacy
    /// <c>OpeningBaselineFor</c> path is reserved for them — because
    /// no save should invent a weapon the player never chose.
    /// </summary>
    /// <summary>
    /// v35 → v36. Records the tick a hosted prospect arrived on.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A prospect's profile is regenerated on load rather than stored, and the
    /// generator now draws them from the founder, the arrival tick and the
    /// citizen id together — previously it was the citizen id alone, which is
    /// always 2 for a city's first migrant and so produced the same person in
    /// every playthrough.
    /// </para>
    /// <para>
    /// A v35 save never recorded that tick and it cannot be recovered: nothing
    /// else in the snapshot says when the Town Hall took the prospect in. The
    /// migration therefore leaves it null, and the applier regenerates against
    /// tick zero. The consequence is bounded and worth naming: a save whose
    /// prospect had not yet been accepted may show a different person after
    /// loading. An accepted migrant is a real citizen with stored data and is
    /// not touched, and a save with no pending prospect is unaffected entirely.
    /// Inventing a plausible tick here would be worse — it would silently claim
    /// to have restored the same person while restoring a different one.
    /// </para>
    /// </remarks>
    /// <summary>
    /// v37 — an expedition's return can move, so it carries the estimate it was
    /// dispatched with and the ledger of what changed it.
    /// </summary>
    /// <remarks>
    /// A v36 expedition could not be delayed or hurried, so its arrival <em>was</em>
    /// its estimate: copying <c>EndTick</c> across loses nothing and leaves the
    /// delta at zero, which is the truth for a journey that never had events.
    /// </remarks>
    /// <summary>
    /// v37 → v38. An expedition becomes a position walking a distance instead of a
    /// clock interpolating one, so every in-flight journey is given the position it
    /// was already standing at.
    /// </summary>
    /// <remarks>
    /// The reconstruction has to happen, and it has to happen here. A v37 save
    /// stored no position at all — it was recomputed from fractions of the
    /// expedition's duration every time anyone asked — so a migration that wrote
    /// nothing would put every party in flight back at the city gate. The
    /// arithmetic is not duplicated: <c>ExpeditionTiming.LegacyPositionAt</c> is the
    /// old formula itself, called once from here, and it goes away when v37 support
    /// does.
    /// </remarks>
    public static WorldSave MigrateV37ToV38(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 37)
        {
            throw new InvalidOperationException(
                $"MigrateV37ToV38 expects version 37 but found {save.Version}.");
        }
        foreach (ExpeditionSave expedition in save.Expeditions)
        {
            _ = ExpeditionPhaseSaveIds.TryParse(expedition.Phase, out ExpeditionPhase phase);
            bool retreating = phase == ExpeditionPhase.Retreating;
            bool homeward = retreating || phase == ExpeditionPhase.Returning;
            int charged = expedition.TimeEvents.Sum(entry => entry.Ticks);
            int travelDuration = (expedition.EstimatedEndTick != 0
                ? expedition.EstimatedEndTick
                : expedition.EndTick) - expedition.StartTick;

            expedition.PositionX = ExpeditionTiming.LegacyPositionAt(
                expedition.StartTick,
                save.CurrentTick,
                charged,
                travelDuration,
                isSpiritTrail: string.Equals(
                    expedition.ResourceOpportunityKind,
                    nameof(ResourceOpportunityKind.SpiritTrailSearch),
                    StringComparison.OrdinalIgnoreCase),
                phase,
                retreatTriggered: retreating);
            expedition.HasTurnedAround = homeward;
            // The depth reached is only knowable for a party already walking back,
            // and for those it is where the old model turned them around.
            expedition.TurnaroundPositionX = homeward ? expedition.PositionX : null;
        }
        save.Version = 38;
        return save;
    }

    /// <summary>
    /// v40 → v41. The ConditionFactor stops being persisted beside its own causes.
    /// </summary>
    /// <remarks>
    /// Nothing to reconstruct and nothing lost: the factor is derived from health, stamina
    /// and a carried wound, all of which are kept. What is dropped is the stored copy, which
    /// was a second authority — nothing recomputed it, so a save written before a rule
    /// changed loaded with a factor its own causes no longer produce, and that had already
    /// happened once (<c>DEC-0018</c>). An older save that still carries the property on
    /// disk simply has it ignored on read.
    /// </remarks>
    /// <summary>
    /// v42 → v43. A source has a place, and a gathering objective demands it.
    /// </summary>
    /// <remarks>
    /// Every source a v42 city knew about is near country, and that is not a compromise:
    /// the two it starts with are the ground by the gate, and a discovered one had no
    /// place to record because nothing recorded one. Zero is therefore the truth for all
    /// of them, and an in-flight party keeps gathering exactly where it already was.
    /// Back-filling a plausible depth would move sources the player has already seen.
    /// </remarks>
    /// <summary>
    /// v43 → v44. The city remembers whether it has already met its first neighbour.
    /// </summary>
    /// <remarks>
    /// A city that already has more than one citizen is plainly past the milestone, so it is
    /// stamped as met at the tick the save was written — not back-dated to a journey nobody
    /// recorded. A city still alone has not met anyone, and null is the truth. Writing null
    /// for everyone would have handed an established city a free neighbour on its next
    /// sortie.
    /// </remarks>
    /// <summary>
    /// v45 — decisions become city state. The founder's onboarding answers were
    /// already being collected and persisted inside
    /// <c>CitizenProfileSave.NarrativeMemory</c>, where nothing could read them,
    /// so the step inherits them instead of starting empty: the data exists, and
    /// a migration moving where it lives is exactly the right place to say so.
    /// A city that never answered anything migrates to an empty ledger, which is
    /// a valid city and not a lossy one.
    /// </summary>
    public static WorldSave MigrateV44ToV45(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 44)
        {
            throw new InvalidOperationException(
                $"MigrateV44ToV45 expects version 44 but found {save.Version}.");
        }
        save.Decisions ??= new List<DecisionRecordSave>();
        if (save.Decisions.Count == 0)
        {
            foreach (CitizenSave citizen in save.Citizens)
            {
                List<string>? answers = citizen?.Profile?.NarrativeMemory?.AnswerIds;
                if (answers is null) continue;
                foreach (string entry in answers)
                {
                    if (string.IsNullOrWhiteSpace(entry)) continue;
                    int separator = entry.IndexOf(':');
                    if (separator <= 0 || separator == entry.Length - 1) continue;
                    save.Decisions.Add(new DecisionRecordSave
                    {
                        ConversationId = "founder.onboarding",
                        DecisionId = entry.Substring(0, separator),
                        AnswerId = entry.Substring(separator + 1),
                        // The answers were given before the city had a clock the
                        // player could see, so tick 0 is the honest stamp rather
                        // than the moment the save happened to be migrated.
                        Tick = 0,
                    });
                }
            }
        }
        save.Version = 45;
        return save;
    }

    public static WorldSave MigrateV43ToV44(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 43)
        {
            throw new InvalidOperationException(
                $"MigrateV43ToV44 expects version 43 but found {save.Version}.");
        }
        save.FirstCitizenMetAtTick = save.Citizens.Count > 1 ? save.CurrentTick : null;
        save.Version = 44;
        return save;
    }

    public static WorldSave MigrateV42ToV43(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 42)
        {
            throw new InvalidOperationException(
                $"MigrateV42ToV43 expects version 42 but found {save.Version}.");
        }
        foreach (ResourceOpportunitySave opportunity in save.ResourceOpportunities)
        {
            opportunity.DistancePx = 0;
        }
        foreach (ExpeditionSave expedition in save.Expeditions)
        {
            expedition.ObjectiveFoundBeyondPx = 0;
        }
        save.Version = 43;
        return save;
    }

    /// <summary>
    /// v41 → v42. Food is charged by the jornada, so an expedition carries provisions
    /// instead of meeting a supply requirement.
    /// </summary>
    /// <remarks>
    /// A party in flight when the save was written was holding whatever its route
    /// demanded to be dispatched — a unit of Branches for a food forage, which was
    /// never food and was never going to be eaten. There is no honest way to turn that
    /// into provisions, so the hold goes back to the store it came from and the party
    /// keeps walking on the jornada it already ate at home. It will turn for home at
    /// the next daybreak, which is what a party with empty packs does under the new
    /// rule; inventing rations it was never given would be the only worse answer.
    /// </remarks>
    public static WorldSave MigrateV41ToV42(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 41)
        {
            throw new InvalidOperationException(
                $"MigrateV41ToV42 expects version 41 but found {save.Version}.");
        }
        foreach (ExpeditionSave expedition in save.Expeditions)
        {
            if (expedition.ReservationId is int reservationId)
            {
                save.ResourceReservations.RemoveAll(
                    reservation => reservation.Id == reservationId);
            }
            expedition.ReservationId = null;
            expedition.SupplyResource = null;
            expedition.SupplyAmount = 0;
            expedition.RationsEaten = 0;
        }
        save.Version = 42;
        return save;
    }

    public static WorldSave MigrateV40ToV41(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 40)
        {
            throw new InvalidOperationException(
                $"MigrateV40ToV41 expects version 40 but found {save.Version}.");
        }
        save.Version = 41;
        return save;
    }

    /// <summary>
    /// v39 → v40. Gathering becomes an activity with a duration.
    /// </summary>
    /// <remarks>
    /// Nothing to reconstruct, and this time the absence is the truth rather than a
    /// compromise: before this version there was no such thing as a gather in progress.
    /// It happened inside a single tick, in the presentation layer, so a v39 save could
    /// not have been holding one. An empty list is exactly what that city had.
    /// </remarks>
    public static WorldSave MigrateV39ToV40(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 39)
        {
            throw new InvalidOperationException(
                $"MigrateV39ToV40 expects version 39 but found {save.Version}.");
        }
        save.Version = 40;
        return save;
    }

    /// <summary>
    /// v38 → v39. The EG-0 measurement starts booking the expedition loop.
    /// </summary>
    /// <remarks>
    /// Nothing to reconstruct, and reconstructing would be the mistake. Every new
    /// counter is observational — no rule reads one — so a pre-v39 city restores them
    /// at zero, which is the honest statement that its finished sorties happened
    /// before anyone was counting. Back-filling plausible depths and turn reasons
    /// would corrupt exactly the dataset the counters exist to gather, and the report
    /// says out loud when <c>SortiesMeasured</c> trails <c>ExpeditionsDispatched</c>
    /// so a reader does not go looking for the missing sorties.
    /// </remarks>
    public static WorldSave MigrateV38ToV39(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 38)
        {
            throw new InvalidOperationException(
                $"MigrateV38ToV39 expects version 38 but found {save.Version}.");
        }
        save.Version = 39;
        return save;
    }

    public static WorldSave MigrateV36ToV37(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 36)
        {
            throw new InvalidOperationException(
                $"MigrateV36ToV37 expects version 36 but found {save.Version}.");
        }
        foreach (ExpeditionSave expedition in save.Expeditions)
        {
            expedition.EstimatedEndTick = expedition.EndTick;
            expedition.TimeEvents = new List<ExpeditionTimeEventSave>();
            expedition.EncounterStartedAtTick = null;
        }
        save.Version = 37;
        return save;
    }

    public static WorldSave MigrateV35ToV36(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 35)
        {
            throw new InvalidOperationException(
                $"MigrateV35ToV36 expects version 35 but found {save.Version}.");
        }
        save.PendingProspectArrivalTick = null;
        save.Version = 36;
        return save;
    }

    public static WorldSave MigrateV34ToV35(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 34)
        {
            throw new InvalidOperationException(
                $"MigrateV34ToV35 expects version 34 but found {save.Version}.");
        }
        foreach (CitizenSave citizen in save.Citizens)
        {
            PersonalEquipmentSave equipment = citizen.PersonalEquipment ?? new PersonalEquipmentSave();
            WeaponChannelProfileSave? weapon = citizen.EquipmentLoadout?.Weapon;
            if (weapon is null)
            {
                citizen.PersonalEquipment = equipment;
                continue;
            }
            var item = new WeaponItemInstanceSave
            {
                Id = Domain.ItemInstanceId.NewId().PersistenceLabel,
                Family = weapon.Family,
                Channels = weapon,
                Origin = (int)Domain.WeaponOrigin.FounderMaterialization,
            };
            equipment.Weapons.Add(item);
            equipment.EquippedWeaponId = item.Id;
            citizen.PersonalEquipment = equipment;
        }
        save.Version = 35;
        return save;
    }

    public static WorldSave MigrateV29ToV30(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 29)
        {
            throw new InvalidOperationException(
                $"MigrateV29ToV30 expects version 29 but found {save.Version}.");
        }

        StatisticsBalanceConfig balance = StatisticsBalanceConfig.Default;
        var defenseCalculator = new DefensiveStatisticsCalculator(balance);
        var neutralContext = new StatCalculationContext(
            balance.MinimumSkillLevel,
            balance.NeutralConditionFactor,
            balance.NeutralCitySupportFactor,
            balance);
        foreach (CitizenSave citizen in save.Citizens)
        {
            CitizenProfileSave profile = citizen.Profile
                ?? throw new InvalidOperationException($"Citizen {citizen.Id}: profile is missing during v30 migration.");
            profile.ElementalAffinity = NormalizeAffinityForV29(profile.ElementalAffinity);
            if (profile.CubeProfile is null)
            {
                FounderCubeProfile fallback = CubeScoring.ComputeCubeVertex(new LineageId(profile.Lineage));
                profile.CubeProfile = CaptureCubeProfile(fallback);
            }

            citizen.WeaponCompetencies ??= new List<WeaponCompetencySave>();
            citizen.EquipmentLoadout ??= new EquipmentLoadoutSave();
            if (citizen.CurrentHealthAndCondition is null)
            {
                if (!string.IsNullOrWhiteSpace(citizen.WoundSeverity))
                {
                    citizen.CurrentHealthAndCondition = new CurrentHealthAndConditionSave();
                    continue;
                }
                FounderCubeProfileSave savedCube = profile.CubeProfile;
                // v29→v30 runs before v31→v32 in the migration chain, so a
                // legacy save still carries the cube under the bridge field
                // (`Mastery`). The bridge is nullable and the canonical field
                // has its real value once the rename is in effect, so a
                // null-coalesce reads whichever holds the data on disk.
#pragma warning disable CS0618
                int domain = savedCube.Mastery ?? savedCube.Domain;
#pragma warning restore CS0618
                var cube = new FounderCubeProfile(
                    savedCube.Body,
                    savedCube.Bond,
                    savedCube.Stability,
                    savedCube.Impulse,
                    domain,
                    savedCube.Reach);
                EquipmentLoadout loadout = RestoreEquipmentLoadout(citizen.EquipmentLoadout);
                double maxHealth = defenseCalculator.Calculate(cube, loadout, neutralContext).MaxHealth.Value;
                citizen.CurrentHealthAndCondition = new CurrentHealthAndConditionSave
                {
                    CurrentHealth = maxHealth,
                };
            }
        }

        save.Version = 30;
        return save;
    }

    private static string NormalizeAffinityForV29(string? value) =>
        string.IsNullOrWhiteSpace(value)
            || string.Equals(value, "none", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "neutral", StringComparison.OrdinalIgnoreCase)
                ? ElementalAffinityIdSaveIds.ToId(ElementalAffinityId.Silence)
                : value.ToLowerInvariant();

    private static void AddMigratedResourceOpportunity(
        WorldSave save,
        int id,
        ResourceOpportunityKind kind)
    {
        if (save.ResourceOpportunities.Any(opportunity => opportunity.Id == id)) return;
        save.ResourceOpportunities.Add(new ResourceOpportunitySave
        {
            Id = id,
            Kind = kind.ToString(),
            State = ResourceOpportunityStateSaveIds.AvailableId,
        });
    }

    private static void AddPersistedReservationCells(
        WorldSave save,
        ParcelSave parcel,
        HashSet<NaturalResourceUnitPosition> unavailable)
    {
        int parcelStart = parcel.LogicalColumn * ParcelGrid.FrontageColumnsPerParcel;
        foreach (ParcelPlacementSave placement in save.ParcelPlacements)
        {
            if (placement.RowId / ParcelGrid.ConstructionRowsPerParcel != parcel.LogicalRow)
            {
                continue;
            }
            for (int column = placement.StartColumn;
                 column < placement.StartColumn + placement.FrontageColumns;
                 column++)
            {
                int localColumn = column - parcelStart;
                if (localColumn >= 0 && localColumn < ParcelGrid.FrontageColumnsPerParcel)
                {
                    unavailable.Add(new NaturalResourceUnitPosition(
                        placement.RowId % ParcelGrid.ConstructionRowsPerParcel,
                        localColumn));
                }
            }
        }
        foreach (CorridorReservationSave corridor in save.CorridorReservations)
        {
            if (corridor.RowId / ParcelGrid.ConstructionRowsPerParcel != parcel.LogicalRow)
            {
                continue;
            }
            for (int column = corridor.StartColumn;
                 column < corridor.StartColumn + corridor.FrontageColumns;
                 column++)
            {
                int localColumn = column - parcelStart;
                if (localColumn >= 0 && localColumn < ParcelGrid.FrontageColumnsPerParcel)
                {
                    unavailable.Add(new NaturalResourceUnitPosition(
                        corridor.RowId % ParcelGrid.ConstructionRowsPerParcel,
                        localColumn));
                }
            }
        }
    }

    public static WorldSave MigrateV18ToV19(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 18)
        {
            throw new InvalidOperationException(
                $"MigrateV18ToV19 expects version 18 but found {save.Version}.");
        }
        foreach (CitizenSave citizen in save.Citizens)
        {
            citizen.WoundSeverity = null;
            citizen.WoundOriginatingEventId = null;
            citizen.WoundRecoveryTicksRemaining = 0;
        }
        foreach (ParcelSave parcel in save.Parcels)
        {
            parcel.TerritoryState = parcel.IsUnlocked
                ? ParcelTerritoryStateSaveIds.AvailableId
                : ParcelTerritoryStateSaveIds.LockedId;
        }
        if (save.Parcels.All(parcel => parcel.IsUnlocked))
        {
            int targetId = save.Parcels.Count == 0
                ? 1
                : save.Parcels.Max(parcel => parcel.Id) + 1;
            int targetColumn = save.Parcels.Count == 0
                ? 0
                : save.Parcels.Max(parcel => parcel.LogicalColumn) + 1;
            save.Parcels.Add(new ParcelSave
            {
                Id = targetId,
                LogicalColumn = targetColumn,
                LogicalRow = 0,
                IsUnlocked = false,
                TerritoryState = ParcelTerritoryStateSaveIds.LockedId,
            });
        }
        int? firstTargetParcelId = save.Parcels
            .Where(parcel => !parcel.IsUnlocked)
            .OrderBy(parcel => parcel.LogicalRow)
            .ThenBy(parcel => parcel.LogicalColumn)
            .Select(parcel => (int?)parcel.Id)
            .FirstOrDefault();
        foreach (ExpeditionSave expedition in save.Expeditions)
        {
            if (string.Equals(
                expedition.RewardKind,
                ExpeditionRewardKindSaveIds.SuppliesId,
                StringComparison.OrdinalIgnoreCase))
            {
                expedition.TargetParcelId = firstTargetParcelId;
            }
        }
        save.Version = 19;
        return save;
    }

    public static WorldSave MigrateV10ToV11(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.Version != 10)
        {
            throw new InvalidOperationException(
                $"MigrateV10ToV11 expects version 10 but found {save.Version}.");
        }
        save.CityInventory ??= new Dictionary<string, int>();
        int wood = 0;
        foreach (BuildingSave building in save.Buildings)
        {
            if (!string.Equals(
                building.Kind,
                BuildingKindSaveIds.ForestId,
                StringComparison.OrdinalIgnoreCase)
                || building.Stock <= 0)
            {
                continue;
            }
            wood = checked(wood + building.Stock);
            building.Stock = 0;
        }
        if (wood > 0)
        {
            save.CityInventory.TryGetValue(ResourceTypeSaveIds.WoodId, out int existing);
            save.CityInventory[ResourceTypeSaveIds.WoodId] = checked(existing + wood);
        }
        save.Version = 11;
        return save;
    }

    public static WorldSave MigrateV11ToV12(WorldSave save)
    {
        if (save.Version != 11)
        {
            throw new InvalidOperationException(
                $"MigrateV11ToV12 expects version 11 but found {save.Version}.");
        }
        foreach (CitizenSave citizen in save.Citizens)
        {
            citizen.AppearanceVariant = string.IsNullOrEmpty(citizen.AppearanceVariant)
                ? AppearanceVariantId.Standard.Value
                : citizen.AppearanceVariant;
        }
        save.Version = 12;
        return save;
    }

    public static WorldSave MigrateV12ToV13(WorldSave save)
    {
        if (save.Version != 12)
        {
            throw new InvalidOperationException(
                $"MigrateV12ToV13 expects version 12 but found {save.Version}.");
        }
        save.Expeditions ??= new List<ExpeditionSave>();
        save.Version = 13;
        return save;
    }
}
