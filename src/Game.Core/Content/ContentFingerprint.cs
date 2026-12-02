using System.Globalization;

namespace Game.Core;

/// <summary>
/// Identifies a body of content by value. A run record pins the content its run was created from by this
/// fingerprint, so replaying against different content is refused instead of silently diverging (ADR-0003).
/// </summary>
/// <remarks>
/// 64-bit FNV-1a over a canonical encoding of the catalog: its lists in id order, every field of every entry in
/// declaration order (a monster's attacks after its behavior scripts), strings as their UTF-16 code units with a length prefix, and behavior scripts by name. It is
/// written out by hand so it is the same in every process and on every platform; it never uses
/// <see cref="object.GetHashCode"/>, whose string hashes are randomized per process.
/// </remarks>
public readonly record struct ContentFingerprint(ulong Value)
{
    public override string ToString() => "0x" + Value.ToString("x16", CultureInfo.InvariantCulture);

    internal static ContentFingerprint Of(ContentCatalog catalog)
    {
        var hash = new Fnv1a();
        hash.Add(catalog.Monsters.Count);
        foreach (var m in catalog.Monsters)
        {
            hash.Add(m.Id);
            hash.Add(m.Name);
            hash.Add(m.SrdPage);
            hash.Add((int)m.Size);
            hash.Add(m.Type);
            hash.Add(m.ArmorClass);
            hash.Add(m.HitPoints);
            hash.Add(m.HitDice);
            hash.Add(m.Speed.Walk);
            hash.Add(m.Speed.Climb);
            hash.Add(m.Speed.Fly);
            hash.Add(m.Speed.Swim);
            hash.Add(m.Speed.Burrow);
            hash.Add(m.Abilities.Strength);
            hash.Add(m.Abilities.Dexterity);
            hash.Add(m.Abilities.Constitution);
            hash.Add(m.Abilities.Intelligence);
            hash.Add(m.Abilities.Wisdom);
            hash.Add(m.Abilities.Charisma);
            hash.Add(m.DarkvisionFeet);
            hash.Add(m.ChallengeRating);
            hash.Add(m.ExperiencePoints);
            hash.Add(m.Glyph);
            hash.Add(m.Behaviors.Count);
            foreach (var script in m.Behaviors)
            {
                hash.Add(script.Name);
            }

            hash.Add(m.Attacks.Count);
            foreach (var attack in m.Attacks)
            {
                hash.Add(attack.Name);
                hash.Add((int)attack.Kind);
                hash.Add(attack.AttackBonus);
                hash.Add(attack.ReachFeet);
                hash.Add(attack.Range is not null);
                hash.Add(attack.Range?.Normal ?? 0);
                hash.Add(attack.Range?.Long ?? 0);
                hash.Add(attack.Damage);
                hash.Add((int)attack.DamageType);
                hash.Add(attack.AdvantageDamage is not null);
                hash.Add(attack.AdvantageDamage ?? default);
            }
        }

        hash.Add(catalog.Weapons.Count);
        foreach (var w in catalog.Weapons)
        {
            hash.Add(w.Id);
            hash.Add(w.Name);
            hash.Add(w.SrdPage);
            hash.Add((int)w.Category);
            hash.Add((int)w.Kind);
            hash.Add(w.Damage);
            hash.Add((int)w.DamageType);
            hash.Add((int)w.Properties);
            hash.Add(w.VersatileDamage is not null);
            hash.Add(w.VersatileDamage ?? default);
            hash.Add(w.Range is not null);
            hash.Add(w.Range?.Normal ?? 0);
            hash.Add(w.Range?.Long ?? 0);
            hash.Add((int)w.Mastery);
        }

        hash.Add(catalog.Armor.Count);
        foreach (var a in catalog.Armor)
        {
            hash.Add(a.Id);
            hash.Add(a.Name);
            hash.Add(a.SrdPage);
            hash.Add((int)a.Category);
            hash.Add(a.ArmorClass);
            hash.Add(a.MaxDexterityBonus is not null);
            hash.Add(a.MaxDexterityBonus ?? 0);
            hash.Add(a.StrengthRequirement);
            hash.Add(a.StealthDisadvantage);
        }

        return new ContentFingerprint(hash.Value);
    }

    /// <summary>64-bit FNV-1a, fed little-endian bytes.</summary>
    private struct Fnv1a()
    {
        private const ulong Prime = 0x100000001B3UL;

        public ulong Value { get; private set; } = 0xCBF29CE484222325UL;

        public void Add(int value)
        {
            for (var i = 0; i < 4; i++)
            {
                Byte((byte)(value >> (8 * i)));
            }
        }

        public void Add(bool value) => Byte(value ? (byte)1 : (byte)0);

        public void Add(char value)
        {
            Byte((byte)value);
            Byte((byte)(value >> 8));
        }

        public void Add(string value)
        {
            Add(value.Length);
            foreach (var c in value)
            {
                Add(c);
            }
        }

        public void Add(Dice dice)
        {
            Add(dice.Count);
            Add(dice.Sides);
            Add(dice.Modifier);
        }

        private void Byte(byte b) => Value = unchecked((Value ^ b) * Prime);
    }
}
