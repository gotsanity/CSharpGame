using Game.Core;
using static Game.Tests.Generation.GraphChecks;

namespace Game.Tests.Generation;

/// <summary>Property tests for floor generation, over many seeds and every floor number.</summary>
public class FloorGenerationTests
{
    private const int SeedCount = 200;

    public static TheoryData<GeneratorType> Generators() => new(Enum.GetValues<GeneratorType>());

    private static IEnumerable<FloorMap> ManyFloors(GeneratorType generator) =>
        from seed in Enumerable.Range(0, SeedCount)
        select FloorGeneration.Generate((ulong)seed * 7919, floorNumber: 1 + seed % Floors.Count, generator);

    [Theory]
    [MemberData(nameof(Generators))]
    public void The_stairs_are_always_reachable_from_the_start(GeneratorType generator)
    {
        foreach (var floor in ManyFloors(generator))
        {
            Assert.Equal(Tile.Floor, floor.Tiles[floor.Start]);
            Assert.Equal(Tile.Floor, floor.Tiles[floor.Stairs]);
            Assert.NotEqual(floor.Start, floor.Stairs);
            Assert.Contains(floor.Stairs, OrthogonallyReachable(floor.Tiles, floor.Start));
        }
    }

    [Theory]
    [MemberData(nameof(Generators))]
    public void The_room_graph_joins_only_adjacent_rooms_and_reaches_every_room(GeneratorType generator)
    {
        foreach (var floor in ManyFloors(generator))
        {
            var rooms = floor.Rooms.Rooms;
            var adjacent = AdjacentPairs(floor);
            Assert.All(floor.Rooms.Edges, edge =>
            {
                Assert.True(edge.A < edge.B, $"edge {edge} is not stored lowest id first");
                Assert.True(adjacent.Contains((edge.A, edge.B)), $"rooms {edge.A} and {edge.B} are not adjacent");
            });
            Assert.Equal(floor.Rooms.Edges.Count, floor.Rooms.Edges.Distinct().Count());
            Assert.Equal(rooms.Count, Distances(floor.Rooms, 0).Count);
            Assert.All(rooms, room => Assert.All(Tiles(room.Bounds), tile => Assert.Equal(Tile.Floor, floor.Tiles[tile])));
        }
    }

    [Theory]
    [MemberData(nameof(Generators))]
    public void The_room_graph_is_exactly_what_the_corridors_physically_connect(GeneratorType generator)
    {
        var mismatches = new List<string>();
        for (ulong runSeed = 0; runSeed < 300; runSeed++)
        {
            for (var number = 1; number <= Floors.Count; number++)
            {
                var floor = Floors.Generate(runSeed, number, generator);
                var problem = PhysicalMismatch(floor);
                if (problem is not null)
                {
                    mismatches.Add($"run seed {runSeed} floor {number}: {problem}");
                }
            }
        }

        Assert.True(mismatches.Count == 0, $"{mismatches.Count} of 3000 floors: {string.Join("; ", mismatches.Take(5))}");
    }

    [Theory]
    [MemberData(nameof(Generators))]
    public void Each_corridor_records_its_doorway_in_the_wall_of_each_room_it_joins(GeneratorType generator)
    {
        foreach (var floor in ManyFloors(generator))
        {
            var rooms = floor.Rooms.Rooms;
            Assert.All(floor.Rooms.Edges, edge =>
            {
                Assert.Contains(edge.DoorA, Openings(floor, rooms[edge.A]));
                Assert.Contains(edge.DoorB, Openings(floor, rooms[edge.B]));
            });
        }
    }

    /// <summary>Why the floor's corridors do not match its room graph, or null if they match exactly.</summary>
    private static string? PhysicalMismatch(FloorMap floor)
    {
        // Each room's floor is its own: a room that ran into another without passing a doorway would share tiles.
        var claimed = new Dictionary<Position, int>();
        foreach (var room in floor.Rooms.Rooms)
        {
            foreach (var tile in RoomFloor(floor, room))
            {
                if (!claimed.TryAdd(tile, room.Id))
                {
                    return $"rooms {claimed[tile]} and {room.Id} share floor at {tile}";
                }
            }
        }

        var networks = CorridorNetworks(floor);
        if (networks.FirstOrDefault(rooms => rooms.Count != 2) is { } odd)
        {
            return $"a corridor network touches rooms [{string.Join(", ", odd)}]";
        }

        var physical = networks.Select(rooms => (rooms.Min, rooms.Max)).Order().ToList();
        var graph = floor.Rooms.Edges.Select(edge => (edge.A, edge.B)).Order().ToList();
        if (!physical.SequenceEqual(graph))
        {
            return $"corridors join {string.Join(" ", physical)} but the graph has {string.Join(" ", graph)}";
        }

        foreach (var room in floor.Rooms.Rooms)
        {
            var degree = floor.Rooms.Edges.Count(edge => edge.A == room.Id || edge.B == room.Id);
            var openings = Openings(floor, room).Count;
            if (openings != degree)
            {
                return $"room {room.Id} has {openings} openings but {degree} corridors";
            }
        }

        return null;
    }

    [Theory]
    [MemberData(nameof(Generators))]
    public void The_room_graph_has_loops_at_about_15_percent_of_the_non_tree_edges_between_adjacent_rooms(GeneratorType generator)
    {
        var loopsAdded = 0;
        var loopsAvailable = 0;
        foreach (var floor in ManyFloors(generator))
        {
            var rooms = floor.Rooms.Rooms;
            var adjacentPairs = AdjacentPairs(floor).Count;
            var treeEdges = rooms.Count - 1;
            var loops = floor.Rooms.Edges.Count - treeEdges;
            var available = adjacentPairs - treeEdges;

            Assert.True(available > 0, $"floor {floor.Number} has no adjacent rooms to loop between");
            Assert.True(loops >= 1, "a floor built from a tree of rooms must have at least one loop");
            Assert.True(loops <= Math.Max(1, available / 5), $"{loops} loops out of {available} is far more than 15%");
            loopsAdded += loops;
            loopsAvailable += available;
        }

        // Over many floors the share comes out at 15%, give or take the rounding on small floors.
        var percent = 100.0 * loopsAdded / loopsAvailable;
        Assert.InRange(percent, 13.0, 20.0);
    }

    [Theory]
    [MemberData(nameof(Generators))]
    public void The_start_and_the_stairs_are_in_rooms_the_greatest_room_graph_distance_apart(GeneratorType generator)
    {
        foreach (var floor in ManyFloors(generator))
        {
            var rooms = floor.Rooms.Rooms;
            var diameter = rooms.Max(room => Distances(floor.Rooms, room.Id).Values.Max());

            Assert.True(rooms[floor.StartRoom].Bounds.Contains(floor.Start), "the start is not in the start room");
            Assert.True(rooms[floor.StairsRoom].Bounds.Contains(floor.Stairs), "the stairs are not in the stairs room");
            Assert.Equal(diameter, Distances(floor.Rooms, floor.StartRoom)[floor.StairsRoom]);
            Assert.True(diameter >= 2, $"floor of {rooms.Count} rooms has its stairs next to the start");
        }
    }

    [Theory]
    [MemberData(nameof(Generators))]
    public void Generation_is_deterministic_for_a_seed_and_floor_number(GeneratorType generator)
    {
        for (ulong seed = 0; seed < 20; seed++)
        {
            var floorNumber = 1 + (int)(seed % Floors.Count);
            Assert.Equal(
                FloorGeneration.Generate(seed, floorNumber, generator),
                FloorGeneration.Generate(seed, floorNumber, generator));
        }
    }

    [Theory]
    [MemberData(nameof(Generators))]
    public void Different_seeds_give_different_floors(GeneratorType generator)
    {
        var layouts = Enumerable.Range(0, 20)
            .Select(seed => FloorGeneration.Generate((ulong)seed, 1, generator))
            .Select(floor => floor.Tiles)
            .Distinct()
            .Count();

        Assert.Equal(20, layouts);
    }

    [Theory]
    [MemberData(nameof(Generators))]
    public void Every_generator_gives_a_floor_of_the_same_shape_with_rooms_that_do_not_overlap(GeneratorType generator)
    {
        var bsp = FloorGeneration.Generate(1, 1, GeneratorType.Bsp);
        foreach (var floor in ManyFloors(generator))
        {
            Assert.Equal(generator, floor.Generator);
            Assert.Equal((bsp.Tiles.Width, bsp.Tiles.Height), (floor.Tiles.Width, floor.Tiles.Height));
            var withWalls = floor.Rooms.Rooms
                .Select(room => new TileRect(room.Bounds.X - 1, room.Bounds.Y - 1, room.Bounds.Width + 2, room.Bounds.Height + 2))
                .ToList();
            Assert.All(withWalls, rect => Assert.True(rect.X > 0 && rect.Y > 0 && rect.Right < floor.Tiles.Width && rect.Bottom < floor.Tiles.Height));
            for (var a = 0; a < withWalls.Count; a++)
            {
                for (var b = a + 1; b < withWalls.Count; b++)
                {
                    var (ra, rb) = (withWalls[a], withWalls[b]);
                    var apart = ra.Right <= rb.X || rb.Right <= ra.X || ra.Bottom <= rb.Y || rb.Bottom <= ra.Y;
                    Assert.True(apart, $"rooms {a} and {b} overlap, walls included");
                }
            }
        }
    }

    [Fact]
    public void Loops_go_first_where_they_shorten_the_longest_detour()
    {
        // Rooms 0-1-2-3-4-5 in a chain. Joining 0 and 5 saves a 5-step detour, 1 and 4 a 3-step one, 0 and 2 a 2-step one.
        RoomPair[] chain = [new(0, 1), new(1, 2), new(2, 3), new(3, 4), new(4, 5)];
        RoomPair[] candidates = [new(0, 2), new(1, 4), new(0, 5)];

        // Once 0-5 closes the ring, 1 and 4 are still 3 apart but 0 and 2 only 2.
        Assert.Equal([new RoomPair(0, 5), new RoomPair(1, 4)], FloorGeneration.ChooseLoops(6, chain, candidates, count: 2));
        Assert.Equal([new RoomPair(0, 5)], FloorGeneration.ChooseLoops(6, chain, candidates, count: 1));
    }

    [Fact]
    public void A_floor_number_below_1_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => FloorGeneration.Generate(1, 0, GeneratorType.Bsp));
    }

    private static IEnumerable<Position> Tiles(TileRect rect) =>
        from y in Enumerable.Range(rect.Y, rect.Height)
        from x in Enumerable.Range(rect.X, rect.Width)
        select new Position(x, y);
}
