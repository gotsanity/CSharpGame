using Game.Core;
using Terminal.Gui.Drawing;
using Terminal.Gui.ViewBase;
using Attribute = Terminal.Gui.Drawing.Attribute;

namespace Game.Tui;

/// <summary>
/// Draws the explored map as ASCII: <c>#</c> wall, <c>.</c> floor, <c>:</c> rubble (difficult terrain),
/// <c>&gt;</c> stairs down, <c>+</c> a closed (or locked) door, <c>'</c> an open one, <c>~</c> a key, <c>@</c> the
/// player and each other creature in sight by its content glyph (<c>c</c> for a creature without one), the player's
/// target in magenta and the rest in red. Tiles in bright
/// light are drawn bright, dim ones grey, and explored tiles out of sight dark grey; unexplored tiles stay blank. A
/// floor that fits is centred; a larger one scrolls to follow the player (<see cref="MapCamera"/>).
/// </summary>
internal sealed class MapView : View
{
    private RunSnapshot _snapshot;

    public MapView(RunSnapshot snapshot)
    {
        _snapshot = snapshot;
    }

    public void Show(RunSnapshot snapshot)
    {
        _snapshot = snapshot;
        SetNeedsDraw();
    }

    protected override bool OnDrawingContent(DrawContext? context)
    {
        var map = _snapshot.Map;
        var player = _snapshot.Player.Position;
        var left = MapCamera.Origin(map.Width, Viewport.Width, player.X);
        var top = MapCamera.Origin(map.Height, Viewport.Height, player.Y);
        var background = GetAttributeForRole(VisualRole.Normal).Background;

        // A lookup, not a dictionary keyed by position: two creatures may share a tile. The lowest id is drawn.
        var creatures = _snapshot.VisibleCreatures.ToLookup(c => c.Position);
        var doors = _snapshot.Doors.ToDictionary(door => door.At, door => door.State);
        var keys = _snapshot.Keys.Select(key => key.At).ToHashSet();

        for (var row = 0; row < Viewport.Height; row++)
        {
            for (var column = 0; column < Viewport.Width; column++)
            {
                var position = new Position(left + column, top + row);
                if (!map.Contains(position) || (!_snapshot.Explored[position] && position != player))
                {
                    continue;
                }

                var isPlayer = position == player;
                var isCreature = creatures.Contains(position);
                var glyph = isPlayer ? '@'
                    : isCreature ? creatures[position].First().Glyph ?? 'c'
                    : position == _snapshot.Stairs ? '>'
                    : keys.Contains(position) ? '~'
                    : doors.TryGetValue(position, out var door) ? (door == DoorState.Open ? '\'' : '+')
                    : map[position] switch
                    {
                        Tile.Wall => '#',
                        Tile.Rubble => ':',
                        _ => '.',
                    };
                var isTarget = isCreature && creatures[position].First().Id == _snapshot.Player.Target;
                var color = (isPlayer, isCreature) switch
                {
                    (true, _) => ColorName16.BrightYellow,
                    (_, true) when isTarget => ColorName16.BrightMagenta,
                    (_, true) => ColorName16.BrightRed,
                    _ => _snapshot.Sight[position] switch
                    {
                        Light.Bright => ColorName16.White,
                        Light.Dim => ColorName16.Gray,
                        _ => ColorName16.DarkGray,
                    },
                };
                SetAttribute(new Attribute(new Color(color), background));
                AddRune(column, row, new System.Text.Rune(glyph));
            }
        }

        return true;
    }
}
