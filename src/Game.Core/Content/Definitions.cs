namespace Game.Core;

/// <summary>
/// Behavior that content data cannot describe, written in C# and referred to from the data by
/// <see cref="Name"/>. The content loader resolves names against a registry, so a loaded entry holds the
/// script itself and an unknown name never gets as far as a run.
/// </summary>
public abstract class BehaviorScript
{
    /// <summary>The name content data uses for this script, e.g. "nimble-escape".</summary>
    public abstract string Name { get; }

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
    ValueList<BehaviorScript> Behaviors);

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
/// How much of the Dexterity modifier adds to AC: null for all of it (Light), 2 for Medium, 0 for Heavy and Shield.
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
    bool StealthDisadvantage);

/// <summary>
/// All loaded content: what a run is created from, alongside its seed (see <see cref="Run.Create(ulong, ContentCatalog)"/>).
/// Each list is ordered by id (ordinal), never by load order or hashing, so anything picked from it is deterministic (ADR-0003).
/// </summary>
public sealed record ContentCatalog
{
    public ContentCatalog(IEnumerable<MonsterDefinition> monsters, IEnumerable<WeaponDefinition> weapons, IEnumerable<ArmorDefinition> armor)
    {
        Monsters = new ValueList<MonsterDefinition>(monsters.OrderBy(m => m.Id, StringComparer.Ordinal));
        Weapons = new ValueList<WeaponDefinition>(weapons.OrderBy(w => w.Id, StringComparer.Ordinal));
        Armor = new ValueList<ArmorDefinition>(armor.OrderBy(a => a.Id, StringComparer.Ordinal));
    }

    /// <summary>No content at all. A run created from it holds only the player.</summary>
    public static ContentCatalog Empty { get; } = new([], [], []);

    public ValueList<MonsterDefinition> Monsters { get; }

    public ValueList<WeaponDefinition> Weapons { get; }

    public ValueList<ArmorDefinition> Armor { get; }
}
