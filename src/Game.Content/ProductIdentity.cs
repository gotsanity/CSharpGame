using System.Text.Json;

namespace Game.Content;

/// <summary>
/// Names that are Product Identity and excluded from the SRD, so content may never use them (ADR-0002). The list is
/// from docs/research/tui-and-srd.md ("Trademarks and terms to avoid"). Brand trademarks are guarded separately,
/// by a test that scans all of src/ (content data included).
/// </summary>
internal static class ProductIdentity
{
    private static readonly string[] Names =
    [
        // Creatures
        "beholder", "gauth", "carrion crawler", "tanar'ri", "baatezu", "displacer beast", "githyanki", "githzerai",
        "mind flayer", "illithid", "umber hulk", "yuan-ti",

        // Settings, places and named characters
        "Forgotten Realms", "Faerûn", "Underdark", "Sigil", "Lady of Pain", "Red Wizard of Thay", "City of Union",
        "Nine Hells of Baator", "Infinite Layers of the Abyss", "Book of Exalted Deeds", "Book of Vile Darkness",
        "Strahd", "Orcus", "Tiamat",

        // Pre-SRD 5.2.1 item names
        "Deck of Many Things", "Orb of Dragonkind",
    ];

    /// <summary>Adds an error for every string value in the entry that uses a Product Identity name as a whole word.</summary>
    public static void Check(JsonElement element, string path, EntryReader entry)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    Check(property.Value, path.Length == 0 ? property.Name : $"{path}.{property.Name}", entry);
                }

                break;
            case JsonValueKind.Array:
                var index = 0;
                foreach (var item in element.EnumerateArray())
                {
                    Check(item, $"{path}[{index++}]", entry);
                }

                break;
            case JsonValueKind.String:
                var text = Normalize(element.GetString()!);
                foreach (var name in Names)
                {
                    if (ContainsWord(text, Normalize(name)))
                    {
                        entry.Error(path, $"uses \"{name}\", which is Product Identity excluded from the SRD (ADR-0002)");
                    }
                }

                break;
        }
    }

    /// <summary>Lower-case, with hyphens and underscores read as spaces, so "Mind-Flayer" and "mind_flayer" both match.</summary>
    private static string Normalize(string text) =>
        text.ToLowerInvariant().Replace('-', ' ').Replace('_', ' ');

    private static bool ContainsWord(string text, string word)
    {
        for (var at = text.IndexOf(word, StringComparison.Ordinal); at >= 0; at = text.IndexOf(word, at + 1, StringComparison.Ordinal))
        {
            var end = at + word.Length;
            if ((at == 0 || !char.IsLetter(text[at - 1])) && (end == text.Length || !char.IsLetter(text[end])))
            {
                return true;
            }
        }

        return false;
    }
}
