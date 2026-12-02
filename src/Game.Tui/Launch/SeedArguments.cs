namespace Game.Tui.Launch;

/// <summary>Reads <c>--seed &lt;number&gt;</c> from the command line.</summary>
internal static class SeedArguments
{
    /// <returns>The seed given on the command line, or null if there is none.</returns>
    public static ulong? Parse(string[] args)
    {
        var index = Array.IndexOf(args, "--seed");
        if (index < 0)
        {
            return null;
        }

        if (index + 1 < args.Length && SeedText.TryParse(args[index + 1], out var seed))
        {
            return seed;
        }

        throw new ArgumentException("--seed needs a whole number from 0 to 18446744073709551615.");
    }
}
