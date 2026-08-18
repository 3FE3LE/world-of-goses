namespace WorldofGoses.Domain;

/// <summary>
/// docs/systems/expeditions.md: an active expedition is a journey
/// with a shape, not an opaque timer.
/// <para>
/// Every phase boundary is a <strong>place on the road</strong>, crossed by
/// walking to it — never a share of a duration. They used to be quarters, which
/// is why a party could stand at the encounter site for a quarter of the trip
/// after a fight that had already ended. How long a phase lasts is therefore an
/// outcome, not a property: it is however long the distance takes at the pace it
/// is walked, plus whatever the road charges. The terminal
/// <see cref="Resolved"/> phase is set together with
/// <see cref="ExpeditionStatus"/> leaving Active.
/// </para>
/// <para>
/// <see cref="Retreating"/> and <see cref="Returning"/> are both the walk home and
/// neither hands over to the other: which one it is says <em>why</em> the party
/// turned around, not how far it still has to go.
/// </para>
/// <para>
/// <see cref="Encounter"/> is where a party is standing and fighting, and it is not
/// once-only: a diced road holds as many meetings as it holds, so it is re-entered
/// from <see cref="Objective"/> and hands the road back to it afterwards.
/// <see cref="Outbound"/> and <see cref="Objective"/> are therefore the same
/// activity — exploring outward — separated only by whether anything has been met
/// yet, which is what the route strip shows the player.
/// </para>
/// There is no
/// separate "Preparing" phase: team selection happens in the UI before
/// <see cref="CityWorld.StartExpedition"/> ever creates the expedition, so
/// the object only exists once the team has already departed.
/// </summary>
public enum ExpeditionPhase
{
    Outbound = 0,
    Encounter = 1,
    Objective = 2,
    Returning = 3,
    Resolved = 4,
    Retreating = 5,
}
