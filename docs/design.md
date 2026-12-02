# Game Design: Real-Time SRD Roguelike (Text Adventure)

Status: agreed 2026-12-01 (design grilling session, decisions Q1–Q41).
Hard-to-reverse decisions are recorded as ADRs in `docs/adr/`. Supporting research is in `docs/research/`.

The game is a single-player, real-time roguelike that tells its story in text. The rules are faithful to SRD 5.2.1. The world is shown two ways: as prose describing what the player can see, and as an explored ASCII map. Each run is ten procedurally generated dungeon floors, with permadeath.

## 1. Platform and architecture

- **Runtime:** .NET 10 (LTS, C# 14). `global.json` pins SDK 10.0.404 or newer, with `rollForward: latestFeature`. See `docs/research/dotnet-versions.md`.
- **Terminal UI:** Terminal.Gui **2.6.0**, pinned to that exact version, because its minor versions may still make planned API breaks. Only the front end refers to it. See `docs/research/tui-and-srd.md`.
- **Solution layout:**
  - `Game.Core`: the simulation. It has no dependency on the user interface.
  - `Game.Content`: the JSON schemas, the loaders and the validator.
  - `Game.Tui`: the Terminal.Gui front end, which turns simulation events into views.
  - `Game.Tests`: the xUnit tests.
- **Simulation loop:** a fixed timestep of **10 ticks per second**.
- **Determinism** (ADR-0003):
  - Each run uses one seeded random-number generator, and all randomness comes from it.
  - Every input is logged with the tick it happened on.
  - The same seed, the same input log and the same created character, with content whose fingerprint matches the one the run recorded, always replay the same game (ADR-0003).
- **Players:** single-player only. Because the simulation and the front end are separate, a different front end, or multiplayer, stays possible later.

## 2. Time and the action economy (ADR-0001)

- **The clock:** game time always runs at **1:1** with real time. It is never sped up; the only time skips are rests inside a safe area (see section 6).
- **Round length:** one SRD round is 6 seconds.

| Rule element | Real-time version |
|---|---|
| Movement | Continuous at the creature's speed. 30 ft per round means 6 tiles per 6 s, so 1 tile per second. Difficult terrain halves speed: each 5 ft moved into it costs 10 ft. Rubble in caves is difficult terrain; it does not block sight. |
| Action | Has a 6 s cooldown after use, shown as a cooldown bar. |
| Bonus action | Has its own independent 6 s cooldown. |
| Reaction | Refreshes every 6 s. It triggers automatically for opportunity attacks and reaction spells (Shield). Each automatic trigger can be switched off. |
| Extra Attack | Attacks are spread across the cooldown. For example, 2 attacks means one every 3 s. |
| Initiative | When combat starts, a creature's initiative roll sets **how much of its first action cooldown is already done**. A high roll can act almost at once; a low roll waits up to about 6 s. Ties in the same tick go to the higher initiative. |
| Surprise | A surprised creature starts with a full cooldown still to wait out. |
| Longer casting times and rituals | A **channel**: the caster stands still for the real casting time, which adds 60 s for a ritual. Taking damage forces a Constitution save. A failed save wastes the slot, unless the spell was cast as a ritual. |
| Concentration | Rules as written: DC is 10 or half the damage, whichever is higher, and only one concentration spell at a time. The status bar shows the spell and its remaining duration. |
| Opening or closing a door (`O`) | Happens at once, with no cooldown, like the SRD's free object interaction. With no direction held it works the adjacent door; between two doors, the one the player last moved toward, and otherwise the player is asked to step toward the one they mean. |

## 3. Screen and input

### Screen layout
The screen is split into panels:
- a status bar (HP, conditions, action, bonus-action and reaction cooldowns, concentration)
- a **prose panel** describing what the player can see
- an **explored ASCII map** with a glyph for each creature
- a scrolling **event log**
- the **quick bar** (slots 1–9)

### Combat log
- Each message is prose, followed by the roll in a dimmed suffix, for example: "The goblin's scimitar glances off your shield. (14 vs 16)".
- A setting chooses between prose only, compact, and full detail.
- Messages are colored by type: damage taken, damage dealt, and status changes.

### Movement
Which mode the game uses depends on whether the terminal reports key releases. The game shows the mode at startup, waiting up to half a second for the terminal to answer, and switches to chord mode if a key release arrives later.
- **Chord mode** is used when the terminal supports the kitty keyboard protocol's key-release events (Windows Terminal, kitty, WezTerm and others):
  - The game keeps a set of held keys.
  - Each movement tick, the held WASD keys add up to a direction (W+D means northeast).
  - Holding the keys keeps the player moving.
- **Fallback mode** is used on any other terminal:
  - W/A/S/D move in the four main directions, and Q/E/Z/C move diagonally.
  - Movement is driven by repeated key presses.

### Other keys
All bindings can be changed in `keybindings.json`, in the user config folder (`%APPDATA%\CSharpGame` on Windows, `~/.config/CSharpGame` elsewhere).
- The file is a JSON object from action names to keys, and lists only the actions it changes, for example `{ "inventory": "B", "cycleTarget": "Space" }`.
- The actions are `moveNorth`, `moveNorthEast`, `moveEast`, `moveSouthEast`, `moveSouth`, `moveSouthWest`, `moveWest`, `moveNorthWest`, `pause`, `inventory`, `cast`, `pickUp`, `openClose`, `hide`, `search`, `rest`, `stairs` and `cycleTarget`.
- A key is a single character, `Space` or `Tab`. Each key can do only one thing, and `1`–`9` are reserved for the quick bar.
- A file with any error is not used at all: the startup notice lists every problem and the default keys apply.

| Key | Action |
|---|---|
| `I` | Inventory |
| `F` | Cast a spell |
| `G` | Pick up |
| `O` | Open or close a door |
| `H` | Hide |
| `X` | Search |
| `R` | Rest |
| `T` | Take the stairs |
| `Tab` | Cycle targets |
| `Space` | Pause |
| `1`–`9` | Quick bar slots (assigned by the player). Slot 1 starts as an attack on the current target with the equipped weapon; the others start empty. |

### Pausing and menus
- **Space** pauses and unpauses the world. Saving is only possible while paused.
- Menus **do not** pause the world.

### Targeting
- The player has a **default target that stays selected**: the nearest visible hostile, with `Tab` cycling through the others.
- Quick bar attacks and single-target spells fire at that target immediately.
- Area spells enter **aim mode**: a template you can move (a cone, sphere or line) shows exactly which tiles it covers. `Enter` confirms and `Esc` cancels. The world keeps running while aiming, unless the player paused first.
- A spell aimed at a target that is out of range or out of sight is refused, with a log message.

## 4. Rules: SRD 5.2.1 (ADR-0002)

### Fidelity
The game follows the SRD 5.2.1 core rules:
- the six ability scores and their modifiers
- the proficiency bonus
- d20 + modifier against AC
- advantage and disadvantage
- saving throws
- spell slots
- Weapon Mastery
- conditions
- death saves as written: at 0 HP the creature makes a save every 6 s, a hit counts as one failed save and a critical hit as two, and a natural 20 revives with 1 HP

### Licensing
- The CC-BY-4.0 attribution text appears in `NOTICE.md` and on a credits screen.
- The game never uses "Dungeons & Dragons" or "D&D", and never uses Product Identity (no beholders, mind flayers and so on).
- The most the game may claim is "5E compatible".

### Version 1 content
- **Classes:** Fighter, Rogue, Cleric and Wizard, each with its single SRD subclass.
- **Species:** all 9.
- **Backgrounds:** all 4.
- **Feats:** the origin feats.
- **Ability scores:** standard array or point buy.

### Light and vision
- Floors are dark by default.
- A torch gives 20 ft of bright light and 20 ft of dim light, and burns for **1 real hour**.
- Darkvision and the Light spell work as in the SRD.
- Dim light gives disadvantage on Perception checks.
- Unseen attackers have advantage.
- Monsters can notice a light source from beyond its radius, so stealth means choosing to go without light.

## 5. Run structure and progression

### The run
- A run is a roguelike run with **permadeath**: **10 floors**, character **levels 1 to 10**, and a boss on floor 10.
- Each run has a seed, shown to the player.

### Levelling
- The player gains about one level per floor, using the SRD XP table.
- A level-up is held as "level up ready" and is **applied at the next rest** (short or long) **or when taking the stairs**.

### Loot
- Treasure comes from the SRD treasure tables, scaled to the floor's challenge rating.
- Magic items are common or uncommon on floors 1–5, and can be rare from floor 6 on.
- Gold counts toward the score only. There is no shop.
- Items start unidentified. They can be used without knowing what they are, or identified during a short rest.
- Attunement is limited to 3 items.
- The variant encumbrance rule applies, so carrying too much reduces speed.

### Saving
- Save and quit only, from the paused state.
- There is one save slot, and the save file is deleted when it is loaded.
- Death shows a run summary: the cause, the floor, the level, the seed and the gear.
- Each summary is added to a run history file.

## 6. Rests and safe areas

### Short rest
- A short rest anywhere takes **60 real seconds** of standing still.
- It is cancelled if any hostile creature notices the player.
- These rest lengths are a deliberate departure from the SRD.

### Safe areas
- **Placement:**
  - Each floor has about a 50% chance of a safe area, seeded with the rest of the floor, and there is a guaranteed one at least every 2 floors.
  - A safe area is never on floor 10.
  - It is a room with a single entrance, placed away from the stairs and never on the path from the start to the stairs.
- **Protection:** it is a warded shrine. Monsters will not path into it, and ranged attacks and spells cannot cross its threshold.
- **Resting there:** short rests and long rests in a safe area **skip time**. A long rest there is allowed **once per floor**.
- **No other long rest:** there is no long rest anywhere else, not even on the stairs. On a floor without a safe area, there is no long rest at all.

## 7. Map generation

### The grid
- Tiles are 5-ft squares, and movement is 8-directional.
- A diagonal step costs 5 ft, the 5e default.
- Reach, ranges and areas of effect are measured in tiles.
- Line of sight uses shadowcasting.

### Generators
The generator is chosen **per floor** by a weighted random choice from the run seed. Caves become more likely deeper down, and floor 10 always uses a room-based generator. Out of 100, caves weigh 10 on floor 1 and 5 more each floor down, to 50 on floor 9, and 0 on floor 10; BSP and MST split the rest evenly.

1. **BSP rooms and corridors:**
   - Split the map recursively.
   - Place a room in each leaf.
   - Join sibling rooms with corridors. The result is a tree.
2. **MST:**
   - Scatter rooms, rejecting any that would overlap another room (walls and a free ring included) or put four centers on one circle or three on one line, so the triangulation is unique.
   - Build a Delaunay triangulation of the room centers, with exact integer predicates (ADR-0003).
   - Take its minimum spanning tree. An edge with no room for a corridor is skipped for the next shortest one. The result is a tree.
3. **Cellular-automata caves:**
   - About 45% initial fill, then 5 smoothing passes.
   - Flood-fill, keep the largest open region, and tunnel to any other region worth keeping.
   - The room graph must match the tiles, so the caves grow in a jittered grid of zones, with a two-tile seam of rock between neighbouring zones. Each zone keeps its largest open region as a **chamber**, and the chambers are the rooms. Every edge is a narrow tunnel between chambers in touching zones, dug under the same rules as corridors, so each tunnel joins exactly two chambers. Tunnels take the cheapest way over a random dig cost per rock tile (1 to 9), so they wander.
   - The tunnels join the chambers in a spanning tree, and then get loops like the tree generators. Three dead-end chambers are kept free of loops, so there is always a dead end besides the start and the stairs.
   - A chamber's bounds are its largest rectangle of clear floor. Rubble (difficult terrain) is strewn over the rest of the chamber floor, never in tunnels.

### Adding loops
BSP and MST both produce trees, so they get an extra step:
- Put back about **15%** of the edges between adjacent rooms that are not in the tree. For MST these come from the Delaunay graph; for BSP, from rooms whose areas touch.
- Prefer the edges that **most shorten the longest detour**, so the loops create real alternative routes and reduce the direct path to the goal.

### Start and stairs
- The start and the stairs down are placed at the **greatest distance apart in the room graph**.
- A floor is rejected and generated again if the stairs cannot be reached.

### Special rooms
There are no hand-made templates. Special roles are **assigned by rules** in a post-processing step, based on each room's position in the room graph, and the room is then fitted with doors, keys and features:

| Position in the room graph | Role |
|---|---|
| Dead end | Vault (locked; the key is placed elsewhere on the floor) |
| Chokepoint | Trap room |
| Farthest from the start | Monster lair |
| Floor 10 | Generated boss arena (large room, pillars, alcoves) |
| A single-entrance room, chosen as above | Safe area (section 6) |

How the rules are applied (#9):
- **One role per room**, given in this order: boss arena, lair, safe area, vaults, trap rooms. Each later role skips rooms already taken, and the start room and the stairs room never get one (except that floor 10's arena is its stairs room). Roles are read from the room graph alone, so every generator gets them.
- **Boss arena:** the stairs room of floor 10, which is the room farthest from the start. Its pillars and alcoves are a follow-up.
- **Lair:** the room farthest from the start **other than the stairs room**, because the stairs room gets its own guardian encounter (section 8). Ties go to the lowest room id.
- **Safe area:** a dead-end room (one entrance), which is therefore off every path from the start to the stairs; the one farthest from the stairs room, ties to the lowest id. A floor scheduled for one that has no such room is generated again. The schedule comes from the run seed alone: floor 10 never, floor 9 always, a floor after one without always, floor 1 on an even chance, and a floor after one with a 1 in 4 chance. That keeps it to about half the floors (at least five a run) while never leaving two floors in a row without.
- **Vaults:** each remaining dead end on an even chance, at most 2 a floor. The vault's doorway gets a locked door; its key lies in a random room that is neither a vault nor the start room.
- **Trap rooms:** each remaining chokepoint (a room the room graph falls apart without) on an even chance, at most 2 a floor.
- **Doors:** every doorway has a door. Vault doors start locked and every other door starts open. Closed and locked doors block movement and sight. Monsters never start in a doorway or inside a vault.
- **Keys (stopgap until loot, #33):** a key is a floor item that the player picks up just by walking onto it. A held key unlocks its door for good; keys stay on their floor.

## 8. Floor population

### When a floor is generated
- The floor gets an XP budget of about **6–8 medium encounters** for the player's level.
- Encounters are spread across rooms, often in groups.
- The lair gets a harder encounter, and the room with the stairs gets a guardian encounter.

### While the player is on the floor
- Every 2 real minutes there is a wandering-monster roll. A wandering monster arrives at a spot the player cannot see.
- The total number of wandering monsters is capped.
- There are no respawns.

## 9. Monster AI

### AI profiles
- Each monster's data names an **AI profile**: brute, skirmisher, archer, caster, pack hunter or coward.

### Choosing an action
- When a monster's action cooldown finishes, it **scores the moves available to it** (attack, cast, close in, back off, take cover, flee) and picks the best one.

### Morale
- Below a set fraction of its HP, an intelligent monster may flee or surrender.

### Detection
- A monster notices the player through its Perception against the player's Stealth, the player's light, and noise (combat, doors).
- Monsters that are unaware of the player wander or stand guard, which makes ambushes possible.

## 10. Content

### Data files
- Monsters, spells, items, classes, species and backgrounds are **JSON data files** loaded at startup.
- Behavior that the data cannot express is written as **named C# behavior scripts**, which the data refers to (for example, `"behaviors": ["pack-tactics"]`), resolved against a registry when content loads.
- A **validator** checks every file at load time, so a bad entry fails at startup, not partway through a run.

### Converting the SRD
- An agent converts SRD 5.2.1 into the JSON format.
- Every entry records its SRD page reference, so a mistake can be traced back to the source.
- **Scope:**
  - monsters of CR 0 to about 12
  - the four classes' spells up to 5th level
  - weapons, armor and adventuring gear
- **Phase 2:** magic items, added as a separate pass.

## Decision index (grilling session)

| Q | Decision |
|---|---|
| Q1 | .NET 10 LTS, console app, terminal UI library |
| Q2 | Continuous world clock, 6 s rounds, a timer per creature |
| Q3 | Hotkeys and menus, no typed commands |
| Q4 | Split-screen layout |
| Q5 | SRD-faithful rules |
| Q6 | Tile grid with positions inside rooms |
| Q7 | Roguelike run, permadeath |
| Q8 | Single-player; simulation separate from the front end |
| Q9 | Prose panel and ASCII map |
| Q10 | Pause key and quick bar; menus don't pause the world |
| Q11 | Action, bonus action and reaction cooldowns |
| Q12 | Initiative sets how much of the first cooldown is done; ties go to the higher initiative |
| Q13 | 5-ft tiles, 8-way movement, shadowcasting |
| Q14 | Terminal.Gui 2.6.0 |
| Q15 | SRD 5.2.1 |
| Q16 | Always 1:1 time |
| Q17 | 10 floors, levels 1–10 |
| Q18 | Content as JSON, with C# behavior scripts |
| Q19 | 60 s short rest; safe areas allow resting that skips time |
| Q20 | SRD lighting |
| Q21 | Fighter, Rogue, Cleric and Wizard; all species and backgrounds |
| Q22 | BSP, MST and cave generators chosen per floor; loops added to trees |
| Q23 | AI profiles and scoring of possible moves |
| Q24 | Safe area rules |
| Q25 | Generator algorithms and settings |
| Q26, Q29 | Special rooms assigned by rules, no hand-made content |
| Q27 | Prose combat log with rolls shown |
| Q28 | Save and quit only, run history |
| Q30 | SRD-to-JSON conversion and scope |
| Q31 | Loot without a shop |
| Q32 | Death saves as written |
| Q33 | Solution layout, determinism, replay tests |
| Q34, Q39, Q40 | WASD chords with fallback, key layout |
| Q35 | Targeting and aim mode |
| Q36 | Level-up applied at rest or on the stairs |
| Q37 | Floor population |
| Q38 | Channelled casting, concentration |
| Q41 | This document and the ADRs |
