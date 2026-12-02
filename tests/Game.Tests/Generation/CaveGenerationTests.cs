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
    public void Room_based_floors_have_no_rubble()
    {
        for (ulong seed = 0; seed < 50; seed++)
        {
            var floor = FloorGeneration.Generate(seed, 1, GeneratorType.Bsp);
            Assert.DoesNotContain(WalkableTiles(floor.Tiles), tile => floor.Tiles[tile] == Tile.Rubble);
        }
    }

    private static List<Position> WalkableTiles(TileMap tiles) =>
        (from y in Enumerable.Range(0, tiles.Height)
         from x in Enumerable.Range(0, tiles.Width)
         let position = new Position(x, y)
         where tiles[position].IsWalkable()
         select position).ToList();
}
