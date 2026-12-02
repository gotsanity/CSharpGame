using System.Security.Cryptography;
using Terminal.Gui.App;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace Game.Tui;

internal static class SeedArguments
{
    public static ulong? Parse(string[] args)
    {
        var index = Array.IndexOf(args, "--seed");
        if (index < 0)
        {
            return null;
        }

        if (index + 1 < args.Length && ulong.TryParse(args[index + 1], out var seed))
        {
            return seed;
        }

        throw new ArgumentException("--seed needs a whole number from 0 to 18446744073709551615.");
    }
}

internal static class RandomSeed
{
    /// <summary>
    /// A fresh seed for a new run. Kept to nine digits so it is easy to read out and share;
    /// typed seeds may use the full 64-bit range.
    /// </summary>
    public static ulong Next() => (ulong)RandomNumberGenerator.GetInt32(1_000_000_000);
}

/// <summary>Asks for a seed at launch: type one, or leave it blank for a random seed.</summary>
internal static class SeedDialog
{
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
            dialog.AddButton(new Button { Text = "Start" });
            field.SetFocus();

            app.Run(dialog);

            if (dialog.Canceled)
            {
                return null;
            }

            text = (field.Text ?? "").Trim();
            if (text.Length == 0)
            {
                return RandomSeed.Next();
            }

            if (ulong.TryParse(text, out var seed))
            {
                return seed;
            }

            error = "A seed is a whole number, e.g. 12345.";
        }
    }
}
