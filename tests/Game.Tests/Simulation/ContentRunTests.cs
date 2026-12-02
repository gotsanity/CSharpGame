using Game.Content;
using Game.Core;

namespace Game.Tests.Simulation;

public class ContentRunTests
{
    private static readonly ContentCatalog Content = LoadStarterContent();

    [Theory]
    [InlineData(1UL)]
    [InlineData(42UL)]
    [InlineData(ulong.MaxValue)]
    public void A_run_created_with_content_places_a_data_defined_monster_in_the_room(ulong seed)
    {
        var snapshot = Run.Create(seed, setup: null, Content).Snapshot();

        var monster = Assert.Single(snapshot.Creatures, c => c.Id != snapshot.PlayerId);
        var definition = Assert.Single(Content.Monsters, m => m.Id == monster.MonsterId);
        Assert.Equal(definition.Name, monster.Name);
        Assert.Equal(definition.Glyph, monster.Glyph);
        Assert.Equal(definition.Speed.Walk, monster.SpeedFeet);
        Assert.Equal(definition.DarkvisionFeet, monster.DarkvisionFeet);
        Assert.Equal(Tile.Floor, snapshot.Map[monster.Position]);
        Assert.NotEqual(snapshot.Player.Position, monster.Position);
    }

    [Fact]
    public void A_monster_never_starts_in_a_doorway_or_inside_a_vault()
    {
        var problems = new List<string>();
        for (ulong seed = 0; seed < 1500; seed++)
        {
            var snapshot = Run.Create(seed, setup: null, Content).Snapshot();
            var monster = snapshot.Creatures.Single(c => c.Id != snapshot.PlayerId).Position;
            if (snapshot.Doors.Any(door => door.At == monster))
            {
                problems.Add($"seed {seed}: on the door at {monster}");
            }

            if (snapshot.SpecialRooms.Any(room => room.Role == RoomRole.Vault && room.Bounds.Contains(monster)))
            {
                problems.Add($"seed {seed}: inside a vault at {monster}");
            }
        }

        Assert.True(problems.Count == 0, $"{problems.Count} bad starts: {string.Join("; ", problems.Take(5))}");
    }

    [Fact]
    public void The_player_is_not_a_monster()
    {
        var player = Run.Create(1, setup: null, Content).Snapshot().Player;

        Assert.Null(player.MonsterId);
        Assert.Null(player.Glyph);
    }

    [Fact]
    public void The_monster_closes_in_on_the_player_it_can_see()
    {
        // The first seed that puts the monster in the player's sight at the start (floors are generated, so on most
        // seeds it starts in another room).
        var seed = Enumerable.Range(0, 2000).Select(s => (ulong)s)
            .First(s => Run.Create(s, setup: null, Content).Snapshot().VisibleCreatures.Any());
        var run = Run.Create(seed, setup: null, Content);
        static int Gap(RunSnapshot s) =>
            Math.Max(Math.Abs(s.Player.Position.X - Monster(s).Position.X), Math.Abs(s.Player.Position.Y - Monster(s).Position.Y));
        static CreatureSnapshot Monster(RunSnapshot s) => s.Creatures.Single(c => c.MonsterId is not null);
        var before = Gap(run.Snapshot());

        run.Advance(2 * Run.TicksPerSecond);

        Assert.True(Gap(run.Snapshot()) < before, "the monster did not close in");
    }

    [Fact]
    public void Which_monster_appears_depends_on_the_seed()
    {
        var monsters = Enumerable.Range(0, 40)
            .Select(i => Run.Create((ulong)i, setup: null, Content).Snapshot().Creatures.Single(c => c.MonsterId is not null).MonsterId)
            .Distinct()
            .Count();

        Assert.True(monsters > 1, "every seed placed the same monster");
    }

    [Fact]
    public void Content_does_not_change_the_room_or_the_player_start()
    {
        var without = Run.Create(2026).Snapshot();
        var with = Run.Create(2026, setup: null, Content).Snapshot();

        Assert.Equal(without.Map, with.Map);

        // The player's gear, and so its hit points, AC and attack, does come from the content; nothing else about it does.
        var player = with.Player with
        {
            HitPoints = without.Player.HitPoints,
            MaxHitPoints = without.Player.MaxHitPoints,
            ArmorClass = without.Player.ArmorClass,
        };
        Assert.Equal(without.Player, player);
    }

    [Fact]
    public void A_run_without_content_holds_only_the_player()
    {
        Assert.Single(Run.Create(5).Snapshot().Creatures);
        Assert.Single(Run.Create(5, setup: null, ContentCatalog.Empty).Snapshot().Creatures);
        Assert.Single(Run.Create(5, setup: null, content: null).Snapshot().Creatures);
    }

    [Fact]
    public void A_hand_built_setup_and_content_combine_the_monster_joins_the_setup_creatures_on_a_free_floor_tile()
    {
        var map = TileMap.Room(7, 5);
        var setup = new RunSetup(map, new ValueList<CreatureSetup>([new CreatureSetup(new Position(1, 1)), new CreatureSetup(new Position(5, 3))]));

        var snapshot = Run.Create(3, setup, Content).Snapshot();

        Assert.Equal(3, snapshot.Creatures.Count);
        Assert.Equal([new Position(1, 1), new Position(5, 3)], snapshot.Creatures.Take(2).Select(c => c.Position));
        var monster = snapshot.Creatures[2];
        Assert.NotNull(monster.MonsterId);
        Assert.Equal(Tile.Floor, map[monster.Position]);
        Assert.DoesNotContain(monster.Position, snapshot.Creatures.Take(2).Select(c => c.Position));
    }

    [Fact]
    public void The_monster_starts_away_from_the_player_when_the_floor_allows()
    {
        for (ulong seed = 0; seed < 50; seed++)
        {
            var snapshot = Run.Create(seed, setup: null, Content).Snapshot();
            var monster = snapshot.Creatures.Single(c => c.MonsterId is not null).Position;
            var player = snapshot.Player.Position;

            Assert.True(
                Math.Max(Math.Abs(monster.X - player.X), Math.Abs(monster.Y - player.Y)) >= Run.MonsterStartDistanceTiles,
                $"seed {seed}: the monster at {monster} starts within {Run.MonsterStartDistanceTiles} tiles of the player at {player}");
        }
    }

    [Fact]
    public void Snapshots_of_runs_from_separately_loaded_content_are_equal()
    {
        // Two loads give different object instances; snapshots must compare by value, not identity.
        var a = Run.Create(11, setup: null, LoadStarterContent()).Snapshot();
        var b = Run.Create(11, setup: null, LoadStarterContent()).Snapshot();

        Assert.Equal(a, b);
    }

    [Fact]
    public void Taking_the_stairs_leaves_the_monsters_of_the_floor_above_behind()
    {
        var run = Run.Create(2026, setup: null, Walker.Harmless(Content));
        Assert.Equal(2, run.Snapshot().Creatures.Count);
        Walker.WalkTo(run, run.Snapshot().Stairs!.Value);

        run.Submit(new TakeStairsCommand(run.Snapshot().Tick, run.PlayerId));
        run.Advance(1);

        var snapshot = run.Snapshot();
        Assert.Equal(2, snapshot.FloorNumber);
        Assert.Equal(run.PlayerId, Assert.Single(snapshot.Creatures).Id);
        Assert.Equal(snapshot, Run.Replay(run.Record(), Walker.Harmless(Content)).Snapshot());
    }

    private static ContentCatalog LoadStarterContent()
    {
        var result = StarterContent.Load();
        Assert.True(result.Succeeded, result.Describe());
        return result.Content!;
    }
}
