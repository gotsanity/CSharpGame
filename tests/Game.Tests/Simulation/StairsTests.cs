using Game.Core;

namespace Game.Tests.Simulation;

public class StairsTests
{
    private const ulong Seed = 2026;

    [Fact]
    public void A_run_starts_at_the_start_of_its_generated_first_floor()
    {
        var snapshot = Run.Create(Seed).Snapshot();
        var floor = Floors.Generate(Seed, 1);

        Assert.Equal(1, snapshot.FloorNumber);
        Assert.Equal(floor.Tiles, snapshot.Map);
        Assert.Equal(floor.Start, snapshot.Player.Position);
        Assert.Equal(floor.Stairs, snapshot.Stairs);
    }

    [Fact]
    public void Taking_the_stairs_while_standing_on_them_moves_the_player_to_the_start_of_the_next_floor()
    {
        var run = Run.Create(Seed);
        Walker.WalkTo(run, run.Snapshot().Stairs!.Value);
        var tick = run.Snapshot().Tick;

        run.Submit(new TakeStairsCommand(tick, run.PlayerId));
        run.Advance(1);

        var next = Floors.Generate(Seed, 2);
        var snapshot = run.Snapshot();
        Assert.Equal(2, snapshot.FloorNumber);
        Assert.Equal(next.Tiles, snapshot.Map);
        Assert.Equal(next.Start, snapshot.Player.Position);
        Assert.Equal(next.Stairs, snapshot.Stairs);
        Assert.Null(snapshot.Player.Heading);
        Assert.Equal(new CreatureDescended(tick, run.PlayerId, 2, next.Start), run.Events[^1]);
    }

    [Fact]
    public void A_new_floor_starts_unexplored_and_the_player_sees_from_the_start_at_once()
    {
        var run = Run.Create(Seed);
        Walker.WalkTo(run, run.Snapshot().Stairs!.Value);

        run.Submit(new TakeStairsCommand(run.Snapshot().Tick, run.PlayerId));
        run.Advance(1);

        var snapshot = run.Snapshot();
        var next = Floors.Generate(Seed, 2);
        Assert.True(snapshot.Sight.CanSee(next.Start), "the player cannot see the tile it arrived on");
        Assert.Equal(next.Tiles.Width, snapshot.Explored.Width);
        Assert.Equal(next.Tiles.Height, snapshot.Explored.Height);

        // Everything explored is in sight: nothing carried over from floor 1, such as the route walked there.
        for (var y = 0; y < snapshot.Map.Height; y++)
        {
            for (var x = 0; x < snapshot.Map.Width; x++)
            {
                var position = new Position(x, y);
                Assert.Equal(snapshot.Sight.CanSee(position), snapshot.Explored[position]);
            }
        }
    }

    [Fact]
    public void A_hand_built_floor_has_no_stairs_so_the_run_stays_on_it()
    {
        var map = TileMap.FromRows("#####", "#...#", "#####");
        var run = Run.Create(3, new RunSetup(map, new ValueList<CreatureSetup>([new CreatureSetup(new Position(1, 1))])));

        run.Submit(new TakeStairsCommand(0, run.PlayerId));
        run.Advance(1);

        var snapshot = run.Snapshot();
        Assert.Null(snapshot.Stairs);
        Assert.Equal(1, snapshot.FloorNumber);
        Assert.Equal(map, snapshot.Map);
        Assert.Equal([new NoStairsHere(0, run.PlayerId, new Position(1, 1))], run.Events);
        Assert.Equal(snapshot, Run.Replay(run.Record()).Snapshot());
    }

    [Fact]
    public void A_held_move_ends_on_arrival_so_the_player_stands_at_the_start()
    {
        var run = Run.Create(Seed);
        Walker.WalkTo(run, run.Snapshot().Stairs!.Value);
        var tick = run.Snapshot().Tick;

        // The move is held when the stairs are taken: it must not carry the player off across the new floor.
        run.Submit(new MoveCommand(tick, run.PlayerId, Direction.East));
        run.Submit(new TakeStairsCommand(tick, run.PlayerId));
        run.Advance(30);

        var player = run.Snapshot().Player;
        Assert.Null(player.Heading);
        Assert.Equal(Floors.Generate(Seed, 2).Start, player.Position);
        Assert.DoesNotContain(run.Events, e => e is CreatureMoved && e.Tick >= tick);
    }

    [Fact]
    public void Taking_the_stairs_anywhere_else_does_nothing_but_say_so()
    {
        var run = Run.Create(Seed);
        var before = run.Snapshot();

        run.Submit(new TakeStairsCommand(5, run.PlayerId));
        run.Advance(10);

        var after = run.Snapshot();
        Assert.Equal(1, after.FloorNumber);
        Assert.Equal(before.Map, after.Map);
        Assert.Equal(before.Player.Position, after.Player.Position);
        Assert.Equal([new NoStairsHere(5, run.PlayerId, before.Player.Position)], run.Events);
    }

    [Fact]
    public void Floors_1_to_10_can_be_descended_in_turn_and_there_is_no_floor_11()
    {
        var run = Run.Create(Seed);
        for (var floor = 1; floor < Floors.Count; floor++)
        {
            Assert.Equal(floor, run.Snapshot().FloorNumber);
            Assert.Equal(Floors.Generate(Seed, floor).Tiles, run.Snapshot().Map);
            Walker.WalkTo(run, run.Snapshot().Stairs!.Value);
            run.Submit(new TakeStairsCommand(run.Snapshot().Tick, run.PlayerId));
            run.Advance(1);
        }

        var last = run.Snapshot();
        Assert.Equal(Floors.Count, last.FloorNumber);
        Assert.Equal(Floors.Generate(Seed, Floors.Count).Tiles, last.Map);
        Assert.Null(last.Stairs);

        run.Submit(new TakeStairsCommand(last.Tick, run.PlayerId));
        run.Advance(1);

        Assert.Equal(Floors.Count, run.Snapshot().FloorNumber);
        Assert.Equal(new NoStairsHere(last.Tick, run.PlayerId, last.Player.Position), run.Events[^1]);
        Assert.Equal(Floors.Count - 1, run.Events.OfType<CreatureDescended>().Count());
    }

    [Fact]
    public void A_run_that_took_the_stairs_replays_from_its_record()
    {
        var run = Run.Create(Seed);
        Walker.WalkTo(run, run.Snapshot().Stairs!.Value);
        run.Submit(new TakeStairsCommand(run.Snapshot().Tick, run.PlayerId));
        run.Submit(new MoveCommand(run.Snapshot().Tick + 3, run.PlayerId, Direction.East));
        run.Advance(30);

        var replay = Run.Replay(run.Record());

        Assert.Equal(2, replay.Snapshot().FloorNumber);
        Assert.Equal(run.Snapshot(), replay.Snapshot());
        Assert.Equal(run.Events, replay.Events);
    }

    [Fact]
    public void Each_floor_seed_is_fixed_by_the_run_seed_and_floor_number()
    {
        var seeds = Enumerable.Range(1, Floors.Count).Select(floor => Floors.Seed(Seed, floor)).ToList();

        Assert.Equal(seeds, Enumerable.Range(1, Floors.Count).Select(floor => Floors.Seed(Seed, floor)));
        Assert.Equal(Floors.Count, seeds.Distinct().Count());
        Assert.NotEqual(Floors.Seed(Seed, 1), Floors.Seed(Seed + 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Floors.Seed(Seed, Floors.Count + 1));
    }
}
