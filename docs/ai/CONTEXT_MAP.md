# Context map

> Per-skill deep cards. Load only the route that matches your task; do
> not load the whole file. Reading existing state does not activate a
> domain skill — see
> [`DOMAIN_CONSULTATION.md`](DOMAIN_CONSULTATION.md).
>
> Agent → skill inference lives in
> [`AGENT_DISPATCH.md`](AGENT_DISPATCH.md). Workflow mode
> (`SURGICAL` / `FEATURE` / `RELEASE`) and risk tier
> (`LOW` / `MEDIUM` / `HIGH`) live in
> [`WORKFLOW_MODES.md`](WORKFLOW_MODES.md) and
> [`RISK_MODEL.md`](RISK_MODEL.md). The documentation impact gate lives
> in [`DOCUMENTATION_IMPACT_GATE.md`](DOCUMENTATION_IMPACT_GATE.md).
>
> This file is the per-skill lookup once a route is matched. It is not
> the prompt → agent inference layer; that is `AGENT_DISPATCH.md`.

Skill ids resolve to `.agents/skills/<id>/SKILL.md`.
Agent ids resolve to `.agents/agents/<id>/AGENT.md`.

The local capability adapter layer — `godot-dotnet`,
`godot-presentation`, `godot-persistence`, `dotnet-testing`,
`dotnet-diagnostics`, and `repo-navigation` — is loaded by the agent
whose task names a Godot 4 engine API, a `.NET` test, a diagnostics
question, or any symbol-retrieval question. The adapter layer never
duplicates a project-domain skill; project rules always come from
`technical-foundation` and the relevant domain skill. Engine API
specifics are delegated to the verified upstream provider installed
by `Install-GodotDotNetSkills.ps1`.

Those upstream engine skills (`godot-*` and the engine-neutral
disciplines, installed with `-Preset Full` and pinned in
`skills-lock.json`) reach a subagent in two bounded ways. Each
`AGENT.md` lists them under `## Preloaded engine skills` — copied into
the mirror's `skills:` frontmatter by `Sync-AgentContext.ps1`, so keep
it to one or two — and under `## On-demand engine skills`, which the
agent reads from `.claude/skills/<id>/SKILL.md` only when the listed
trigger fires. The same file's `## Model` section sets the mirror's
fallback `model:` (`sonnet` when absent), and `.claude/settings.json`
sets `CLAUDE_CODE_SUBAGENT_MODEL=sonnet` for the built-in subagents.
The model actually used is chosen per task, not per agent — see
[`WORKFLOW_MODES.md`](WORKFLOW_MODES.md) → "Model per task".

## How to use this file

1. **Find the row that matches the request.** If several match, the
   task is cross-domain — use `gameplay-integrator`.
2. **Read the primary skill in full.**
3. **Read a conditional skill only when its trigger applies.**
4. **Open the canonical docs the skill names, not the whole tree.**
5. **Inspect the code listed before proposing a change.**
6. **Apply the documentation impact gate** before touching any doc.

If no route matches, use `gameplay-integrator` and add the missing
route to this file as part of the change.

---

## Global defaults

`core-game-vision` is **not** loaded by default. Load it only when the
change alters **at least one** of: player decisions, gameplay meaning,
information availability, system purpose, fantasy, progression,
risk/reward, or player agency. The full trigger list lives in the
`core-game-vision` skill. See also
[`DOMAIN_CONSULTATION.md`](DOMAIN_CONSULTATION.md) — a UI panel reading
a snapshot does not activate `core-game-vision` just because the
player can perceive the result.

`technical-foundation` is required whenever persistence, offline
progression, determinism, or the domain/presentation boundary is
touched — regardless of which domain owns the feature.

---

## Onboarding and founder

### Onboarding
- **Primary agent:** `narrative-lore`
- **Required skills:** `narrative-lore`, `core-game-vision`
- **Conditional skills:** `citizens-rpg`, `lineages-and-cultures`, `presentation-experience`, `technical-foundation`
- **Canonical docs:** `docs/systems/onboarding-and-founder.md`, `docs/systems/kovari-cube.md`
- **Code:** `game/scripts/Domain/FounderNarrativeCatalog.cs`, `FounderNarrativeSession.cs`, `FounderNarrativeScorer.cs`, `FounderNarrativeModels.cs`, `game/scripts/AstralOnboardingView.cs`, `OnboardingView.cs`
- **Consult `citizens-rpg` when:** the produced profile, aptitudes, or competencies change.
- **Consult `lineages-and-cultures` when:** lineage is inferred, presented, or selected.
- **Consult `technical-foundation` when:** the profile shape is persisted.

### Founder
- **Primary agent:** `narrative-lore`
- **Required skills:** `narrative-lore`, `core-game-vision`
- **Conditional skills:** `citizens-rpg`, `city-simulation`, `technical-foundation`
- **Canonical docs:** `docs/systems/onboarding-and-founder.md`, `docs/systems/kovari-cube.md`
- **Code:** `game/scripts/FounderArrivalSequence.cs`, `game/scripts/Domain/HeroCreationRequest.cs`, `HeroCreationResult.cs`, `CitizenProfile.cs`
- **Hard rule:** the founder must not become a permanent global bonus. See `CROSS_DOMAIN_INVARIANTS.md` → Citizens.

### First night / fire spirit
- **Primary agent:** `narrative-lore`
- **Required skills:** `narrative-lore`, `core-game-vision`, `presentation-experience`
- **Conditional skills:** `city-simulation` (Founding Site modules and recipes), `lineages-and-cultures` (per-lineage reactions), `technical-foundation` (persistence seam, schema version)
- **Canonical docs:** `docs/systems/first-night.md`, `docs/history/decisions.md` → DEC-0014, `docs/ai/CROSS_DOMAIN_INVARIANTS.md` → First night
- **Code:** `game/scripts/Domain/FirstNightState.cs`, `FirstNightStage.cs`, `FirstNightRules.cs`, `FoundingSiteRules.cs`, `FireSpiritDialogueCatalog.cs`, `game/scenes/Components/DialogueBox.tscn`, `game/scripts/Ui/DialogueBox.cs`, `game/scripts/Ui/DialogueSpeakerNames.cs`, `FirstNightScene.cs`, `FireSpiritVisual.cs`, `FirstNightEmbers.cs`, `FirstNightContextCommentary.cs`, `CityWorldController.cs` (`FirstNightStageChanged` signal), `ExpeditionPanel.cs` (`RefreshObjectives`, the authored-objective branch), `ExpeditionPlanningSnapshot.cs` (`SpiritTrailUnlocked`), `game/locale/en.po` + `es.po` (`firstnight.*` keys)
- **Hard rule:** the route is strictly linear; variations per `LineageId` are textual reactions only, never route branches. `FirstNightState.CurrentDialogueNodeId` is the persistence seam; the async runner that could never honour it was removed (#94). Quantities come from `FoundingSiteRules.InputsFor`, never from a hardcoded msgid. The night advances on a closed dialogue node or a completed module, never on the clock.
- **Consult `city-simulation` when:** the campfire, bedroll, cache, or canopy recipes change — the night's quantities must follow.
- **Consult `lineages-and-cultures` when:** the per-lineage reaction copy changes or a new lineage is added.
- **Consult `technical-foundation` when:** the schema bump question returns, or the `SpiritDeparted` event needs to persist a new field.

### Tools and inventory
- **Primary agent:** _(none yet — populate when a route touches this surface)_
- **Required skills:** _(none yet)_
- **Conditional skills:** _(none yet)_
- **Canonical docs:** _(none yet)_
- **Code:** _(none yet)_
- **Note:** the route exists so a task about tools or inventory has a home, rather than becoming ad-hoc presentation code. Nothing is wired to it yet: an agent acting here fills in the primary / required / conditional sections first.

### Recruitment
- **Primary agent:** `citizens-rpg`
- **Required skills:** `citizens-rpg`, `core-game-vision`
- **Conditional skills:** `city-simulation`, `narrative-lore`, `lineages-and-cultures`, `technical-foundation`
- **Canonical docs:** `docs/systems/citizens.md`
- **Code:** `game/scripts/Domain/CitizenProspect.cs`, `CitizenOrigin.cs`, `game/scripts/MigrantPanel.cs`
- **Consult `city-simulation` when:** housing capacity, consumption, or production is affected.
- **Consult `narrative-lore` when:** there is dialogue, an origin story, or a historical event.
- **Consult `technical-foundation` when:** persistence changes, migrations are needed, or invariants change.

---

## Citizens

### Citizen
- **Primary agent:** `citizens-rpg`
- **Required skills:** `citizens-rpg`, `core-game-vision`
- **Conditional skills:** `technical-foundation`, `city-simulation`, `expeditions-territory`
- **Canonical docs:** `docs/systems/citizens.md`
- **Code:** `game/scripts/Domain/Citizen.cs`, `CitizenId.cs`, `CitizenCommitment.cs`, `CitizenCommitmentKind.cs`, `CitizenAvailabilityReason.cs`, `CitizenAssignmentService.cs`, `Availability.cs`
- **Single-writer:** `Citizen.cs` is a shared-area file. See `AGENT_COLLABORATION_PROTOCOL.md`.

### Professions
- **Primary agent:** `citizens-rpg`
- **Required skills:** `citizens-rpg`, `core-game-vision`
- **Conditional skills:** `lineages-and-cultures`, `city-simulation`, `narrative-lore`
- **Canonical docs:** `docs/systems/citizens.md` (twelve professional families, five competence layers)
- **Code:** `game/scripts/Domain/CompetencyId.cs`, `CompetencyEntry.cs`, `ProfessionFamilyId.cs`, `Role.cs`, `RoleId.cs`
- **Hard rule:** professions are accumulated state on `Citizen`, never a subclass.

### Heroes
- **Primary agent:** `citizens-rpg`
- **Required skills:** `citizens-rpg`, `core-game-vision`
- **Conditional skills:** `expeditions-territory`, `narrative-lore`
- **Canonical docs:** `docs/systems/citizens.md`
- **Code:** `game/scripts/Domain/Role.cs`, `RoleId.cs`, `Citizen.cs`
- **Hard rule:** hero is a rank/recognition on a citizen, not an entity.

### Injuries
- **Primary agent:** `citizens-rpg`
- **Required skills:** `citizens-rpg`, `core-game-vision`
- **Conditional skills:** `expeditions-territory`, `city-simulation`, `technical-foundation`
- **Canonical docs:** `docs/world/vision-and-pillars.md` (pillar 6), `docs/systems/expeditions.md`
- **Code:** `game/scripts/Domain/CitizenVitalStatus.cs`, `StaminaRules.cs`
- **Rule:** a wound is not depleted stamina. It caps usable stamina and blocks expeditions, but rest never cures it — see `docs/history/decisions.md` → DEC-0011.

### Recovery
- **Primary agent:** `citizens-rpg`
- **Required skills:** `citizens-rpg`, `core-game-vision`
- **Conditional skills:** `city-simulation`, `technical-foundation`, `presentation-experience`
- **Canonical docs:** `docs/world/vision-and-pillars.md` (no instant healing)
- **Code:** `game/scripts/Domain/CitizenVitalStatus.cs`, `Building.cs` (Basic Shelter), `CitizenNeedsRules.cs`
- **Consult `city-simulation` when:** recovery consumes beds, staff, food, or medicine.

---

## City

### Construction
- **Primary agent:** `city-simulation`
- **Required skills:** `city-simulation`, `core-game-vision`
- **Conditional skills:** `citizens-rpg`, `technical-foundation`, `presentation-experience`
- **Canonical docs:** `docs/systems/city-and-territory.md`
- **Code:** `game/scripts/Domain/ConstructionProject.cs`, `ConstructionRules.cs`, `ConstructionSimulation.cs`, `ConstructionStopCause.cs`, `ConstructionAuthorizationResult.cs`, `game/scripts/ConstructionPanel.cs`
- **Hard rule:** construction is collaborative, phased work whose duration emerges from assigned citizens and conditions — not a fixed timer.

### Production
- **Primary agent:** `city-simulation`
- **Required skills:** `city-simulation`, `core-game-vision`
- **Conditional skills:** `citizens-rpg`, `technical-foundation`, `lineages-and-cultures`
- **Canonical docs:** `docs/world/vision-and-pillars.md` (pillar 4, causal production)
- **Code:** `game/scripts/Domain/BuildingProductionCalculator.cs`, `BuildingProductionSimulation.cs`, `Recipes.cs`, `ProductionStopCause.cs`, `game/scripts/ProductionPanel.cs`
- **Hard rule:** a building does not produce merely by existing. Every stop cause must be visible.

### Consumption
- **Primary agent:** `city-simulation`
- **Required skills:** `city-simulation`, `core-game-vision`
- **Conditional skills:** `citizens-rpg`, `technical-foundation`
- **Canonical docs:** `docs/world/vision-and-pillars.md`, `docs/systems/city-and-territory.md`
- **Code:** `game/scripts/Domain/Upkeep.cs`, `CitizenNeedsRules.cs`, `CityEconomyRules.cs`, `CityInventory.cs`, `CityResourceLedger.cs`
- **Note:** `Upkeep.ApplyUpkeep` is currently an intentional no-op. Confirm before assuming upkeep runs.

### Farm
- **Primary agent:** `city-simulation`
- **Required skills:** `city-simulation`
- **Conditional skills:** `citizens-rpg`, `presentation-experience`, `technical-foundation`
- **Code:** `game/scripts/Domain/BuildingKind.cs`, `Recipes.cs`, `BuildingProductionCalculator.cs`
- **Note:** no operating input recipe is registered yet (`Recipes.OperatingRecipeFor`).

### Quarry
- **Primary agent:** `city-simulation`
- **Required skills:** `city-simulation`
- **Conditional skills:** `citizens-rpg`, `presentation-experience`, `technical-foundation`
- **Code:** `game/scripts/Domain/BuildingKind.cs`, `Recipes.cs`, `BuildingProductionCalculator.cs`, `TerrainWearGrid.cs`

### Shelter
- **Primary agent:** `city-simulation`
- **Required skills:** `city-simulation`
- **Conditional skills:** `citizens-rpg` (recovery, housing capacity), `presentation-experience`, `technical-foundation`
- **Code:** `game/scripts/Domain/Building.cs`, `BuildingKind.cs`, `ConstructionRules.cs`
- **Consult `citizens-rpg` when:** the shelter hosts recovery or bounds population.

### Building inspector (contextual)
- **Primary agent:** `presentation-experience`
- **Required skills:** `presentation-experience`, `city-simulation`
- **Conditional skills:** `citizens-rpg`, `technical-foundation`
- **Canonical docs:** `docs/engineering/architecture.md` §10 "Spatial grammar" (BuildingDetailView retirement), `docs/presentation/ui-patterns.md` §5, `docs/history/decisions.md` DEC-0040 (construction asks what can be built; a building that exists owns its own upgrades)
- **Code:** `game/scripts/Application/BuildingDetailSnapshot.cs`, `game/scripts/BuildingInspector.cs` (the contextual inspector that replaced the fullscreen `BuildingDetailView` in #20), `game/scripts/Ui/ContextInspector.cs`, `AssignmentPanel.cs`, `ProductionPanel.cs`, `ResourceInventoryPanel.cs`
- **Hard rule:** the inspector is a contextual overlay over the macro; it must not replace the macro with a fullscreen top-level scene. Reuse the canonical `BuildingDetailSnapshot`; do not fork it into a second read model.

---

## Expeditions and territory

### Expeditions
- **Primary agent:** `expeditions-territory`
- **Required skills:** `expeditions-territory`, `core-game-vision`
- **Conditional skills:** `citizens-rpg`, `city-simulation`, `technical-foundation`, `narrative-lore`
- **Canonical docs:** `docs/systems/expeditions.md`
- **Code:** `game/scripts/Domain/Expedition.cs`, `ExpeditionId.cs`, `ExpeditionStatus.cs`, `ExpeditionPhase.cs`, `ExpeditionRequest.cs`, `game/scripts/ExpeditionPanel.cs`
- **Mandatory consultation:** `citizens-rpg` for personal effects, `city-simulation` for costs/rewards/unlocks, `technical-foundation` for persistence and offline behavior.

### Encounters
- **Primary agent:** `expeditions-territory`
- **Required skills:** `expeditions-territory`, `core-game-vision`
- **Conditional skills:** `citizens-rpg`, `technical-foundation`, `narrative-lore`
- **Canonical docs:** `docs/systems/expeditions.md`
- **Code:** `game/scripts/Domain/ExpeditionEncounterOutcome.cs`
- **Hard rule:** the encounter must be deterministic and reproducible from persisted state.

### Retreat
- **Primary agent:** `expeditions-territory`
- **Required skills:** `expeditions-territory`
- **Conditional skills:** `citizens-rpg`, `city-simulation`, `technical-foundation`
- **Canonical docs:** `docs/systems/expeditions.md`
- **Code:** `game/scripts/Domain/ExpeditionPhase.cs`, `ExpeditionStatus.cs`
- **Hard rule:** retreat is a configured posture, not a failure state without consequence.

### Return
- **Primary agent:** `expeditions-territory`
- **Required skills:** `expeditions-territory`, `core-game-vision`
- **Conditional skills:** `citizens-rpg`, `city-simulation`, `technical-foundation`
- **Canonical docs:** `docs/systems/expeditions.md`
- **Code:** `game/scripts/Domain/Expedition.cs`, `ExpeditionPhase.cs`, `CityResourceLedger.cs`
- **Hard rule:** an expedition includes the return leg. Survivors come back carrying their consequences.

### Expedition path & spatial stage
- **Primary agent:** `presentation-experience`
- **Required skills:** `presentation-experience`, `expeditions-territory`
- **Conditional skills:** `technical-foundation` (only if the boundary between presentation and the snapshot layer is touched)
- **Canonical docs:** `docs/engineering/architecture.md` §10 "Spatial grammar", `docs/systems/expeditions.md`
- **Code:** `game/scripts/Prototypes/MacroStreetRenderer.cs` (shared primitives consumer), `game/scripts/Ui/TerrainAtlas.cs`, `game/scripts/Prototypes/StreetDepthProjection.cs`, `game/scripts/Ui/ExpeditionStage.cs`, `game/scripts/ExpeditionLiveView.cs`
- **Hard rule:** the path is presentation; the world offset is **derived** from `Travel.PositionX` and combat positions, never a second authoritative state. No `PositionY`/lane/navmesh and no persistence of path chunks or parallax factors.

### Territory
- **Primary agent:** `expeditions-territory`
- **Required skills:** `expeditions-territory`, `city-simulation`
- **Conditional skills:** `core-game-vision`, `technical-foundation`, `narrative-lore`
- **Canonical docs:** `docs/systems/city-and-territory.md`, `docs/systems/expeditions.md` (territory advances through resource sorties)
- **Code:** `game/scripts/Domain/CityParcel.cs`, `ParcelGrid.cs`, `ParcelId.cs`, `ParcelPlacement.cs`

### Parcels
- **Primary agent:** `city-simulation`
- **Required skills:** `city-simulation`
- **Conditional skills:** `expeditions-territory`, `presentation-experience`, `technical-foundation`
- **Canonical docs:** `docs/systems/city-and-territory.md`, `docs/systems/frontage-and-corridors.md`
- **Code:** `game/scripts/Domain/CityParcel.cs`, `ParcelGrid.cs`, `ParcelPlacement.cs`, `ConstructionRowId.cs`, `BuildingReservation.cs`, `CorridorReservation.cs`, `PassageClass.cs`, `BuildingFootprintCatalog.cs`

---

## Lineages and narrative

### Lineages
- **Primary agent:** depends on what changes. Lineages have **no owning agent**.
- **Required skills:** `lineages-and-cultures`, plus the skill of the domain being changed
- **Conditional skills:** `narrative-lore`, `citizens-rpg`, `presentation-experience`, `city-simulation`
- **Canonical docs:** `docs/world/lineages.md` (index), `docs/systems/kovari-cube.md`, the per-lineage chapters `docs/world/lineages/ardhen.md` through `docs/world/lineages/theryn.md`, `docs/world/lineages.md`
- **Code:** `game/scripts/Domain/LineageDefinition.cs`, `LineageId.cs`, `game/scripts/visual/CharacterVisualRegistry.cs`
- **Hard rule:** lineages are not classes, do not block professions, and must not become automatic multipliers.

### Narrative
- **Primary agent:** `narrative-lore`
- **Required skills:** `narrative-lore`, `core-game-vision`
- **Conditional skills:** `lineages-and-cultures`, `citizens-rpg`, `presentation-experience`
- **Canonical docs:** `docs/world/vision-and-pillars.md`, `06_LINEAGES.md`, `07_ONBOARDING_AND_FOUNDER.md`, `13_KOVARI_CUBE.md`, `14-21_LINEAGES_*.md`
- **Code:** `game/scripts/Domain/DialogueNode.cs`, `DialogueVoice.cs`, `DialogueText.cs`, `DialogueSpeakerId.cs`, `FireSpiritDialogueCatalog.cs`, `FounderNarrativeCatalog.cs`, `DecisionLedger.cs`, `DecisionRecord.cs`, `game/scripts/Ui/DialogueTextResolver.cs`, `game/scripts/Prototypes/MacroDialogueFocus.cs`, `game/scripts/Ui/DialogueReveal.cs`, `WorldEventTextFormatter.cs`
- **Hard rule:** `narrative-lore` may not invent mechanics or bonuses. It proposes; the mechanical domain decides.

### Chronicle
- **Primary agent:** `narrative-lore`
- **Required skills:** `narrative-lore`
- **Conditional skills:** `technical-foundation`, `presentation-experience`, `city-simulation`
- **Code:** `game/scripts/Domain/WorldEvent.cs`, `WorldEventLog.cs`, `WorldEventRetention.cs`, `game/scripts/Ui/WorldEventTextFormatter.cs`, `game/scripts/Ui/ChronicleEventProjection.cs`, `game/scripts/Ui/ChroniclePanel.cs`
- **Consult `technical-foundation` when:** event retention, causality chains, or persistence change.

---

## Technical

### Persistence
- **Primary agent:** `technical-foundation`
- **Required skills:** `technical-foundation`
- **Conditional skills:** the skill of every domain whose state is serialized
- **Canonical docs:** `docs/engineering/architecture.md`, `docs/engineering/architecture.md`
- **Code:** `src/WorldofGoses.Persistence/WorldSave.cs` (`CurrentVersion`), `WorldPersistence.cs`, `IncompatibleSaveVersionException.cs`, and the `*Save.cs` DTOs
- **Hard rule:** any new persisted field requires a version decision, round-trip tests, and a documented migration path.

### Offline progression
- **Primary agent:** `technical-foundation`
- **Required skills:** `technical-foundation`
- **Conditional skills:** `city-simulation`, `expeditions-territory`, `citizens-rpg`
- **Code:** `game/scripts/Domain/OfflineProgression.cs`, `OfflineProgressionReport.cs`, `WorldTimeAdvance.cs`, `GameClock.cs`
- **Hard rule:** live advancement and offline catch-up must use the same domain rules. Never simulate second by second.

### Architecture changes
- **Primary agent:** `technical-foundation`
- **Required skills:** `technical-foundation`, `core-game-vision`
- **Conditional skills:** all affected domains; use `gameplay-integrator` if two or more pillars are involved
- **Canonical docs:** `docs/engineering/architecture.md`, `docs/engineering/state-authority.md`, `docs/engineering/architecture.md`, `docs/engineering/conventions.md`
- **Escalate:** an architecture change that invalidates saves without a migration strategy must stop and ask.

### State authority
- **Primary agent:** `technical-foundation`
- **Required skills:** `technical-foundation`, plus the skill of every domain whose state is touched
- **Conditional skills:** `citizens-rpg`, `expeditions-territory`, `city-simulation`, `narrative-lore`
- **Canonical docs:** `docs/engineering/state-authority.md`, `docs/ai/CROSS_DOMAIN_INVARIANTS.md`
- **Code:** `game/scripts/Domain/Citizen.cs`, `CitizenRoutine.cs`, `Expedition.cs`, `CultivationSite.cs`, `ResourceOpportunity.cs`, `FirstNightState.cs`, `src/WorldofGoses.Persistence/WorldSaveApplier.cs`
- **Tests:** `tests/WorldofGoses.Tests/StateAuthorityInvariantTests.cs`, `CitizenActivityProjectionTests.cs`, `OpeningProgressLivenessTests.cs`
- **Use when:** adding or changing an enum, flag, or field that describes what something *is doing*, *is committed to*, or *is affected by*; or when a projection starts being read as if it were a fact.
- **Hard rule:** one truth, one owner. Classify the concept into the five categories in `STATE_AUTHORITY.md` §1 and add its registry row in the same change. Do not introduce a generic state-machine abstraction; a lifecycle expresses its rules through its own named commands.
- **Escalate:** a change that would make two fields independently answer the same question must be redesigned, not approved.

### Tests
- **Primary agent:** the agent owning the domain under test
- **Required skills:** `technical-foundation`, plus the domain skill
- **Conditional skills:** `vertical-slice-validation` when the test covers the playable loop
- **Code:** `tests/WorldofGoses.Tests/`
- **Command:** `cd tests/WorldofGoses.Tests; dotnet test`

### Refactors
- **Primary agent:** `technical-foundation`
- **Required skills:** `technical-foundation`
- **Conditional skills:** every domain whose files are touched
- **Hard rule:** a refactor changes structure, not behavior. If behavior changes, it is a feature and needs the feature route.
- **Escalate:** a refactor that would require removing or replacing a central system must stop and ask.

### Bugs
- **Primary agent:** the agent owning the domain of the defect
- **Required skills:** the domain skill
- **Conditional skills:** `technical-foundation` when persistence, simulation, or architecture is implicated
- **Workflow:** see `AGENT_COLLABORATION_PROTOCOL.md` → "Bug workflow".
- **Hard rule:** implement the most local fix plus a regression test. Do not escalate a bug into a general refactor.

---

## Presentation

### UI
- **Primary agent:** `presentation-experience`
- **Required skills:** `presentation-experience`
- **Conditional skills:** `core-game-vision`, the domain skill whose state is displayed, `lineages-and-cultures`
- **Canonical docs:** `docs/presentation/ui-patterns.md`, `docs/presentation/visual-language.md`
- **Code:** `game/scripts/Ui/`, `game/scenes/`, the `*Snapshot.cs` presentation DTOs
- **Hard rule:** presentation renders state; it does not decide rules. No domain logic in `_Process`.
- **Verification:** a click-to-X flow is not done until verified with a real click. Code reading and headless boot are not sufficient.

### Pixel art
- **Primary agent:** `presentation-experience`
- **Required skills:** `presentation-experience`
- **Conditional skills:** `lineages-and-cultures`, `core-game-vision`
- **Canonical docs:** `docs/presentation/visual-language.md`, `docs/presentation/art-pipeline.md`, `docs/presentation/asset-inventory.md`, `docs/presentation/licensing-and-attribution.md`
- **Code:** `art/source/`, `art/exports/`, `game/assets/`, `game/scripts/visual/`
- **Hard rule:** integer scale, nearest filter, no antialiasing. Placeholders are not final direction.

### Audio
- **Primary agent:** `presentation-experience`
- **Required skills:** `presentation-experience`
- **Conditional skills:** `lineages-and-cultures`, `narrative-lore`
- **Canonical docs:** `docs/presentation/audio.md`, `docs/presentation/licensing-and-attribution.md`
- **Code:** `game/assets/audio/` (currently empty — no buses are wired yet)
- **Future:** audio may split into a dedicated `audio-direction` agent. See `README.md` → "Adding a new agent".

---

## Cross-cutting

### Any task touching two or more pillars
- **Primary agent:** `gameplay-integrator`
- **Required skills:** `core-game-vision`, plus the primary skill of each affected domain
- **Use when:** progression changes; city, citizens, and expeditions integrate; a foundational decision moves; or the owning agent is unclear.

### Any completed change
- **Reviewer:** `quality-guardian` (read-only)
- **Required skills:** `vertical-slice-validation`, `core-game-vision`
- **Rule:** the reviewer must not be the agent that implemented the change.
