namespace Game.Content;

/// <summary>The content files that ship with the game, copied next to the executable from src/Game.Content/Data.</summary>
public static class StarterContent
{
    /// <summary>Where the shipped content files are at run time.</summary>
    public static string Directory => Path.Combine(AppContext.BaseDirectory, "Content");

    /// <summary>Loads the shipped content against the built-in behavior scripts.</summary>
    public static ContentLoadResult Load() => ContentLoader.LoadDirectory(Directory, BehaviorRegistry.Default);
}
