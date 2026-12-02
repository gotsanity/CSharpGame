using System.Globalization;
using System.Text.Json;
using Game.Core;

namespace Game.Content;

/// <summary>
/// Reads the fields of one JSON object, recording a <see cref="ContentError"/> for each field that is missing,
/// of the wrong kind or out of range instead of throwing, so one load reports every problem at once.
/// </summary>
internal sealed class EntryReader
{
    private readonly JsonElement _element;
    private readonly string _source;
    private readonly string _path;
    private readonly List<ContentError> _errors;
    private readonly HashSet<string> _read = new(StringComparer.Ordinal);
    private readonly EntryReader? _parent;

    public EntryReader(JsonElement element, string source, string entry, string path, List<ContentError> errors)
        : this(element, source, entry, path, errors, parent: null)
    {
    }

    private EntryReader(JsonElement element, string source, string entry, string path, List<ContentError> errors, EntryReader? parent)
    {
        _parent = parent;
        _element = element;
        _source = source;
        Entry = entry;
        _path = path;
        _errors = errors;
    }

    /// <summary>How the entry is named in errors, e.g. "monster 'goblin-warrior'" or "monsters[2]".</summary>
    public string Entry { get; }

    /// <summary>The source (file) the entry is in.</summary>
    public string Source => _source;

    /// <summary>A field's full path within the entry, as errors name it, e.g. "startingEquipment[0].items[1].id".</summary>
    public string PathOf(string field) => _path + field;

    /// <summary>Whether any field read through this reader (or a nested one) was bad.</summary>
    public bool Failed => ErrorCount > 0;

    /// <summary>How many errors this reader (and its nested readers) has recorded so far.</summary>
    public int ErrorCount { get; private set; }

    public void Error(string field, string message)
    {
        MarkFailed();
        _errors.Add(new ContentError(_source, Entry, $"'{_path}{field}' {message}"));
    }

    public string RequiredString(string field)
    {
        if (Required(field, JsonValueKind.String, "a string") is not { } value)
        {
            return string.Empty;
        }

        var text = value.GetString()!;
        if (string.IsNullOrWhiteSpace(text))
        {
            Error(field, "must not be empty");
        }

        return text;
    }

    public int RequiredInt(string field, int min, int max) =>
        Required(field, JsonValueKind.Number, "a whole number") is { } value ? Int(field, value, min, max) : min;

    public int? OptionalInt(string field, int min, int max) =>
        Optional(field, JsonValueKind.Number, "a whole number") is { } value ? Int(field, value, min, max) : null;

    public bool OptionalBool(string field)
    {
        if (!_element.TryGetProperty(field, out var value))
        {
            return false;
        }

        _read.Add(field);
        if (value.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            return value.GetBoolean();
        }

        Error(field, "must be true or false");
        return false;
    }

    public T RequiredEnum<T>(string field)
        where T : struct, Enum
    {
        var text = RequiredString(field);
        return text.Length == 0 ? default : ParseEnum<T>(field, text);
    }

    public Dice RequiredDice(string field)
    {
        var text = RequiredString(field);
        return text.Length == 0 ? default : ParseDice(field, text);
    }

    public Dice? OptionalDice(string field) =>
        Optional(field, JsonValueKind.String, "a dice expression such as \"1d8\"") is { } value
            ? ParseDice(field, value.GetString()!)
            : null;

    /// <summary>The strings in an optional array field; empty when the field is absent.</summary>
    public IReadOnlyList<string> OptionalStrings(string field)
    {
        if (Optional(field, JsonValueKind.Array, "a list") is not { } array)
        {
            return [];
        }

        var items = new List<string>();
        var index = 0;
        foreach (var item in array.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(item.GetString()))
            {
                items.Add(item.GetString()!);
            }
            else
            {
                Error($"{field}[{index}]", "must be a non-empty string");
            }

            index++;
        }

        return items;
    }

    public string? OptionalString(string field)
    {
        if (Optional(field, JsonValueKind.String, "a string") is not { } value)
        {
            return null;
        }

        var text = value.GetString()!;
        if (string.IsNullOrWhiteSpace(text))
        {
            Error(field, "must not be empty");
        }

        return text;
    }

    public T? OptionalEnum<T>(string field)
        where T : struct, Enum =>
        OptionalString(field) is { Length: > 0 } text ? ParseEnum<T>(field, text) : null;

    /// <summary>
    /// The values of an enum-list field, in order. A required list must be present (it may still be empty unless
    /// <paramref name="minCount"/> says otherwise) and may hold at most <paramref name="maxCount"/>; a repeated value
    /// is an error.
    /// </summary>
    public List<T> EnumList<T>(string field, bool required, int minCount = 0, int maxCount = int.MaxValue)
        where T : struct, Enum
    {
        if (required && !_element.TryGetProperty(field, out _))
        {
            Required(field, JsonValueKind.Array, "a list");
            return [];
        }

        var names = OptionalStrings(field);
        var values = new List<T>();
        for (var i = 0; i < names.Count; i++)
        {
            var errorsBefore = ErrorCount;
            var value = ParseEnum<T>($"{field}[{i}]", names[i]);
            if (ErrorCount != errorsBefore)
            {
                continue;
            }

            if (values.Contains(value))
            {
                Error($"{field}[{i}]", $"repeats \"{names[i]}\"");
                continue;
            }

            values.Add(value);
        }

        if (names.Count < minCount)
        {
            Error(field, $"must list at least {minCount.ToString(CultureInfo.InvariantCulture)}, not {names.Count.ToString(CultureInfo.InvariantCulture)}");
        }
        else if (names.Count > maxCount)
        {
            Error(field, $"must list at most {maxCount.ToString(CultureInfo.InvariantCulture)}, not {names.Count.ToString(CultureInfo.InvariantCulture)}");
        }

        return values;
    }

    /// <summary>Readers over the objects of a list field; empty when an optional list is absent.</summary>
    public List<EntryReader> ObjectList(string field, bool required)
    {
        var array = required
            ? Required(field, JsonValueKind.Array, "a list")
            : Optional(field, JsonValueKind.Array, "a list");
        if (array is not { } items)
        {
            return [];
        }

        var readers = new List<EntryReader>();
        var index = 0;
        foreach (var item in items.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Object)
            {
                readers.Add(new EntryReader(item, _source, Entry, $"{_path}{field}[{index}].", _errors, this));
            }
            else
            {
                Error($"{field}[{index}]", "must be an object");
            }

            index++;
        }

        return readers;
    }

    public T ParseEnum<T>(string field, string text)
        where T : struct, Enum
    {
        // A flags enum's empty value ("none") is not something data can name.
        var allowed = typeof(T).IsDefined(typeof(FlagsAttribute), inherit: false)
            ? Enum.GetValues<T>().Where(v => Convert.ToInt64(v, CultureInfo.InvariantCulture) != 0).ToArray()
            : Enum.GetValues<T>();
        foreach (var value in allowed)
        {
            if (string.Equals(EnumNames.Of(value), text, StringComparison.Ordinal))
            {
                return value;
            }
        }

        Error(field, $"must be one of {string.Join(", ", allowed.Select(v => EnumNames.Of(v)))}, not \"{text}\"");
        return default;
    }

    /// <summary>A reader over a required nested object; its errors count against this entry.</summary>
    public EntryReader? RequiredObject(string field) =>
        Required(field, JsonValueKind.Object, "an object") is { } value ? Nested(field, value) : null;

    public EntryReader? OptionalObject(string field) =>
        Optional(field, JsonValueKind.Object, "an object") is { } value ? Nested(field, value) : null;

    /// <summary>
    /// Readers over the objects in an optional array field, one per item, each reporting its fields as
    /// <c>field[i].name</c>; empty when the field is absent. An item that is not an object is an error.
    /// </summary>
    public IReadOnlyList<EntryReader> OptionalObjects(string field)
    {
        if (Optional(field, JsonValueKind.Array, "a list") is not { } array)
        {
            return [];
        }

        var items = new List<EntryReader>();
        var index = 0;
        foreach (var item in array.EnumerateArray())
        {
            var at = $"{field}[{index++}]";
            if (item.ValueKind == JsonValueKind.Object)
            {
                items.Add(Nested(at, item));
            }
            else
            {
                Error(at, "must be an object");
            }
        }

        return items;
    }

    /// <summary>Reports every field present that nothing read: usually a typo, which would otherwise be silently ignored.</summary>
    public void RejectUnknownFields()
    {
        foreach (var property in _element.EnumerateObject())
        {
            if (!_read.Contains(property.Name))
            {
                Error(property.Name, "is not a known field");
            }
        }
    }

    private void MarkFailed()
    {
        ErrorCount++;
        _parent?.MarkFailed();
    }

    private EntryReader Nested(string field, JsonElement value) => new(value, _source, Entry, $"{_path}{field}.", _errors, this);

    private JsonElement? Required(string field, JsonValueKind kind, string description)
    {
        if (!_element.TryGetProperty(field, out _))
        {
            MarkFailed();
            _errors.Add(new ContentError(_source, Entry, $"missing required field '{_path}{field}'"));
            return null;
        }

        return Optional(field, kind, description);
    }

    private JsonElement? Optional(string field, JsonValueKind kind, string description)
    {
        if (!_element.TryGetProperty(field, out var value))
        {
            return null;
        }

        _read.Add(field);
        if (value.ValueKind != kind)
        {
            Error(field, $"must be {description}");
            return null;
        }

        return value;
    }

    private int Int(string field, JsonElement value, int min, int max)
    {
        if (!value.TryGetInt32(out var number))
        {
            Error(field, "must be a whole number");
            return min;
        }

        if (number < min || number > max)
        {
            Error(field, $"must be between {min.ToString(CultureInfo.InvariantCulture)} and {max.ToString(CultureInfo.InvariantCulture)}, not {number.ToString(CultureInfo.InvariantCulture)}");
            return min;
        }

        return number;
    }

    private Dice ParseDice(string field, string text)
    {
        if (Dice.TryParse(text) is { } dice)
        {
            return dice;
        }

        Error(field, $"must be a dice expression such as \"1d8\" or \"3d6 - 3\", not \"{text}\"");
        return default;
    }
}

/// <summary>Enum values as content data spells them: lower-case, hyphen-separated ("TwoHanded" is "two-handed").</summary>
internal static class EnumNames
{
    public static string Of<T>(T value)
        where T : struct, Enum
    {
        var name = value.ToString();
        var spelled = new System.Text.StringBuilder(name.Length + 4);
        for (var i = 0; i < name.Length; i++)
        {
            if (i > 0 && char.IsUpper(name[i]))
            {
                spelled.Append('-');
            }

            spelled.Append(char.ToLowerInvariant(name[i]));
        }

        return spelled.ToString();
    }
}
