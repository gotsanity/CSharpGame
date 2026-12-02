namespace Game.Core;

/// <summary>
/// Behavior that content data cannot describe, written in C# and referred to from the data by
/// <see cref="Name"/>. The content loader resolves names against a registry, so a loaded entry holds the
/// script itself and an unknown name never gets as far as a run. Scripts are equal when their names are, so content
/// compares (and fingerprints) by value whichever registry instance it was loaded against.
/// </summary>
public abstract class BehaviorScript : IEquatable<BehaviorScript>
{
    /// <summary>The name content data uses for this script, e.g. "nimble-escape".</summary>
    public abstract string Name { get; }

    public bool Equals(BehaviorScript? other) => other is not null && string.Equals(Name, other.Name, StringComparison.Ordinal);

    public override bool Equals(object? obj) => Equals(obj as BehaviorScript);

    // Deterministic on purpose (ADR-0003): string hashes are randomized per process.
    public override int GetHashCode()
    {
        var hash = 17;
        foreach (var c in Name)
        {
            hash = unchecked((hash * 31) + c);
        }

        return hash;
    }

    public override string ToString() => Name;
}

public enum CreatureSize
{
    Tiny,
    Small,
    Medium,
    Large,
    Huge,
    Gargantuan,
}

/// <summary>The six ability scores.</summary>
public sealed record AbilityScores(int Strength, int Dexterity, int Constitution, int Intelligence, int Wisdom, int Charisma);

/// <summary>Speeds in feet per round. Zero means the creature lacks that kind of movement.</summary>
public sealed record Speeds(int Walk, int Climb, int Fly, int Swim, int Burrow);

/// <summary>A monster stat block, as far as the simulation uses it so far.</summary>
/// <param name="Id">Stable content id, e.g. "goblin-warrior".</param>
/// <param name="Name">Display name.</param>
/// <param name="SrdPage">The SRD 5.2.1 page the stat block starts on.</param>
/// <param name="Type">Creature type, e.g. "fey", "undead".</param>
/// <param name="HitPoints">The stat block's fixed hit points (the average of <paramref name="HitDice"/>).</param>
/// <param name="DarkvisionFeet">How far its darkvision reaches, in feet; 0 for none.</param>
/// <param name="ChallengeRating">As written in the SRD: "0", "1/8", "1/4", "1/2", "1" … "30".</param>
/// <param name="Glyph">The map glyph.</param>
/// <param name="Behaviors">Behavior scripts the monster uses, resolved at load.</param>
public sealed record MonsterDefinition(
    string Id,
    string Name,
    int SrdPage,
    CreatureSize Size,
    string Type,
    int ArmorClass,
    int HitPoints,
    Dice HitDice,
    Speeds Speed,
    AbilityScores Abilities,
    int DarkvisionFeet,
    string ChallengeRating,
    int ExperiencePoints,
    char Glyph,
    ValueList<BehaviorScript> Behaviors)
{
    /// <summary>The attacks in its stat block's Actions, in the order written; empty for a monster with none.</summary>
    public ValueList<MonsterAttack> Attacks { get; init; } = new([]);
}

/// <summary>Whether an attack is made in melee, at range, or either ("Melee or Ranged Attack Roll").</summary>
public enum AttackKind
{
    Melee,
    Ranged,
    MeleeOrRanged,
}

public static class AttackKindExtensions
{
    /// <summary>Whether an attack of this kind can be made in melee, at its reach.</summary>
    public static bool IsMelee(this AttackKind kind) => kind is AttackKind.Melee or AttackKind.MeleeOrRanged;

    /// <summary>Whether an attack of this kind can be made at range.</summary>
    public static bool IsRanged(this AttackKind kind) => kind is AttackKind.Ranged or AttackKind.MeleeOrRanged;
}

/// <summary>One attack action from a monster stat block, e.g. "Scimitar. Melee Attack Roll: +4, reach 5 ft. Hit: 5 (1d6 + 2) Slashing damage".</summary>
/// <param name="Name">As the stat block names it, e.g. "Scimitar".</param>
/// <param name="AttackBonus">The attack roll's bonus as printed (ability modifier and proficiency already included).</param>
/// <param name="ReachFeet">Melee reach in feet; 0 for an attack that is only ranged.</param>
/// <param name="Range">Normal and long range of an attack that can be ranged; null for a melee-only attack.</param>
/// <param name="Damage">The damage on a hit, modifier included, e.g. 1d6 + 2.</param>
/// <param name="AdvantageDamage">Extra damage of the same type "if the attack roll had Advantage"; null for none.</param>
public sealed record MonsterAttack(
    string Name,
    AttackKind Kind,
    int AttackBonus,
    int ReachFeet,
    RangeFeet? Range,
    Dice Damage,
    DamageType DamageType,
    Dice? AdvantageDamage)
{
    public bool IsMelee => Kind.IsMelee();
}

public enum DamageType
{
    Acid,
    Bludgeoning,
    Cold,
    Fire,
    Force,
    Lightning,
    Necrotic,
    Piercing,
    Poison,
    Psychic,
    Radiant,
    Slashing,
    Thunder,
}

public enum WeaponCategory
{
    Simple,
    Martial,
}

public enum WeaponRange
{
    Melee,
    Ranged,
}

[Flags]
public enum WeaponProperties
{
    None = 0,
    Ammunition = 1 << 0,
    Finesse = 1 << 1,
    Heavy = 1 << 2,
    Light = 1 << 3,
    Loading = 1 << 4,
    Reach = 1 << 5,
    Thrown = 1 << 6,
    TwoHanded = 1 << 7,
    Versatile = 1 << 8,
}

public enum WeaponMastery
{
    Cleave,
    Graze,
    Nick,
    Push,
    Sap,
    Slow,
    Topple,
    Vex,
}

/// <summary>A normal and a long range, in feet, for a Thrown or Ammunition weapon.</summary>
public sealed record RangeFeet(int Normal, int Long);

/// <summary>A weapon from the SRD weapons table.</summary>
/// <param name="VersatileDamage">The two-handed damage of a Versatile weapon; null otherwise.</param>
/// <param name="Range">Range of a Thrown or Ammunition weapon; null otherwise.</param>
public sealed record WeaponDefinition(
    string Id,
    string Name,
    int SrdPage,
    WeaponCategory Category,
    WeaponRange Kind,
    Dice Damage,
    DamageType DamageType,
    WeaponProperties Properties,
    Dice? VersatileDamage,
    RangeFeet? Range,
    WeaponMastery Mastery);

public enum ArmorCategory
{
    Light,
    Medium,
    Heavy,
    Shield,
}

/// <summary>An armor (or the Shield) from the SRD armor table.</summary>
/// <param name="ArmorClass">Base AC; for a Shield, the bonus it adds.</param>
/// <param name="MaxDexterityBonus">
/// The most of a positive Dexterity modifier that adds to AC: null for all of it (Light), 2 for Medium, 0 for Heavy
/// and Shield. It caps a bonus only: Medium armor still takes a Dexterity penalty, while Heavy armor ignores Dexterity
/// entirely, penalty included (p. 92). Use <see cref="DexterityBonus"/> rather than this cap to work out AC.
/// </param>
/// <param name="StrengthRequirement">The Strength score below which the armor slows its wearer; 0 for none.</param>
public sealed record ArmorDefinition(
    string Id,
    string Name,
    int SrdPage,
    ArmorCategory Category,
    int ArmorClass,
    int? MaxDexterityBonus,
    int StrengthRequirement,
    bool StealthDisadvantage)
{
    /// <summary>
    /// What a wearer's Dexterity modifier adds to this armor's AC (p. 92): all of it for Light armor, up to the cap for
    /// Medium (a negative modifier in full), and nothing for Heavy armor or a Shield, whatever the modifier.
    /// </summary>
    public int DexterityBonus(int dexterityModifier) => Category switch
    {
        ArmorCategory.Heavy or ArmorCategory.Shield => 0,
        _ => Math.Min(dexterityModifier, MaxDexterityBonus ?? int.MaxValue),
    };
}

/// <summary>
/// All loaded content: what a run is created from, alongside its seed (see <see cref="Run.Create(ulong, RunSetup?, ContentCatalog?)"/>).
/// Each list is ordered by id (ordinal), never by load order or hashing, so anything picked from it is deterministic (ADR-0003).
/// </summary>
public sealed record ContentCatalog
{
    /// <summary>Throws if two entries of one kind share an id.</summary>
    public ContentCatalog(IEnumerable<MonsterDefinition> monsters, IEnumerable<WeaponDefinition> weapons, IEnumerable<ArmorDefinition> armor)
        : this(monsters, weapons, armor, [], [], [], [], [])
    {
    }

    /// <summary>
    /// Throws if two entries of one kind share an id, or if a weapon, an armor and a gear entry share one (equipment
    /// names its items by id alone).
    /// </summary>
    public ContentCatalog(
        IEnumerable<MonsterDefinition> monsters,
        IEnumerable<WeaponDefinition> weapons,
        IEnumerable<ArmorDefinition> armor,
        IEnumerable<GearDefinition> gear,
        IEnumerable<ClassDefinition> classes,
        IEnumerable<SpeciesDefinition> species,
        IEnumerable<BackgroundDefinition> backgrounds,
        IEnumerable<FeatDefinition> feats)
    {
        Monsters = Sorted(monsters, m => m.Id, "monster");
        Weapons = Sorted(weapons, w => w.Id, "weapon");
        Armor = Sorted(armor, a => a.Id, "armor");
        Gear = Sorted(gear, g => g.Id, "gear");
        Classes = Sorted(classes, c => c.Id, "class");
        Species = Sorted(species, s => s.Id, "species");
        Backgrounds = Sorted(backgrounds, b => b.Id, "background");
        Feats = Sorted(feats, f => f.Id, "feat");
        Sorted(Weapons.Select(w => w.Id).Concat(Armor.Select(a => a.Id)).Concat(Gear.Select(g => g.Id)), id => id, "item");
        Fingerprint = ContentFingerprint.Of(this);
    }

    /// <summary>No content at all. A run created from it holds only the player.</summary>
    public static ContentCatalog Empty { get; } = new([], [], []);

    public ValueList<MonsterDefinition> Monsters { get; }

    public ValueList<WeaponDefinition> Weapons { get; }

    public ValueList<ArmorDefinition> Armor { get; }

    /// <summary>Adventuring gear and tools.</summary>
    public ValueList<GearDefinition> Gear { get; }

    public ValueList<ClassDefinition> Classes { get; }

    public ValueList<SpeciesDefinition> Species { get; }

    public ValueList<BackgroundDefinition> Backgrounds { get; }

    public ValueList<FeatDefinition> Feats { get; }

    /// <summary>Identifies this content by value; see <see cref="ContentFingerprint"/>.</summary>
    public ContentFingerprint Fingerprint { get; }

    /// <summary>Whether there is no content at all.</summary>
    public bool IsEmpty =>
        Monsters.Count == 0 && Weapons.Count == 0 && Armor.Count == 0 && Gear.Count == 0 && Classes.Count == 0
        && Species.Count == 0 && Backgrounds.Count == 0 && Feats.Count == 0;

    /// <summary>The display name of the weapon, armor or gear with this id; null if there is none.</summary>
    public string? ItemName(string id) =>
        Weapons.FirstOrDefault(w => w.Id == id)?.Name
        ?? Armor.FirstOrDefault(a => a.Id == id)?.Name
        ?? Gear.FirstOrDefault(g => g.Id == id)?.Name;

    private static ValueList<T> Sorted<T>(IEnumerable<T> entries, Func<T, string> id, string kind)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var sorted = entries.OrderBy(id, StringComparer.Ordinal).ToList();
        for (var i = 1; i < sorted.Count; i++)
        {
            if (string.Equals(id(sorted[i - 1]), id(sorted[i]), StringComparison.Ordinal))
            {
                throw new ArgumentException($"Two {kind} entries have the id '{id(sorted[i])}'.", nameof(entries));
            }
        }

        return new ValueList<T>(sorted);
    }
}
