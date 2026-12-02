using Game.Core;

namespace Game.Tests.Simulation;

public class DoorTests
{
    // The first run seed whose first floor has a locked vault.
    private static readonly Lazy<ulong> VaultSeed = new(() => FirstSeed(floor => floor.Keys.Count > 0));

    [Fact]
    public void A_generated_floor_shows_its_doors_and_keys_and_special_rooms_in_the_snapshot()
    {
        var floor = Floors.Generate(VaultSeed.Value, 1);
        var snapshot = Run.Create(VaultSeed.Value).Snapshot();

        Assert.Equal(floor.Doors, snapshot.Doors);
        Assert.Equal(floor.Keys, snapshot.Keys);
        Assert.Empty(snapshot.KeysHeld);
        var expected = floor.Rooms.Rooms
            .Where(room => floor.Roles[room.Id] != RoomRole.None)
            .Select(room => new SpecialRoom(room.Id, floor.Roles[room.Id], room.Bounds));
        Assert.Equal(expected, snapshot.SpecialRooms);
    }

    [Fact]
    public void O_closes_an_adjacent_open_door_which_then_blocks_movement_and_sight_and_O_opens_it_again()
    {
        var run = Run.Create(VaultSeed.Value);
        var door = run.Snapshot().Doors.First(d => d.State == DoorState.Open).At;
        var (near, toDoor) = Approach(run.Snapshot(), door);
        Walker.WalkTo(run, near);
        var beyond = door.Step(toDoor);
        Assert.True(run.Snapshot().Sight.CanSee(beyond), "the tile past the open door is out of sight to begin with");

        var tick = run.Snapshot().Tick;
        run.Submit(new OpenCloseCommand(tick, run.PlayerId, Direction: null));
        run.Advance(1);

        Assert.Contains(new Door(door, DoorState.Closed), run.Snapshot().Doors);
        Assert.Equal(new DoorClosed(tick, run.PlayerId, door), run.Events[^1]);
        Assert.False(run.Snapshot().Sight.CanSee(beyond), "the closed door does not block sight");

        run.Submit(new MoveCommand(run.Snapshot().Tick, run.PlayerId, toDoor));
        run.Advance(5);
        Assert.Equal(near, run.Snapshot().Player.Position);
        Assert.IsType<CreatureBlocked>(run.Events[^1]);

        tick = run.Snapshot().Tick;
        run.Submit(new OpenCloseCommand(tick, run.PlayerId, toDoor));
        run.Advance(1);

        Assert.Contains(new Door(door, DoorState.Open), run.Snapshot().Doors);
        Assert.Equal(new DoorOpened(tick, run.PlayerId, door), run.Events[^1]);
        Assert.True(run.Snapshot().Sight.CanSee(beyond));
        AssertReplays(run);
    }

    [Fact]
    public void A_locked_door_stays_shut_until_the_player_holds_its_key()
    {
        var run = Run.Create(VaultSeed.Value);
        var key = run.Snapshot().Keys[0];
        var (near, toDoor) = Approach(run.Snapshot(), key.Door);
        Walker.WalkTo(run, near);

        var tick = run.Snapshot().Tick;
        run.Submit(new OpenCloseCommand(tick, run.PlayerId, toDoor));
        run.Advance(1);

        Assert.Contains(new Door(key.Door, DoorState.Locked), run.Snapshot().Doors);
        Assert.Equal(new DoorIsLocked(tick, run.PlayerId, key.Door), run.Events[^1]);

        // Walking onto the key picks it up.
        Walker.WalkTo(run, key.At);
        Assert.Contains(run.Events, e => e is KeyPickedUp picked && picked.At == key.At && picked.Door == key.Door);
        Assert.Equal([key.Door], run.Snapshot().KeysHeld);
        Assert.DoesNotContain(key, run.Snapshot().Keys);

        Walker.WalkTo(run, near);
        tick = run.Snapshot().Tick;
        run.Submit(new OpenCloseCommand(tick, run.PlayerId, toDoor));
        run.Advance(1);

        Assert.Contains(new Door(key.Door, DoorState.Open), run.Snapshot().Doors);
        Assert.Equal(
            [new DoorUnlocked(tick, run.PlayerId, key.Door), new DoorOpened(tick, run.PlayerId, key.Door)],
            run.Events.Where(e => e.Tick == tick));
        Walker.WalkTo(run, key.Door);
        AssertReplays(run);
    }

    [Fact]
    public void O_with_no_door_next_to_the_player_does_nothing_but_say_so()
    {
        var run = Run.Create(VaultSeed.Value);
        var before = run.Snapshot();
        Assert.DoesNotContain(before.Doors, d => Math.Max(Math.Abs(d.At.X - before.Player.Position.X), Math.Abs(d.At.Y - before.Player.Position.Y)) <= 1);

        run.Submit(new OpenCloseCommand(0, run.PlayerId, Direction: null));
        run.Submit(new OpenCloseCommand(0, run.PlayerId, Direction.East));
        run.Advance(1);

        Assert.Equal(before.Doors, run.Snapshot().Doors);
        Assert.Equal(
            [new NoDoorToOpenOrClose(0, run.PlayerId, null), new NoDoorToOpenOrClose(0, run.PlayerId, Direction.East)],
            run.Events);
    }

    [Fact]
    public void Keys_and_doors_belong_to_their_floor()
    {
        var run = Run.Create(VaultSeed.Value);
        Walker.WalkTo(run, run.Snapshot().Keys[0].At);
        Walker.WalkTo(run, run.Snapshot().Stairs!.Value);
        run.Submit(new TakeStairsCommand(run.Snapshot().Tick, run.PlayerId));
        run.Advance(1);

        var next = Floors.Generate(VaultSeed.Value, 2);
        Assert.Equal(next.Doors, run.Snapshot().Doors);
        Assert.Equal(next.Keys, run.Snapshot().Keys);
        Assert.Empty(run.Snapshot().KeysHeld);
    }

    /// <summary>A floor tile orthogonally next to <paramref name="door"/>, outside any doorway, and the way to the door from it.</summary>
    private static (Position Near, Direction ToDoor) Approach(RunSnapshot snapshot, Position door)
    {
        var doors = snapshot.Doors.Select(d => d.At).ToHashSet();
        foreach (var toDoor in new[] { Direction.North, Direction.East, Direction.South, Direction.West })
        {
            var (dx, dy) = toDoor.Offset();
            var near = new Position(door.X - dx, door.Y - dy);
            var reachable = Walker.Reachable(snapshot, snapshot.Player.Position);
            if (snapshot.Map[near] == Tile.Floor && !doors.Contains(near) && reachable.Contains(near) && snapshot.Map[door.Step(toDoor)] == Tile.Floor)
            {
                return (near, toDoor);
            }
        }

        throw new InvalidOperationException($"No way up to the door at {door}.");
    }

    private static ulong FirstSeed(Func<FloorMap, bool> wanted)
    {
        for (ulong seed = 0; ; seed++)
        {
            if (wanted(Floors.Generate(seed, 1)))
            {
                return seed;
            }
        }
    }

    private static void AssertReplays(Run run)
    {
        var replay = Run.Replay(run.Record());
        Assert.Equal(run.Snapshot(), replay.Snapshot());
        Assert.Equal(run.Events, replay.Events);
    }
}
