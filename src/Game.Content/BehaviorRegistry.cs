using Game.Core;

namespace Game.Content;

/// <summary>The named behavior scripts content data may refer to. Names are matched exactly (ordinal).</summary>
public sealed class BehaviorRegistry
{
    private readonly SortedDictionary<string, BehaviorScript> _scripts = new(StringComparer.Ordinal);

    public BehaviorRegistry(IEnumerable<BehaviorScript> scripts)
    {
        ArgumentNullException.ThrowIfNull(scripts);
        foreach (var script in scripts)
        {
            if (string.IsNullOrWhiteSpace(script.Name))
            {
                throw new ArgumentException("A behavior script needs a name.", nameof(scripts));
            }

            if (!_scripts.TryAdd(script.Name, script))
            {
                throw new ArgumentException($"Two behavior scripts are named '{script.Name}'.", nameof(scripts));
            }
        }
    }

    /// <summary>A registry with no scripts: any script name in the data is an error.</summary>
    public static BehaviorRegistry Empty { get; } = new([]);

    /// <summary>Every script the game ships with.</summary>
    public static BehaviorRegistry Default { get; } = new(BuiltInBehaviors.All);

    /// <summary>The registered names, in ordinal order.</summary>
    public IReadOnlyCollection<string> Names => _scripts.Keys;

    /// <summary>The script with this name, or null if none is registered.</summary>
    public BehaviorScript? Resolve(string name) => _scripts.GetValueOrDefault(name);
}
