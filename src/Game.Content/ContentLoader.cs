using System.Text.Json;
using Game.Core;

namespace Game.Content;

/// <summary>
/// Loads and validates SRD-derived content from JSON. A content file is an object with any of the sections
/// "monsters", "weapons", "armor", "gear", "classes", "species", "backgrounds" and "feats", each a list of entries. Loading either succeeds completely or reports
/// every problem found, naming the file, the entry and the field, so bad data fails at startup and never
/// partway through a run.
/// </summary>
/// <remarks>
/// Every entry needs an "id" (lower-case words joined by hyphens, unique within its section), a "name" and an
/// "srdPage": the SRD 5.2.1 page the entry is transcribed from. Unknown fields are errors, so a misspelt field
/// cannot be silently ignored. Behavior scripts are referred to by name and resolved against a
/// <see cref="BehaviorRegistry"/>; an unknown name is an error. References between entries (equipment naming a weapon,
/// armor or gear id; a background naming its feat) are checked once every source is read, so they may cross files.
/// </remarks>
public static class ContentLoader
{
    /// <summary>The number of pages in the SRD 5.2.1 PDF; page references must fall within it.</summary>
    public const int SrdPageCount = 364;

    private const int MaxScore = 30;
    private const int MaxSpeedFeet = 300;

    /// <summary>The section names, as a file spells them.</summary>
    private const string Sections = "\"monsters\", \"weapons\", \"armor\", \"gear\", \"classes\", \"species\", \"backgrounds\" or \"feats\"";

    /// <summary>Experience Points by Challenge Rating, SRD 5.2.1 p. 256. CR 0 is worth 0 or 10 XP.</summary>
    private static readonly (string Rating, int Xp)[] ExperienceByChallenge =
    [
        ("0", 10), ("1/8", 25), ("1/4", 50), ("1/2", 100), ("1", 200), ("2", 450), ("3", 700), ("4", 1_100),
        ("5", 1_800), ("6", 2_300), ("7", 2_900), ("8", 3_900), ("9", 5_000), ("10", 5_900), ("11", 7_200),
        ("12", 8_400), ("13", 10_000), ("14", 11_500), ("15", 13_000), ("16", 15_000), ("17", 18_000),
        ("18", 20_000), ("19", 22_000), ("20", 25_000), ("21", 33_000), ("22", 41_000), ("23", 50_000),
        ("24", 62_000), ("25", 75_000), ("26", 90_000), ("27", 105_000), ("28", 120_000), ("29", 135_000),
        ("30", 155_000),
    ];

    private static readonly JsonDocumentOptions DocumentOptions = new()
    {
        AllowTrailingCommas = false,
        CommentHandling = JsonCommentHandling.Skip,
    };

    public static ContentLoadResult Load(string sourceName, string json, BehaviorRegistry behaviors) =>
        Load([new ContentSource(sourceName, json)], behaviors);

    /// <summary>Loads every source together, as one body of content: ids must be unique across all of them.</summary>
    public static ContentLoadResult Load(IEnumerable<ContentSource> sources, BehaviorRegistry behaviors)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(behaviors);

        var loader = new Loading(behaviors);
        foreach (var source in sources)
        {
            loader.Read(source);
        }

        return loader.Finish();
    }

    /// <summary>
    /// Loads every *.json file in a directory, in ordinal file-name order. A missing directory, or one with no
    /// content files, is an error: the game cannot run without content.
    /// </summary>
    public static ContentLoadResult LoadDirectory(string directory, BehaviorRegistry behaviors)
    {
        ArgumentNullException.ThrowIfNull(directory);
        if (!Directory.Exists(directory))
        {
            return ContentLoadResult.Failed([new ContentError(directory, null, "content directory not found")]);
        }

        var files = Directory.GetFiles(directory, "*.json").Order(StringComparer.Ordinal).ToList();
        if (files.Count == 0)
        {
            return ContentLoadResult.Failed([new ContentError(directory, null, "no content files (*.json) found")]);
        }

        return Load(files.Select(f => new ContentSource(Path.GetFileName(f), File.ReadAllText(f))), behaviors);
    }

    /// <summary>One load in progress: what has been read so far and every error found.</summary>
    private sealed class Loading(BehaviorRegistry behaviors)
    {
        private readonly List<ContentError> _errors = [];
        private readonly List<MonsterDefinition> _monsters = [];
        private readonly List<WeaponDefinition> _weapons = [];
        private readonly List<ArmorDefinition> _armor = [];
        private readonly List<GearDefinition> _gear = [];
        private readonly List<ClassDefinition> _classes = [];
        private readonly List<SpeciesDefinition> _species = [];
        private readonly List<BackgroundDefinition> _backgrounds = [];
        private readonly List<FeatDefinition> _feats = [];

        // References to other entries, checked once every source is read.
        private readonly List<Reference> _references = [];

        // Which source each id came from, per section, to report duplicates. Only looked up, never iterated.
        private readonly Dictionary<string, string> _monsterIds = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _weaponIds = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _armorIds = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _gearIds = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _classIds = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _speciesIds = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _backgroundIds = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _featIds = new(StringComparer.Ordinal);

        private enum ReferenceKind
        {
            Item,
            Tool,
            Feat,

            /// <summary>Not a single entry: a species that gives an Origin feat of your choice needs one to exist.</summary>
            AnyOriginFeat,
        }

        public void Read(ContentSource source)
        {
            JsonDocument document;
            try
            {
                document = JsonDocument.Parse(source.Json, DocumentOptions);
            }
            catch (JsonException ex)
            {
                _errors.Add(new ContentError(source.Name, null, $"malformed JSON (line {ex.LineNumber + 1}): {ex.Message}"));
                return;
            }

            using (document)
            {
                var root = document.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                {
                    _errors.Add(new ContentError(source.Name, null, $"must be a JSON object with {Sections} lists"));
                    return;
                }

                foreach (var section in root.EnumerateObject())
                {
                    switch (section.Name)
                    {
                        case "monsters":
                            ReadSection(source.Name, section, "monster", _monsterIds, ReadMonster, _monsters);
                            break;
                        case "weapons":
                            ReadSection(source.Name, section, "weapon", _weaponIds, ReadWeapon, _weapons);
                            break;
                        case "armor":
                            ReadSection(source.Name, section, "armor", _armorIds, ReadArmor, _armor);
                            break;
                        case "gear":
                            ReadSection(source.Name, section, "gear", _gearIds, ReadGear, _gear);
                            break;
                        case "classes":
                            ReadSection(source.Name, section, "class", _classIds, ReadClass, _classes);
                            break;
                        case "species":
                            ReadSection(source.Name, section, "species", _speciesIds, ReadSpecies, _species);
                            break;
                        case "backgrounds":
                            ReadSection(source.Name, section, "background", _backgroundIds, ReadBackground, _backgrounds);
                            break;
                        case "feats":
                            ReadSection(source.Name, section, "feat", _featIds, ReadFeat, _feats);
                            break;
                        default:
                            _errors.Add(new ContentError(source.Name, null, $"unknown section '{section.Name}' (expected {Sections})"));
                            break;
                    }
                }
            }
        }

        public ContentLoadResult Finish()
        {
            CheckReferences();
            return _errors.Count > 0
                ? ContentLoadResult.Failed(_errors)
                : ContentLoadResult.Loaded(new ContentCatalog(_monsters, _weapons, _armor, _gear, _classes, _species, _backgrounds, _feats));
        }

        /// <summary>
        /// Every reference must name an entry of the right kind, wherever it was loaded from. Weapons, armor and gear
        /// share one set of item ids, since equipment names its items by id alone.
        /// </summary>
        private void CheckReferences()
        {
            // Each id is reported once, against the file of its last use (weapons, then armor, then gear).
            var items = _weaponIds.Concat(_armorIds).Concat(_gearIds).GroupBy(pair => pair.Key, StringComparer.Ordinal);
            foreach (var shared in items.Where(g => g.Count() > 1).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                _errors.Add(new ContentError(shared.Last().Value, null, $"the item id '{shared.Key}' is used by more than one weapon, armor or gear entry"));
            }

            foreach (var reference in _references)
            {
                var message = reference.Kind switch
                {
                    ReferenceKind.Item when !_weaponIds.ContainsKey(reference.Id) && !_armorIds.ContainsKey(reference.Id) && !_gearIds.ContainsKey(reference.Id) =>
                        $"names an unknown item \"{reference.Id}\" (no weapon, armor or gear has that id)",
                    ReferenceKind.Tool when !_gearIds.ContainsKey(reference.Id) => $"names an unknown tool \"{reference.Id}\" (no gear has that id)",
                    ReferenceKind.Feat => FeatProblem(reference),
                    ReferenceKind.AnyOriginFeat when !_feats.Exists(f => f.Category == FeatCategory.Origin) =>
                        "gives an Origin feat of your choice, but no origin feat is loaded",
                    _ => null,
                };
                if (message is not null)
                {
                    _errors.Add(new ContentError(reference.Source, reference.Entry, $"'{reference.Field}' {message}"));
                }
            }
        }

        private string? FeatProblem(Reference reference)
        {
            var feat = _feats.Find(f => string.Equals(f.Id, reference.Id, StringComparison.Ordinal));
            if (feat is null)
            {
                return $"names an unknown feat \"{reference.Id}\"";
            }

            if (feat.Category != FeatCategory.Origin)
            {
                return $"must name an origin feat, not \"{reference.Id}\"";
            }

            if (feat.SpellLists.Count > 0 && reference.SpellList is null)
            {
                return $"names \"{reference.Id}\", which needs a spellList ({string.Join(", ", feat.SpellLists.Select(l => EnumNames.Of(l)))})";
            }

            if (reference.SpellList is { } given && !feat.SpellLists.Contains(given))
            {
                return feat.SpellLists.Count == 0
                    ? $"gives a spellList but \"{reference.Id}\" draws on none"
                    : $"gives the spellList \"{EnumNames.Of(given)}\", which \"{reference.Id}\" does not draw on";
            }

            return null;
        }

        private void ReadSection<T>(
            string source,
            JsonProperty section,
            string kind,
            Dictionary<string, string> ids,
            Func<EntryReader, string, T> read,
            List<T> into)
        {
            if (section.Value.ValueKind != JsonValueKind.Array)
            {
                _errors.Add(new ContentError(source, null, $"'{section.Name}' must be a list of entries"));
                return;
            }

            var index = 0;
            foreach (var element in section.Value.EnumerateArray())
            {
                var label = $"{section.Name}[{index++}]";
                if (element.ValueKind != JsonValueKind.Object)
                {
                    _errors.Add(new ContentError(source, label, "must be an object"));
                    continue;
                }

                // Name the entry by its id when it has a usable one, so every error says which entry it is in.
                if (element.TryGetProperty("id", out var idValue) && idValue.ValueKind == JsonValueKind.String && IsValidId(idValue.GetString()!))
                {
                    label = $"{kind} '{idValue.GetString()}'";
                }

                var entry = new EntryReader(element, source, label, string.Empty, _errors);
                var id = ReadId(entry);
                if (id.Length > 0 && !ids.TryAdd(id, source))
                {
                    entry.Error("id", $"duplicates the {kind} '{id}' already loaded from {ids[id]}");
                }

                var value = read(entry, id);
                entry.RejectUnknownFields();
                ProductIdentity.Check(element, string.Empty, entry);
                if (!entry.Failed)
                {
                    into.Add(value);
                }
            }
        }

        /// <summary>The entry's id, or empty (with an error recorded) if it has no valid one.</summary>
        private static string ReadId(EntryReader entry)
        {
            var read = entry.RequiredString("id");
            if (read.Length > 0 && !IsValidId(read))
            {
                entry.Error("id", $"must be lower-case letters and digits joined by single hyphens, e.g. \"goblin-warrior\", not \"{read}\"");
                return string.Empty;
            }

            return read;
        }

        private static bool IsValidId(string id)
        {
            if (id.Length == 0 || id[0] == '-' || id[^1] == '-' || id.Contains("--", StringComparison.Ordinal))
            {
                return false;
            }

            return id.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-');
        }

        private static (string Name, int SrdPage) ReadCommon(EntryReader entry) =>
            (entry.RequiredString("name"), entry.RequiredInt("srdPage", 1, SrdPageCount));

        private MonsterDefinition ReadMonster(EntryReader entry, string id)
        {
            var (name, page) = ReadCommon(entry);
            var size = entry.RequiredEnum<CreatureSize>("size");
            var type = entry.RequiredString("type");
            var armorClass = entry.RequiredInt("armorClass", 1, MaxScore);
            // Compare hit points with the dice only when both read cleanly.
            var errorsBefore = entry.ErrorCount;
            var hitPoints = entry.RequiredInt("hitPoints", 1, 1000);
            var hitDice = entry.RequiredDice("hitDice");
            if (entry.ErrorCount == errorsBefore && hitDice.Average != hitPoints)
            {
                entry.Error("hitPoints", $"must be the average of its hit dice {hitDice} ({hitDice.Average}), not {hitPoints}");
            }

            var speed = ReadSpeeds(entry);
            var abilities = ReadAbilities(entry);
            var darkvision = ReadDarkvision(entry);
            var challenge = entry.RequiredString("challengeRating");
            var tableXp = Array.Find(ExperienceByChallenge, row => string.Equals(row.Rating, challenge, StringComparison.Ordinal));
            if (challenge.Length > 0 && tableXp.Rating is null)
            {
                entry.Error("challengeRating", $"must be 0, 1/8, 1/4, 1/2 or a whole number from 1 to 30, not \"{challenge}\"");
            }

            var errorsBeforeXp = entry.ErrorCount;
            var experience = entry.RequiredInt("experiencePoints", 0, 155_000);
            if (tableXp.Rating is not null && entry.ErrorCount == errorsBeforeXp)
            {
                var matches = experience == tableXp.Xp || (challenge == "0" && experience == 0);
                if (!matches)
                {
                    var expected = challenge == "0" ? "0 or 10" : tableXp.Xp.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    entry.Error("experiencePoints", $"must be {expected} for challenge rating {challenge}, not {experience}");
                }
            }

            var glyph = ReadGlyph(entry);
            var scripts = ReadBehaviors(entry);
            var attacks = ReadAttacks(entry);

            return new MonsterDefinition(
                id,
                name,
                page,
                size,
                type,
                armorClass,
                hitPoints,
                hitDice,
                speed,
                abilities,
                darkvision,
                challenge,
                experience,
                glyph,
                new ValueList<BehaviorScript>(scripts))
            {
                Attacks = new ValueList<MonsterAttack>(attacks),
            };
        }

        /// <summary>Attacks are optional; a monster without them has none.</summary>
        private static List<MonsterAttack> ReadAttacks(EntryReader entry)
        {
            var attacks = new List<MonsterAttack>();
            foreach (var attack in entry.OptionalObjects("attacks"))
            {
                var name = attack.RequiredString("name");
                var kind = attack.RequiredEnum<AttackKind>("kind");
                var bonus = attack.RequiredInt("attackBonus", -5, MaxScore);
                var melee = kind.IsMelee();
                var ranged = kind.IsRanged();
                var kindName = EnumNames.Of(kind);

                var reach = 0;
                var reachGiven = attack.OptionalInt("reach", 5, MaxSpeedFeet);
                if (melee && reachGiven is null)
                {
                    attack.Error("reach", $"is required for a {kindName} attack");
                }
                else if (!melee && reachGiven is not null)
                {
                    attack.Error("reach", $"applies only to melee attacks; a {kindName} attack must leave it out");
                }
                else if (reachGiven is { } feet)
                {
                    if (feet % 5 != 0)
                    {
                        attack.Error("reach", $"must be a multiple of 5 ft, not {feet}");
                    }

                    reach = feet;
                }

                RangeFeet? range = null;
                var rangeReader = attack.OptionalObject("range");
                if (rangeReader is not null)
                {
                    var normal = rangeReader.RequiredInt("normal", 5, 1000);
                    var far = rangeReader.RequiredInt("long", 5, 1000);
                    rangeReader.RejectUnknownFields();
                    if (far < normal)
                    {
                        rangeReader.Error("long", $"must not be shorter than the normal range ({normal})");
                    }

                    range = new RangeFeet(normal, far);
                }

                if (ranged && rangeReader is null)
                {
                    attack.Error("range", $"is required for a {kindName} attack");
                }
                else if (!ranged && rangeReader is not null)
                {
                    attack.Error("range", $"applies only to ranged attacks; a {kindName} attack must leave it out");
                }

                var damage = attack.RequiredDice("damage");
                var damageType = attack.RequiredEnum<DamageType>("damageType");
                var advantageDamage = attack.OptionalDice("advantageDamage");
                attack.RejectUnknownFields();
                attacks.Add(new MonsterAttack(name, kind, bonus, reach, ranged ? range : null, damage, damageType, advantageDamage));
            }

            return attacks;
        }

        private static Speeds ReadSpeeds(EntryReader entry)
        {
            if (entry.RequiredObject("speed") is not { } speed)
            {
                return new Speeds(0, 0, 0, 0, 0);
            }

            var result = new Speeds(
                speed.RequiredInt("walk", 5, MaxSpeedFeet),
                speed.OptionalInt("climb", 0, MaxSpeedFeet) ?? 0,
                speed.OptionalInt("fly", 0, MaxSpeedFeet) ?? 0,
                speed.OptionalInt("swim", 0, MaxSpeedFeet) ?? 0,
                speed.OptionalInt("burrow", 0, MaxSpeedFeet) ?? 0);
            speed.RejectUnknownFields();
            return result;
        }

        private static AbilityScores ReadAbilities(EntryReader entry)
        {
            if (entry.RequiredObject("abilities") is not { } abilities)
            {
                return new AbilityScores(0, 0, 0, 0, 0, 0);
            }

            var result = new AbilityScores(
                abilities.RequiredInt("str", 1, MaxScore),
                abilities.RequiredInt("dex", 1, MaxScore),
                abilities.RequiredInt("con", 1, MaxScore),
                abilities.RequiredInt("int", 1, MaxScore),
                abilities.RequiredInt("wis", 1, MaxScore),
                abilities.RequiredInt("cha", 1, MaxScore));
            abilities.RejectUnknownFields();
            return result;
        }

        /// <summary>Senses are optional; a monster without them has none.</summary>
        private static int ReadDarkvision(EntryReader entry)
        {
            if (entry.OptionalObject("senses") is not { } senses)
            {
                return 0;
            }

            var darkvision = senses.OptionalInt("darkvision", 0, MaxSpeedFeet) ?? 0;
            senses.RejectUnknownFields();
            return darkvision;
        }

        private static char ReadGlyph(EntryReader entry)
        {
            var glyph = entry.RequiredString("glyph");
            if (glyph.Length == 0)
            {
                return '?';
            }

            // One printable ASCII character that the map does not already use: walls, floor, the player, stairs.
            if (glyph.Length != 1 || glyph[0] is < '!' or > '~' or '#' or '.' or '@' or '>')
            {
                entry.Error("glyph", $"must be a single printable ASCII character other than #, ., @ and >, not \"{glyph}\"");
                return '?';
            }

            return glyph[0];
        }

        private List<BehaviorScript> ReadBehaviors(EntryReader entry)
        {
            var scripts = new List<BehaviorScript>();
            var names = entry.OptionalStrings("behaviors");
            for (var i = 0; i < names.Count; i++)
            {
                if (behaviors.Resolve(names[i]) is { } script)
                {
                    scripts.Add(script);
                }
                else
                {
                    var known = behaviors.Names.Count == 0 ? "none are registered" : $"known scripts: {string.Join(", ", behaviors.Names)}";
                    entry.Error($"behaviors[{i}]", $"names an unknown behavior script \"{names[i]}\" ({known})");
                }
            }

            return scripts;
        }

        private static WeaponDefinition ReadWeapon(EntryReader entry, string id)
        {
            var (name, page) = ReadCommon(entry);
            var category = entry.RequiredEnum<WeaponCategory>("category");
            var kind = entry.RequiredEnum<WeaponRange>("kind");
            var damage = entry.RequiredDice("damage");
            var damageType = entry.RequiredEnum<DamageType>("damageType");

            var properties = WeaponProperties.None;
            var listed = entry.OptionalStrings("properties");
            for (var i = 0; i < listed.Count; i++)
            {
                var property = entry.ParseEnum<WeaponProperties>($"properties[{i}]", listed[i]);
                if (property == WeaponProperties.None)
                {
                    continue;
                }

                if (properties.HasFlag(property))
                {
                    entry.Error($"properties[{i}]", $"repeats \"{listed[i]}\"");
                }

                properties |= property;
            }

            var versatile = entry.OptionalDice("versatileDamage");
            if (properties.HasFlag(WeaponProperties.Versatile) != versatile.HasValue)
            {
                entry.Error("versatileDamage", "must be given exactly when the weapon has the versatile property");
            }

            RangeFeet? range = null;
            if (entry.OptionalObject("range") is { } rangeReader)
            {
                var normal = rangeReader.RequiredInt("normal", 5, 1000);
                var far = rangeReader.RequiredInt("long", 5, 1000);
                rangeReader.RejectUnknownFields();
                if (far < normal)
                {
                    rangeReader.Error("long", $"must not be shorter than the normal range ({normal})");
                }

                range = new RangeFeet(normal, far);
            }

            var needsRange = properties.HasFlag(WeaponProperties.Thrown) || properties.HasFlag(WeaponProperties.Ammunition);
            if (needsRange != range is not null)
            {
                entry.Error("range", "must be given exactly when the weapon has the thrown or ammunition property");
            }

            var mastery = entry.RequiredEnum<WeaponMastery>("mastery");

            return new WeaponDefinition(
                id, name, page, category, kind, damage, damageType, properties, versatile, range, mastery);
        }

        private static ArmorDefinition ReadArmor(EntryReader entry, string id)
        {
            var (name, page) = ReadCommon(entry);
            var category = entry.RequiredEnum<ArmorCategory>("category");
            var armorClass = entry.RequiredInt("armorClass", 1, MaxScore);
            var maxDex = entry.OptionalInt("maxDexterityBonus", 0, 10);
            switch (category)
            {
                case ArmorCategory.Medium when maxDex is null:
                    entry.Error("maxDexterityBonus", "is required for medium armor");
                    break;
                case ArmorCategory.Light or ArmorCategory.Heavy or ArmorCategory.Shield when maxDex is not null:
                    entry.Error("maxDexterityBonus", $"applies only to medium armor; {EnumNames.Of(category)} armor must leave it out");
                    break;
            }

            var dexterity = category switch
            {
                ArmorCategory.Light => (int?)null,
                ArmorCategory.Medium => maxDex,
                _ => 0,
            };

            var strength = entry.OptionalInt("strengthRequirement", 1, MaxScore) ?? 0;
            var stealth = entry.OptionalBool("stealthDisadvantage");

            return new ArmorDefinition(id, name, page, category, armorClass, dexterity, strength, stealth);
        }

        private static GearDefinition ReadGear(EntryReader entry, string id)
        {
            var (name, page) = ReadCommon(entry);
            return new GearDefinition(id, name, page);
        }

        private ClassDefinition ReadClass(EntryReader entry, string id)
        {
            var (name, page) = ReadCommon(entry);
            var primary = entry.EnumList<Ability>("primaryAbilities", required: true, minCount: 1, maxCount: 2);
            var hitDie = entry.RequiredInt("hitDie", 6, 12);
            if (hitDie is not (6 or 8 or 10 or 12))
            {
                entry.Error("hitDie", $"must be 6, 8, 10 or 12 (a D6 to D12 Hit Point Die), not {hitDie}");
            }

            var saves = entry.EnumList<Ability>("savingThrows", required: true, minCount: 2, maxCount: 2);
            var skills = new SkillChoice(0, new ValueList<Skill>([]));
            if (entry.RequiredObject("skillProficiencies") is { } skillReader)
            {
                var count = skillReader.RequiredInt("choose", 1, 18);
                var from = skillReader.EnumList<Skill>("from", required: true, minCount: 1);
                skillReader.RejectUnknownFields();
                if (from.Count > 0 && count > from.Count)
                {
                    skillReader.Error("choose", $"must not be more than the {from.Count} skills to choose from, not {count}");
                }

                skills = new SkillChoice(count, new ValueList<Skill>(from));
            }

            var weapons = new List<WeaponProficiency>();
            foreach (var proficiency in entry.ObjectList("weaponProficiencies", required: true))
            {
                var category = proficiency.RequiredEnum<WeaponCategory>("category");
                var properties = WeaponProperties.None;
                foreach (var property in proficiency.EnumList<WeaponProperties>("withAnyProperty", required: false))
                {
                    properties |= property;
                }

                proficiency.RejectUnknownFields();
                weapons.Add(new WeaponProficiency(category, properties));
            }

            var armor = entry.EnumList<ArmorCategory>("armorTraining", required: true);
            var tools = entry.OptionalStrings("toolProficiencies");
            for (var i = 0; i < tools.Count; i++)
            {
                if (tools.Take(i).Contains(tools[i], StringComparer.Ordinal))
                {
                    entry.Error($"toolProficiencies[{i}]", $"repeats \"{tools[i]}\"");
                    continue;
                }

                Refer(entry, $"toolProficiencies[{i}]", tools[i], ReferenceKind.Tool);
            }

            var equipment = ReadEquipment(entry, "startingEquipment");
            return new ClassDefinition(
                id,
                name,
                page,
                new ValueList<Ability>(primary),
                hitDie,
                new ValueList<Ability>(saves),
                skills,
                new ValueList<WeaponProficiency>(weapons),
                new ValueList<ArmorCategory>(armor),
                new ValueList<string>(tools),
                equipment);
        }

        private SpeciesDefinition ReadSpecies(EntryReader entry, string id)
        {
            var (name, page) = ReadCommon(entry);
            var sizes = entry.EnumList<CreatureSize>("sizes", required: true, minCount: 1);
            var speed = entry.RequiredInt("speed", 5, MaxSpeedFeet);
            var darkvision = entry.OptionalInt("darkvision", 0, MaxSpeedFeet) ?? 0;
            var resistances = entry.EnumList<DamageType>("resistances", required: false);
            var hitPointBonus = entry.OptionalInt("hitPointBonusPerLevel", 0, 10) ?? 0;
            var originFeat = entry.OptionalBool("originFeat");
            if (originFeat)
            {
                _references.Add(new Reference(entry.Source, entry.Entry, entry.PathOf("originFeat"), string.Empty, ReferenceKind.AnyOriginFeat, null));
            }

            var choice = entry.OptionalObject("choice") is { } choiceReader ? ReadSpeciesChoice(choiceReader) : null;
            var traits = entry.OptionalStrings("traits");
            return new SpeciesDefinition(
                id,
                name,
                page,
                new ValueList<CreatureSize>(sizes),
                speed,
                darkvision,
                new ValueList<DamageType>(resistances),
                hitPointBonus,
                originFeat,
                choice,
                new ValueList<string>(traits));
        }

        private static SpeciesChoice ReadSpeciesChoice(EntryReader choice)
        {
            var name = choice.RequiredString("name");
            var options = new List<SpeciesOption>();
            var readers = choice.ObjectList("options", required: true);
            foreach (var option in readers)
            {
                var optionId = option.RequiredString("id");
                if (optionId.Length > 0 && !IsValidId(optionId))
                {
                    option.Error("id", $"must be lower-case letters and digits joined by single hyphens, not \"{optionId}\"");
                }
                else if (options.Exists(o => string.Equals(o.Id, optionId, StringComparison.Ordinal)))
                {
                    option.Error("id", $"repeats \"{optionId}\"");
                }

                options.Add(new SpeciesOption(
                    optionId,
                    option.RequiredString("name"),
                    option.OptionalInt("speed", 5, MaxSpeedFeet),
                    option.OptionalInt("darkvision", 0, MaxSpeedFeet),
                    option.OptionalEnum<DamageType>("resistance")));
                option.RejectUnknownFields();
            }

            if (readers.Count < 2)
            {
                choice.Error("options", "must offer at least two options to choose from");
            }

            choice.RejectUnknownFields();
            return new SpeciesChoice(name, new ValueList<SpeciesOption>(options));
        }

        private BackgroundDefinition ReadBackground(EntryReader entry, string id)
        {
            var (name, page) = ReadCommon(entry);
            var abilities = entry.EnumList<Ability>("abilityScores", required: true);
            if (abilities.Count != 3)
            {
                entry.Error("abilityScores", $"must list exactly three different abilities, not {abilities.Count}");
            }

            var feat = new FeatGrant(string.Empty);
            if (entry.RequiredObject("feat") is { } featReader)
            {
                var featId = featReader.RequiredString("id");
                var spellList = featReader.OptionalEnum<SpellList>("spellList");
                featReader.RejectUnknownFields();
                feat = new FeatGrant(featId, spellList);
                if (featId.Length > 0)
                {
                    _references.Add(new Reference(featReader.Source, featReader.Entry, featReader.PathOf("id"), featId, ReferenceKind.Feat, spellList));
                }
            }

            var skills = entry.EnumList<Skill>("skillProficiencies", required: true);
            if (skills.Count != 2)
            {
                entry.Error("skillProficiencies", $"must list exactly two different skills, not {skills.Count}");
            }

            var tool = entry.RequiredString("toolProficiency");
            if (tool.Length > 0)
            {
                Refer(entry, "toolProficiency", tool, ReferenceKind.Tool);
            }

            var equipment = ReadEquipment(entry, "equipment");
            return new BackgroundDefinition(
                id, name, page, new ValueList<Ability>(abilities), feat, new ValueList<Skill>(skills), tool, equipment);
        }

        private static FeatDefinition ReadFeat(EntryReader entry, string id)
        {
            var (name, page) = ReadCommon(entry);
            var category = entry.RequiredEnum<FeatCategory>("category");
            var repeatable = entry.OptionalBool("repeatable");
            var spellLists = entry.EnumList<SpellList>("spellLists", required: false);
            return new FeatDefinition(id, name, page, category, repeatable, new ValueList<SpellList>(spellLists));
        }

        /// <summary>Lettered equipment options, "A" first and in order: each a package of items and coins, or coins alone.</summary>
        private ValueList<EquipmentOption> ReadEquipment(EntryReader entry, string field)
        {
            var options = new List<EquipmentOption>();
            var errorsBefore = entry.ErrorCount;
            var readers = entry.ObjectList(field, required: true);
            var listRead = entry.ErrorCount == errorsBefore;
            foreach (var reader in readers)
            {
                var expected = (EquipmentChoice)options.Count;
                var text = reader.RequiredString("option");
                var letter = expected;
                if (text.Length > 0)
                {
                    // Letters are written as the SRD prints them, upper case, so they are not EnumNames' lower-case spelling.
                    var known = Enum.GetValues<EquipmentChoice>().Select(c => c.ToString()).ToList();
                    if (!known.Contains(text, StringComparer.Ordinal))
                    {
                        reader.Error("option", $"must be one of {string.Join(", ", known)}, not \"{text}\"");
                    }
                    else if (!string.Equals(text, expected.ToString(), StringComparison.Ordinal))
                    {
                        reader.Error("option", $"must be \"{expected}\": options are lettered A, B, C in order, not \"{text}\"");
                    }
                }

                var items = new List<EquipmentItem>();
                foreach (var item in reader.ObjectList("items", required: false))
                {
                    var itemId = item.RequiredString("id");
                    var quantity = item.OptionalInt("quantity", 1, 1000) ?? 1;
                    var note = item.OptionalString("note");
                    item.RejectUnknownFields();
                    if (itemId.Length > 0)
                    {
                        Refer(item, "id", itemId, ReferenceKind.Item);
                    }

                    items.Add(new EquipmentItem(itemId, quantity, note));
                }

                var gold = reader.RequiredInt("gp", 0, 100_000);
                reader.RejectUnknownFields();
                if (items.Count == 0 && gold == 0)
                {
                    reader.Error("items", "must hold at least one item, or the option must give some gp");
                }

                options.Add(new EquipmentOption(letter, new ValueList<EquipmentItem>(items), gold));
            }

            if (readers.Count == 0 && listRead)
            {
                entry.Error(field, "must offer at least one option");
            }

            return new ValueList<EquipmentOption>(options);
        }

        private void Refer(EntryReader reader, string field, string id, ReferenceKind kind) =>
            _references.Add(new Reference(reader.Source, reader.Entry, reader.PathOf(field), id, kind, null));

        /// <summary>A reference from one entry's field to another entry, by id.</summary>
        private sealed record Reference(string Source, string Entry, string Field, string Id, ReferenceKind Kind, SpellList? SpellList);
    }
}
