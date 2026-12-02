using System.Text;
using Terminal.Gui.App;
using Terminal.Gui.Views;

namespace Game.Tui.Launch;

/// <summary>Shows the credits: the NOTICE.md text, including the SRD 5.2.1 attribution (ADR-0002).</summary>
internal static class CreditsDialog
{
    private const int Columns = 72;

    public static void Show(IApplication app)
    {
        using var dialog = new Dialog { Title = "Credits" };
        dialog.Add(new Label { Text = Wrap(Credits.Text.Trim(), Columns), X = 1, Y = 1 });
        dialog.AddButton(new Button { Text = "Back" });

        app.Run(dialog);
    }

    /// <summary>Word-wraps each line to at most <paramref name="columns"/> characters (a longer word stays whole).</summary>
    private static string Wrap(string text, int columns)
    {
        var wrapped = new StringBuilder();
        foreach (var line in text.ReplaceLineEndings("\n").Split('\n'))
        {
            var width = 0;
            // NOTICE.md is Markdown: show a heading as plain text.
            foreach (var word in line.TrimStart('#').Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (width > 0 && width + 1 + word.Length > columns)
                {
                    wrapped.Append('\n');
                    width = 0;
                }
                else if (width > 0)
                {
                    wrapped.Append(' ');
                    width++;
                }

                wrapped.Append(word);
                width += word.Length;
            }

            wrapped.Append('\n');
        }

        return wrapped.ToString().TrimEnd('\n');
    }
}
