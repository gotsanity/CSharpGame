using Game.Core;

namespace Game.Tests.Simulation;

public class DarkvisionTests
{
    [Fact]
    public void Darkvision_sees_dark_tiles_within_its_range_as_dim_light()
    {
        var run = Run.Create(1, Layouts.Parse(
            Layouts.InTheDark with { DarkvisionFeet = 30 },
            "###############",
            "#@............#",
            "###############"));

        // 30 ft is 6 tiles; beyond that the corridor is dark and out of sight.
        Assert.Equal(
            [
                "DDDDDDDD",
                "DDDDDDDD",
                "DDDDDDDD",
            ],
            Layouts.DrawSight(run.Snapshot()));
    }

    [Fact]
    public void Darkvision_sees_dim_light_within_its_range_as_bright()
    {
        // A torch-bearer 9 tiles east lights x 6-14 brightly and x 2-5 and 15-18 dimly. The player's 30-ft
        // darkvision reaches 6 tiles (x 0-7): the darkness there reads as dim and the dim light as bright.
        var run = Run.Create(1, Layouts.Parse(
            Layouts.InTheDark with { DarkvisionFeet = 30 },
            Layouts.WithTorch,
            "###################",
            "#@........c.......#",
            "###################"));

        Assert.Equal(
            [
                "DDBBBBBBBBBBBBBDDDD",
                "DDBBBBBBBBBBBBBDDDD",
                "DDBBBBBBBBBBBBBDDDD",
            ],
            Layouts.DrawSight(run.Snapshot()));
    }

    [Fact]
    public void Darkvision_does_not_see_through_walls()
    {
        var run = Run.Create(1, Layouts.Parse(
            Layouts.InTheDark with { DarkvisionFeet = 60 },
            "#########",
            "#.@.#...#",
            "#########"));

        Assert.Equal(
            [
                "DDDDD",
                "DDDDD",
                "DDDDD",
            ],
            Layouts.DrawSight(run.Snapshot()));
    }
}
