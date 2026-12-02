namespace Game.Tui.Launch;

/// <summary>
/// What the credits screen shows: the repository's NOTICE.md, embedded at build time, so the in-game
/// SRD 5.2.1 attribution is always the one in NOTICE.md (ADR-0002).
/// </summary>
public static class Credits
{
    private static readonly Lazy<string> Notice = new(Load);

    public static string Text => Notice.Value;

    private static string Load()
    {
        using var stream = typeof(Credits).Assembly.GetManifestResourceStream("NOTICE.md")
            ?? throw new InvalidOperationException("NOTICE.md is not embedded in Game.Tui.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
