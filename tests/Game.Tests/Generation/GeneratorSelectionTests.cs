using Game.Core;

namespace Game.Tests.Generation;

/// <summary>Property tests for choosing each floor's generator from the run seed.</summary>
public class GeneratorSelectionTests
{
    private const int RunCount = 3000;

    [Fact]
    public void The_generator_is_the_same_every_time_for_a_run_seed_and_floor()
    {
        for (ulong seed = 0; seed < 200; seed++)
        {
            for (var floor = 1; floor <= Floors.Count; floor++)
            {
                Assert.Equal(Floors.GeneratorFor(seed, floor), Floors.GeneratorFor(seed, floor));
            }
        }
    }

    [Fact]
    public void A_floor_is_generated_by_the_generator_chosen_for_it()
    {
        for (ulong seed = 0; seed < 30; seed++)
        {
            for (var floor = 1; floor <= Floors.Count; floor++)
            {
                Assert.Equal(Floors.GeneratorFor(seed, floor), Floors.Generate(seed, floor).Generator);
            }
        }
    }

    [Fact]
    public void Floor_10_is_never_a_cave_but_can_be_either_room_based_generator()
    {
        for (ulong seed = 0; seed < RunCount; seed++)
        {
            Assert.NotEqual(GeneratorType.Cave, Floors.GeneratorFor(seed, Floors.Count));
        }

        var last = Enumerable.Range(0, 100).Select(seed => Floors.GeneratorFor((ulong)seed, Floors.Count)).Distinct();
        Assert.Equal([GeneratorType.Bsp, GeneratorType.Mst], last.Order());
    }

    [Fact]
    public void Caves_become_more_frequent_on_deeper_floors()
    {
        int Caves(int floor) =>
            Enumerable.Range(0, RunCount).Count(seed => Floors.GeneratorFor((ulong)seed, floor) == GeneratorType.Cave);

        var shallow = Caves(1) + Caves(2) + Caves(3);
        var middle = Caves(4) + Caves(5) + Caves(6);
        var deep = Caves(7) + Caves(8) + Caves(9);

        Assert.True(shallow > 0, "no caves at all on floors 1-3");
        Assert.True(shallow < middle && middle < deep, $"caves on floors 1-3, 4-6, 7-9: {shallow}, {middle}, {deep}");

        // Even deep down, room-based floors stay common.
        Assert.True(deep < 3 * RunCount * 6 / 10, $"{deep} caves in {3 * RunCount} deep floors");
    }

    [Fact]
    public void Different_runs_get_different_generators_for_the_same_floor()
    {
        var chosen = Enumerable.Range(0, 100).Select(seed => Floors.GeneratorFor((ulong)seed, 5)).Distinct();

        Assert.Equal(Enum.GetValues<GeneratorType>(), chosen.Order());
    }

    [Fact]
    public void Every_floor_but_the_last_gives_each_generator_a_positive_weight()
    {
        for (var floor = 1; floor < Floors.Count; floor++)
        {
            var weights = Floors.GeneratorWeights(floor);
            Assert.All(Enum.GetValues<GeneratorType>(), generator => Assert.True(weights[generator] > 0, $"{generator} on floor {floor}"));
        }

        Assert.Equal(0, Floors.GeneratorWeights(Floors.Count)[GeneratorType.Cave]);
        Assert.True(Floors.GeneratorWeights(Floors.Count)[GeneratorType.Mst] > 0, "MST on floor 10");
        Assert.True(Floors.GeneratorWeights(Floors.Count)[GeneratorType.Bsp] > 0, "BSP on floor 10");
    }

    [Fact]
    public void Choosing_a_generator_for_a_floor_outside_the_run_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Floors.GeneratorFor(1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Floors.GeneratorFor(1, Floors.Count + 1));
    }
}
