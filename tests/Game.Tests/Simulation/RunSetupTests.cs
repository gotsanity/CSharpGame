using Game.Core;

namespace Game.Tests.Simulation;

public class RunSetupTests
{
    private static readonly TileMap Floor = TileMap.FromRows("#####", "#...#", "#####");

    [Fact]
    public void A_hand_built_run_starts_the_first_creature_as_the_player_on_the_given_floor()
    {
        var run = Run.Create(3, new RunSetup(Floor, new ValueList<CreatureSetup>(
            [new CreatureSetup(new Position(1, 1)), new CreatureSetup(new Position(3, 1)) { SpeedFeet = 25 }])));

        var snapshot = run.Snapshot();
        Assert.Equal(Floor, snapshot.Map);
        Assert.Equal(new Position(1, 1), snapshot.Player.Position);
        Assert.Equal([30, 25], snapshot.Creatures.Select(c => c.SpeedFeet));
    }

    public static TheoryData<CreatureSetup[]> BadCreatures() => new()
    {
        Array.Empty<CreatureSetup>(),
        new[] { new CreatureSetup(new Position(0, 0)) },
        new[] { new CreatureSetup(new Position(9, 9)) },
        new[] { new CreatureSetup(new Position(1, 1)), new CreatureSetup(new Position(1, 1)) },
        new[] { new CreatureSetup(new Position(1, 1)) { SpeedFeet = 0 } },
        new[] { new CreatureSetup(new Position(1, 1)) { DarkvisionFeet = -5 } },
    };

    [Theory]
    [MemberData(nameof(BadCreatures))]
    public void A_setup_without_a_player_or_with_a_creature_off_a_free_floor_tile_is_rejected(CreatureSetup[] creatures)
    {
        Assert.Throws<ArgumentException>(() => Run.Create(3, new RunSetup(Floor, new ValueList<CreatureSetup>(creatures))));
    }

    [Theory]
    [InlineData("#.", "#")]
    [InlineData("#x", "##")]
    public void A_drawn_floor_must_be_rectangular_and_use_only_wall_and_floor(string first, string second)
    {
        Assert.Throws<ArgumentException>(() => TileMap.FromRows(first, second));
    }
}
