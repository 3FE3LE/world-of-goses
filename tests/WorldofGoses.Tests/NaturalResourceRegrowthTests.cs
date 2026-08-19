using System.Linq;
using WorldofGoses.Domain;
using WorldofGoses.Persistence;
using Xunit;

namespace WorldofGoses.Tests;

/// <summary>
/// The recovery floor. A city that lost an expedition and emptied its store could
/// reach a state it never got out of — no food, no supplies, no dispatch, no food —
/// having done nothing wrong except lose once. What grows now grows back.
///
/// <para>
/// The rule is narrow on purpose, and these tests are mostly about the edges of it:
/// a felled tree's wood and a picked-up stone stay gone, growth never exceeds what
/// the world seeded, and nothing reaches the store without someone walking out to
/// gather it.
/// </para>
/// </summary>
public sealed class NaturalResourceRegrowthTests
{
    [Fact]
    public void ForagedFoodGrowsBackAtTheBoundary()
    {
        CityWorld world = NewWorldPastTheFirstNight();
        NaturalResourcePatch patch = PatchOf(world, ResourceType.WildFood);
        world.GatherFromPatch(patch.Id, unitId: 0, amount: NaturalResourceRegrowth.UnitCapacity);
        Assert.Equal(0, patch.UnitReserves[0]);

        AdvanceToNextRegrowthBoundary(world);

        Assert.Equal(NaturalResourceRegrowth.AmountPerUnit, patch.UnitReserves[0]);
    }

    [Fact]
    public void GrowthNeverExceedsWhatTheWorldSeeded()
    {
        CityWorld world = NewWorldPastTheFirstNight();
        NaturalResourcePatch patch = PatchOf(world, ResourceType.Branches);
        int seeded = patch.TotalReserve;

        // Several boundaries, nothing taken in between. Recovery that overshot the
        // seed would be growth, and growth by waiting is the farm this pillar refuses.
        for (int boundary = 0; boundary < 4; boundary++)
        {
            AdvanceToNextRegrowthBoundary(world);
        }

        Assert.Equal(seeded, patch.TotalReserve);
        Assert.All(
            patch.UnitReserves,
            reserve => Assert.True(reserve <= NaturalResourceRegrowth.UnitCapacity));
    }

    [Fact]
    public void AFelledTreeAndAPickedUpStoneStayGone()
    {
        CityWorld world = NewWorldPastTheFirstNight();
        world.SeedStartingForests();
        NaturalResourcePatch forest = PatchOf(world, ResourceType.Wood);
        NaturalResourcePatch stone = PatchOf(world, ResourceType.SmallStone);
        world.GatherWood(
            new BuildingId(forest.Id),
            unitId: 0,
            amount: CityWorld.StartingTreeWoodReserve);
        world.GatherFromPatch(stone.Id, unitId: 0, amount: NaturalResourceRegrowth.UnitCapacity);

        for (int boundary = 0; boundary < 3; boundary++)
        {
            AdvanceToNextRegrowthBoundary(world);
        }

        // The canon this does not touch: the outside is finite, and what sustains a
        // growing city is still walking further.
        Assert.Equal(0, forest.UnitReserves[0]);
        Assert.Equal(0, stone.UnitReserves[0]);
    }

    [Fact]
    public void RegrowthIsAFloorAndNotAnIncome()
    {
        // Plant fibre rather than wild food: the city eats anything edible at the same
        // boundary that regrows the ground, and a store that shrank because someone had
        // breakfast would say nothing about whether regrowth pays out.
        CityWorld world = NewWorldPastTheFirstNight();
        NaturalResourcePatch patch = PatchOf(world, ResourceType.PlantFiber);
        world.GatherFromPatch(patch.Id, unitId: 0, amount: NaturalResourceRegrowth.UnitCapacity);
        int storedBefore = world.Resources.Total(ResourceType.PlantFiber);

        AdvanceToNextRegrowthBoundary(world);

        // The unit recovered, the store did not. Somewhere to gather from is not the
        // same thing as something gathered.
        Assert.True(patch.UnitReserves[0] > 0);
        Assert.Equal(storedBefore, world.Resources.Total(ResourceType.PlantFiber));
    }

    [Fact]
    public void TheChronicleSaysTheGroundCameBack()
    {
        CityWorld world = NewWorldPastTheFirstNight();
        NaturalResourcePatch patch = PatchOf(world, ResourceType.WildFood);
        world.GatherFromPatch(patch.Id, unitId: 0, amount: NaturalResourceRegrowth.UnitCapacity);

        AdvanceToNextRegrowthBoundary(world);

        // A recovery the player cannot see is one they will not plan around: they have
        // to know there is somewhere to start again rather than guess it.
        Assert.Contains(
            world.Log.Events,
            entry => entry.Kind == WorldEventKind.NaturalResourceRegrew
                && entry.Amount == (int)ResourceType.WildFood);
    }

    [Fact]
    public void ABatchedCatchUpGrowsExactlyWhatALiveSessionGrows()
    {
        CityWorld source = NewWorldPastTheFirstNight();
        NaturalResourcePatch sourcePatch = PatchOf(source, ResourceType.PlantFiber);
        source.GatherFromPatch(
            sourcePatch.Id,
            unitId: 0,
            amount: NaturalResourceRegrowth.UnitCapacity);

        WorldSave save = WorldPersistence.Capture(source);
        CityWorld live = WorldPersistence.FromSave(save);
        CityWorld offline = WorldPersistence.FromSave(save);
        int span = GameClock.TicksPerInGameDay * (NaturalResourceRegrowth.PeriodDays + 1);

        for (int tick = 0; tick < span; tick++) live.AdvanceWorldTick();
        WorldTimeAdvance.Advance(offline, span);

        // A world closed for a week has to come back to the same ground a world left
        // open does, or the recovery becomes a reason to close the game.
        Assert.Equal(
            PatchOf(live, ResourceType.PlantFiber).UnitReserves,
            PatchOf(offline, ResourceType.PlantFiber).UnitReserves);
    }

    /// <summary>
    /// A world whose authored first night is over, because the night holds the
    /// calendar: no day boundary fires while it is running, so a test that skipped it
    /// would assert against a boundary that never happened.
    /// </summary>
    private static CityWorld NewWorldPastTheFirstNight()
    {
        CityWorld world = TestHelpers.NewHeroWorld();
        world.SeedStartingOpportunities();
        Combat.ExpeditionCombatSessionIntegrationTests.DriveNightToDawn(world);
        return world;
    }

    private static NaturalResourcePatch PatchOf(CityWorld world, ResourceType resource) =>
        world.NaturalResourcePatches.Values.First(patch => patch.ResourceType == resource);

    /// <summary>Walks the world to the next day boundary that regrows anything.</summary>
    private static void AdvanceToNextRegrowthBoundary(CityWorld world)
    {
        int safety = GameClock.TicksPerInGameDay * (NaturalResourceRegrowth.PeriodDays + 2);
        int startDay = GameClock.DayNumber(world.CurrentTick);
        while (safety-- > 0)
        {
            world.AdvanceWorldTick();
            int day = GameClock.DayNumber(world.CurrentTick);
            if (day > startDay
                && NaturalResourceRegrowth.IsRegrowthDay(world.CurrentTick)
                && GameClock.IsDaytime(world.CurrentTick))
            {
                // One more tick is not needed: the boundary applies inside the tick
                // that crosses it.
                return;
            }
        }
        Assert.Fail("No regrowth boundary was reached.");
    }
}
