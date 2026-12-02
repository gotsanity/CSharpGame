using System.Text;
using Game.Core;

namespace Game.Content;

/// <summary>One JSON content file: a name to report errors against (usually the file name) and its text.</summary>
public sealed record ContentSource(string Name, string Json);

/// <summary>A problem found while loading content.</summary>
/// <param name="Source">The file (or other source) the problem is in.</param>
/// <param name="Entry">The entry it is in, e.g. "monster 'goblin-warrior'" or "weapons[3]"; null for the file as a whole.</param>
/// <param name="Message">What is wrong, naming the field when there is one.</param>
public sealed record ContentError(string Source, string? Entry, string Message)
{
    public override string ToString() => Entry is null ? $"{Source}: {Message}" : $"{Source}, {Entry}: {Message}";
}

/// <summary>Either the loaded content or every problem found; never both.</summary>
public sealed class ContentLoadResult
{
    private ContentLoadResult(ContentCatalog? content, IReadOnlyList<ContentError> errors)
    {
        Content = content;
        Errors = errors;
    }

    /// <summary>The loaded content, or null if there were errors.</summary>
    public ContentCatalog? Content { get; }

    /// <summary>Every problem found, in file and entry order. Empty when loading succeeded.</summary>
    public IReadOnlyList<ContentError> Errors { get; }

    public bool Succeeded => Errors.Count == 0;

    /// <summary>A readable report of the errors, one per line, for showing to a developer at startup.</summary>
    public string Describe()
    {
        if (Succeeded)
        {
            return "Content loaded.";
        }

        var report = new StringBuilder();
        report.Append("Content failed to load (").Append(Errors.Count).Append(Errors.Count == 1 ? " error" : " errors").AppendLine("):");
        foreach (var error in Errors)
        {
            report.Append("  ").AppendLine(error.ToString());
        }

        return report.ToString();
    }

    internal static ContentLoadResult Loaded(ContentCatalog content) => new(content, []);

    internal static ContentLoadResult Failed(IReadOnlyList<ContentError> errors) => new(null, errors);
}
