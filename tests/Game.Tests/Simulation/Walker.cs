using Game.Content;
using Game.Core;

namespace Game.Tests.Simulation;

/// <summary>Walks the player across a floor the way a front end would: one tick-stamped move per step.</summary>
internal static class Walker
{
    /// <summary>
    /// The starter content with every monster's attacks removed: the same monsters, picked and placed the same
    /// way, that follow the player without fighting, for tests about walking a floor rather than about combat.
    /// </summary>
    public static ContentCatalog Harmless(ContentCatalog content) =>
        new(content.Monsters.Select(m => m with { Attacks = new ValueList<MonsterAttack>([]) }), content.Weapons, content.Armor);

    /// <summary>The starter content, made <see cref="Harmless"/>.</summary>
    public static ContentCatalog HarmlessStarterContent()
    {
        var result = StarterContent.Load();
        Assert.True(result.Succeeded, result.Describe());
        return Harmless(result.Content!);
    }

    /// <summary>
    /// Walks the player to <paramref name="target"/> along a shortest 8-way path over walkable tiles and open doors,
    /// stopping on it. Each step is a move pressed and released, then the 10 ticks a 30-ft creature needs before its
    /// next step, or 20 after a step into difficult terrain.
    /// The path is worked out afresh before each step around the other living creatures, which block movement;
    /// when they block every way, the player waits a moment.
    /// </summary>
    public static void WalkTo(Run run, Position target)
    {
        for (var attempts = 0; run.Snapshot().Player.Position != target; attempts++)
        {
            Assert.True(attempts < 2000, $"could not walk to {target}");
            var snapshot = run.Snapshot();
            var tick = snapshot.Tick;
            if (FirstStep(snapshot, target) is { } direction)
            {
                run.Submit(new MoveCommand(tick, run.PlayerId, direction));
                run.Submit(new StopCommand(tick + 1, run.PlayerId));
            }

            run.Advance(10);
            if (run.Snapshot().Player.MovementBudget < 0)
            {
                run.Advance(10);
            }
        }
    }

    /// <summary>Every tile the player could walk to from <paramref name="from"/> as the doors stand now.</summary>
    public static HashSet<Position> Reachable(RunSnapshot snapshot, Position from)
    {
        var shut = Shut(snapshot);
        var seen = new HashSet<Position> { from };
        var frontier = new Queue<Position>([from]);
        while (frontier.TryDequeue(out var position))
        {
            foreach (var direction in Enum.GetValues<Direction>())
            {
                var next = position.Step(direction);
                if (snapshot.Map[next].IsWalkable() && !shut.Contains(next) && seen.Add(next))
                {
                    frontier.Enqueue(next);
                }
            }
        }

        return seen;
    }

    private static HashSet<Position> Shut(RunSnapshot snapshot) =>
        snapshot.Doors.Where(door => door.State != DoorState.Open).Select(door => door.At).ToHashSet();

    private static Direction? FirstStep(RunSnapshot snapshot, Position to)
    {
        var map = snapshot.Map;
        var from = snapshot.Player.Position;
        var blocked = snapshot.Creatures.Where(c => !c.IsDead && c.Id != snapshot.PlayerId).Select(c => c.Position).ToHashSet();
        blocked.UnionWith(Shut(snapshot));
        var cameFrom = new Dictionary<Position, (Position From, Direction Direction)>();
        var frontier = new Queue<Position>([from]);
        var seen = new HashSet<Position> { from };
        while (frontier.TryDequeue(out var position) && position != to)
        {
            foreach (var direction in Enum.GetValues<Direction>())
            {
                var next = position.Step(direction);
                if (map[next].IsWalkable() && !blocked.Contains(next) && seen.Add(next))
                {
                    cameFrom[next] = (position, direction);
                    frontier.Enqueue(next);
                }
            }
        }

        if (!seen.Contains(to))
        {
            return null;
        }

        var step = to;
        while (cameFrom[step].From != from)
        {
            step = cameFrom[step].From;
        }

        return cameFrom[step].Direction;
    }
}
