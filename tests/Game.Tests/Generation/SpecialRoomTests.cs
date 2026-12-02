using Game.Core;
using static Game.Tests.Generation.GraphChecks;

namespace Game.Tests.Generation;

/// <summary>Property tests for the special rooms assigned from each floor's room graph, over many runs and every floor.</summary>
public class SpecialRoomTests
{
    private const int RunCount = 150;

    private static readonly Dictionary<GeneratorType, Lazy<List<FloorMap>>> AllFloors =
        Enum.GetValues<GeneratorType>().ToDictionary(
            generator => generator,
            generator => new Lazy<List<FloorMap>>(() =>
                (from runSeed in Enumerable.Range(0, RunCount)
                 from number in Enumerable.Range(1, Floors.Count)
                 select Floors.Generate((ulong)runSeed * 104729, number, generator)).ToList()));

    public static TheoryData<GeneratorType> Generators() => new(Enum.GetValues<GeneratorType>());

    private static List<FloorMap> Many(GeneratorType generator) => AllFloors[generator].Value;

    [Theory]
    [MemberData(nameof(Generators))]
    public void Every_room_has_exactly_one_role_entry(GeneratorType generator)
    {
        foreach (var floor in Many(generator))
        {
            Assert.Equal(floor.Rooms.Rooms.Count, floor.Roles.Count);
        }
    }

    [Theory]
    [MemberData(nameof(Generators))]
    public void Floor_10_always_has_one_boss_arena_and_other_floors_never_do(GeneratorType generator)
    {
        foreach (var floor in Many(generator))
        {
            var arenas = RoomsWith(floor, RoomRole.BossArena);
            if (floor.Number == Floors.Count)
            {
                // The arena is where the last floor ends: the room the stairs would be in, farthest from the start.
                Assert.Equal([floor.StairsRoom], arenas);
            }
            else
            {
                Assert.Empty(arenas);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Generators))]
    public void The_lair_is_the_room_farthest_from_the_start_other_than_the_stairs_room(GeneratorType generator)
    {
        foreach (var floor in Many(generator))
        {
            var distances = Distances(floor.Rooms, floor.StartRoom);
            var others = floor.Rooms.Rooms.Select(room => room.Id).Where(id => id != floor.StartRoom && id != floor.StairsRoom).ToList();
            var farthest = others.Max(id => distances[id]);

            var lair = Assert.Single(RoomsWith(floor, RoomRole.Lair));
            Assert.Equal(farthest, distances[lair]);

            // Ties go to the lowest room id.
            Assert.Equal(others.First(id => distances[id] == farthest), lair);
        }
    }

    [Theory]
    [MemberData(nameof(Generators))]
    public void Trap_rooms_are_chokepoints_of_the_room_graph(GeneratorType generator)
    {
        var traps = 0;
        foreach (var floor in Many(generator))
        {
            foreach (var trap in RoomsWith(floor, RoomRole.Trap))
            {
                Assert.True(IsChokepoint(floor.Rooms, trap), $"trap room {trap} on floor {floor.Number} is not a chokepoint");
                Assert.NotEqual(floor.StartRoom, trap);
                Assert.NotEqual(floor.StairsRoom, trap);
                traps++;
            }
        }

        Assert.True(traps > Many(generator).Count / 2, $"only {traps} trap rooms on {Many(generator).Count} floors");
    }

    [Theory]
    [MemberData(nameof(Generators))]
    public void Every_vault_is_a_dead_end_behind_a_locked_door_and_its_key_is_reachable_without_passing_that_door(GeneratorType generator)
    {
        var vaults = 0;
        foreach (var floor in Many(generator))
        {
            var locked = floor.Doors.Where(door => door.State == DoorState.Locked).Select(door => door.At).ToHashSet();
            var reachable = Reachable(floor.Tiles, floor.Start, blocked: locked);
            foreach (var vault in RoomsWith(floor, RoomRole.Vault))
            {
                vaults++;
                var room = floor.Rooms.Rooms[vault];
                var edge = Assert.Single(floor.Rooms.Edges, e => e.A == vault || e.B == vault);
                var doorway = edge.A == vault ? edge.DoorA : edge.DoorB;

                Assert.NotEqual(floor.StartRoom, vault);
                Assert.NotEqual(floor.StairsRoom, vault);
                Assert.Contains(new Door(doorway, DoorState.Locked), floor.Doors);
                var key = Assert.Single(floor.Keys, k => k.Door == doorway);
                Assert.False(room.Bounds.Contains(key.At), "the key is inside its own vault");
                Assert.Contains(key.At, reachable);
                Assert.Equal(Tile.Floor, floor.Tiles[key.At]);
                Assert.NotEqual(floor.Start, key.At);
                Assert.DoesNotContain(new Position(room.Bounds.X, room.Bounds.Y), reachable);
            }

            // Only vault doors are locked, and each has exactly one key.
            Assert.Equal(RoomsWith(floor, RoomRole.Vault).Count, locked.Count);
            Assert.Equal(locked.Count, floor.Keys.Count);
        }

        Assert.True(vaults > Many(generator).Count / 20, $"only {vaults} vaults on {Many(generator).Count} floors");
    }

    [Theory]
    [MemberData(nameof(Generators))]
    public void Every_doorway_has_a_door_and_only_vault_doors_start_shut(GeneratorType generator)
    {
        foreach (var floor in Many(generator))
        {
            var doorways = floor.Rooms.Edges.SelectMany(edge => new[] { edge.DoorA, edge.DoorB }).OrderBy(p => (p.Y, p.X)).ToList();
            Assert.Equal(doorways, floor.Doors.Select(door => door.At).OrderBy(p => (p.Y, p.X)));
            Assert.All(floor.Doors, door => Assert.Contains(door.State, new[] { DoorState.Open, DoorState.Locked }));
        }
    }

    [Theory]
    [MemberData(nameof(Generators))]
    public void Safe_areas_follow_their_schedule_in_a_single_entrance_room_off_every_path_from_start_to_stairs(GeneratorType generator)
    {
        foreach (var floor in Many(generator))
        {
            var safe = RoomsWith(floor, RoomRole.SafeArea);
            Assert.True(safe.Count <= 1);
            if (safe.Count == 0)
            {
                continue;
            }

            var room = safe[0];
            Assert.Equal(1, floor.Rooms.Edges.Count(e => e.A == room || e.B == room));
            Assert.Single(Openings(floor.Tiles, floor.Rooms.Rooms[room]));
            Assert.NotEqual(floor.StartRoom, room);
            Assert.NotEqual(floor.StairsRoom, room);

            // Off the path: with the safe area taken away, the start still reaches the stairs.
            Assert.Contains(floor.StairsRoom, Distances(Without(floor.Rooms, room), floor.StartRoom).Keys);
        }
    }

    [Fact]
    public void Safe_areas_come_on_about_half_the_floors_at_least_once_in_every_two_and_never_on_floor_10()
    {
        var withSafeArea = 0;
        for (ulong runSeed = 0; runSeed < 2000; runSeed++)
        {
            var schedule = Enumerable.Range(1, Floors.Count).Select(number => Floors.HasSafeArea(runSeed, number)).ToList();
            Assert.False(schedule[Floors.Count - 1], "floor 10 has a safe area");
            for (var i = 0; i + 1 < Floors.Count; i++)
            {
                Assert.True(schedule[i] || schedule[i + 1], $"run seed {runSeed}: floors {i + 1} and {i + 2} both lack a safe area");
            }

            withSafeArea += schedule.Count(has => has);
        }

        // The rules force at least five safe areas a run (floors 9 and one of every pair before it): 50% is the floor.
        Assert.InRange(100.0 * withSafeArea / (2000 * Floors.Count), 50.0, 65.0);
    }

    [Theory]
    [MemberData(nameof(Generators))]
    public void Each_generated_floor_has_a_safe_area_exactly_when_its_schedule_says_so(GeneratorType generator)
    {
        for (ulong runSeed = 0; runSeed < 60; runSeed++)
        {
            for (var number = 1; number <= Floors.Count; number++)
            {
                var floor = Floors.Generate(runSeed, number, generator);
                Assert.Equal(Floors.HasSafeArea(runSeed, number), floor.Roles.Contains(RoomRole.SafeArea));
            }
        }
    }

    [Fact]
    public void The_safe_area_schedule_is_fixed_by_the_run_seed_and_varies_between_runs()
    {
        static string Schedule(ulong seed) =>
            string.Concat(Enumerable.Range(1, Floors.Count).Select(number => Floors.HasSafeArea(seed, number) ? 'S' : '-'));

        Assert.Equal(Schedule(42), Schedule(42));
        Assert.True(Enumerable.Range(0, 50).Select(seed => Schedule((ulong)seed)).Distinct().Count() > 10);
    }

    [Theory]
    [MemberData(nameof(Generators))]
    public void The_start_room_has_no_role_and_the_stairs_room_none_but_the_last_floors_arena(GeneratorType generator)
    {
        foreach (var floor in Many(generator))
        {
            Assert.Equal(RoomRole.None, floor.Roles[floor.StartRoom]);
            if (floor.Number < Floors.Count)
            {
                Assert.Equal(RoomRole.None, floor.Roles[floor.StairsRoom]);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Generators))]
    public void Role_assignment_is_deterministic_for_a_seed(GeneratorType generator)
    {
        for (ulong runSeed = 0; runSeed < 20; runSeed++)
        {
            var number = 1 + (int)(runSeed % Floors.Count);
            var first = Floors.Generate(runSeed, number, generator);
            var second = Floors.Generate(runSeed, number, generator);
            Assert.Equal(first.Roles, second.Roles);
            Assert.Equal(first.Doors, second.Doors);
            Assert.Equal(first.Keys, second.Keys);
        }
    }

    private static List<int> RoomsWith(FloorMap floor, RoomRole role) =>
        Enumerable.Range(0, floor.Roles.Count).Where(id => floor.Roles[id] == role).ToList();

    /// <summary>Whether taking the room away splits the rest of the room graph apart.</summary>
    private static bool IsChokepoint(RoomGraph graph, int room)
    {
        var rest = Without(graph, room);
        var someOther = room == 0 ? 1 : 0;
        return Distances(rest, someOther).Count < graph.Rooms.Count - 1;
    }

    /// <summary>The graph with every corridor of <paramref name="room"/> removed (the room itself stays, cut off).</summary>
    private static RoomGraph Without(RoomGraph graph, int room) =>
        graph with { Edges = new ValueList<RoomEdge>(graph.Edges.Where(e => e.A != room && e.B != room)) };

    private static HashSet<Position> Reachable(TileMap tiles, Position from, HashSet<Position> blocked)
    {
        var seen = new HashSet<Position> { from };
        var frontier = new Queue<Position>([from]);
        while (frontier.TryDequeue(out var position))
        {
            foreach (var direction in Enum.GetValues<Direction>())
            {
                var next = position.Step(direction);
                if (tiles[next] == Tile.Floor && !blocked.Contains(next) && seen.Add(next))
                {
                    frontier.Enqueue(next);
                }
            }
        }

        return seen;
    }
}
