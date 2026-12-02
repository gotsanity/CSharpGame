using Game.Core;
using Game.Tests.Characters;
using static Game.Core.AbilityScoreRules;

namespace Game.Tests.Simulation;

/// <summary>A run is created from a seed, the loaded content and a created character.</summary>
public class CharacterRunTests
{
    private static readonly ContentCatalog Content = CharacterCreationTests.Content;

    private static Character HumanFighter => CharacterCreation.Create(Content, CharacterCreationTests.HumanFighter).Character!;

    private static Character DwarfCleric =>
        CharacterCreation.Create(
            Content,
            new CharacterChoices("cleric", "dwarf", "acolyte", AbilityScoreMethod.StandardArray, new(14, 8, 13, 10, 15, 12), PlusTwoPlusOne(Ability.Wisdom, Ability.Charisma)))
        .Character!;

    [Fact]
    public void A_run_created_from_a_character_exposes_its_class_species_scores_hit_points_armor_class_and_equipment()
    {
        var snapshot = Run.Create(2026, setup: null, Content, HumanFighter).Snapshot();

        var character = snapshot.Character!;
        Assert.Equal(("fighter", "Fighter"), (character.Choices.ClassId, character.ClassName));
        Assert.Equal(("human", "Human"), (character.Choices.SpeciesId, character.SpeciesName));
        Assert.Equal(new AbilityScores(17, 14, 14, 8, 10, 12), character.Scores);
        Assert.Equal(12, character.HitPointMaximum);
        Assert.Equal(16, character.ArmorClass);
        Assert.Contains(new EquipmentItem("greatsword"), character.Equipment);
        Assert.Contains(new EquipmentItem("javelin", 8), character.Equipment);
    }

    [Fact]
    public void The_player_takes_the_species_speed_and_darkvision()
    {
        var woodElf = CharacterCreation.Create(
            Content,
            new CharacterChoices("rogue", "elf", "criminal", AbilityScoreMethod.StandardArray, new(12, 15, 13, 14, 10, 8), PlusTwoPlusOne(Ability.Dexterity, Ability.Constitution))
            {
                SpeciesOptionId = "wood-elf",
            }).Character!;

        var elf = Run.Create(5, setup: null, Content, woodElf).Snapshot().Player;
        var dwarf = Run.Create(5, setup: null, Content, DwarfCleric).Snapshot().Player;

        Assert.Equal((35, 60), (elf.SpeedFeet, elf.DarkvisionFeet));
        Assert.Equal((30, 120), (dwarf.SpeedFeet, dwarf.DarkvisionFeet));
    }

    [Fact]
    public void Species_darkvision_lets_the_player_see_in_the_dark()
    {
        // A dark room with no torch: a human sees nothing beyond its own tile, a dwarf sees through its darkvision.
        var map = TileMap.Room(20, 5);
        var setup = new RunSetup(map, new ValueList<CreatureSetup>([new CreatureSetup(new Position(1, 2))]));

        var human = Run.Create(1, setup, Content, HumanFighter).Snapshot();
        var dwarf = Run.Create(1, setup, Content, DwarfCleric).Snapshot();

        Assert.False(human.Sight.CanSee(new Position(5, 2)));
        Assert.True(dwarf.Sight.CanSee(new Position(5, 2)));
    }

    [Fact]
    public void A_character_moves_at_its_species_speed()
    {
        // Speed 35 earns 35 foot-ticks a tick toward a 300 foot-tick step: after the banked first step, one every 9 ticks.
        var woodElf = CharacterCreation.Create(
            Content,
            new CharacterChoices("rogue", "elf", "criminal", AbilityScoreMethod.StandardArray, new(12, 15, 13, 14, 10, 8), PlusTwoPlusOne(Ability.Dexterity, Ability.Constitution))
            {
                SpeciesOptionId = "wood-elf",
            }).Character!;
        var setup = new RunSetup(TileMap.Room(40, 5), new ValueList<CreatureSetup>([new CreatureSetup(new Position(1, 2))]));
        var run = Run.Create(1, setup, Content, woodElf);

        run.Submit(new MoveCommand(0, run.PlayerId, Direction.East));
        run.Advance(60);

        Assert.Equal(new Position(1 + 1 + (59 * 35 / CreatureSnapshot.StepCost), 2), run.Snapshot().Player.Position);
    }

    [Fact]
    public void On_a_generated_floor_the_character_starts_at_the_floor_start_and_keeps_its_traits_down_the_stairs()
    {
        var run = Run.Create(2026, setup: null, Content, DwarfCleric);
        Assert.Equal(Floors.Generate(2026, 1).Start, run.Snapshot().Player.Position);

        Walker.WalkTo(run, run.Snapshot().Stairs!.Value);
        run.Submit(new TakeStairsCommand(run.Snapshot().Tick, run.PlayerId));
        run.Advance(1);

        var snapshot = run.Snapshot();
        Assert.Equal(2, snapshot.FloorNumber);
        Assert.Equal(Floors.Generate(2026, 2).Start, snapshot.Player.Position);
        Assert.Equal((30, 120), (snapshot.Player.SpeedFeet, snapshot.Player.DarkvisionFeet));
        Assert.Equal(DwarfCleric, snapshot.Character);
        Assert.Equal(snapshot, Run.Replay(run.Record(), Content).Snapshot());
    }

    [Fact]
    public void A_run_with_a_character_replays_from_its_record_and_content()
    {
        var live = Run.Create(77, setup: null, Content, DwarfCleric);
        live.Submit(new MoveCommand(2, live.PlayerId, Direction.West));
        live.Submit(new StopCommand(25, live.PlayerId));
        live.Advance(40);

        var record = live.Record();
        var replay = Run.Replay(record, Content);

        Assert.Equal(DwarfCleric, record.Character);
        Assert.Equal(live.Snapshot(), replay.Snapshot());
        Assert.Equal(live.Events, replay.Events);
    }

    /// <summary>The player beside a dummy to hit, by the player's torch.</summary>
    private static readonly RunSetup BesideADummy = Layouts.Parse(
        Layouts.WithTorch,
        Fighters.As(Fighters.Dummy),
        "#####",
        "#@c.#",
        "#####");

    private static AttackResolved FirstAttack(Character character, ulong seed = 1)
    {
        var run = Run.Create(seed, BesideADummy, Content, character);
        run.Submit(new AttackCommand(0, run.PlayerId));
        run.Advance(1);
        return run.EventsOf<AttackResolved>().First(a => a.Attacker == run.PlayerId);
    }

    [Fact]
    public void A_created_rogue_attacks_with_its_Finesse_shortsword_using_Dexterity()
    {
        // Standard array with Dex 15 and Str 12, then +2 Dex from the Criminal: Dex 17 (+3) beats Str 12 (+1).
        var rogue = CharacterCreation.Create(
            Content,
            new CharacterChoices("rogue", "halfling", "criminal", AbilityScoreMethod.StandardArray, new(12, 15, 13, 14, 10, 8), PlusTwoPlusOne(Ability.Dexterity, Ability.Constitution)))
            .Character!;
        Assert.Equal("shortsword", rogue.WieldedWeaponId);

        var attack = FirstAttack(rogue, Fighters.FirstSeed(s => FirstAttack(rogue, s).Outcome == AttackOutcome.Hit));

        Assert.Equal("Shortsword", attack.Attack);
        Assert.Equal(3 + 2, attack.Roll.Modifier); // Dex +3, proficiency +2
        Assert.Equal([new Dice(1, 6, 3)], attack.Damage!.Dice); // Shortsword 1d6 + Dex 3, Piercing
        Assert.Equal(DamageType.Piercing, attack.Damage.Type);
    }

    [Fact]
    public void A_created_fighter_attacks_with_its_greatsword_using_Strength()
    {
        var attack = FirstAttack(HumanFighter); // Str 17 (+3)

        Assert.Equal("Greatsword", attack.Attack);
        Assert.Equal(3 + 2, attack.Roll.Modifier);
    }

    [Fact]
    public void A_character_without_a_weapon_makes_an_Unarmed_Strike()
    {
        var unarmed = CharacterCreation.Create(
            Content, CharacterCreationTests.HumanFighter with { ClassEquipment = EquipmentChoice.C, BackgroundEquipment = EquipmentChoice.B }).Character!;

        var attack = FirstAttack(unarmed);

        Assert.Null(unarmed.WieldedWeaponId);
        Assert.Equal("Unarmed Strike", attack.Attack);
        Assert.Equal(3 + 2, attack.Roll.Modifier);
    }

    [Theory]
    [InlineData(15, 14)] // Chain Mail 16 at any Dexterity
    [InlineData(15, 8)]
    public void A_created_fighters_armor_class_and_hit_points_in_the_run_match_its_character_sheet(int strength, int dexterity)
    {
        var scores = new AbilityScores(strength, dexterity, 13, dexterity == 8 ? 14 : 8, 10, 12);
        var fighter = CharacterCreation.Create(
            Content,
            CharacterCreationTests.HumanFighter with { Method = AbilityScoreMethod.StandardArray, BaseScores = scores }).Character!;

        var player = Run.Create(1, setup: null, Content, fighter).Snapshot().Player;

        Assert.Equal(16, fighter.ArmorClass);
        Assert.Equal((fighter.ArmorClass, fighter.HitPointMaximum, fighter.HitPointMaximum), (player.ArmorClass, player.MaxHitPoints, player.HitPoints));
    }

    [Fact]
    public void A_dwarf_clerics_armor_class_and_dwarven_toughness_carry_into_the_run()
    {
        var player = Run.Create(1, setup: null, Content, DwarfCleric).Snapshot().Player;

        Assert.Equal((14, 10), (player.ArmorClass, player.MaxHitPoints)); // Chain Shirt 13 - 1 + Shield 2; 8 + 1 + 1
    }

    [Fact]
    public void A_character_spawns_at_the_floor_start_on_floors_with_doors_and_safe_areas_as_the_plain_player_does()
    {
        var sawDoors = false;
        var sawSafeArea = false;
        for (ulong seed = 0; seed < 40; seed++)
        {
            var plain = Run.Create(seed, setup: null, Content).Snapshot();
            var played = Run.Create(seed, setup: null, Content, DwarfCleric).Snapshot();

            Assert.Equal(Floors.Generate(seed, 1).Start, played.Player.Position);
            Assert.Equal(plain.Player.Position, played.Player.Position);
            Assert.Equal(plain.Map, played.Map);
            Assert.Equal(plain.Doors, played.Doors);
            Assert.Equal(plain.Keys, played.Keys);
            Assert.Equal(plain.SpecialRooms, played.SpecialRooms);
            Assert.Equal(plain.Creatures.Skip(1).Select(c => (c.MonsterId, c.Position)), played.Creatures.Skip(1).Select(c => (c.MonsterId, c.Position)));
            Assert.DoesNotContain(played.Doors, d => d.At == played.Player.Position);
            sawDoors |= played.Doors.Count > 0;
            sawSafeArea |= played.SpecialRooms.Any(r => r.Role == RoomRole.SafeArea);
        }

        Assert.True(sawDoors && sawSafeArea, "no seed gave a floor with doors and one with a safe area");
    }

    [Fact]
    public void Runs_without_a_character_are_unchanged()
    {
        Assert.Null(Run.Create(9).Snapshot().Character);
        Assert.Null(Run.Create(9).Record().Character);
        Assert.Equal(Run.Create(9, setup: null, Content).Snapshot(), Run.Create(9, setup: null, Content, character: null).Snapshot());
    }

    [Fact]
    public void A_character_does_not_change_the_floor_the_start_or_the_monster()
    {
        var without = Run.Create(31, setup: null, Content).Snapshot();
        var with = Run.Create(31, setup: null, Content, HumanFighter).Snapshot();

        Assert.Equal(without.Map, with.Map);
        Assert.Equal(without.Player.Position, with.Player.Position);
        Assert.Equal(without.Creatures.Skip(1), with.Creatures.Skip(1));
    }

    [Fact]
    public void A_character_not_created_from_the_runs_content_is_refused()
    {
        var tampered = HumanFighter with { ArmorClass = 25 };

        var changed = Assert.Throws<ArgumentException>(() => Run.Create(1, setup: null, Content, tampered));
        var missing = Assert.Throws<ArgumentException>(() => Run.Create(1, setup: null, content: null, HumanFighter));

        Assert.StartsWith("The character does not match what the character-creation rules make of its choices", changed.Message);
        Assert.StartsWith("A character needs the content it was created from, but the run was given none.", missing.Message);
    }
}
