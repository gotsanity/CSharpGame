using Game.Core;
using Terminal.Gui.ViewBase;

namespace Game.Tui;

/// <summary>Draws the floor as ASCII, centred in the view: <c>#</c> wall, <c>.</c> floor, <c>@</c> the player.</summary>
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

        for (var y = 0; y < map.Height; y++)
        {
            for (var x = 0; x < map.Width; x++)
            {
                var position = new Position(x, y);
                var glyph = position == _snapshot.Player.Position ? '@' : map[position] == Tile.Wall ? '#' : '.';
                AddRune(left + x, top + y, new System.Text.Rune(glyph));
            }
        }

        return true;
    }
}
