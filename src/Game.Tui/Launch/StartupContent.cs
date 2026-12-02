using Game.Content;
using Game.Core;

namespace Game.Tui.Launch;

/// <summary>
/// Loads the game's content before the terminal UI starts. Any content error stops the game there, with every
/// problem written out, so bad data never surfaces partway through a run.
/// </summary>
public static class StartupContent
{
    /// <summary>The loaded content, or null after writing the errors to <paramref name="error"/>.</summary>
    public static ContentCatalog? Load(string directory, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(error);
        var result = ContentLoader.LoadDirectory(directory, BehaviorRegistry.Default);
        if (result.Succeeded)
        {
            return result.Content;
        }

        error.Write(result.Describe());
        return null;
    }
}
