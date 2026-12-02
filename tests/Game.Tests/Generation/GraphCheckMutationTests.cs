using Game.Core;
using static Game.Tests.Generation.GraphChecks;

namespace Game.Tests.Generation;

/// <summary>
/// The graph-matches-tiles check catches the faults it exists for: generated floors are cut open the way a buggy
/// generator might, and the check must reject every one.
/// </summary>
public class GraphCheckMutationTests
{
    private const int SeedCount = 100;

    public static TheoryData<GeneratorType, int> RoomBasedStubs() => new()
    {
        { GeneratorType.Bsp, 1 },
        { GeneratorType.Bsp, 3 },
        { GeneratorType.Mst, 1 },
        { GeneratorType.Mst, 3 },
    };

    [Theory]
    [MemberData(nameof(RoomBasedStubs))]
    public void A_stray_stub_cut_into_a_room_wall_fails_the_check(GeneratorType generator, int length)
    {
        for (ulong seed = 0; seed < SeedCount; seed++)
        {
            var floor = FloorGeneration.Generate(seed, 1 + (int)(seed % Floors.Count), generator);
            Assert.Null(PhysicalMismatch(floor));

            var cut = WithStub(floor, length);

            Assert.NotNull(PhysicalMismatch(cut));
        }
    }

    [Fact]
    public void A_cave_chamber_leaking_into_the_seam_around_its_zone_fails_the_check()
    {
        for (ulong seed = 0; seed < SeedCount; seed++)
        {
            var floor = FloorGeneration.Generate(seed, 1 + (int)(seed % Floors.Count), GeneratorType.Cave);
            Assert.Null(PhysicalMismatch(floor));

            var leaked = WithLeak(floor);

            Assert.NotNull(PhysicalMismatch(leaked));
        }
    }

    /// <summary>
    /// The floor with a dead-end stub of <paramref name="length"/> tiles cut straight out from the middle of a
    /// room's top wall, where no corridor leaves.
    /// </summary>
    private static FloorMap WithStub(FloorMap floor, int length)
    {
        foreach (var room in floor.Rooms.Rooms)
        {
            var x = room.Bounds.X + room.Bounds.Width / 2;
            var stub = Enumerable.Range(1, length).Select(i => new Position(x, room.Bounds.Y - i)).ToList();
            if (stub.All(tile => floor.Tiles[tile] == Tile.Wall && tile.Y > 0))
            {
                return floor with { Tiles = Carve(floor.Tiles, stub) };
            }
        }

        throw new InvalidOperationException($"No room on floor {floor.Number} has solid rock above its top wall.");
    }

    /// <summary>The floor with a chamber's westmost tile dug west through rock to the seam at its zone's edge.</summary>
    private static FloorMap WithLeak(FloorMap floor)
    {
        var room = floor.Rooms.Rooms[0];
        var west = RoomFloor(floor, room).OrderBy(tile => tile.X).ThenBy(tile => tile.Y).First();
        var leak = Enumerable.Range(room.Area.X, west.X - room.Area.X).Select(x => new Position(x, west.Y)).ToList();
        return floor with { Tiles = Carve(floor.Tiles, leak) };
    }

    private static TileMap Carve(TileMap tiles, IReadOnlyCollection<Position> carved)
    {
        var rows = new string[tiles.Height];
        for (var y = 0; y < tiles.Height; y++)
        {
            var row = new char[tiles.Width];
            for (var x = 0; x < tiles.Width; x++)
            {
                var position = new Position(x, y);
                row[x] = carved.Contains(position) ? '.' : tiles[position] switch
                {
                    Tile.Wall => '#',
                    Tile.Rubble => ':',
                    _ => '.',
                };
            }

            rows[y] = new string(row);
        }

        return TileMap.FromRows(rows);
    }
}
