namespace Game.Core;

/// <summary>How a character's six base ability scores were generated (SRD 5.2.1 p. 21).</summary>
public enum AbilityScoreMethod
{
    /// <summary>The six scores 15, 14, 13, 12, 10 and 8, one to each ability.</summary>
    StandardArray,

    /// <summary>27 points spent on scores from 8 to 15, at the costs of the Ability Score Point Costs table.</summary>
    PointBuy,
}

/// <summary>The SRD 5.2.1 rules for generating, adjusting and reading ability scores (p. 21).</summary>
public static class AbilityScoreRules
{
    /// <summary>The points point buy has to spend.</summary>
    public const int PointBuyBudget = 27;

    /// <summary>The lowest score point buy allows.</summary>
    public const int PointBuyMinimum = 8;

    /// <summary>The highest score point buy allows.</summary>
    public const int PointBuyMaximum = 15;

    /// <summary>No background increase can raise a score above this.</summary>
    public const int MaximumScore = 20;

    /// <summary>The standard array, highest first.</summary>
    public static ValueList<int> StandardArray { get; } = new([15, 14, 13, 12, 10, 8]);

    /// <summary>The six abilities in the SRD's order.</summary>
    public static ValueList<Ability> Abilities { get; } = new(Enum.GetValues<Ability>());

    /// <summary>What a score costs under point buy (the Ability Score Point Costs table); null outside 8 to 15.</summary>
    public static int? PointCost(int score) => score switch
    {
        8 => 0,
        9 => 1,
        10 => 2,
        11 => 3,
        12 => 4,
        13 => 5,
        14 => 7,
        15 => 9,
        _ => null,
    };

    /// <summary>The total point-buy cost of six scores; null if any is outside 8 to 15.</summary>
    public static int? PointCost(AbilityScores scores)
    {
        ArgumentNullException.ThrowIfNull(scores);
        var total = 0;
        foreach (var ability in Abilities)
        {
            if (PointCost(scores.Of(ability)) is not { } cost)
            {
                return null;
            }

            total += cost;
        }

        return total;
    }

    /// <summary>Whether the six scores are exactly the standard array, in any order.</summary>
    public static bool IsStandardArray(AbilityScores scores)
    {
        ArgumentNullException.ThrowIfNull(scores);
        return Abilities.Select(scores.Of).OrderDescending().SequenceEqual(StandardArray);
    }

    /// <summary>
    /// Why six base scores break the rules of the method that generated them, or null if they keep to them: the
    /// standard array assigns its six values once each; point buy keeps every score from 8 to 15 within 27 points.
    /// </summary>
    public static string? Problem(AbilityScoreMethod method, AbilityScores scores)
    {
        ArgumentNullException.ThrowIfNull(scores);
        switch (method)
        {
            case AbilityScoreMethod.StandardArray when !IsStandardArray(scores):
                return $"The standard array assigns 15, 14, 13, 12, 10 and 8, one to each ability, not {Describe(scores)}.";
            case AbilityScoreMethod.PointBuy when PointCost(scores) is null:
                return $"Point buy allows scores from 8 to 15 only, not {Describe(scores)}.";
            case AbilityScoreMethod.PointBuy when PointCost(scores) > PointBuyBudget:
                return $"Point buy has {PointBuyBudget} points to spend, but {Describe(scores)} costs {PointCost(scores)}.";
            default:
                return null;
        }
    }

    /// <summary>The six scores, Strength to Charisma, e.g. "15, 14, 13, 12, 10, 8".</summary>
    public static string Describe(AbilityScores scores)
    {
        ArgumentNullException.ThrowIfNull(scores);
        return string.Join(", ", Abilities.Select(a => scores.Of(a).ToString(System.Globalization.CultureInfo.InvariantCulture)));
    }

    /// <summary>The ability modifier for a score (the Ability Scores and Modifiers table): 10-11 is +0, each 2 more +1.</summary>
    public static int Modifier(int score) => (score / 2) - 5;

    /// <summary>One ability's score.</summary>
    public static int Of(this AbilityScores scores, Ability ability)
    {
        ArgumentNullException.ThrowIfNull(scores);
        return ability switch
        {
            Ability.Strength => scores.Strength,
            Ability.Dexterity => scores.Dexterity,
            Ability.Constitution => scores.Constitution,
            Ability.Intelligence => scores.Intelligence,
            Ability.Wisdom => scores.Wisdom,
            Ability.Charisma => scores.Charisma,
            _ => throw new ArgumentOutOfRangeException(nameof(ability), ability, null),
        };
    }

    /// <summary>The same scores with one ability's replaced.</summary>
    public static AbilityScores With(this AbilityScores scores, Ability ability, int score)
    {
        ArgumentNullException.ThrowIfNull(scores);
        return ability switch
        {
            Ability.Strength => scores with { Strength = score },
            Ability.Dexterity => scores with { Dexterity = score },
            Ability.Constitution => scores with { Constitution = score },
            Ability.Intelligence => scores with { Intelligence = score },
            Ability.Wisdom => scores with { Wisdom = score },
            Ability.Charisma => scores with { Charisma = score },
            _ => throw new ArgumentOutOfRangeException(nameof(ability), ability, null),
        };
    }

    /// <summary>Adds two sets of scores ability by ability.</summary>
    public static AbilityScores Plus(this AbilityScores scores, AbilityScores other)
    {
        ArgumentNullException.ThrowIfNull(scores);
        ArgumentNullException.ThrowIfNull(other);
        return new AbilityScores(
            scores.Strength + other.Strength,
            scores.Dexterity + other.Dexterity,
            scores.Constitution + other.Constitution,
            scores.Intelligence + other.Intelligence,
            scores.Wisdom + other.Wisdom,
            scores.Charisma + other.Charisma);
    }

    /// <summary>All six at the same score; with 0, the starting point for a set of increases.</summary>
    public static AbilityScores All(int score) => new(score, score, score, score, score, score);

    /// <summary>A background's +2 to one ability and +1 to another.</summary>
    public static AbilityScores PlusTwoPlusOne(Ability two, Ability one) => All(0).With(two, 2).With(one, 1);

    /// <summary>A background's +1 to each of its three abilities.</summary>
    public static AbilityScores PlusOneEach(IEnumerable<Ability> abilities)
    {
        ArgumentNullException.ThrowIfNull(abilities);
        return abilities.Aggregate(All(0), (sum, ability) => sum.With(ability, 1));
    }

    /// <summary>
    /// Every increase a background with these three abilities allows (p. 21, 83): +2 to one and +1 to another, for
    /// each ordered pair, then +1 to each of the three. Any other set of increases breaks the rules.
    /// </summary>
    public static ValueList<AbilityScores> IncreaseOptions(IReadOnlyList<Ability> abilities)
    {
        ArgumentNullException.ThrowIfNull(abilities);
        var options = new List<AbilityScores>();
        foreach (var two in abilities)
        {
            options.AddRange(abilities.Where(one => one != two).Select(one => PlusTwoPlusOne(two, one)));
        }

        options.Add(PlusOneEach(abilities));
        return new ValueList<AbilityScores>(options);
    }

    /// <summary>A set of increases as text, e.g. "+2 Strength, +1 Dexterity"; abilities in the SRD's order.</summary>
    public static string DescribeIncreases(AbilityScores increases)
    {
        ArgumentNullException.ThrowIfNull(increases);
        var raised = Abilities.Where(a => increases.Of(a) != 0).OrderByDescending(increases.Of).ThenBy(a => a);
        return string.Join(", ", raised.Select(a => $"+{increases.Of(a)} {a}"));
    }

    /// <summary>The point-buy costs as text: "8 costs 0, 9 costs 1, ... 15 costs 9".</summary>
    public static string DescribePointCosts() =>
        string.Join(", ", Enumerable.Range(PointBuyMinimum, PointBuyMaximum - PointBuyMinimum + 1).Select(s => $"{s} costs {PointCost(s)}"));
}
