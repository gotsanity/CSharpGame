using Game.Core;

namespace Game.Tui.Prose;

/// <summary>
/// Writes the prose panel: a short description of what the player can see right now, built only from a
/// snapshot. Pure, so it can be tested without a terminal.
/// </summary>
public static class SightProse
{
    private const int TicksPerMinute = 60 * Run.TicksPerSecond;
    private const int FeetPerTile = 5;

    private static readonly (Direction Direction, string Name)[] Compass =
    [
        (Direction.North, "north"),
        (Direction.East, "east"),
        (Direction.South, "south"),
        (Direction.West, "west"),
    ];

    public static string Describe(RunSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var player = snapshot.Player;
        var seesBeyondOwnTile = SeenTiles(snapshot).Any(p => p != player.Position);

        if (player.TorchTicksLeft == 0 && player.DarkvisionFeet == 0 && !seesBeyondOwnTile)
        {
            return "It is pitch dark. You can see nothing beyond your own feet.";
        }

        var sentences = new List<string> { LightSentence(player) };
        if (AreaSentence(snapshot) is { } area)
        {
            sentences.Add(area);
        }

        if (BoundsSentence(snapshot) is { } bounds)
        {
            sentences.Add(bounds);
        }

        sentences.Add(CreaturesSentence(snapshot));
        return string.Join(" ", sentences);
    }

    private static string LightSentence(CreatureSnapshot player)
    {
        if (player.TorchTicksLeft > 0)
        {
            if (player.TorchTicksLeft < TicksPerMinute)
            {
                return "Your torch is guttering and will soon go out.";
            }

            var minutes = (player.TorchTicksLeft + TicksPerMinute - 1) / TicksPerMinute;
            return $"Your torch burns steadily, with about {minutes} {(minutes == 1 ? "minute" : "minutes")} left.";
        }

        return player.DarkvisionFeet > 0
            ? "You carry no light, but your darkvision shows the dark in shades of grey."
            : "You carry no light and stand in darkness.";
    }

    private static string? AreaSentence(RunSnapshot snapshot)
    {
        var floor = SeenTiles(snapshot).Where(p => snapshot.Map[p] == Tile.Floor).ToList();
        if (floor.Count <= 1)
        {
            return null;
        }

        var eastWest = (floor.Max(p => p.X) - floor.Min(p => p.X) + 1) * FeetPerTile;
        var northSouth = (floor.Max(p => p.Y) - floor.Min(p => p.Y) + 1) * FeetPerTile;
        return $"You can see floor stretching {eastWest} ft east to west and {northSouth} ft north to south.";
    }

    /// <summary>Looks straight out from the player each way: a wall in sight, or floor running out of sight.</summary>
    private static string? BoundsSentence(RunSnapshot snapshot)
    {
        var walls = new List<string>();
        var open = new List<string>();
        foreach (var (direction, name) in Compass)
        {
            var at = snapshot.Player.Position;
            var steps = 0;
            do
            {
                at = at.Step(direction);
                steps++;
            }
            while (snapshot.Map[at] == Tile.Floor && snapshot.Sight.CanSee(at));

            if (!snapshot.Sight.CanSee(at))
            {
                open.Add(name);
            }
            else
            {
                walls.Add($"{steps * FeetPerTile} ft to the {name}");
            }
        }

        var wallText = walls.Count switch
        {
            0 => null,
            1 => $"A wall stands {walls[0]}",
            _ => $"Walls stand {JoinAnd(walls)}",
        };
        var openText = open.Count == 0 ? null : $"to the {JoinAnd(open)} the floor runs on into darkness";

        return (wallText, openText) switch
        {
            (null, null) => null,
            (not null, null) => $"{wallText}.",
            (null, not null) => $"{char.ToUpperInvariant(openText[0])}{openText[1..]}.",
            _ => $"{wallText}; {openText}.",
        };
    }

    private static string CreaturesSentence(RunSnapshot snapshot)
    {
        var from = snapshot.Player.Position;
        var seen = snapshot.VisibleCreatures
            .Select(c => (Feet: Distance(from, c.Position) * FeetPerTile, Bearing: Bearing(from, c.Position), c.Id))
            .OrderBy(c => c.Feet)
            .ThenBy(c => c.Id)
            .ToList();

        return seen.Count switch
        {
            0 => "No other creature is in sight.",
            1 => $"You see a creature {seen[0].Feet} ft to the {seen[0].Bearing}.",
            _ => $"You see {seen.Count} creatures: {JoinAnd(seen.Select(c => $"one {c.Feet} ft to the {c.Bearing}").ToList())}.",
        };
    }

    private static IEnumerable<Position> SeenTiles(RunSnapshot snapshot)
    {
        for (var y = 0; y < snapshot.Map.Height; y++)
        {
            for (var x = 0; x < snapshot.Map.Width; x++)
            {
                var position = new Position(x, y);
                if (snapshot.Sight.CanSee(position))
                {
                    yield return position;
                }
            }
        }
    }

    private static int Distance(Position a, Position b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

    /// <summary>One of eight compass points. A bearing within about 26 degrees of a main direction is named as it.</summary>
    private static string Bearing(Position from, Position to)
    {
        var dx = to.X - from.X;
        var dy = to.Y - from.Y;
        var northSouth = 2 * Math.Abs(dx) < Math.Abs(dy) || dx == 0 ? (dy < 0 ? "north" : "south") : null;
        var eastWest = 2 * Math.Abs(dy) < Math.Abs(dx) || dy == 0 ? (dx < 0 ? "west" : "east") : null;
        return (northSouth, eastWest) switch
        {
            (not null, _) => northSouth,
            (_, not null) => eastWest,
            _ => (dy < 0 ? "north" : "south") + (dx < 0 ? "west" : "east"),
        };
    }

    private static string JoinAnd(IReadOnlyList<string> items) =>
        items.Count == 1 ? items[0] : $"{string.Join(", ", items.Take(items.Count - 1))} and {items[^1]}";
}
