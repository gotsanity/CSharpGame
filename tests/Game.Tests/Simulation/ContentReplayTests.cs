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

        Assert.Equal("0x9eb486ada6d38c1e", new ContentCatalog([], [weapon], []).Fingerprint.ToString());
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
