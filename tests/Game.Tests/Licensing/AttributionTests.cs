using Game.Tui.Launch;

namespace Game.Tests.Licensing;

/// <summary>
/// The SRD 5.2.1 is licensed under CC-BY-4.0 (ADR-0002): its attribution statement must appear word for word
/// in NOTICE.md and on the credits screen.
/// </summary>
public class AttributionTests
{
    /// <summary>Verbatim from the SRD 5.2.1 Legal Information page (docs/research/tui-and-srd.md).</summary>
    private const string SrdAttribution =
        "This work includes material from the System Reference Document 5.2.1 (\"SRD 5.2.1\") by Wizards of " +
        "the Coast LLC, available at https://www.dndbeyond.com/srd. The SRD 5.2.1 is licensed under the " +
        "Creative Commons Attribution 4.0 International License, available at " +
        "https://creativecommons.org/licenses/by/4.0/legalcode.";

    [Fact]
    public void The_NOTICE_file_carries_the_SRD_attribution_word_for_word()
    {
        Assert.Contains(SrdAttribution, Unwrapped(RepoFile("NOTICE.md")));
    }

    [Fact]
    public void The_credits_screen_carries_the_SRD_attribution_word_for_word()
    {
        Assert.Contains(SrdAttribution, Unwrapped(Credits.Text));
    }

    [Fact]
    public void The_credits_screen_shows_the_NOTICE_file_so_the_two_never_drift_apart()
    {
        Assert.Equal(Unwrapped(RepoFile("NOTICE.md")), Unwrapped(Credits.Text));
    }

    /// <summary>Trademarks and branding the game must never use (docs/research/tui-and-srd.md).</summary>
    public static TheoryData<string> Trademarks =>
    [
        "D&D",
        "Dungeons & Dragons",
        "Dungeons and Dragons",
        "Dungeon Master",
        "Player's Handbook",
        "Monster Manual",
        "Wizards of the Coast",
    ];

    [Theory]
    [MemberData(nameof(Trademarks))]
    public void The_NOTICE_file_and_credits_name_no_trademark_beyond_the_attribution_itself(string trademark)
    {
        var notice = Unwrapped(RepoFile("NOTICE.md")).Replace(SrdAttribution, "", StringComparison.Ordinal);
        var credits = Unwrapped(Credits.Text).Replace(SrdAttribution, "", StringComparison.Ordinal);

        Assert.DoesNotContain(trademark, notice, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(trademark, credits, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [MemberData(nameof(Trademarks))]
    public void The_game_source_and_content_name_no_trademark(string trademark)
    {
        var offenders =
            from path in Directory.EnumerateFiles(Path.Combine(RepoRoot(), "src"), "*", SearchOption.AllDirectories)
            where !IsBuildOutput(path)
            where File.ReadAllText(path).Contains(trademark, StringComparison.OrdinalIgnoreCase)
            select Path.GetRelativePath(RepoRoot(), path);

        Assert.Empty(offenders);
    }

    private static bool IsBuildOutput(string path) =>
        path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) is var parts &&
        (parts.Contains("bin") || parts.Contains("obj"));

    /// <summary>Joins wrapped lines so a statement can be matched however the file breaks its lines.</summary>
    private static string Unwrapped(string text) =>
        string.Join(' ', text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()));

    private static string RepoFile(string name) => File.ReadAllText(Path.Combine(RepoRoot(), name));

    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "CSharpGame.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Could not find the repository root (CSharpGame.slnx).");
    }
}
