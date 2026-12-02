using Game.Content;
using Game.Core;

namespace Game.Tests.Simulation;

/// <summary>
/// Content is a versioned input to a run, pinned in its record by fingerprint (ADR-0003): the seed, the input log
/// and content with a matching fingerprint replay the run, and anything else is refused rather than diverging.
/// </summary>
public class ContentReplayTests
{
    private static readonly ContentCatalog Content = Load(StarterJson());

    [Fact]
    public void A_run_with_content_replays_from_its_record_and_the_same_content()
    {
        var live = PlayLive(Content);

        var replay = Run.Replay(live.Record(), Load(StarterJson()));

        Assert.Equal(live.Snapshot(), replay.Snapshot());
        Assert.Equal(live.Events, replay.Events);
    }

    [Fact]
    public void A_record_pins_the_content_it_was_made_with()
    {
        Assert.Equal(Content.Fingerprint, PlayLive(Content).Record().ContentFingerprint);
        Assert.Null(PlayLive(null).Record().ContentFingerprint);
    }

    [Fact]
    public void Replaying_against_changed_content_is_refused()
    {
        var record = PlayLive(Content).Record();
        var changed = Load(StarterJson().Select(s => s.Name == "monsters.json" ? s with { Json = s.Json.Replace("\"armorClass\": 15", "\"armorClass\": 16") } : s));

        var error = Assert.Throws<ArgumentException>(() => Run.Replay(record, changed));

        Assert.Contains(record.ContentFingerprint!.Value.ToString(), error.Message);
        Assert.Contains(changed.Fingerprint.ToString(), error.Message);
    }

    [Fact]
    public void Replaying_a_content_run_without_content_is_refused()
    {
        var record = PlayLive(Content).Record();

        Assert.Throws<ArgumentException>(() => Run.Replay(record));
    }

    [Fact]
    public void Replaying_a_run_made_without_content_against_content_is_refused()
    {
        var record = PlayLive(null).Record();

        Assert.Throws<ArgumentException>(() => Run.Replay(record, Content));
        Assert.Equal(PlayLive(null).Snapshot(), Run.Replay(record).Snapshot());
    }

    [Fact]
    public void The_fingerprint_is_the_same_however_the_content_files_are_ordered()
    {
        Assert.Equal(Content.Fingerprint, Load(StarterJson().Reverse()).Fingerprint);
    }

    [Theory]
    [InlineData("monsters.json", "\"glyph\": \"g\"", "\"glyph\": \"G\"")]
    [InlineData("monsters.json", "\"name\": \"Skeleton\"", "\"name\": \"Skeleton \"")]
    [InlineData("monsters.json", "\"behaviors\": [\"nimble-escape\"]", "\"behaviors\": [\"pack-tactics\"]")]
    [InlineData("weapons.json", "\"damage\": \"1d12\"", "\"damage\": \"1d10\"")]
    [InlineData("armor.json", "\"armorClass\": 18", "\"armorClass\": 17")]
    public void Any_change_to_the_content_changes_the_fingerprint(string file, string from, string to)
    {
        var sources = StarterJson().ToList();
        Assert.Contains(from, sources.Single(s => s.Name == file).Json);

        var changed = Load(sources.Select(s => s.Name == file ? s with { Json = s.Json.Replace(from, to) } : s));

        Assert.NotEqual(Content.Fingerprint, changed.Fingerprint);
    }

    [Fact]
    public void Behavior_scripts_are_fingerprinted_by_name_not_by_instance()
    {
        var other = new BehaviorRegistry(BehaviorRegistry.Default.Names.Select(n => new NamedScript(n)));

        var result = ContentLoader.Load(StarterJson(), other);

        Assert.Equal(Content.Fingerprint, result.Content!.Fingerprint);
        Assert.Equal(Content, result.Content);
    }

    [Fact]
    public void The_fingerprint_of_known_content_never_changes_between_processes()
    {
        // A fixed literal, cross-checked with an independent FNV-1a computation over the documented encoding: the
        // fingerprint never comes from per-process randomized hashes.
        var weapon = new WeaponDefinition(
            "dagger", "Dagger", 91, WeaponCategory.Simple, WeaponRange.Melee, new Dice(1, 4, 0), DamageType.Piercing,
            WeaponProperties.Finesse, null, new RangeFeet(20, 60), WeaponMastery.Nick);

        Assert.Equal("0xa126dbcc26d5747e", new ContentCatalog([], [weapon], []).Fingerprint.ToString());
    }

    [Fact]
    public void The_fingerprint_of_a_known_monster_never_changes_between_processes()
    {
        // Cross-checked like the weapon literal: an independent FNV-1a over the documented encoding.
        var goblin = new MonsterDefinition(
            "goblin-warrior", "Goblin Warrior", 290, CreatureSize.Small, "fey (goblinoid)", 15, 10, new Dice(3, 6, 0),
            new Speeds(30, 0, 0, 0, 0), new AbilityScores(8, 15, 10, 10, 8, 8), 60, "1/4", 50, 'g',
            new ValueList<BehaviorScript>([new NamedScript("nimble-escape")]))
        {
            Attacks = new ValueList<MonsterAttack>(
                [new MonsterAttack("Scimitar", AttackKind.Melee, 4, 5, null, new Dice(1, 6, 2), DamageType.Slashing, new Dice(1, 4, 0))]),
        };

        Assert.Equal("0xb50f6ed0277092b4", new ContentCatalog([goblin], [], []).Fingerprint.ToString());
    }

    [Fact]
    public void The_fingerprint_of_a_known_armor_never_changes_between_processes()
    {
        // Cross-checked like the weapon literal: an independent FNV-1a over the documented encoding.
        var chainMail = new ArmorDefinition("chain-mail", "Chain Mail", 92, ArmorCategory.Heavy, 16, 0, 13, true);

        Assert.Equal("0x042fc2ce140567c2", new ContentCatalog([], [], [chainMail]).Fingerprint.ToString());
    }

    [Fact]
    public void The_fingerprint_of_known_character_content_never_changes_between_processes()
    {
        // Cross-checked like the weapon literal: an independent FNV-1a over the documented encoding.
        var elf = new SpeciesDefinition(
            "elf", "Elf", 84, new ValueList<CreatureSize>([CreatureSize.Medium]), 30, 60, new ValueList<DamageType>([]), 0, false,
            new SpeciesChoice(
                "Elven Lineage",
                new ValueList<SpeciesOption>([new SpeciesOption("drow", "Drow", DarkvisionFeet: 120), new SpeciesOption("wood-elf", "Wood Elf", SpeedFeet: 35)])),
            new ValueList<string>(["Trance"]));
        var magicInitiate = new FeatDefinition(
            "magic-initiate", "Magic Initiate", 87, FeatCategory.Origin, true, new ValueList<SpellList>([SpellList.Cleric, SpellList.Druid, SpellList.Wizard]));

        Assert.Equal("0xbf696b788b7b7782", new ContentCatalog([], [], [], [], [], [elf], [], [magicInitiate]).Fingerprint.ToString());
    }

    [Theory]
    [InlineData("species.json", "\"darkvision\": 120,\n      \"traits\": [\"Adrenaline Rush\"", "\"darkvision\": 60,\n      \"traits\": [\"Adrenaline Rush\"")]
    [InlineData("classes.json", "\"hitDie\": 10", "\"hitDie\": 12")]
    [InlineData("backgrounds.json", "\"spellList\": \"wizard\"", "\"spellList\": \"druid\"")]
    [InlineData("feats.json", "\"name\": \"Alert\"", "\"name\": \"Alert \"")]
    [InlineData("gear.json", "\"srdPage\": 78", "\"srdPage\": 77")]
    [InlineData("classes.json", "{ \"id\": \"javelin\", \"quantity\": 8 }", "{ \"id\": \"javelin\", \"quantity\": 7 }")]
    public void Any_change_to_the_character_content_changes_the_fingerprint(string file, string from, string to)
    {
        var sources = StarterJson().Select(s => s with { Json = s.Json.ReplaceLineEndings("\n") }).ToList();
        Assert.Contains(from, sources.Single(s => s.Name == file).Json);

        var changed = Load(sources.Select(s => s.Name == file ? s with { Json = s.Json.Replace(from, to) } : s));

        Assert.NotEqual(Content.Fingerprint, changed.Fingerprint);
    }

    [Fact]
    public void A_run_created_with_both_a_setup_and_content_replays_from_its_record_and_the_same_content()
    {
        var setup = new RunSetup(
            TileMap.Room(12, 8),
            new ValueList<CreatureSetup>([new CreatureSetup(new Position(2, 2)), new CreatureSetup(new Position(9, 5))]));
        var live = Run.Create(77, setup, Content);
        live.Submit(new MoveCommand(1, live.PlayerId, Direction.SouthEast));
        live.Submit(new StopCommand(30, live.PlayerId));
        live.Advance(45);
        var record = live.Record();

        var replay = Run.Replay(record, Load(StarterJson()));

        Assert.Equal(setup, record.Setup);
        Assert.Equal(Content.Fingerprint, record.ContentFingerprint);
        Assert.Contains(live.Snapshot().Creatures, c => c.MonsterId is not null);
        Assert.Equal(live.Snapshot(), replay.Snapshot());
        Assert.Equal(live.Events, replay.Events);
        Assert.Throws<ArgumentException>(() => Run.Replay(record));
    }

    private static Run PlayLive(ContentCatalog? content)
    {
        var run = Run.Create(2026, setup: null, content);
        run.Submit(new MoveCommand(3, run.PlayerId, Direction.East));
        run.Submit(new StopCommand(40, run.PlayerId));
        run.Advance(60);
        return run;
    }

    private static IEnumerable<ContentSource> StarterJson() =>
        Directory.GetFiles(StarterContent.Directory, "*.json")
            .Order(StringComparer.Ordinal)
            .Select(f => new ContentSource(Path.GetFileName(f), File.ReadAllText(f)));

    private static ContentCatalog Load(IEnumerable<ContentSource> sources)
    {
        var result = ContentLoader.Load(sources, BehaviorRegistry.Default);
        Assert.True(result.Succeeded, result.Describe());
        return result.Content!;
    }

    private sealed class NamedScript(string name) : BehaviorScript
    {
        public override string Name { get; } = name;
    }
}
