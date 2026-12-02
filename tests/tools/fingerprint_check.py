"""Independent cross-check of the content fingerprint literals pinned in ContentReplayTests.

Re-implements 64-bit FNV-1a over the encoding documented on Game.Core's ContentFingerprint, by hand and without the
C# code, and prints the fingerprint of each catalog the tests pin. Run with any Python 3:

    python tests/tools/fingerprint_check.py

Each printed value must equal the literal in the test of the same name. The catalogs below mirror the test data;
enums are encoded as their declaration index (see the enums in src/Game.Core/Content).
"""
import struct


class Fnv1a:
    def __init__(self):
        self.value = 0xCBF29CE484222325

    def byte(self, b):
        self.value = ((self.value ^ b) * 0x100000001B3) & 0xFFFFFFFFFFFFFFFF

    def int(self, n):
        for b in struct.pack('<i', n):
            self.byte(b)

    def bool(self, x):
        self.byte(1 if x else 0)

    def char(self, c):
        u = ord(c)
        self.byte(u & 0xFF)
        self.byte(u >> 8)

    def str(self, s):
        self.int(len(s))
        for c in s:
            self.char(c)

    def dice(self, count, sides, modifier):
        self.int(count)
        self.int(sides)
        self.int(modifier)

    def optional(self, v):
        self.bool(v is not None)
        self.int(v or 0)

    def hex(self):
        return '0x%016x' % self.value


def empty_character_sections(h):
    # gear, classes, species, backgrounds, feats
    for _ in range(5):
        h.int(0)


def dagger_catalog():
    h = Fnv1a()
    h.int(0)  # monsters
    h.int(1)  # weapons
    h.str('dagger'); h.str('Dagger'); h.int(91)
    h.int(0); h.int(0)  # Simple, Melee
    h.dice(1, 4, 0); h.int(7)  # Piercing
    h.int(2)  # Finesse
    h.bool(False); h.dice(0, 0, 0)  # no versatile damage
    h.bool(True); h.int(20); h.int(60)  # range
    h.int(2)  # Nick
    h.int(0)  # armor
    empty_character_sections(h)
    return h.hex()


def goblin_catalog():
    h = Fnv1a()
    h.int(1)
    h.str('goblin-warrior'); h.str('Goblin Warrior'); h.int(290); h.int(1); h.str('fey (goblinoid)')
    h.int(15); h.int(10); h.dice(3, 6, 0)
    for x in (30, 0, 0, 0, 0):
        h.int(x)
    for x in (8, 15, 10, 10, 8, 8):
        h.int(x)
    h.int(60); h.str('1/4'); h.int(50); h.char('g')
    h.int(1); h.str('nimble-escape')
    h.int(1)  # attacks: Scimitar, Melee, +4, reach 5, no range, 1d6 + 2 Slashing, 1d4 with Advantage
    h.str('Scimitar'); h.int(0); h.int(4); h.int(5)
    h.bool(False); h.int(0); h.int(0)
    h.dice(1, 6, 2); h.int(11)
    h.bool(True); h.dice(1, 4, 0)
    h.int(0); h.int(0)  # weapons, armor
    empty_character_sections(h)
    return h.hex()


def chain_mail_catalog():
    h = Fnv1a()
    h.int(0); h.int(0)
    h.int(1)
    h.str('chain-mail'); h.str('Chain Mail'); h.int(92); h.int(2)  # Heavy
    h.int(16); h.bool(True); h.int(0); h.int(13); h.bool(True)
    empty_character_sections(h)
    return h.hex()


def elf_and_magic_initiate_catalog():
    h = Fnv1a()
    h.int(0); h.int(0); h.int(0)  # monsters, weapons, armor
    h.int(0)  # gear
    h.int(0)  # classes
    h.int(1)  # species
    h.str('elf'); h.str('Elf'); h.int(84)
    h.int(1); h.int(2)  # sizes: [Medium]
    h.int(30); h.int(60)  # speed, darkvision
    h.int(0)  # resistances
    h.int(0)  # hit point bonus per level
    h.bool(False)  # origin feat
    h.bool(True); h.str('Elven Lineage'); h.int(2)
    h.str('drow'); h.str('Drow'); h.optional(None); h.optional(120); h.optional(None)
    h.str('wood-elf'); h.str('Wood Elf'); h.optional(35); h.optional(None); h.optional(None)
    h.int(1); h.str('Trance')
    h.int(0)  # backgrounds
    h.int(1)  # feats
    h.str('magic-initiate'); h.str('Magic Initiate'); h.int(87)
    h.int(0)  # Origin
    h.bool(True)  # repeatable
    h.int(3); h.int(0); h.int(1); h.int(2)  # Cleric, Druid, Wizard
    return h.hex()


if __name__ == '__main__':
    print('The_fingerprint_of_known_content_never_changes_between_processes', dagger_catalog())
    print('The_fingerprint_of_a_known_monster_never_changes_between_processes', goblin_catalog())
    print('The_fingerprint_of_a_known_armor_never_changes_between_processes', chain_mail_catalog())
    print('The_fingerprint_of_known_character_content_never_changes_between_processes', elf_and_magic_initiate_catalog())
