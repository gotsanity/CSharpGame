using Game.Core;

namespace Game.Tests.Simulation;

public class VisionTests
{
    [Fact]
    public void With_no_light_and_no_darkvision_the_player_sees_only_their_own_tile()
    {
        var run = Run.Create(1, Layouts.Parse(
            Layouts.InTheDark,
            "#######",
            "#.....#",
            "#..@..#",
            "#.....#",
            "#######"));

        Assert.Equal(
            [
                "",
                "",
                "   x",
                "",
                "",
            ],
            Layouts.DrawSight(run.Snapshot()));
    }

    [Fact]
    public void A_lit_torch_gives_bright_light_within_20_ft_and_dim_light_from_20_to_40_ft()
    {
        // A diagonal step counts 5 ft like any other, so the lit areas are squares: bright 4 tiles out, dim 8.
        var run = Run.Create(1, Layouts.Parse(
            Layouts.WithTorch,
            "#####################",
            "#...................#",
            "#...................#",
            "#...................#",
            "#...................#",
            "#...................#",
            "#...................#",
            "#...................#",
            "#...................#",
            "#...................#",
            "#.........@.........#",
            "#...................#",
            "#...................#",
            "#...................#",
            "#...................#",
            "#...................#",
            "#...................#",
            "#...................#",
            "#...................#",
            "#...................#",
            "#####################"));

        Assert.Equal(
            [
                "",
                "",
                "  DDDDDDDDDDDDDDDDD",
                "  DDDDDDDDDDDDDDDDD",
                "  DDDDDDDDDDDDDDDDD",
                "  DDDDDDDDDDDDDDDDD",
                "  DDDDBBBBBBBBBDDDD",
                "  DDDDBBBBBBBBBDDDD",
                "  DDDDBBBBBBBBBDDDD",
                "  DDDDBBBBBBBBBDDDD",
                "  DDDDBBBBBBBBBDDDD",
                "  DDDDBBBBBBBBBDDDD",
                "  DDDDBBBBBBBBBDDDD",
                "  DDDDBBBBBBBBBDDDD",
                "  DDDDBBBBBBBBBDDDD",
                "  DDDDDDDDDDDDDDDDD",
                "  DDDDDDDDDDDDDDDDD",
                "  DDDDDDDDDDDDDDDDD",
                "  DDDDDDDDDDDDDDDDD",
                "",
                "",
            ],
            Layouts.DrawSight(run.Snapshot()));
    }

    [Fact]
    public void Torchlight_lights_the_walls_it_reaches_and_stops_at_40_ft_down_a_corridor()
    {
        var run = Run.Create(1, Layouts.Parse(
            Layouts.WithTorch,
            "###############",
            "#@............#",
            "###############"));

        Assert.Equal(
            [
                "BBBBBBDDDD",
                "BBBBBBDDDD",
                "BBBBBBDDDD",
            ],
            Layouts.DrawSight(run.Snapshot()));
    }

    [Fact]
    public void A_wall_blocks_sight_and_light_of_the_tiles_behind_it()
    {
        var run = Run.Create(1, Layouts.Parse(
            Layouts.WithTorch,
            "###########",
            "#....#....#",
            "#.@..#....#",
            "#....#....#",
            "###########"));

        Assert.Equal(
            [
                "BBBBBB",
                "BBBBBB",
                "BBBBBB",
                "BBBBBB",
                "BBBBBB",
            ],
            Layouts.DrawSight(run.Snapshot()));
    }

    [Fact]
    public void A_pillar_casts_a_shadow_that_hides_the_tiles_straight_behind_it()
    {
        var run = Run.Create(1, Layouts.Parse(
            Layouts.WithTorch,
            "##########",
            "#........#",
            "#........#",
            "#@.#.....#",
            "#........#",
            "#........#",
            "##########"));

        var sight = run.Snapshot().Sight;

        Assert.True(sight.CanSee(new Position(3, 3)), "the pillar itself is lit and in view");
        Assert.False(sight.CanSee(new Position(4, 3)));
        Assert.False(sight.CanSee(new Position(5, 3)));
        Assert.False(sight.CanSee(new Position(8, 3)));
        Assert.False(sight.CanSee(new Position(9, 3)), "the wall straight behind the pillar is in its shadow");
        Assert.True(sight.CanSee(new Position(4, 2)), "the shadow is narrow beside the pillar");
        Assert.True(sight.CanSee(new Position(4, 4)), "the shadow is narrow beside the pillar");
        Assert.True(sight.CanSee(new Position(8, 1)));
        Assert.True(sight.CanSee(new Position(8, 5)));
    }

    [Fact]
    public void Line_of_sight_is_symmetric_around_a_pillar()
    {
        string[] rows =
        [
            "##########",
            "#........#",
            "#..#.....#",
            "#........#",
            "#....#...#",
            "#........#",
            "##########",
        ];

        // With darkvision reaching the whole room, sight is decided by line of sight alone.
        var floor = TileMap.FromRows(rows);
        var seeing = new CreatureSetup(default) { DarkvisionFeet = 60 };
        var sights = new Dictionary<Position, Sight>();
        for (var y = 0; y < floor.Height; y++)
        {
            for (var x = 0; x < floor.Width; x++)
            {
                var at = new Position(x, y);
                if (floor[at] == Tile.Floor)
                {
                    var setup = new RunSetup(floor, new ValueList<CreatureSetup>([seeing with { Position = at }]));
                    sights[at] = Run.Create(1, setup).Snapshot().Sight;
                }
            }
        }

        foreach (var (a, sightOfA) in sights)
        {
            foreach (var (b, sightOfB) in sights)
            {
                Assert.True(sightOfA.CanSee(b) == sightOfB.CanSee(a), $"{a} and {b} disagree about seeing each other");
            }
        }

        Assert.False(sights[new Position(1, 2)].CanSee(new Position(5, 2)), "the pillar at (3, 2) blocks the row behind it");
    }
}
