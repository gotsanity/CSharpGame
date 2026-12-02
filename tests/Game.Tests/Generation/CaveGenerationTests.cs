using Game.Core;
using static Game.Tests.Generation.GraphChecks;

namespace Game.Tests.Generation;

/// <summary>
/// Property tests for cellular-automata cave floors. The generator-wide properties (room graph matches the tiles,
/// loops, start and stairs, determinism) run for caves in <see cref="FloorGenerationTests"/>.
/// </summary>
public class CaveGenerationTests
{
    private const int SeedCount = 200;

    private static IEnumerable<FloorMap> ManyCaves() =>
        from seed in Enumerable.Range(0, SeedCount)
        select FloorGeneration.Generate((ulong)seed * 104729, floorNumber: 1 + seed % Floors.Count, GeneratorType.Cave);

    [Fact]
    public void Generating_a_cave_returns_a_floor_map_with_tiles_a_start_and_stairs()
    {
        var floor = FloorGeneration.Generate(7, 3, GeneratorType.Cave);

        Assert.Equal(GeneratorType.Cave, floor.Generator);
        Assert.Equal(3, floor.Number);
        Assert.Equal(80, floor.Tiles.Width);
        Assert.Equal(40, floor.Tiles.Height);
        Assert.Equal(Tile.Floor, floor.Tiles[floor.Start]);
        Assert.Equal(Tile.Floor, floor.Tiles[floor.Stairs]);
        Assert.NotEqual(floor.Start, floor.Stairs);
    }

    [Fact]
    public void A_cave_floor_is_one_connected_walkable_region_with_the_stairs_in_it()
    {
        foreach (var floor in ManyCaves())
        {
            var reachable = OrthogonallyReachable(floor.Tiles, floor.Start);

            Assert.Contains(floor.Stairs, reachable);
            Assert.Equal(WalkableTiles(floor.Tiles).Count, reachable.Count);
        }
    }

    [Fact]
    public void A_cave_floor_is_walled_all_round_its_edge()
    {
        foreach (var floor in ManyCaves())
        {
            var tiles = floor.Tiles;
            Assert.All(WalkableTiles(tiles), tile =>
                Assert.True(tile.X > 0 && tile.Y > 0 && tile.X < tiles.Width - 1 && tile.Y < tiles.Height - 1, $"{tile} is on the edge"));
        }
    }

    [Fact]
    public void Cave_chambers_are_irregular_open_areas_not_rectangles()
    {
        foreach (var floor in ManyCaves())
        {
            // Most chambers spill well beyond the rectangle of clear floor recorded as their bounds.
            var chambers = floor.Rooms.Rooms.Select(room => RoomFloor(floor, room)).ToList();
            var irregular = floor.Rooms.Rooms.Count(room => RoomFloor(floor, room).Count > room.Bounds.Width * room.Bounds.Height);
            Assert.True(irregular * 2 > chambers.Count, $"only {irregular} of {chambers.Count} chambers are irregular");
            Assert.True(floor.Rooms.Rooms.Count >= 4, $"a cave of only {floor.Rooms.Rooms.Count} chambers");
        }
    }

    [Fact]
    public void Cave_floors_are_open_for_about_half_their_area()
    {
        // About 45% rock to start, smoothed: caves are roomy, not a maze of tunnels.
        var open = ManyCaves().Sum(floor => WalkableTiles(floor.Tiles).Count);
        var area = SeedCount * 78 * 38;
        Assert.InRange(100 * open / area, 30, 65);
    }

    [Fact]
    public void Cave_floors_have_rubble_as_difficult_terrain_and_the_start_and_stairs_are_clear()
    {
        foreach (var floor in ManyCaves())
        {
            var rubble = WalkableTiles(floor.Tiles).Where(tile => floor.Tiles[tile] == Tile.Rubble).ToList();

            Assert.NotEmpty(rubble);
            Assert.All(rubble, tile => Assert.True(floor.Tiles[tile].IsDifficult()));
            Assert.DoesNotContain(floor.Start, rubble);
            Assert.DoesNotContain(floor.Stairs, rubble);
        }
    }

    [Fact]
    public void Rubble_lies_only_in_chambers_never_in_the_passages_between_them()
    {
        foreach (var floor in ManyCaves())
        {
            var chambers = floor.Rooms.Rooms.SelectMany(room => RoomFloor(floor, room)).ToHashSet();
            Assert.All(
                WalkableTiles(floor.Tiles).Where(tile => floor.Tiles[tile] == Tile.Rubble),
                tile => Assert.Contains(tile, chambers));
        }
    }

    [Fact]
    public void Every_cave_floor_has_a_dead_end_chamber_besides_the_start_and_stairs_chambers()
    {
        // Safe areas go in a dead-end room that is neither the start nor the stairs room (#9), on caves too.
        const int Many = 2000;
        for (ulong seed = 0; seed < Many; seed++)
        {
            var floor = FloorGeneration.Generate(seed * 15485863, 1 + (int)(seed % 9), GeneratorType.Cave);
            var deadEnds = floor.Rooms.Rooms
                .Where(room => floor.Rooms.Edges.Count(edge => edge.A == room.Id || edge.B == room.Id) == 1)
                .Select(room => room.Id)
                .Except([floor.StartRoom, floor.StairsRoom]);

            Assert.NotEmpty(deadEnds);
        }
    }

    [Fact]
    public void A_cave_floor_scheduled_for_a_safe_area_always_gets_one_in_a_dead_end_chamber()
    {
        for (ulong seed = 0; seed < 1000; seed++)
        {
            var floor = FloorGeneration.Generate(seed * 7919, 1 + (int)(seed % 9), GeneratorType.Cave, safeArea: true);

            var safe = Assert.Single(Enumerable.Range(0, floor.Roles.Count), room => floor.Roles[room] == RoomRole.SafeArea);
            Assert.Single(floor.Rooms.Edges, edge => edge.A == safe || edge.B == safe);
        }
    }

    [Fact]
    public void Tunnels_wander_rather_than_running_straight()
    {
        var longTunnels = 0;
        var winding = 0;
        var detours = 0;
        foreach (var floor in ManyCaves())
        {
            var chambers = floor.Rooms.Rooms.SelectMany(room => RoomFloor(floor, room)).ToHashSet();
            foreach (var edge in floor.Rooms.Edges)
            {
                var tunnel = Tunnel(floor.Tiles, chambers, edge.DoorA, edge.DoorB);
                if (tunnel.Count < 6)
                {
                    continue; // Only a few tiles through a seam: no room to wander.
                }

                var shortest = Math.Abs(edge.DoorA.X - edge.DoorB.X) + Math.Abs(edge.DoorA.Y - edge.DoorB.Y) + 1;
                longTunnels++;
                winding += Turns(tunnel) >= 2 ? 1 : 0;
                detours += tunnel.Count > shortest ? 1 : 0;
            }
        }

        // Dug the shortest way, tunnels of 6 tiles or more bend twice only about half the time and almost never
        // detour; with a random cost for each tile dug they bend most of the time and detour now and then.
        Assert.True(winding * 10 > longTunnels * 7, $"only {winding} of {longTunnels} long tunnels bend twice or more");
        Assert.True(detours * 20 > longTunnels, $"only {detours} of {longTunnels} long tunnels take a detour");
    }

    [Theory]
    [InlineData(GeneratorType.Bsp)]
    [InlineData(GeneratorType.Mst)]
    public void Room_based_floors_have_no_rubble(GeneratorType generator)
    {
        for (ulong seed = 0; seed < 50; seed++)
        {
            var floor = FloorGeneration.Generate(seed, 1, generator);
            Assert.DoesNotContain(WalkableTiles(floor.Tiles), tile => floor.Tiles[tile] == Tile.Rubble);
        }
    }

    /// <summary>A tunnel's tiles in order, from one doorway to the other, by the shortest way through its tiles.</summary>
    private static List<Position> Tunnel(TileMap tiles, HashSet<Position> chambers, Position from, Position to)
    {
        var cameFrom = new Dictionary<Position, Position> { [from] = from };
        var frontier = new Queue<Position>([from]);
        while (frontier.TryDequeue(out var position) && position != to)
        {
            foreach (var direction in new[] { Direction.North, Direction.East, Direction.South, Direction.West })
            {
                var next = position.Step(direction);
                if (tiles[next].IsWalkable() && !chambers.Contains(next) && cameFrom.TryAdd(next, position))
                {
                    frontier.Enqueue(next);
                }
            }
        }

        var path = new List<Position> { to };
        while (path[^1] != from)
        {
            path.Add(cameFrom[path[^1]]);
        }

        return path;
    }

    /// <summary>How many times a path changes direction.</summary>
    private static int Turns(List<Position> path) =>
        Enumerable.Range(2, Math.Max(0, path.Count - 2)).Count(i =>
            (path[i].X - path[i - 1].X, path[i].Y - path[i - 1].Y) != (path[i - 1].X - path[i - 2].X, path[i - 1].Y - path[i - 2].Y));

    private static List<Position> WalkableTiles(TileMap tiles) =>
        (from y in Enumerable.Range(0, tiles.Height)
         from x in Enumerable.Range(0, tiles.Width)
         let position = new Position(x, y)
         where tiles[position].IsWalkable()
         select position).ToList();
}
