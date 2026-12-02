using Game.Content;
using Game.Core;

namespace Game.Tests.Simulation;

/// <summary>Monsters and gear for combat tests.</summary>
internal static class Fighters
{
    /// <summary>
    /// The starter weapons and armor without any monster, so a run created with it adds no random monster. The
    /// player's default loadout from it is a Longsword (+5 to hit, 1d8 + 3 Slashing), Chain Mail and a Shield (AC 18), 12 HP.
    /// </summary>
    public static readonly ContentCatalog Gear = LoadGear();

    public const int PlayerArmorClass = 18;
    public const int PlayerHitPoints = 12;
    public const int PlayerAttackBonus = 5;

    /// <summary>A monster with no attacks and plenty of hit points: something to hit.</summary>
    public static readonly MonsterDefinition Dummy = Monster("dummy", armorClass: 12, hitPoints: 100, attack: null);

    /// <summary>A weak biter: +3 to hit, 1d4 Piercing.</summary>
    public static readonly MonsterDefinition Biter = Monster(
        "biter", armorClass: 12, hitPoints: 100, new MonsterAttack("Bite", AttackKind.Melee, 3, 5, null, new Dice(1, 4, 0), DamageType.Piercing, null));

    /// <summary>Always hits AC 18 unless it rolls a 1, and kills a 12-HP player outright.</summary>
    public static readonly MonsterDefinition Ogreish = Monster(
        "crusher", armorClass: 12, hitPoints: 100, new MonsterAttack("Club", AttackKind.Melee, 20, 5, null, new Dice(1, 4, 30), DamageType.Bludgeoning, null));

    public static MonsterDefinition Monster(string id, int armorClass, int hitPoints, MonsterAttack? attack) =>
        new(id, id, 1, CreatureSize.Medium, "beast", armorClass, hitPoints, new Dice(1, 1, hitPoints - 1), new Speeds(30, 0, 0, 0, 0),
            new AbilityScores(10, 10, 10, 10, 10, 10), 0, "0", 0, id[0], new ValueList<BehaviorScript>([]))
        {
            Attacks = new ValueList<MonsterAttack>(attack is null ? [] : [attack]),
        };

    /// <summary>A creature setup for a monster: its own speed, and no darkvision unless given.</summary>
    public static CreatureSetup As(MonsterDefinition monster, int darkvisionFeet = 0) =>
        new(default) { Monster = monster, DarkvisionFeet = darkvisionFeet };

    public static Run Create(ulong seed, RunSetup setup) => Run.Create(seed, setup, Gear);

    public static CreatureSnapshot Creature(this RunSnapshot snapshot, int id) => snapshot.Creatures.Single(c => c.Id == new CreatureId(id));

    public static IEnumerable<T> EventsOf<T>(this Run run) => run.Events.OfType<T>();

    /// <summary>The lowest seed for which <paramref name="accept"/> holds; a pure function of its arguments.</summary>
    public static ulong FirstSeed(Func<ulong, bool> accept)
    {
        for (ulong seed = 0; seed < 10_000; seed++)
        {
            if (accept(seed))
            {
                return seed;
            }
        }

        throw new InvalidOperationException("No seed found.");
    }

    private static ContentCatalog LoadGear()
    {
        var result = ContentLoader.LoadDirectory(StarterContent.Directory, BehaviorRegistry.Default);
        Assert.True(result.Succeeded, result.Describe());
        return new ContentCatalog([], result.Content!.Weapons, result.Content.Armor);
    }
}
