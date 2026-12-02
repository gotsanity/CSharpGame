namespace Game.Core;

/// <summary>A dice expression such as 3d6, 1d8 + 2 or 3d6 - 3: <see cref="Count"/> dice of <see cref="Sides"/> sides, plus a flat modifier.</summary>
public readonly record struct Dice(int Count, int Sides, int Modifier)
{
    /// <summary>The SRD's fixed value for the roll: the average, rounded down (e.g. 3d6 - 3 gives 7).</summary>
    public int Average => (Count * (Sides + 1) / 2) + Modifier;

    /// <summary>Parses "NdM", "NdM + K" or "NdM - K", ignoring spaces. Returns null if the text is not a dice expression.</summary>
    public static Dice? TryParse(string? text)
    {
        if (text is null)
        {
            return null;
        }

        var compact = text.Replace(" ", string.Empty, StringComparison.Ordinal);
        var d = compact.IndexOf('d', StringComparison.Ordinal);
        if (d <= 0)
        {
            return null;
        }

        var signAt = compact.IndexOfAny(['+', '-'], d);
        var sidesText = signAt < 0 ? compact[(d + 1)..] : compact[(d + 1)..signAt];
        var modifier = 0;
        if (signAt >= 0)
        {
            if (!TryParseDigits(compact[(signAt + 1)..], out var magnitude))
            {
                return null;
            }

            modifier = compact[signAt] == '-' ? -magnitude : magnitude;
        }

        if (!TryParseDigits(compact[..d], out var count) || !TryParseDigits(sidesText, out var sides) || count < 1 || sides < 1)
        {
            return null;
        }

        return new Dice(count, sides, modifier);
    }

    public override string ToString() => Modifier switch
    {
        0 => $"{Count}d{Sides}",
        > 0 => $"{Count}d{Sides} + {Modifier}",
        _ => $"{Count}d{Sides} - {-Modifier}",
    };

    // Digits only and at most 4 of them: no signs, no culture-specific forms, no overflow.
    private static bool TryParseDigits(string text, out int value)
    {
        value = 0;
        if (text.Length is 0 or > 4)
        {
            return false;
        }

        foreach (var c in text)
        {
            if (c is < '0' or > '9')
            {
                return false;
            }

            value = (value * 10) + (c - '0');
        }

        return true;
    }
}
