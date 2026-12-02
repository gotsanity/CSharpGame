using Terminal.Gui.App;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace Game.Tui.Launch;

/// <summary>Asks for a seed at launch: type one, or leave it blank for a random seed.</summary>
internal static class SeedDialog
{
    /// <summary>Index of the Credits button among the dialog's buttons (Quit, Credits, Start).</summary>
    private const int CreditsButton = 1;

    /// <returns>The chosen seed, or null if the player quit.</returns>
    public static ulong? Ask(IApplication app)
    {
        var text = "";
        var error = "";
        while (true)
        {
            var field = new TextField { Text = text, X = 1, Y = 2, Width = 30 };
            using var dialog = new Dialog { Title = "New run" };
            dialog.Add(
                new Label { Text = "Seed (leave blank for a random one):", X = 1, Y = 1 },
                field,
                new Label { Text = error, X = 1, Y = 3 });
            dialog.AddButton(new Button { Text = "Quit" });
            dialog.AddButton(new Button { Text = "Credits" });
            dialog.AddButton(new Button { Text = "Start" });
            field.SetFocus();

            app.Run(dialog);

            if (dialog.Result == CreditsButton)
            {
                text = field.Text ?? "";
                CreditsDialog.Show(app);
                continue;
            }

            if (dialog.Canceled)
            {
                return null;
            }

            text = (field.Text ?? "").Trim();
            if (text.Length == 0)
            {
                return RandomSeed.Next();
            }

            if (SeedText.TryParse(text, out var seed))
            {
                return seed;
            }

            error = "A seed is a whole number, e.g. 12345.";
        }
    }
}
