using Game.Core;

namespace Game.Tests.Simulation;

/// <summary>Walks the player across a floor the way a front end would: one tick-stamped move per step.</summary>
internal static class Walker
{
    /// <summary>
    /// Walks the player to <paramref name="target"/> along a shortest 8-way path over floor tiles, stopping on it.
    /// Each step is a move pressed and released, then the 10 ticks a 30-ft creature needs before its next step.
    /// </summary>
    public static void WalkTo(Run run, Position target)
    {
        foreach (var direction in Path(run.Snapshot().Map, run.Snapshot().Player.Position, target))
        {
            var tick = run.Snapshot().Tick;
            run.Submit(new MoveCommand(tick, run.PlayerId, direction));
            run.Submit(new StopCommand(tick + 1, run.PlayerId));
            run.Advance(10);
        }

        Assert.Equal(target, run.Snapshot().Player.Position);
    }

    private static List<Direction> Path(TileMap map, Position from, Position to)
    {
        var cameFrom = new Dictionary<Position, (Position From, Direction Direction)>();
        var frontier = new Queue<Position>([from]);
        var seen = new HashSet<Position> { from };
        while (frontier.TryDequeue(out var position) && position != to)
        {
            foreach (var direction in Enum.GetValues<Direction>())
            {
                var next = position.Step(direction);
                if (map[next] == Tile.Floor && seen.Add(next))
                {
                    cameFrom[next] = (position, direction);
                    frontier.Enqueue(next);
                }
            }
        }

        Assert.True(seen.Contains(to), $"{to} cannot be reached from {from}");
        var path = new List<Direction>();
        for (var position = to; position != from; position = cameFrom[position].From)
        {
            path.Add(cameFrom[position].Direction);
        }

        path.Reverse();
        return path;
    }
}
