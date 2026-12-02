using Game.Tui.Prose;
using Terminal.Gui.Drawing;
using Terminal.Gui.ViewBase;
using Attribute = Terminal.Gui.Drawing.Attribute;

namespace Game.Tui;

/// <summary>
/// The scrolling combat log: the newest lines at the bottom, each colored by its tone (damage dealt green, damage
/// taken red, changes of state cyan) with its roll dimmed after it, e.g. "(14 vs 16)".
/// </summary>
internal sealed class CombatLogView : View
{
    private const int Kept = 100;
    private readonly List<LogLine> _lines = [];

    public void Add(LogLine line)
    {
        _lines.Add(line);
        if (_lines.Count > Kept)
        {
            _lines.RemoveAt(0);
        }

        SetNeedsDraw();
    }

    protected override bool OnDrawingContent(DrawContext? context)
    {
        var background = GetAttributeForRole(VisualRole.Normal).Background;
        var shown = _lines.Skip(Math.Max(0, _lines.Count - Viewport.Height)).ToList();
        for (var row = 0; row < shown.Count; row++)
        {
            var line = shown[row];
            var column = 1;
            column = Write(column, row, line.Text, new Attribute(new Color(ColorOf(line.Tone)), background));
            if (line.Detail is { } detail)
            {
                Write(column + 1, row, detail, new Attribute(new Color(ColorName16.DarkGray), background));
            }
        }

        return true;
    }

    private static ColorName16 ColorOf(LogTone tone) => tone switch
    {
        LogTone.DamageDealt => ColorName16.BrightGreen,
        LogTone.DamageTaken => ColorName16.BrightRed,
        LogTone.Status => ColorName16.BrightCyan,
        _ => ColorName16.White,
    };

    /// <summary>Writes text from a column, clipped to the view; returns the column after it.</summary>
    private int Write(int column, int row, string text, Attribute attribute)
    {
        SetAttribute(attribute);
        foreach (var c in text)
        {
            if (column >= Viewport.Width)
            {
                break;
            }

            AddRune(column++, row, new System.Text.Rune(c));
        }

        return column;
    }
}
