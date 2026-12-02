using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Game.Content;

/// <summary>
/// Names that are Product Identity and excluded from the SRD, so content may never use them (ADR-0002). The list is
/// from docs/research/tui-and-srd.md ("Trademarks and terms to avoid"). Brand trademarks are guarded separately,
/// by a test that scans all of src/ (content data included).
/// </summary>
/// <remarks>
/// A name matches as whole words, ignoring case, diacritics (Faerun is Faerûn), curly apostrophes, hyphens and
/// underscores (mind-flayer is mind flayer), and with an optional plural "s" or "es". The cost is the odd false
/// alarm, such as "sigil" in ordinary prose, which is acceptable for content data.
/// </remarks>
internal static class ProductIdentity
{
    /// <summary>Each name as it is reported, with any irregular forms that must match too.</summary>
    private static readonly (string Name, string[] Forms)[] Names =
    [
        // Creatures
        ("beholder", []), ("gauth", []), ("carrion crawler", []), ("tanar'ri", []), ("baatezu", []),
        ("displacer beast", []), ("githyanki", []), ("githzerai", []), ("mind flayer", []), ("illithid", []),
        ("umber hulk", []), ("yuan-ti", []), ("kuo-toa", []), ("slaad", ["slaadi"]),

        // Settings, places and named characters
        ("Forgotten Realms", []), ("Faerûn", []), ("Underdark", []), ("Sigil", []), ("Lady of Pain", []),
        ("Red Wizard of Thay", []), ("City of Union", []), ("Nine Hells of Baator", []),
        ("Infinite Layers of the Abyss", []), ("Book of Exalted Deeds", []), ("Book of Vile Darkness", []),
        ("Strahd", []), ("Orcus", []), ("Tiamat", []),

        // Pre-SRD 5.2.1 item names
        ("Deck of Many Things", []), ("Orb of Dragonkind", []),
    ];

    /// <summary>Adds an error for every string value in the entry that uses a Product Identity name.</summary>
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
                foreach (var (name, forms) in Names)
                {
                    if (ContainsWord(text, Normalize(name)) || forms.Any(f => ContainsWord(text, Normalize(f))))
                    {
                        entry.Error(path, $"uses \"{name}\", which is Product Identity excluded from the SRD (ADR-0002)");
                    }
                }

                break;
        }
    }

    /// <summary>
    /// Lower-case, without diacritics, with curly apostrophes made straight and hyphens and underscores read as
    /// spaces, so "Mind-Flayer", "mind_flayer" and "MIND FLAYER" all read the same.
    /// </summary>
    private static string Normalize(string text)
    {
        var plain = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            plain.Append(c switch
            {
                '‘' or '’' or 'ʼ' => '\'',
                '-' or '_' => ' ',
                _ => char.ToLowerInvariant(c),
            });
        }

        return plain.ToString();
    }

    /// <summary>Whether <paramref name="word"/> appears as whole words, optionally followed by a plural "s" or "es".</summary>
    private static bool ContainsWord(string text, string word)
    {
        for (var at = text.IndexOf(word, StringComparison.Ordinal); at >= 0; at = text.IndexOf(word, at + 1, StringComparison.Ordinal))
        {
            if (at > 0 && char.IsLetter(text[at - 1]))
            {
                continue;
            }

            var end = at + word.Length;
            foreach (var suffix in (string[])["", "s", "es"])
            {
                var after = end + suffix.Length;
                if (string.CompareOrdinal(text, end, suffix, 0, suffix.Length) == 0
                    && after <= text.Length
                    && (after == text.Length || !char.IsLetter(text[after])))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
