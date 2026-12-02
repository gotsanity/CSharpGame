using Game.Core;

namespace Game.Tests.Simulation;

public class WallTests
{
    public static TheoryData<ulong, Direction> SeedsAndDirections()
    {
        var data = new TheoryData<ulong, Direction>();
        foreach (var seed in new ulong[] { 3, 99 })
        {
            foreach (var direction in Enum.GetValues<Direction>())
            {
                data.Add(seed, direction);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(SeedsAndDirections))]
    public void Walking_into_a_wall_is_blocked_and_the_player_stays_in_the_room(ulong seed, Direction direction)
    {
        var run = Run.Create(seed);
        run.Submit(new MoveCommand(Tick: 0, run.PlayerId, direction));

        run.Advance(1_000);

        var snapshot = run.Snapshot();
        Assert.Equal(Tile.Floor, snapshot.Map[snapshot.Player.Position]);
        Assert.Equal(Tile.Wall, snapshot.Map[snapshot.Player.Position.Step(direction)]);
        Assert.All(run.Events.OfType<CreatureMoved>(), moved => Assert.Equal(Tile.Floor, snapshot.Map[moved.To]));
        var blocked = Assert.Single(run.Events.OfType<CreatureBlocked>());
        Assert.Equal(direction, blocked.Direction);
        Assert.Equal(snapshot.Player.Position, blocked.At);
    }
}
