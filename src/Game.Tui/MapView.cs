using Game.Core;
using Terminal.Gui.Drawing;
using Terminal.Gui.ViewBase;
using Attribute = Terminal.Gui.Drawing.Attribute;

namespace Game.Tui;

/// <summary>
/// Draws the explored map as ASCII, centred in the view: <c>#</c> wall, <c>.</c> floor, <c>@</c> the player and
/// each other creature in sight by its content glyph (<c>c</c> for a creature without one). Tiles in bright light are drawn bright, dim ones grey, and explored
/// tiles out of sight dark grey; unexplored tiles stay blank.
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
        var left = Math.Max(0, (Viewport.Width - map.Width) / 2);
        var top = Math.Max(0, (Viewport.Height - map.Height) / 2);
        var background = GetAttributeForRole(VisualRole.Normal).Background;
        var creatures = _snapshot.VisibleCreatures.ToDictionary(c => c.Position, c => c.Glyph ?? 'c');

        for (var y = 0; y < map.Height; y++)
        {
            for (var x = 0; x < map.Width; x++)
            {
                var position = new Position(x, y);
                if (!_snapshot.Explored[position] && position != _snapshot.Player.Position)
                {
                    continue;
                }

                var isPlayer = position == _snapshot.Player.Position;
                var isCreature = creatures.TryGetValue(position, out var creatureGlyph);
                var glyph = isPlayer ? '@'
                    : isCreature ? creatureGlyph
                    : map[position] == Tile.Wall ? '#'
                    : '.';
                var color = (isPlayer, isCreature) switch
                {
                    (true, _) => ColorName16.BrightYellow,
                    (_, true) => ColorName16.BrightRed,
                    _ => _snapshot.Sight[position] switch
                    {
                        Light.Bright => ColorName16.White,
                        Light.Dim => ColorName16.Gray,
                        _ => ColorName16.DarkGray,
                    },
                };
                SetAttribute(new Attribute(new Color(color), background));
                AddRune(left + x, top + y, new System.Text.Rune(glyph));
            }
        }

        return true;
    }
}
