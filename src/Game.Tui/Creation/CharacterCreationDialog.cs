using System.Collections.ObjectModel;
using Game.Core;
using Terminal.Gui.App;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace Game.Tui.Creation;

/// <summary>
/// Walks the player through creating a level 1 character before the run starts (SRD 5.2.1 "Character Creation"):
/// class, species and its options, background and feat, ability scores by standard array or point buy, the
/// background's increases, and starting equipment, then shows the finished character. It only collects choices;
/// <see cref="CharacterCreation"/> applies the rules. The world is not running while it is open.
/// </summary>
internal sealed class CharacterCreationDialog
{
    private const int Width = 78;
    private const int BackButton = 0;

    private readonly IApplication _app;
    private readonly ContentCatalog _content;

    // The choices so far, kept so Back returns to them.
    private ClassDefinition _class;
    private SpeciesDefinition _species;
    private SpeciesOption? _option;
    private CreatureSize? _size;
    private FeatGrant? _speciesFeat;
    private BackgroundDefinition _background;
    private AbilityScoreMethod _method = AbilityScoreMethod.StandardArray;
    private AbilityScores? _scores;
    private AbilityScores? _increases;
    private EquipmentChoice _classEquipment = EquipmentChoice.A;
    private EquipmentChoice _backgroundEquipment = EquipmentChoice.A;

    private CharacterCreationDialog(IApplication app, ContentCatalog content)
    {
        _app = app;
        _content = content;
        _class = content.Classes[0];
        _species = content.Species[0];
        _background = content.Backgrounds[0];
    }

    private enum Outcome
    {
        Next,
        Back,
    }

    /// <returns>The created character, or null if the player backed out of the first step.</returns>
    public static Character? Ask(IApplication app, ContentCatalog content)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (content.Classes.Count == 0 || content.Species.Count == 0 || content.Backgrounds.Count == 0)
        {
            throw new ArgumentException("Character creation needs classes, species and backgrounds in the content.", nameof(content));
        }

        return new CharacterCreationDialog(app, content).Run();
    }

    private Character? Run()
    {
        Func<bool, Outcome>[] steps =
        [
            // The background comes before the species' feat: what that feat may be depends on the background's.
            ChooseClass, ChooseSpecies, ChooseSpeciesOption, ChooseSize, ChooseBackground, ChooseSpeciesFeat,
            ChooseMethod, ChooseScores, ChooseIncreases, ChooseClassEquipment, ChooseBackgroundEquipment,
        ];

        var step = 0;
        var forward = true;
        while (true)
        {
            if (step < 0)
            {
                return null;
            }

            if (step == steps.Length)
            {
                if (Review() is { } character)
                {
                    return character;
                }

                step--;
                forward = false;
                continue;
            }

            forward = steps[step](forward) == Outcome.Next;
            step += forward ? 1 : -1;
        }
    }

    private Outcome ChooseClass(bool forward)
    {
        var picked = Pick("Class", "Choose a class.", _content.Classes.Select(CharacterText.Class).ToList(), _content.Classes.IndexOf(_class));
        if (picked is { } index)
        {
            _class = _content.Classes[index];
            return Outcome.Next;
        }

        return Outcome.Back;
    }

    private Outcome ChooseSpecies(bool forward)
    {
        var picked = Pick("Species", "Choose a species.", _content.Species.Select(CharacterText.Species).ToList(), _content.Species.IndexOf(_species));
        if (picked is not { } index)
        {
            return Outcome.Back;
        }

        if (_content.Species[index] != _species)
        {
            _species = _content.Species[index];
            _option = null;
            _size = null;
            _speciesFeat = null;
        }

        return Outcome.Next;
    }

    private Outcome ChooseSpeciesOption(bool forward)
    {
        if (_species.Choice is not { } choice)
        {
            _option = null;
            return forward ? Outcome.Next : Outcome.Back;
        }

        var current = _option is null ? 0 : choice.Options.IndexOf(_option);
        var picked = Pick(choice.Name, $"Choose your {_species.Name}'s {choice.Name}.", choice.Options.Select(CharacterText.SpeciesOption).ToList(), current);
        if (picked is not { } index)
        {
            return Outcome.Back;
        }

        _option = choice.Options[index];
        return Outcome.Next;
    }

    private Outcome ChooseSize(bool forward)
    {
        if (_species.Sizes.Count < 2)
        {
            _size = null;
            return forward ? Outcome.Next : Outcome.Back;
        }

        var current = _size is { } size ? _species.Sizes.IndexOf(size) : 0;
        var picked = Pick("Size", $"A {_species.Name} may be {string.Join(" or ", _species.Sizes)}.", _species.Sizes.Select(s => s.ToString()).ToList(), current);
        if (picked is not { } index)
        {
            return Outcome.Back;
        }

        _size = _species.Sizes[index];
        return Outcome.Next;
    }

    private Outcome ChooseSpeciesFeat(bool forward)
    {
        if (!_species.OriginFeat)
        {
            _speciesFeat = null;
            return forward ? Outcome.Next : Outcome.Back;
        }

        // Only the feats the rules allow alongside the background's, once per spell list, e.g. Magic Initiate (Druid).
        var grants = CharacterCreation.SpeciesFeatChoices(_content, _background).ToList();
        var current = _speciesFeat is null ? 0 : Math.Max(0, grants.IndexOf(_speciesFeat));
        var picked = Pick("Origin feat", $"Your {_species.Name} gains an Origin feat of your choice.", grants.Select(g => CharacterText.Feat(g, _content)).ToList(), current);
        if (picked is not { } index)
        {
            return Outcome.Back;
        }

        _speciesFeat = grants[index];
        return Outcome.Next;
    }

    private Outcome ChooseBackground(bool forward)
    {
        var picked = Pick(
            "Background",
            "Choose a background: the abilities it can raise, and its Origin feat.",
            _content.Backgrounds.Select(b => CharacterText.Background(b, _content)).ToList(),
            _content.Backgrounds.IndexOf(_background));
        if (picked is not { } index)
        {
            return Outcome.Back;
        }

        if (_content.Backgrounds[index] != _background)
        {
            _background = _content.Backgrounds[index];
            _increases = null;
            _backgroundEquipment = EquipmentChoice.A;
        }

        return Outcome.Next;
    }

    private Outcome ChooseMethod(bool forward)
    {
        string[] methods =
        [
            $"Standard array: {string.Join(", ", AbilityScoreRules.StandardArray)}",
            $"Point buy: {AbilityScoreRules.PointBuyBudget} points, scores {AbilityScoreRules.PointBuyMinimum} to {AbilityScoreRules.PointBuyMaximum}",
        ];
        var picked = Pick("Ability scores", "How will you generate your ability scores?", methods, (int)_method);
        if (picked is not { } index)
        {
            return Outcome.Back;
        }

        var method = (AbilityScoreMethod)index;
        if (method != _method)
        {
            _method = method;
            _scores = null;
        }

        return Outcome.Next;
    }

    private Outcome ChooseScores(bool forward)
    {
        // The standard array starts out in the SRD's order, Strength to Charisma; point buy at the lowest score.
        var array = AbilityScoreRules.StandardArray;
        var scores = _scores ?? (_method == AbilityScoreMethod.StandardArray
            ? new AbilityScores(array[0], array[1], array[2], array[3], array[4], array[5])
            : AbilityScoreRules.All(AbilityScoreRules.PointBuyMinimum));
        var error = "";
        while (true)
        {
            var prompt = _method == AbilityScoreMethod.StandardArray
                ? $"Assign {string.Join(", ", array)}, one to each ability."
                : $"Spend up to {AbilityScoreRules.PointBuyBudget} points.\n{AbilityScoreRules.DescribePointCosts()}.";
            using var dialog = NewDialog("Ability scores");
            var wrapped = Wrap(prompt, Width - 4);
            var top = wrapped.Split('\n').Length;
            dialog.Add(new Label { Text = wrapped, X = 1, Y = 1 });
            dialog.Add(new Label { Text = $"Your {_class.Name}'s primary ability: {string.Join(" or ", _class.PrimaryAbilities)}.", X = 1, Y = 1 + top });
            var fields = new List<TextField>();
            for (var i = 0; i < AbilityScoreRules.Abilities.Count; i++)
            {
                var ability = AbilityScoreRules.Abilities[i];
                dialog.Add(new Label { Text = ability.ToString(), X = 1, Y = 3 + top + i });
                var field = new TextField { Text = scores.Of(ability).ToString(System.Globalization.CultureInfo.InvariantCulture), X = 16, Y = 3 + top + i, Width = 4 };
                fields.Add(field);
                dialog.Add(field);
            }

            var cost = AbilityScoreRules.PointCost(scores);
            var status = _method == AbilityScoreMethod.PointBuy && cost is { } spent ? $"Points spent: {spent} of {AbilityScoreRules.PointBuyBudget}. " : "";
            dialog.Add(new Label { Text = Wrap(status + error, Width - 4), X = 1, Y = 10 + top });
            AddButtons(dialog);
            fields[0].SetFocus();
            _app.Run(dialog);

            if (dialog.Result is null or BackButton)
            {
                return Outcome.Back;
            }

            var read = new int[6];
            var parsed = fields.Select((f, i) => int.TryParse((f.Text ?? "").Trim(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out read[i])).All(ok => ok);
            if (!parsed)
            {
                error = "Every score is a whole number.";
                continue;
            }

            scores = new AbilityScores(read[0], read[1], read[2], read[3], read[4], read[5]);
            if (AbilityScoreRules.Problem(_method, scores) is { } problem)
            {
                error = problem;
                continue;
            }

            _scores = scores;
            return Outcome.Next;
        }
    }

    private Outcome ChooseIncreases(bool forward)
    {
        var options = AbilityScoreRules.IncreaseOptions(_background.AbilityScores);
        var current = _increases is null ? 0 : Math.Max(0, options.ToList().IndexOf(_increases));
        var picked = Pick(
            "Ability score increases",
            $"Your {_background.Name} background raises one score by 2 and another by 1,\n"
            + $"or all three by 1. Scores now: {AbilityScoreRules.Describe(_scores!)}",
            options.Select(o => $"{AbilityScoreRules.DescribeIncreases(o)}  ->  {AbilityScoreRules.Describe(_scores!.Plus(o))}").ToList(),
            current);
        if (picked is not { } index)
        {
            return Outcome.Back;
        }

        _increases = options[index];
        return Outcome.Next;
    }

    private Outcome ChooseClassEquipment(bool forward) =>
        ChooseEquipment($"{_class.Name} equipment", _class.StartingEquipment, ref _classEquipment);

    private Outcome ChooseBackgroundEquipment(bool forward) =>
        ChooseEquipment($"{_background.Name} equipment", _background.Equipment, ref _backgroundEquipment);

    private Outcome ChooseEquipment(string title, ValueList<EquipmentOption> options, ref EquipmentChoice chosen)
    {
        var letter = chosen;
        var current = Math.Max(0, options.ToList().FindIndex(o => o.Option == letter));
        var picked = Pick(title, "Choose your starting equipment.", options.Select(o => CharacterText.EquipmentOption(o, _content)).ToList(), current);
        if (picked is not { } index)
        {
            return Outcome.Back;
        }

        chosen = options[index].Option;
        return Outcome.Next;
    }

    /// <summary>Shows the finished character (or what is wrong with the choices); null to go back.</summary>
    private Character? Review()
    {
        var choices = new CharacterChoices(_class.Id, _species.Id, _background.Id, _method, _scores!, _increases!)
        {
            SpeciesOptionId = _option?.Id,
            Size = _size,
            SpeciesFeat = _speciesFeat,
            ClassEquipment = _classEquipment,
            BackgroundEquipment = _backgroundEquipment,
        };
        var result = CharacterCreation.Create(_content, choices);

        using var dialog = NewDialog("Your character");
        var text = result.Character is { } character
            ? CharacterText.Sheet(character, _content)
            : "These choices break the rules; go back and change them:\n" + string.Join('\n', result.Errors.Select(e => $"- {e}"));
        dialog.Add(new Label { Text = Wrap(text, Width - 4), X = 1, Y = 1 });
        var back = new Button { Text = "Back" };
        dialog.AddButton(back);
        if (result.Character is not null)
        {
            var begin = new Button { Text = "Begin" };
            dialog.AddButton(begin);
            begin.SetFocus();
        }
        else
        {
            back.SetFocus();
        }

        _app.Run(dialog);
        return result.Character is not null && dialog.Result == 1 ? result.Character : null;
    }

    /// <summary>A list to pick one line from; the index picked, or null to go back.</summary>
    private int? Pick(string title, string prompt, IReadOnlyList<string> items, int selected)
    {
        using var dialog = NewDialog(title);
        var promptLines = prompt.Split('\n').Length;
        dialog.Add(new Label { Text = prompt, X = 1, Y = 1 });
        var list = new ListView { X = 1, Y = 2 + promptLines, Width = Width - 4, Height = Math.Min(items.Count, 12) };
        list.SetSource(new ObservableCollection<string>(items));
        list.SelectedItem = Math.Clamp(selected, 0, items.Count - 1);
        dialog.Add(list);

        // A line too long for the list is shown in full, wrapped, below it while it is selected.
        if (items.Any(i => i.Length > Width - 4))
        {
            var detail = new Label { X = 1, Y = 3 + promptLines + Math.Min(items.Count, 12), Text = Wrap(items[list.SelectedItem ?? 0], Width - 4) };
            list.ValueChanged += (_, _) => detail.Text = Wrap(items[Math.Clamp(list.SelectedItem ?? 0, 0, items.Count - 1)], Width - 4);
            dialog.Add(detail);
        }

        AddButtons(dialog);
        list.SetFocus();
        _app.Run(dialog);

        if (dialog.Result is null or BackButton)
        {
            return null;
        }

        return list.SelectedItem is { } index and >= 0 ? index : selected;
    }

    private static Dialog NewDialog(string title) => new() { Title = $"New character: {title}", Width = Width };

    private static void AddButtons(Dialog dialog)
    {
        dialog.AddButton(new Button { Text = "Back" });
        dialog.AddButton(new Button { Text = "Next" });
    }

    /// <summary>Word-wraps each line to at most <paramref name="columns"/> characters.</summary>
    private static string Wrap(string text, int columns) =>
        string.Join('\n', text.Split('\n').Select(line => WrapLine(line, columns)));

    private static string WrapLine(string line, int columns)
    {
        var lines = new List<string>();
        var current = "";
        foreach (var word in line.Split(' '))
        {
            if (current.Length > 0 && current.Length + 1 + word.Length > columns)
            {
                lines.Add(current);
                current = "  " + word;
            }
            else
            {
                current = current.Length == 0 ? word : $"{current} {word}";
            }
        }

        lines.Add(current);
        return string.Join('\n', lines);
    }
}
