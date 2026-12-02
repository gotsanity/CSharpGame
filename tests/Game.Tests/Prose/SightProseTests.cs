using Game.Core;
using Game.Tests.Simulation;
using Game.Tui.Prose;

namespace Game.Tests.Prose;

public class SightProseTests
{
    [Fact]
    public void In_pitch_darkness_the_player_is_told_they_can_see_nothing()
    {
        var run = Run.Create(1, Layouts.Parse(
            Layouts.InTheDark,
            "#####",
            "#.@.#",
            "#####"));

        Assert.Equal(
            "It is pitch dark. You can see nothing beyond your own feet.",
            SightProse.Describe(run.Snapshot()));
    }

    [Fact]
    public void By_torchlight_the_room_its_walls_and_the_time_left_on_the_torch_are_described()
    {
        var run = Run.Create(1, Layouts.Parse(
            Layouts.WithTorch,
            "################",
            "#..............#",
            "#.@............#",
            "#..............#",
            "################"));

        Assert.Equal(
            "Your torch burns steadily, with about 60 minutes left. "
            + "You can see floor stretching 50 ft east to west and 15 ft north to south. "
            + "Walls stand 10 ft to the north, 10 ft to the south and 10 ft to the west; "
            + "to the east the floor runs on into darkness. "
            + "No other creature is in sight.",
            SightProse.Describe(run.Snapshot()));
    }

    [Fact]
    public void Visible_creatures_are_described_by_distance_and_direction_and_hidden_ones_are_not()
    {
        var run = Run.Create(1, Layouts.Parse(
            Layouts.WithTorch,
            "###############",
            "#.....#......c#",
            "#.@...#.......#",
            "#.....#.......#",
            "#....c........#",
            "###############"));

        Assert.EndsWith(
            "You see a creature 15 ft to the southeast.",
            SightProse.Describe(run.Snapshot()));
    }

    [Fact]
    public void Several_creatures_are_listed_nearest_first()
    {
        var run = Run.Create(1, Layouts.Parse(
            Layouts.WithTorch,
            "##########",
            "#....c...#",
            "#........#",
            "#.@......#",
            "#........#",
            "#c.......#",
            "##########"));

        Assert.EndsWith(
            "You see 2 creatures: one 10 ft to the southwest and one 15 ft to the northeast.",
            SightProse.Describe(run.Snapshot()));
    }

    [Fact]
    public void With_darkvision_and_no_light_the_world_is_seen_in_shades_of_grey()
    {
        var run = Run.Create(1, Layouts.Parse(
            Layouts.InTheDark with { DarkvisionFeet = 60 },
            "#####",
            "#.@.#",
            "#####"));

        Assert.StartsWith(
            "You carry no light, but your darkvision shows the dark in shades of grey. ",
            SightProse.Describe(run.Snapshot()));
    }

    [Fact]
    public void A_torch_in_its_last_minute_is_said_to_be_guttering()
    {
        var run = Run.Create(4);
        run.Advance(Torch.BurnTicks - 300);

        Assert.StartsWith("Your torch is guttering and will soon go out. ", SightProse.Describe(run.Snapshot()));
    }
}
