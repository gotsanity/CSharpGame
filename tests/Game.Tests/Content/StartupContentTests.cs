using Game.Content;
using Game.Tui.Launch;

namespace Game.Tests.Content;

/// <summary>Content is loaded before the terminal UI starts, so bad data stops the game before any run begins.</summary>
public sealed class StartupContentTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "csharpgame-content-" + Path.GetRandomFileName());

    public StartupContentTests()
    {
        Directory.CreateDirectory(_directory);
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void Bad_content_aborts_startup_with_a_readable_message()
    {
        File.WriteAllText(Path.Combine(_directory, "monsters.json"), """{ "monsters": [ { "id": "goblin-warrior" } ] }""");
        var error = new StringWriter();

        var content = StartupContent.Load(_directory, error);

        Assert.Null(content);
        var message = error.ToString();
        Assert.StartsWith("Content failed to load", message);
        Assert.Contains("monsters.json, monster 'goblin-warrior': missing required field 'name'", message);
    }

    [Fact]
    public void A_missing_content_directory_aborts_startup()
    {
        var error = new StringWriter();

        var content = StartupContent.Load(Path.Combine(_directory, "nowhere"), error);

        Assert.Null(content);
        Assert.Contains("content directory not found", error.ToString());
    }

    [Fact]
    public void Good_content_starts_the_game_and_writes_nothing()
    {
        var error = new StringWriter();

        var content = StartupContent.Load(StarterContent.Directory, error);

        Assert.NotNull(content);
        Assert.Equal(string.Empty, error.ToString());
    }
}
