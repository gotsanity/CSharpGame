using Game.Core;

namespace Game.Tests.Simulation;

public class RoomTests
{
    [Theory]
    [InlineData(1UL)]
    [InlineData(42UL)]
    [InlineData(ulong.MaxValue)]
    public void A_run_starts_on_a_generated_floor_walled_all_round_its_edge(ulong seed)
    {
        var map = Run.Create(seed).Snapshot().Map;

        for (var y = 0; y < map.Height; y++)
        {
            for (var x = 0; x < map.Width; x++)
            {
                var onEdge = x == 0 || y == 0 || x == map.Width - 1 || y == map.Height - 1;
                if (onEdge)
                {
                    Assert.Equal(Tile.Wall, map[new Position(x, y)]);
                }
            }
        }

        Assert.Equal(Floors.Generate(seed, 1).Tiles, map);
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(42UL)]
    public void The_player_starts_on_a_floor_tile_with_a_speed_of_30_ft(ulong seed)
    {
        var snapshot = Run.Create(seed).Snapshot();

        Assert.Equal(Tile.Floor, snapshot.Map[snapshot.Player.Position]);
        Assert.Equal(30, snapshot.Player.SpeedFeet);
    }

    [Fact]
    public void The_same_seed_gives_the_same_room_and_start()
    {
        var a = Run.Create(7).Snapshot();
        var b = Run.Create(7).Snapshot();

        Assert.Equal(a.Map, b.Map);
        Assert.Equal(a.Player, b.Player);
    }

    [Fact]
    public void Different_seeds_give_different_rooms()
    {
        var layouts = Enumerable.Range(0, 20)
            .Select(i => Run.Create((ulong)i).Snapshot())
            .Select(s => (s.Map.Width, s.Map.Height, s.Player.Position))
            .Distinct()
            .Count();

        Assert.True(layouts > 1, "every seed produced the same room and start");
    }
}
