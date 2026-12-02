using Game.Core;

namespace Game.Tests.Simulation;

/// <summary>
/// Hand-built floors for tests, drawn as ASCII: <c>#</c> wall, <c>.</c> floor, <c>:</c> rubble, <c>@</c> the
/// player and <c>c</c> another creature (each standing on floor). Other creatures are added in reading order.
/// </summary>
internal static class Layouts
{
    /// <summary>A player with no light and no darkvision.</summary>
    public static readonly CreatureSetup InTheDark = new(default);

    /// <summary>A player carrying a freshly lit torch.</summary>
    public static readonly CreatureSetup WithTorch = new(default) { CarriesLitTorch = true };

    public static RunSetup Parse(CreatureSetup player, params string[] rows) => Parse(player, InTheDark, rows);

    public static RunSetup Parse(CreatureSetup player, CreatureSetup others, params string[] rows)
    {
        var playerAt = (Position?)null;
        var creatures = new List<CreatureSetup>();
        var floor = new string[rows.Length];
        for (var y = 0; y < rows.Length; y++)
        {
            for (var x = 0; x < rows[y].Length; x++)
            {
                switch (rows[y][x])
                {
                    case '@':
                        playerAt = new Position(x, y);
                        break;
                    case 'c':
                        creatures.Add(others with { Position = new Position(x, y) });
                        break;
                }
            }

            floor[y] = rows[y].Replace('@', '.').Replace('c', '.');
        }

        var start = playerAt ?? throw new ArgumentException("The layout has no @.", nameof(rows));
        return new RunSetup(TileMap.FromRows(floor), new ValueList<CreatureSetup>([player with { Position = start }, .. creatures]));
    }

    /// <summary>
    /// Draws what the player sees: <c>B</c> bright, <c>D</c> dim, <c>x</c> seen in darkness (only ever the player's
    /// own tile), and a space for a tile out of sight. Trailing spaces are trimmed.
    /// </summary>
    public static string[] DrawSight(RunSnapshot snapshot) =>
        Draw(snapshot.Map, p => snapshot.Sight[p] switch
        {
            Light.Bright => 'B',
            Light.Dim => 'D',
            Light.Dark => 'x',
            _ => ' ',
        });

    /// <summary>Draws the explored map: the tile's own glyph where explored, a space elsewhere.</summary>
    public static string[] DrawExplored(RunSnapshot snapshot) =>
        Draw(snapshot.Map, p => !snapshot.Explored[p] ? ' ' : snapshot.Map[p] switch
        {
            Tile.Wall => '#',
            Tile.Rubble => ':',
            _ => '.',
        });

    private static string[] Draw(TileMap map, Func<Position, char> glyph)
    {
        var rows = new string[map.Height];
        for (var y = 0; y < map.Height; y++)
        {
            var row = new char[map.Width];
            for (var x = 0; x < map.Width; x++)
            {
                row[x] = glyph(new Position(x, y));
            }

            rows[y] = new string(row).TrimEnd();
        }

        return rows;
    }
}
