using Game.Content;
using Game.Core;

namespace Game.Tests.Content;

/// <summary>A monster's attacks: the "attacks" list of its stat block's Actions.</summary>
public class MonsterAttackLoadingTests
{
    private const string Attacks = """
        [
          {
            "name": "Scimitar", "kind": "melee", "attackBonus": 4, "reach": 5,
            "damage": "1d6 + 2", "damageType": "slashing", "advantageDamage": "1d4"
          },
          {
            "name": "Shortbow", "kind": "ranged", "attackBonus": 4, "range": { "normal": 80, "long": 320 },
            "damage": "1d6 + 2", "damageType": "piercing"
          },
          {
            "name": "Dagger", "kind": "melee-or-ranged", "attackBonus": 4, "reach": 5, "range": { "normal": 20, "long": 60 },
            "damage": "1d4 + 2", "damageType": "piercing"
          }
        ]
        """;

    private static string Monster(string? attacks) => $$"""
        {
          "monsters": [
            {
              "id": "goblin-warrior", "name": "Goblin Warrior", "srdPage": 290, "size": "small", "type": "fey",
              "armorClass": 15, "hitPoints": 10, "hitDice": "3d6", "speed": { "walk": 30 },
              "abilities": { "str": 8, "dex": 15, "con": 10, "int": 10, "wis": 8, "cha": 8 },
              {{(attacks is null ? "" : $"\"attacks\": {attacks},")}}
              "challengeRating": "1/4", "experiencePoints": 50, "glyph": "g"
            }
          ]
        }
        """;

    [Fact]
    public void Melee_ranged_and_melee_or_ranged_attacks_load_in_the_order_written()
    {
        var result = ContentLoader.Load("monsters.json", Monster(Attacks), BehaviorRegistry.Empty);

        Assert.Empty(result.Errors);
        Assert.Equal(
            [
                new MonsterAttack("Scimitar", AttackKind.Melee, 4, 5, null, new Dice(1, 6, 2), DamageType.Slashing, new Dice(1, 4, 0)),
                new MonsterAttack("Shortbow", AttackKind.Ranged, 4, 0, new RangeFeet(80, 320), new Dice(1, 6, 2), DamageType.Piercing, null),
                new MonsterAttack("Dagger", AttackKind.MeleeOrRanged, 4, 5, new RangeFeet(20, 60), new Dice(1, 4, 2), DamageType.Piercing, null),
            ],
            result.Content!.Monsters[0].Attacks);
    }

    [Fact]
    public void A_monster_without_attacks_has_none()
    {
        var result = ContentLoader.Load("monsters.json", Monster(attacks: null), BehaviorRegistry.Empty);

        Assert.Empty(result.Errors);
        Assert.Empty(result.Content!.Monsters[0].Attacks);
    }

    [Theory]
    [InlineData(
        """{ "name": "Bite", "kind": "melee", "attackBonus": 4, "damage": "1d4", "damageType": "piercing" }""",
        "'attacks[0].reach' is required for a melee attack")]
    [InlineData(
        """{ "name": "Bow", "kind": "ranged", "attackBonus": 4, "reach": 5, "range": { "normal": 80, "long": 320 }, "damage": "1d6", "damageType": "piercing" }""",
        "'attacks[0].reach' applies only to melee attacks; a ranged attack must leave it out")]
    [InlineData(
        """{ "name": "Bow", "kind": "ranged", "attackBonus": 4, "damage": "1d6", "damageType": "piercing" }""",
        "'attacks[0].range' is required for a ranged attack")]
    [InlineData(
        """{ "name": "Bite", "kind": "melee", "attackBonus": 4, "reach": 5, "range": { "normal": 20, "long": 60 }, "damage": "1d4", "damageType": "piercing" }""",
        "'attacks[0].range' applies only to ranged attacks; a melee attack must leave it out")]
    [InlineData(
        """{ "name": "Bite", "kind": "melee", "attackBonus": 31, "reach": 5, "damage": "1d4", "damageType": "piercing" }""",
        "'attacks[0].attackBonus' must be between -5 and 30, not 31")]
    [InlineData(
        """{ "name": "Bite", "kind": "melee", "attackBonus": 4, "reach": 7, "damage": "1d4", "damageType": "piercing" }""",
        "'attacks[0].reach' must be a multiple of 5 ft, not 7")]
    [InlineData(
        """{ "name": "Bite", "kind": "claw", "attackBonus": 4, "reach": 5, "damage": "1d4", "damageType": "piercing" }""",
        "'attacks[0].kind' must be one of melee, ranged, melee-or-ranged, not \"claw\"")]
    [InlineData(
        """{ "name": "Bite", "kind": "melee", "attackBonus": 4, "reach": 5, "damage": "1d4", "damageType": "piercing", "bonus": 2 }""",
        "'attacks[0].bonus' is not a known field")]
    [InlineData(
        """{ "kind": "melee", "attackBonus": 4, "reach": 5, "damage": "1d4", "damageType": "piercing" }""",
        "missing required field 'attacks[0].name'")]
    public void A_bad_attack_is_an_error_naming_the_attack_and_field(string attack, string message)
    {
        var result = ContentLoader.Load("monsters.json", Monster($"[{attack}]"), BehaviorRegistry.Empty);

        Assert.Null(result.Content);
        var error = Assert.Single(result.Errors);
        Assert.Equal(new ContentError("monsters.json", "monster 'goblin-warrior'", message), error);
    }

    [Fact]
    public void Attacks_must_be_a_list_of_objects()
    {
        var result = ContentLoader.Load("monsters.json", Monster("""["Bite"]"""), BehaviorRegistry.Empty);

        Assert.Equal(
            ["monsters.json, monster 'goblin-warrior': 'attacks[0]' must be an object"],
            result.Errors.Select(e => e.ToString()));
    }

    [Fact]
    public void An_attack_name_that_is_Product_Identity_is_an_error()
    {
        var attack = """{ "name": "Beholder Bite", "kind": "melee", "attackBonus": 4, "reach": 5, "damage": "1d4", "damageType": "piercing" }""";

        var result = ContentLoader.Load("monsters.json", Monster($"[{attack}]"), BehaviorRegistry.Empty);

        Assert.Null(result.Content);
        Assert.Contains(result.Errors, e => e.Message.Contains("beholder", StringComparison.Ordinal));
    }

    [Fact]
    public void A_change_to_an_attack_changes_the_content_fingerprint()
    {
        var before = ContentLoader.Load("monsters.json", Monster(Attacks), BehaviorRegistry.Empty).Content!;
        var after = ContentLoader.Load("monsters.json", Monster(Attacks.Replace("\"melee\", \"attackBonus\": 4", "\"melee\", \"attackBonus\": 5")), BehaviorRegistry.Empty).Content!;
        var noBonusDice = ContentLoader.Load("monsters.json", Monster(Attacks.Replace(", \"advantageDamage\": \"1d4\"", "")), BehaviorRegistry.Empty).Content!;

        Assert.NotEqual(before.Monsters[0].Attacks, after.Monsters[0].Attacks);
        Assert.NotEqual(before.Fingerprint, after.Fingerprint);
        Assert.NotEqual(before.Fingerprint, noBonusDice.Fingerprint);
    }
}
