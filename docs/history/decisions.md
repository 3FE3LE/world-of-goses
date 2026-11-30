# Decision records

> Kept only where a **current** rule is counterintuitive and the reason is not
> visible in the code or in the canon. A decision that merely restates a rule
> already documented under `docs/systems/` or `docs/world/` was removed: the
> rule survives where it belongs, and `git log` keeps the rest.
>
> These are not a queue and not a status log. Superseded sequencing decisions
> (which increment lands first) were dropped entirely — that job is GitHub
> Issues'.


## DEC-0002 — Lineages are not classes or professions

**Accepted** 2026-07-29 · citizens, narrative, presentation, city

The eight lineages are cultural identities. They do not block professions, do
not guarantee competence, do not replace experience, and must never become
automatic production multipliers. Every profession admits eight approaches.

*Why it is restated here:* lineage is the most natural place in this design to
accidentally put a bonus, and a bonus is the one thing it may never carry.
Lineage may influence flavour, learning *context* and visual/audio identity —
nothing else. There is no lineage agent; the `lineages-and-cultures` skill is
consulted by whichever domain is changing.

## DEC-0011 — A wound is not depleted stamina

**Accepted** 2026-07-29 · citizens, expeditions, city, persistence

A persistent wound is a subsystem separate from stamina, so it cannot be
expressed as a low stamina value. The two interact — a wound caps usable
stamina and blocks expedition participation — but **ordinary rest never cures
it**. Treatment requires a Basic Shelter, time and an explicit resource cost.

*Why it is not obvious:* a rested but wounded citizen looks recovered in every
short-term reading. Collapsing the two axes would make the injury disappear the
moment they slept, which is exactly the no-instant-healing rule the game is
built on.

## DEC-0013 — The onboarding produces a cube and nothing else

**Accepted** 2026-08-04 · onboarding, citizens, lineage, narrative, combat, persistence

1. **The output is reduced.** The onboarding produces `LineageId`,
   `ElementalAffinity`, `FounderCubeProfile` and `FounderNarrativeMemory`.
   It must **not** produce `WeaponPreferences`, `ProfessionalAffinities`,
   `CombatStyle`, `PoliticalOrientation`, `SpiritualPosture`,
   `LeadershipStyle`, `RiskProfile` or `Traits`. Those are earned during a
   citizen's life.
2. **Canonical face names** are `Body`, `Bond`, `Stability`, `Impulse`,
   `Domain`, `Reach`. Cultural aliases (Sustancia, Relación, Contención,
   Proyección, Concentración, Distribución) may appear in lore copy but are
   never the technical identifiers.
3. **The anchoring is `60/40` per axis at the lineage vertex, with `±8` of
   onboarding variation.** This bound is load-bearing well beyond the
   onboarding — see DEC-0018.
4. **Six affinities are the six faces, independent of lineage.** Element does
   not select lineage and lineage does not force element.
5. **Equipment is a channel and a demand, not a source of power.** It must not
   grant base attack or base speed independently of the citizen.
6. **Eight lineage signatures** are visible one-liners for each vertex —
   Anclaje, Corola, Reconfiguración, Rumbo, Custodia, Adaptación, Resonancia,
   Síntesis. Each is a small interaction, never a class definition.

*Why it needed a decision:* three earlier documents described three different
scoring shapes, and the natural instinct at the end of a personality test is to
hand the player a build. Removing the extra fields is what keeps the founder a
person with predispositions instead of a class selection.

## DEC-0014 — The first night is authored, and the clock never freezes

**Accepted** 2026-08-06 · narrative, citizens, city, presentation

The period from the founder's arrival at `00:00` to dawn is a bounded authored
sequence: six linear dialogue nodes, one body variant per lineage, advancing
only on a closed dialogue node or a completed module — **never on the clock**.

Three consequences that a reader would otherwise get wrong:

- **`_tick` is never frozen.** Freezing it would stop construction, which
  depends on the tick interval, and create the circularity of "you cannot meet
  the milestone because the clock that measures it is stopped". Instead the
  *displayed* hour stalls at `05:59` and the **calendar is deferred**: no Food
  ration and no day/night boundary while the night runs.
- **The spirit's position is not persisted.** It derives from the stage, the
  way building anchors derive from placement. A temporary apparition is not a
  reason to start storing authoritative visual coordinates.
- **Quantities are never baked into dialogue text.** Every visible number is
  interpolated at runtime from the recipe, so a recipe change cannot make the
  guidance lie.

`DialogueRunner.RunAsync` is deliberately unused here: a coroutine holding its
position across `await` cannot survive save/restore. The night persists its
current node id instead.

## DEC-0015 — Slate is the neutral surface; warm tones mean state

**Accepted** 2026-08-06 · presentation

Neutral chrome — buttons, panels, inputs, the status strip — is the dark slate
9-slice. Gold and warm tones are reserved for **state**: focus ring, elevated
border, stabilised fragment pips. Green keeps only its success semantic and red
only its destructive one.

*Why it needed a decision:* the yellow surface that used to govern almost every
button was never chosen. It was the sum of two defaults — the button variation
most controls use pointed at a yellow 9-slice, and the lineage fallback pointed
at the same file while the active lineage id started as `"default"`, which was
not a key of the lineage dictionary. Every panel built before a hero existed
resolved through that fallback and, because most consumers apply the stylebox
once in `_Ready`, stayed yellow for the whole session.

Consequence worth keeping: `"default"` resolves explicitly to the neutral
surface and is deliberately **not** an entry in the per-lineage dictionary — it
is not a lineage, and the available-lineages list must keep returning exactly
eight.

## DEC-0017 — The biome is where the founder fell, not what the lineage is

**Accepted** 2026-08-06 · presentation

Each city draws its ground from one of eight biomes, keyed to the founder's
lineage. **Presentation only**: no resource, yield, recipe, rate or rule
differs by biome, and nothing about it is persisted.

*Why the framing matters:* keyed-to-lineage looks like a lineage trait, which
would make lineages destiny. It is the opposite claim — the land did not change
because of who founded it; the founder arrived somewhere. Terrain art must
never become simulation state.

## DEC-0018 — The Cube decides the expression, and a weapon family is learned in tiers

**Accepted** 2026-08-07 · citizens, combat

`PhysicalExpression` derives from the **highest face of the persisted cube**,
not from the elemental affinity. The two are independent axes.

Weapon experience is acquired at one of three rates: `100 %` for the two
families of the citizen's own expression, `50 %` for the four their lineage's
vertex also reaches, `10 %` for the remaining six. The tier scales
**experience acquisition only** — never damage, accuracy, channel transfer,
cooldown, defence or technique coefficients.

*Why it is not obvious:*

- The derivation was a **correction**. The statistics chapter publishes one
  table with three columns — face, affinity, expression — and an earlier
  implementation read it as a chain, deriving expression from affinity. That
  collapsed two independent axes into one and erased six of the thirty-six
  combinations the technique model assumes.
- **Existing saves load with a different expression than before.** Nothing on
  disk changed; the obsolete derivation simply no longer exists. No schema bump
  was needed because the expression was never a stored field.
- Each lineage admits exactly three expressions, enforced by geometry rather
  than by a blacklist: under `60/40` with the `±8` cap a favoured face stays in
  `52–68`. That cap is therefore load-bearing — widening it past `10` breaks
  the property.
- A level reached through a foreign family is worth exactly what any other
  level of that number is worth. The tier is a qualitative *learning context*,
  never a bonus.

## DEC-0019 — An ordinary citizen's cube is derived from their id, not stored

**Accepted** 2026-08-07 · citizens, persistence

Every non-founder's cube is a pure function of `(lineage, id)`: the lineage
vertex shifted `±8` per axis with FNV-1a, applied through the same clamp and
pair invariant the onboarding uses. The name index deliberately uses a
different mix of the same seed, so two migrants of one lineage are distinct
people rather than statistical copies.

*Why it is not obvious:* without this, a citizen with no onboarding sat on the
bare `60/60/60` vertex — a three-way tie — so **every** non-founder of a Body
lineage was `Fracture` and every one of a Bond lineage was `Poisoning`: two of
six expressions in play across a whole population.

**Cities saved before this date keep their uniform population.** The migration
fills the vertex only when the cube is null; variation appears only in migrants
who arrive afterwards. That is deliberate — regenerating existing people would
rewrite player history.

## DEC-0022 — The opening Spirit Trail yields a discovery, not a resource

**Accepted** 2026-08-10 · expeditions, narrative, persistence

The first `SpiritTrailSearch` is Founder-only, lasts about four world hours,
requires **no supply** and resolves as a non-material `Discovery`. Its
encounter begins at the named half-hour milestone; victory continues to a
physical trail manifestation, and only arrival back in the city completes the
expedition.

*Why it is not obvious:* the obvious implementation of a long route is to make
it cost food and pay resources, and that is what it used to do (`1 Food →
Wood`). A route whose purpose is narrative must not be balanced as a harvesting
trip, and its final material reward is deliberately left open rather than
filled with a placeholder conversion. `SupplyRequirement.None` and
`ExpeditionReward.Discovery` are real contracts, not zero-valued resources.

Combat rules are versioned per expedition, so a replay already in flight keeps
the rules it started with while new routes use the current ones.

## DEC-0023 — World time is the only authority that ends a journey

**Accepted** 2026-08-11 · citizens, presentation, persistence

A citizen's journey ends when the world tick reaches their arrival tick, and at
no other moment. Presentation draws the journey and has no vote: the macro view
paces its route across the domain's own arrival window, so the drawn arrival
lands on the tick the domain chose, speed multipliers scale it for free, and a
dropped frame catches up on the next.

*Why it needed reversing:* the previous design was deliberate and documented —
live play required the view's route completion so elapsed ticks could not start
production before the visible arrival, while offline catch-up completed the same
journey on elapsed ticks because no sprite existed. That is two semantic
authorities for one fact, and it meant an animation that never ran could hold a
citizen in transit indefinitely, with their workplace reporting
`WorkersInTransit` forever.

## DEC-0024 — Nobody runs in the city, and the run gait waits for combat

**Accepted** 2026-08-18 · presentation, citizens

A citizen walks. There is no gait switch based on how far the destination is:
the proposed "run when the trip is longer than three tiles" rule is rejected,
and the city never shows a running person. `CitizenSpriteCarrier.Run` and
`LineageSpritePlayer.PlayRun` stay in the codebase with **no callers**, waiting
for a combat trigger that will ask for them by name.

*Why it is not obvious:* an authored gait with no callers reads as an oversight,
so the next reader either wires it up or deletes it, and both are wrong. The
animation is listed among the priority set in `docs/systems/expeditions.md`, and
combat is where a burst of speed means something — closing distance, breaking
away. Distance travelled is not a reason to run; it is a reason to take longer.
The forced-march seam already exists in the domain with nothing running for it:
`ExpeditionTiming.DurationTicksAt(pixelsPerTick)` prices the same route at any
pace, and `ExpeditionTimeEventKind.ForcedMarch` records what it cost.

## DEC-0025 — Distance and time are independent, and the way home is a distance

**Accepted** 2026-08-18 · expeditions, persistence · amends DEC-0023

An expedition's distance and its duration are separate variables, and neither
derives the other:

- **Geometry is the fact.** The whole journey is one stored position in pixels
  from the city (`Expedition.PositionX`): it rises as the party walks out, falls as
  it walks home, and nothing but real displacement moves it (`AdvanceWalk`).
  Position is read from it rather than reconstructed from a clock, which is why the
  live view, the macro and an offline catch-up agree without any of them re-deriving
  the journey. Every phase boundary is a place on that line, crossed by walking to
  it; a party standing still fighting costs time and no distance.
- **Time is the measurement.** The party arrives on whatever tick its last pixel
  is walked. Nothing is written down in advance for it to reach:
  `Expedition.IsComplete` asks the distance, not the clock. World time is still
  the only authority that *ends* the journey (DEC-0023) — it simply is no longer
  told when to.
- **A leg out costing 150 ticks obliges the leg home to nothing.** The same
  kilometre walked twice can cost completely different amounts of time, because
  cost belongs to the pace and to what happens on the road.

*Why it needed amending twice in one day:* DEC-0023 is about who ends a journey,
and that is unchanged. What it assumed is that the arrival tick could be known at
dispatch, which holds only while every expedition turns around at the same
waypoint. It did not: a retreat turned around at the encounter site and kept the
arrival of a full-length trip, so the party stood still until the second half of
its original duration began and then covered the real distance at about a third of
its own pace. Fixing the arrival at the turn instead was the same mistake one step
later — it made the way home owe exactly what the way out had cost, which is a
duration wearing a distance's clothes. Only spending displacement removes the
dependency instead of relocating it.

`EndTick` survives as a projection refreshed from the remaining distance every
tick, for surfaces that still show a time. It decides nothing, and removing it
from those surfaces belongs to the objective-condition work
([#62](https://github.com/3FE3LE/world-of-goses/issues/62)).

A route whose objective is still a waypoint keeps the older arithmetic, and so
does any expedition already in flight in a save: `TurnaroundPositionX` is absent
there, and an absent turn is drawn and completed the way it was dispatched rather
than retrofitted mid-journey.

## DEC-0027 — Supplies are survival capacity, and the squadron does the arithmetic

**Accepted** 2026-08-18 · expeditions, citizens, city · **refined by DEC-0034**

> The principle held and the unit did not. Supplies are still survival capacity and
> the squadron still does the arithmetic, but food is charged by the jornada rather
> than per member-tick, and nothing is required to leave. See DEC-0034.

Being away eats the city's own ration — one unit per person per in-game day
(`Upkeep.FoodPerResidentPerDay`) — whether the party walks, fights or waits. Every
tick the squadron asks whether what is left would still feed the walk home from
where it stands; if not, it turns around and the reason is recorded
(`ExpeditionTurnaroundReason.SuppliesLow`). Supplies are never a trip length: food
for two days does not make a two-day expedition, it makes one that can be away for
up to two days.

*Why the ration is the city's and not the expedition's:* a person away eats what a
person at home eats, and two numbers for one appetite drift apart the first time
either moves.

*Why the count is an integer:* rations are fractional — a four-hour route eats a
sixteenth of a day's food — and accumulating that as a double made a live session
and a batched offline catch-up disagree in the sixteenth decimal.
`MemberTicksAway` is exact and batch-invariant; `SuppliesConsumed` derives from it.

**Measured, the rule does not bite yet, and that is written down on purpose.** A
Fallen Wood sortie eats 0.072 of the single ration it carries; walking home from the
route's deepest point costs 0.025; the ration would fund a depth 32× what the route
allows. Eleven of twelve runs turned back because the route ran out, none because
the food did. The mechanism is correct and slack: what would make it bind is deeper
routes or a ration that means a meal rather than a day, and that is a balance
decision, not a bug. `ExpeditionSupplyTests` asserts the slack so the day it closes
is visible.

## DEC-0028 — There is no maximum expedition distance

**Accepted** 2026-08-18 · expeditions, presentation

Distance is a magnitude the world grows into — village, region, another biome — and
nothing in the implementation caps it. A gathering objective names an amount and no
distance; the party walks until it has it. What limits how far an expedition can
really go is **survival**: supplies, then stamina, then health (DEC-0027).

*Why removing the bound was the fix and not a risk:* the bound was
`MaximumDepthPx`, derived from the route's declared length, and measured it was the
only thing that ever ended a sortie. It capped a route at about a thirtieth of what
its own food could fund, so coming home short of the objective was the normal
outcome: a Fallen Wood sortie sent for 8 brought 5.17, eleven of twelve runs turning
back because the route ran out. With it gone the same sortie brings **8 of 8** in
about 379 ticks, turning around some 15,900 px out having eaten 0.154 of one ration.
A four-hour walk now yields what a four-hour walk should.

*Why depth is measured in world distance now:* the roll used the route's own maximum
as its depth scale, so a short errand and a week-long march were "equally deep" at
their respective ends and a road's danger depended on its paperwork rather than on
where it went. `ExpeditionExplorationConfig.DeepDistancePx` is an absolute distance
instead — half an in-game day of walking — clamped rather than extrapolated.

The renderer was already built for this and needed nothing:
`ExpeditionPathChunkPool` recycles seven parcel-wide chunks around a focus and **no
chunk is persisted**, so a road of any length costs what a short one costs. Distance
is unbounded; render is one segment; time is the consequence.

## DEC-0029 — A spent source never refills; walking further opens another

**Accepted** 2026-08-18 · expeditions, city

A resource opportunity is finite and stays spent. What keeps a city supplied is
**recognition**: a stretch of road can hold a discovery, with a chance that rises
with depth, and a party that finds one brings home a new — also finite — source, which
the chronicle records. A cap bounds how many undepleted sources the city may hold at
once.

*Why it had to be built before anything else in the pillar could matter:* the city is
seeded with exactly three opportunities — food, wood, and the authored trail — and
nothing ever created another. Measured, the loop ended on the third dispatch:
`round 3: nothing available`, with the panel correctly reporting every source spent.
Every increment of this pillar — the objective as a condition, probabilistic
exploration, supplies, unbounded distance, the rail — therefore ran exactly twice per
city. The finitude was designed and defended; its counterpart was never built, and the
canon had named the three doors that should open new sources without any of them
existing.

*Why discovery and not a respawn:* a source that refills on a timer is the resource
button finitude exists to prevent. Discovery costs a journey that is longer and more
dangerous than the last, so repetition is never free and the pressure stays where the
pillar wants it.

*Why the road and not a depth record:* the obvious trigger was "beat your deepest
trip", and it does not work. A gathering objective stops the party the moment it has
its amount, so every sortie turns around at roughly the same depth and the record
would be beaten once and never again. A roll on the road is the same mechanism the
rest of exploration already uses, it never stalls, and it is deterministic from the
expedition seed and the stretch index like everything else.

## DEC-0036 — Population arrives in four layers, and none of them rolls per tick

**Accepted** 2026-08-21 · citizens, expeditions, city, narrative

How a city gains people is decided, and it is deliberately **not** one probabilistic
system. There are four layers, and each one exists because the previous one cannot do its
job:

| Stage | How | Nature |
| --- | --- | --- |
| First expedition | The opening's own milestone — the authored trail (DEC-0022) | Deterministic |
| First citizen | A directed event inside an ordinary sortie, after its requirements are met | Deterministic |
| Later citizens | Met on the road, during expeditions that are otherwise organic | Probabilistic |
| Spontaneous arrival at the city | Nobody went looking; someone came | Exceptionally improbable |

The first expedition happens before any migrant can arrive, and it keeps the role its
narration gave it — following the trail is the territory's first discovery — even if the
concept it follows changes. After the opening's requirements are met (the first night, the
fire, the spirit's full account), a later sortie can carry a **directed event**: a beat
placed inside a journey that is otherwise diced. Directed events do not contradict the
procedural road; they are the story taking a turn it needs, in a place the road provided.
The first citizen is one of those. From then on, meeting someone is a chance the road
holds, and the player may decline them: staying is not owed to anyone.

*Why the narrative works at all, and it is the part that was already written.* The founder
does not build a house first, he builds **a fire, which is a signal and not progress**
(`onboarding-and-founder.md`), and the arc puts *receiving another person* **before**
forming a settlement. Nobody arrives for the accommodation — a tent in the middle of
nowhere is not an offer, it is the price. What draws people is that the anomaly was seen
from the whole continent: every civilization recorded a distinct effect the same night, so
there are already people whose instrument, ceremony or record points here. And what makes
them stay scales with the city: food, a shelter, and other people in the same situation
beat continuing alone through hostile country.

**The hard rule: no roll per tick.** A chance small enough to look harmless becomes an
event machine in a session left running, and this game's sessions are meant to be left
running. Two more reasons make it a rule rather than a preference:

- **It would kill the offline batching.** `CityWorld.TryAdvanceQuiescentTicks` collapses
  quiescent stretches, and a per-tick roll makes every tick non-quiescent — a catch-up over
  days would become millions of stepped ticks, or the roll would have to be batched into a
  different distribution than the live one, which is the same divergence in a costume.
- **It could not be deterministic.** Encounters are reproducible from persisted state, so a
  roll has to be seeded from something the save holds. A boundary has a number; a tick in a
  batch does not have an identity of its own.

So an arrival is asked **at a boundary the batcher already stops at** — daybreak is the one
that exists (`ApplyResidentFoodRation`) — or at the outer world's own cycle when that lands
(#65, where "what the outside knows about you" belongs). Small city: extremely improbable.
Developed city: more probable. The loop is the point — more people, a steadier settlement,
more reason to stay, more arrivals.

*What keeps its gate and what does not.* Going **looking** for people is a deliberate
sortie and keeps needing a Town Hall (`ExpeditionStartOutcome.TownHallUnavailable`): a city
cannot send for someone before it has anywhere to receive them. **Meeting** someone on a
road walked for stone or branches is not a search and has no such gate, which is what lets
the first citizen arrive long before a Town Hall exists.

*Numbers are shapes here, not values.* "After two to four gathering sorties" and
"exceptionally improbable" are the intended feel; the tuned figures belong to a measured
report and not to this prose, like every other balance number in this repository.

*What the only door open today does, measured.* `PopulationReachTests` walks it: finish the
founding site, build a quarry, work six Stone out of it, build the Town Hall, send a contact
sortie, accept. It works end to end and the housing is not the limit — the founding site
houses five. What it also shows is that this door has **no rarity at all**: a contact sortie
brings someone back unless the encounter ends in a setback, and a rested party never rolls
one, so a city with a Town Hall gains a citizen per sortie for the price of the walk. The
four layers therefore do not only add doors; they have to **replace a free one**, or the
rarity the fourth layer is built around will sit next to something that hands out people on
demand.

*Deliberately unresolved.* Whether a newcomer stays only while they recover, leaves again,
is convinced by a settlement that turned out safe, or is held by a circumstance of their
own — none of that is decided, and none of it has to be for the four layers to stand.

## DEC-0035 — A source has a place, and that is what makes depth observable

**Accepted** 2026-08-20 · expeditions, city

A resource opportunity records the distance it was found at
(`ResourceOpportunity.DistancePx`), and a gathering objective demands it
(`ExpeditionObjective.FoundBeyondPx`): closer in than the source, the road holds nothing
for that errand. It is not a ceiling and not a waypoint — the party still walks until it
has its amount, and there is still no maximum distance (DEC-0028). What the distance says
is that the near country does not hold this.

*Why the shape and not the numbers.* Measured, an objective bounded only by an amount
ends at about a tenth of the depth axis **whatever the axis is**: near the city finds are
likelier, the bag fills sooner, and the two cancel. Shortening the axis from six times the
authored route to one moved sources opened per sortie from 0.675 to 0.692 — nothing. So
`FindChanceWhenDeep`, `EncounterChanceWhenDeep` and `DiscoveryChanceWhenDeep` were
unreachable in practice and *«danger and reward grow with depth»* was built and could not
be seen. Moving a far value that nothing reaches does nothing; moving a near one flattens
the design instead of fixing it.

*Why the source's own place, rather than a depth per resource type.* Recognition already
opens sources by walking (DEC-0029), so the depth is a fact the world already produces:
where the party was standing when it found it. A table of "wood is near, stone is far"
would have been a second authority to keep in step with the biome the game does not have
yet, and it would have made every instance of a resource equally far. This way the frontier
walks itself outward — the sortie sent to a source found at a tenth of the axis spends its
road out there, where the discovery curve is steeper, and what it finds sits deeper still.
The city's two starting sources are at zero, which is the truth about them, so the opening
is untouched.

*Measured, over twenty seeds.* Mean depth per sortie 10% → **20.3%** of the axis. Sources
opened per sortie 0.675 → **1.014**: the city now replaces what it spends. Available
choices at dispatch 1.49 → **2.88** against a cap of four, which is the one number that
moved further than the pillar's prose describes ("usually one place to go, sometimes two").
The loop still runs sixty sorties on every seed, so nothing starves; whether 2.88 is too
much choice is a balance decision and the far-end chances are, for the first time,
reachable enough for tuning them to mean something. The cap that bounds it no longer bites
in silence: `OpportunitiesMissedForRoom` counts the sources a full list had to refuse.

*What it does not do.* It does not touch the chances, the cap, or the objective's amount.
The amount is still `min(FullReturn, free store room)` — the store still has a say in how
deep a sortie goes, which is its own defect and its own issue.

A discovery reveals another instance of a resource the city already works, not a new
kind: no invented content, and the finite-source rule holds because the new one is
finite too.

## DEC-0034 — Food is eaten by the jornada, and leaving costs the store nothing

**Accepted** 2026-08-20 · expeditions, city, citizens · refines DEC-0027

A ration is one person's food for one jornada. What a party eats is decided by the
**calendar**, never by the road: at the same daybreak crossing that charges every
resident their Food (`Upkeep.FoodPerResidentPerDay`,
`CityWorld.ApplyResidentFoodRation`), a party still away eats one ration per member
out of what it carried. Distance decides displacement; time decides when the jornada
turns; the jornada decides when food is eaten. Events and rest will decide stamina.

Three consequences, and each one closes a defect that only became visible once the
rule was stated this way:

1. **One eater.** The city's ration counts only the mouths that are here. Before
   this, a citizen on the road was charged at home *and* held a reservation of their
   own: one appetite, two consumptions.
2. **No requirement to leave.** `ExpeditionSupplyRequirement` is gone, and with it
   the absurdity that a **food** forage demanded a unit of **Branches** which the
   consumption code then ate as a ration. A party shoulders what the larder can spare
   up to what it can carry (`ExpeditionSupplyRules.JornadasCarriedPerMember`), and an
   empty larder is not a refusal — whether someone can walk out of the gate is a fact
   about them. The risk appears on the road.
3. **Nothing is wasted.** Meals are drained from the hold one at a time
   (`CityResourceLedger.ConsumeReserved`) and the remainder is released, so a sortie
   home inside its jornada costs the city nothing. The old lifecycle could only commit
   the whole reservation or release it, which is why a sortie cost the same whether it
   was out one jornada or five.

*Why the judgement moved into time.* It has to be asked in the unit the food is
charged in: *can I be home before the first jornada I cannot pay?* The retreat
posture stays the policy of that judgement, now as clock slack, and the cushion buys
the unforeseen — a fight is the usual one, and a fight is exactly what spends it. A
party the road delayed past daybreak eats, whatever its orders said, because being
away is what costs. The player defines what to go and get; the player does not define
how long a person survives.

*Why the numbers did not move.* Measured, a party carrying nothing reaches 90% of the
deep axis under orders to press on and 60% under orders to return — the same reach one
ration bought under the per-tick rule, because the base margin stayed 0.2 and only its
unit changed. Beyond that, **each ration buys about one deep axis of outbound reach**
(0 → 90%, 1 → 190%, 2 → 290%, 3 → 390%): `DeepDistancePx` is half a jornada of walking,
so out and back to the deep end is exactly one jornada of food. The axis was already
calibrated for this rule and not for the one it replaced.
`ExpeditionDepthCalibrationTests` is the artifact; the figures live there, not here.

*What it deliberately does not do.* The night is not a systemic event yet — no extra
encounters, no penalty for not sleeping — and hunger leaves no state on the Citizen.
That chain is #72 and touches DEC-0011, so it stays a product decision. The abstract
encounter score also lost its supply term: provisions are now whatever the pantry
could spare, so keeping it would have made a fight easier because the shelf was full.
The thresholds came down by the five a one-unit route used to add, so every party kept
the odds it already had.

## DEC-0033 — The ConditionFactor is derived, never stored

**Accepted** 2026-08-19 · citizens

`ConditionFactor` is computed on demand from three causes that persist — current health,
the stamina the citizen is missing, and a carried wound — by
`CitizenStatisticsService.ConditionFactorFor`. It is written to no field and to no save.

*Why it could not stay stored.* It sat on the citizen beside the very causes it comes
from, and nothing recomputed it. A citizen wounded after the last combat preparation kept
the condition of a healthy person until something happened to ask again, and a save
written before a derivation rule changed loaded with a factor its own causes no longer
produce. That is not hypothetical: `DEC-0018` changed what the combat expression derives
from, and older saves loaded with a different one. A value stored beside its inputs is a
second authority, and the only question is when the two will disagree.

*Why tiredness is stamina and not combat fatigue.* Fatigue is a fact about a fight: it
accumulates during an encounter and does not survive it. Stamina is the persisted,
recovering version of the same idea, with a cap that a wound already lowers
(`Citizen.EffectiveMaxStamina`). So the derivation reads stamina, and an expedition's toll
is charged against stamina — which is what makes the toll last past the walk home
(`DEC-0032`) instead of evaporating the next time anything asked.

*Why the wound and not the combat injury list.* The injury list belongs to a
`CombatantState` and dies with it. A wound persists, has a severity, has a recovery, and is
the thing the city has to treat. Deriving from what survives is the whole point.

*No circularity.* MaxHealth deliberately ignores the context factors, so it is computed
against a neutral condition and then used to derive the real one.

*What this closes and what it does not.* The factor is no longer a second authority and a
changed cause shows immediately. Hunger still contributes nothing, because the starvation
chain does not exist yet; when it does it enters through this derivation and not through a
parallel one. The record that used to hold the factor is still called
`CurrentHealthAndCondition`, which is now wider than what it holds — renaming it touches
sixty-odd call sites and nothing else, so it is left for its own change.

## DEC-0032 — Being away is the unit: the road is paid for in person-days

**Accepted** 2026-08-19 · expeditions, citizens

Fatigue and Survival experience are charged per **person-day away from the city**, read
from `Expedition.MemberTicksAway`. A whole day away costs exactly
`FatigueForMinimumCondition`, so a full day on foot at the edge of what the city knows
leaves a person spent, and a half-hour errand costs a twentieth of that.

*Why this unit and not a new one.* It is not a new unit. `MemberTicksAway` is already
persisted, already charged per member, and already the denominator of the ration:
`DEC-0027` reuses the city's own appetite for exactly this reason — two numbers for one
absence drift apart the first time either moves. Hunger, tiredness and what the road
teaches are all paid for by the same thing, which is being out there.

*Why the old scale could not be translated.* It charged per *segment*, a fixed count per
run, and the run stopped existing when the distance ceiling went (`DEC-0028`). A road that
can be hundreds of stretches long has no fixed number of anything: multiplying the old
per-segment number by the stretches walked would have multiplied the cost twentyfold, not
converted it. The rate was left at zero with the reason in the code until this decision
replaced the unit rather than the number.

*Why the fatigue rate is derived and not picked.* The anchor is
`FatigueForMinimumCondition`, and the sentence it makes is the justification: a day away
is what it takes to reach the floor. `SurvivalExperiencePerDayAway` keeps the old
per-segment value with its unit corrected and stays PROVISIONAL — there is no equivalent
anchor for how fast a profession is learned.

*What this does not do, and it matters.* Fatigue does not accumulate across sorties. A
citizen stores the resulting `ConditionFactor`, not the fatigue that produced it, so the
tiredness shows up as a worse condition on return and is gone the next time anything
derives it. That is the same defect `#40` names: the factor is persisted as a second
authority beside its own causes. Charging the road exposed it rather than caused it.

## DEC-0031 — A city is never left with nowhere to go, and the road decides how much choice it has

**Accepted** 2026-08-19 · expeditions, city

Two rules, and the second exists because the first was measured and was not enough.

1. **The road opens sources probabilistically** (`DEC-0029`), and the rate is
   deliberately below one per sortie, so the pool of places to go **trends down**.
2. **The party that spends the last material source comes home knowing where another
   one is.** The floor is explicit, not probabilistic.

Together they produce the shape the pillar wants: usually one place to go, sometimes
two, never none. Depth buys the **choice**; it does not buy survival.

*Why a number could not do it.* Measured across twenty seeds, the loop was opening
about two thirds of a source per sortie and cities ran out after two to seven of them.
Raising the discovery chance fixed the average and never the worst case: at every rate
tried, some seed still ended a city after **two** sorties, because a starting pool of
two material sources can be drained by two unlucky roads whatever the rate is. The
chance governs the drift; the starting pool governs the ruin. And pushing the rate
towards one per sortie made the good runs unbounded — the stopping time has a heavy
tail near parity — so the same number that fixed the floor destroyed the scarcity.
With the floor in place the original chances are untouched and every seed runs
indefinitely at about one and a half places to choose from.

*Why it is not a respawn.* Nothing refills a spent source; the floor **reveals** one,
as exhaustible as the one it replaces and costing its own journey, and the chronicle
records it as a discovery like any other. A settlement that can see the horizon can
always name the next stand of trees; what it cannot do is get that stand's wood
without walking there.

*What was also wrong, and is now separate.* The recognition bound counted the authored
Spirit Trail, which is a story beat rather than a material source and sits available
until it is walked. A city that had not yet walked its trail therefore spent a quarter
of its bound on something recognition can never replace. The bound now counts material
sources only.

*What this does not fix.* Depth barely influences how much the road opens, because a
gathering objective ends the sortie at a roughly constant, shallow depth — measured at
about a tenth of the depth axis — so almost every roll happens at the near end of every
curve, discovery and danger alike. Shortening the axis does not help: it raises the find
chance too, the objective completes sooner, and the shorter sortie cancels the gain.
That is a separate problem about the shape of the roll, tracked as its own issue.

## DEC-0030 — What grows grows back; what is felled or mined does not

**Accepted** 2026-08-19 · city, expeditions

The ground around the city recovers on a slow boundary: **wild food, plant fibre and
branches** return to the units they were taken from, up to the reserve the world
seeded and never past it. **The wood inside a mature tree and the stone that was
picked up do not.** The rule is what a person would expect of the thing itself — a
bush regrows, a felled tree does not — so it needs no explanation in the fiction and
none in the interface beyond a chronicle line saying it happened.

*Why it does not contradict `DEC-0029`.* That decision governs a **resource
opportunity**: the place an expedition is sent to. Those are still finite and still
stay spent, and what keeps a growing city supplied is still walking further to open
another. This decision governs a **natural resource patch**: the gatherable ground
inside the city's own parcels. Two different entities, and conflating them was the
easy mistake here. Berries by the wall keep a lone founder alive; they do not build
anything.

*Why it is a floor and not an income.* A regrown unit is somewhere a citizen can walk
to and gather from again. Nothing reaches the store without the walk and the work, so
waiting is never a better plan than going somewhere. What it removes is a state a
player could reach in the opening having done nothing wrong except lose an expedition
once: no food, no supplies, no dispatch, no food. `NaturalResourcePatch.Regenerate`
had existed since the patch model was written, `internal`, with **no caller** in the
repository, while tests fixed the opposite as a deliberate rule. Both halves are now
deliberate rather than one of them being an omission.

*What it does not fix, measured.* The expedition loop still spends sources faster
than it opens them — three opened against five spent over five consecutive sorties —
and regrowth does not touch that number, because it renews patches and not
opportunities. The recovery floor and the shrinking loop are two problems, and this is
the first one.

The period, the amount per unit and the ceiling are provisional and named once in
`NaturalResourceRegrowth`. The instrument that tunes them is the loop measurement in
`EarlyGameMetrics`; the numbers are not repeated in prose here, because a hand-copied
balance figure is the one that drifts.

## DEC-0026 — What comes home is what was picked up

**Accepted** 2026-08-18 · expeditions, city

An expedition against a material opportunity is sent for an **amount**, not to a
place: it explores until it has that amount or until the route gives no more
depth, and then it turns around. What it delivers is what it actually collected,
capped by what it can carry — `Expedition.ReturnFor` reads
`CollectedAmount`, not a planned reward scaled by how a fight went.

*Why it is not obvious:* the encounter-scaled reward it replaces was doing real
work — a setback used to pay less — so removing the scaling looks like removing
the consequence. It moves it. A party that turns back early carries less because
it collected less, and one whose road was empty comes home nearly empty-handed,
which is the same pressure arriving through the fiction instead of through a
multiplier. Measured on the provisional tuning, a Fallen Wood sortie sent for 8
comes home with about 5 and meets two fights on the way; it used to come home
with exactly 8 or exactly half of it.

Two consequences worth stating, because both look like bugs otherwise:

- **A fight nobody watches still takes world ticks.** It used to open and close
  inside one tick, so meeting something cost nothing at all and a dangerous road
  was exactly as fast as an empty one. The party now stands in it, and standing
  still is the cost. Declared route lengths are therefore no longer trip
  durations — which is the point of DEC-0025.
- **`EncounterOutcome` is the meeting the party is in, not a verdict on the
  trip.** A diced road holds as many encounters as it holds; each clears the
  previous outcome as it begins. What the earlier fights cost is already recorded
  where cost belongs, in `TimeEvents`.

Only opportunity-backed sorties gather. A reconnaissance and a migrant contact are
not out for a quantity of anything, and reading their reward as a target turned
"one stone" into a trip that ended on the first lucky stretch.

---

## Infrastructure

### DEC-I001 — `.agents/` is the canonical agent-context root

**Accepted** 2026-07-29

Canonical skills live in `.agents/skills/<id>/SKILL.md` and agents in
`.agents/agents/<id>/AGENT.md`. `.claude/` and `.codex/` hold generated
mirrors only: edit canonical files, then run `scripts/Sync-AgentContext.ps1`.
Introducing a second root would have created two mechanisms to synchronise.

### DEC-I002 — Codex agent adapters are delivered as Codex skills

**Accepted** 2026-07-29

Agent personas reach Codex as skills at `.codex/skills/agent-<id>/SKILL.md`.
Codex CLI has no sub-agent concept and no `.codex/agents/` directory, but it
does discover project-level skills — verified empirically with a probe skill.
The `agent-` prefix prevents collision with the domain skills of the same name.

### DEC-I003 — Mirroring is copy-based, not symlink-based

**Accepted** 2026-07-29

`Sync-AgentContext.ps1` copies content; symlinks are opt-in. `core.symlinks`
is `false` in this environment and the tracked mirror entries are regular
files, so copies are the committed, portable form. Symlinks in a working tree
are a local convenience a fresh clone would not reproduce. Mirrors are
committed, and `Validate-AgentContext.ps1` fails if they drift.


## DEC-0037 — One combat, observed or not; watching only adds the player's hand

**Accepted** 2026-08-21 · combat, expeditions, citizens, presentation

Two rules, and they are not preferences:

> **There is no "20 ticks per fight".**

> **The observed fight and the unobserved fight are the same fight. Observing it only
> adds the possibility of intervening through active abilities.**

**Duration is derived, never assigned.** A fight lasts as long as what happens in it takes
— health, damage, attacks, cooldowns, states, regeneration, events. `AbstractEncounterTicks`
is the opposite of that: a flat toll that stands in for a fight nobody modelled, and it
goes. DPT stays useful as an *estimate of combat capacity*; it must never become a way to
decide how long a fight lasted. A hundred DPT against a hundred HP does not mean "dies in
one tick and the encounter ends", because the tick is not the unit the fight is made of.

**One model, including the authored one.** The opening's encounter with the fire spirit uses
the same model every later fight uses. Today `CityWorld.UsesObservableCombat` admits the
built model only when the founder walks the Spirit Trail alone, and charges everything else
the flat toll — measured across twenty seeds and 1200 sorties, that is 4114 fights of which
none reach the model (`ObservableCombatReachTests`). The gate goes; the authored encounter
keeps its narrative role and loses its mechanical privilege.

**The fight does not wait.** Basic attacks and automatic behaviour continue, cooldowns
advance, damage and events land, whether or not anyone is looking. A player who opens the
view does not switch the system on; they gain the ability to fire **active abilities** in
real time, whenever a cooldown allows it. Activating one plays its animation immediately,
and the animation shows the action that actually happened — not a flourish over a resolved
number. An ability may lengthen or shorten the fight.

**Targeting is a rule, not a click.** Active abilities have no manual target selection.
The target comes from configurable automatic rules — frontmost enemy, rearmost, melee,
ranged, and whatever priorities later need — the way a unit's engagement pattern is
configured, without this becoming a tower defense. What the player does during an expedition
is fire what is available; what the party attacks is what it was told to prefer.

**Offline and manual are one system with one difference.** Offline the fight runs on the
normal rules with no player abilities, so it performs worse; that gap is a legitimate
consequence of nobody being there, not a second combat system. The engineering consequence
has to be stated, because it is the trap DEC-0036 refused in another costume:
`CityWorld.TryAdvanceQuiescentTicks` already declines to batch while any session is active,
so once every encounter opens a session the batcher must be able to *step the real model*
rather than approximate it. And for a save to replay to the same place, an ability
activation is an input and has to be recorded as one — same fight plus same inputs, same
outcome. A fight that resolved one way live and another way on catch-up would be the same
divergence, however the numbers were reached.

**The founder is authorial, not privileged.** Its only difference is that it was constructed
deliberately rather than generated. In combat the player sees and directs every citizen the
same way. Heroism already lives as an accumulated role on `Citizen` and not as a parallel
person type (DEC-0002's shape), and expedition membership requiring that role is a
privilege by another name; unwinding it is its own work, tracked as an issue, and must land
before more gameplay is built on the assumption.

## DEC-0038 — Being fit for the road is computed, never granted

**Accepted** 2026-08-22 · citizens, expeditions, presentation

> **"Hero" is not a profession, a class, or an intrinsic property of a Citizen. Fitness
> for an expedition is a condition derived from capabilities, statistics, equipment and
> current state. The player defines how demanding the criterion is, and the system
> determines which Citizens meet it.**

**Two questions, not one, and they must not merge.** *Structural aptitude* asks whether
this person is built to be exposed to the outside at all. *Current availability* asks
whether they can leave now. A capable citizen who is wounded, exhausted or already
committed is temporarily out; an unfit citizen is not a candidate at any hour of any day.
Collapsing them is how a flag gets reinvented: one boolean that means both "able" and
"free" has to be set by hand, because nothing can compute it.

The second half already exists and is already separate: `Citizen.CanJoinExpedition` and
`Citizen.AvailabilityReason` answer "now", and `CityWorld` consults them at dispatch. What
is missing is the first half.

**The founder is not the yardstick.** Every arrival already gets a cube of their own —
`MigrantGenerator.Profile` builds it through `CubeScoring.GenerateOrdinaryProfile`, seeded
by the city, the arrival tick and the citizen id, so two migrants are two different people
with different capabilities. Aptitude therefore needs no second person type and no
"explorer" category: it reads what the Cube already wrote. The Cube says who someone is;
the expedition system interprets those capabilities and decides how prepared they are to
face the world.

**The flag stops being the authority.** `Citizen.IsHero` is `RoleId.Hero`, granted by hand
through `CityWorld.TryIncorporateHero`. Dispatch already stopped consulting it — membership
is availability, not identity (DEC-0037) — but the expedition panel did not, so the panel
still offers "incorporate as hero" instead of a row, and still tells the player to pick
"incorporated heroes". At most the role survives as derived or compatibility data. It may
never again decide who is allowed to leave.

**How demanding to be is the player's decision.** The criterion is configurable — from
"anyone who clears a floor" to "only the best available" — which turns squad selection into
a wager instead of a lookup: how much risk am I willing to take, and what quality of
squadron do I want out there. The consequence is that the number of expeditions a city can
run at once follows from how many citizens meet the standard the player set, not from how
many people someone remembered to flag.

**A refusal owes a reason.** "Not fit" is useless; "Body below the floor", "maximum stamina
too low", "currently wounded" is a decision the player can act on. The machinery for that
predates the verdict: `StatisticsBreakdown` already carries the base cube value, gear
support, the condition factor, the per-face calculations and any applied cap.

*Why it is restated here:* this is DEC-0002 in another costume. Lineage is the most natural
place in this design to accidentally put a bonus; a hero flag is the most natural place to
accidentally put a class. The thresholds themselves are deliberately not decided here — a
floor is balance, and balance is measured, not asserted.

## DEC-0039 — A conversation is a framed box that shows who is talking

**Accepted** 2026-08-22 · presentation, narrative

> **Dialogue is presented in a framed box with the speaker's identity beside the text — a
> portrait frame and a name — and the camera, not the surface, is what puts the words on
> the character.**

This retires the world balloon anchored over the speaker (the rule this entry replaces,
`DEC-0016`, kept in `git log`). The balloon obstructs, and inside a persistent HUD it is
expensive to place: it is a `Control` the night repositions by hand every time the
projection moves, clamped between the city panel and the expedition rail, dodging the
status bar above and the action dock below. Proximity to the speaker was bought by making
the surface compete with the HUD for space, and the hand-measurement that placement
requires is what let a sizing defect hide the entire opening scene behind a 380×900 black
column.

**What must not come back.** The balloon replaced a bottom band, and the band's failure was
not its position: it *gave the words no visible speaker*, so the player read a caption bar
while the character teaching them stood elsewhere on screen. A box that ships without a
visible speaker is that band under a new name. Identity is the box's first element, not a
later improvement — and the camera closes the rest of the distance by stepping toward
whoever is talking, in the discrete steps the project already uses to enter a building,
never a continuous glide.

**Art is not the gate.** Fonts are the only assets this design treats as settled. The
portrait frame renders a deliberate empty state until per-speaker art exists; the lineage
splashes that exist today are usable but not final — they carry backgrounds, and the
intent is character-only. A missing portrait must read as a frame waiting, never as a
surface that failed to load.

**Who is speaking is data.** The speaker and whether a line is speech or narration are
fields of the node, resolved by whoever renders it. They are not a hand-maintained set of
ids: that is what the first night does today, with one id in the set and a second render
path that draws a speech tail without consulting it — which presents narration *about* the
spirit as the spirit narrating itself.

## DEC-0040 — What you can build, and what you can do with what you built

**Accepted** 2026-08-22 · city, presentation

> **The construction surface answers one question — *what can I build?* A building
> that already exists answers a different one, on its own surface — *what can I do
> with this?* Phases, upgrades and every later improvement belong to the second.**

**A thing that exists is not an option to make it.** The Founding Site already
obeys half of this: `_authorizeButton.Visible = !hasHome`, so the site stops being
offered once it stands. Its *modules* do not — Bedroll, Cache and Canopy are the
shelter's own phases and they are chosen from the construction panel, which is the
menu of things the city does not have yet. That is the shape this decision
forbids, and forbids generally rather than for the shelter: whatever evolves after
it is built evolves on its own surface.

**The split is by question, not by widget.** Construction holds candidates,
prices and the act of starting one. A building holds its state, its stock, its
workers, and the phases or upgrades still open to it. A surface that lists an
existing building among things to build is answering the wrong question, and the
player pays for it twice: the menu grows with things they already own, and the
building they are looking at cannot tell them what it could become.

**The responsibility outlives its shell.** `BuildingDetailView` was retired in
issue #20 and replaced by the contextual `BuildingInspector`; `ui-patterns.md` and
`architecture.md` §10 both record that. This decision is about the *responsibility*
and not the shell: whatever surface a building speaks through — inspector, panel,
zoomed view — it is the one that owns upgrades. Retiring a shell must never be
read as retiring the question it answered.

**Why it is written before the surfaces are rebuilt.** The alternative is
designing an upgrade control inside the construction panel because that is where
the module buttons happen to live today, and moving it later. A pattern decided
after the components are placed is a pattern nobody follows.

## DEC-0041 — A structure is four flat views, sliced and projected like the ground

**Accepted** 2026-11-30 · presentation, art pipeline · GitHub #104

> **A structure in the macro is drawn from four orthographic views — front, side,
> top, back. The game slices the volume they describe into planes parallel to the
> facade and projects each with the ground's own `StreetDepthProjection`. Every
> angle comes from those four images; none is authored.**

**Why not frames per angle.** Precapturing views every few degrees multiplies by
lateral position, by depth, by phase and by building, and every frame would need
its own retouch. A pan step of the camera is 4 px, so any bucket wide enough to
keep the count manageable would visibly snap. Slices change with every step, and
retouching four images retouches every angle.

**Why the ground's projection.** Two perspective systems on one screen disagree
somewhere. Sharing the function makes disagreement impossible: a side wall shows
on the side that faces the screen centre at exactly the angle the ground has there,
and the roof keeps the ground's compression on every street.

**What it replaces.** `visual-language.md` asked for a roof plane authored per
camera rest row, inventory §9.6 for one flat facade and no lateral variants, and
`frontage-and-corridors.md` §12.3 for five fixed views chosen by camera. The
argument against lateral variants was the door: an interaction anchor must not
depend on art. It still does not — the facade is the front slice and the only rect
anchors and hit-testing read.

**What it keeps.** Still 2D: every slice is a flat sprite rescaled by code, the
same means as the ground; nothing is a mesh, nothing is lit or rotated by the
engine. Navigation still comes only from the domain footprint (§3.4); the views
measure the solid part of that footprint and are drawn at their own size, never
stretched to a frontage (§12.2).

## DEC-0042 — Art standard: a 32 × 32 tile at 1:1 density; LPC citizens stay at half scale

**Accepted** 2026-11-30 · presentation, art pipeline

> **The reference is a 32 × 32 tile at 1:1 density: one source pixel is one pixel
> of the 1280 × 720 base render, before zoom, perspective or window stretch. Final
> world art is designed at that density from the start. LPC citizens are the one
> documented exception: 64 × 64 cells drawn at 0.5 while LPC is their source.**

**Why the exception.** LPC draws the figure at ~46 px in a 64 cell. Kept at the
size it has in the world (~23 px beside 32 px tiles), it can only reach 1:1 by
being reduced or redrawn at ~24 px; drawn at scale 1 it doubles its size in the
world. Scale 1 was tried on 2026-11-30 and reverted. While LPC is the source the
citizen keeps its scale, its 64 × 64 cells (the empty 128 padding they once had is
gone, the pixels are unchanged) and its size.

**What it settles.** The Eirune ground is the only set adapted today. Kenney
assets stay as provisional placeholders, neither deleted nor replaced. Structures
and every other element are pending adaptation to the 32 × 32, 1:1 standard and are
reworked progressively, not all at once. No asset compensates a resolution
difference with an arbitrary scale.

**What it closes.** Further changes to the citizens' scale or resolution are out of
scope until the character source format itself is replaced.
