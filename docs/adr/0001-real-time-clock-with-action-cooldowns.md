# ADR-0001: The game runs on a 1:1 real-time clock, with the SRD action economy turned into cooldowns

Status: accepted (2026-12-01)

## Context

The game is a text roguelike with SRD 5.2.1 rules, but it plays in real time: monsters act whether or not the player presses anything. The SRD's action economy assumes turns. In each 6-second round a creature gets one action, one bonus action, one reaction and its movement, in initiative order.

We considered these options:
- timed turns
- pausing the world while the player is typing
- running faster than real time when exploring or resting

## Decision

- **The clock:** the world simulation runs at a fixed 10 ticks per second, and game time **always runs at 1:1 with real time**. The only exception is resting inside a safe area: that rest skips time instantly, rather than running the clock faster.
  - *Amendment (2026-12-02):* **a stall pauses the world instead of catching up.** If the front end finds it has missed more than about 1 second of real time (the process was suspended, a debugger broke in, the machine slept), it drops the missed time and pauses the world, rather than running the backlog all at once while the player could not see it. Smaller lateness is caught up as normal, so ordinary play stays 1:1.
- **The round:** one SRD round is 6 real seconds.
  - Movement is continuous, at the creature's speed per 6 seconds.
  - *Amendment (2026-12-02):* **a move from rest steps immediately**, on its first tick, and then once per step's worth of speed (every 10 ticks at 30 ft). A creature banks at most one step while standing still, so stopping and moving again never beats its speed.
  - The action and the bonus action each have their own independent 6-second cooldown.
  - The reaction refreshes every 6 seconds and triggers automatically.
  - Extra Attack spreads its attacks across the action cooldown.
- **Initiative** is rolled when combat starts and sets how much of the first action cooldown is already done. Surprise means starting with a full cooldown.
  - *Amendment (2026-12-02):* **what combat, initiative and surprise mean in real time.**
    - **Combat starts** the first time, with no fight on, that a hostile notices the player or the player attacks a hostile. Every living hostile that perceives the player at that moment joins, and so does the player. A hostile that notices the player during a fight joins it then, rolling its own initiative; nobody else re-rolls.
    - **Combat ends** when no living hostile on the floor is hunting the player: the last one dies, or the player takes the stairs and leaves them behind. Initiative is forgotten; cooldowns run on. The next fight rolls afresh.
    - **The roll** is d20 + Dexterity modifier. Each point of the total is 3 ticks (0.3 s) of the first action cooldown already done: 20 or more acts at once, 10 waits 3 s, 0 or less waits the whole 6 s. A creature already in the middle of a cooldown keeps whichever wait is longer.
    - **Surprise** means being caught unaware: the player when the hostiles that start a fight by noticing it are all out of its sight, or a hostile the player attacks while it cannot perceive the player. A surprised creature waits the full 6 s whatever it rolls, and rolls with Disadvantage (SRD 5.2.1), which only affects the same-tick order. Surprise touches only the action, not the bonus action.
    - **The opening attack:** the player's attack that starts a fight lands at once, before initiative applies; it is never surprised.
    - **Same-tick order:** in a fight, every attack taken on a tick (the player's commands and the monsters' choices alike) waits until all have chosen, then resolves in initiative order: higher total, then higher Dexterity modifier, then lower creature id. Each is checked again as it resolves, so one killed earlier in the tick does not strike. Pausing does not resolve them early: they wait, queued, and resolve on the same world tick once the world resumes. Combat in this slice ends only by death or the stairs; when monster AI (#28) lets a hostile lose track of the player, losing awareness must end combat too.
- **Durations that are long in the SRD** are handled in real time:
  - a short rest outside a safe area is shortened to 60 seconds
  - spells with longer casting times are channelled for their real casting time
  - a torch burns for one real hour
- **Pausing:** the player can pause explicitly. Menus do not pause the world.

## Consequences

- Speed, initiative and Dexterity matter more than in turn-based 5e.
- Rest lengths and resting in safe areas are deliberate departures from the SRD rules.
- All timing is measured in simulation ticks, never in wall-clock time, so a game can be replayed exactly (see ADR-0003).
- Going back to turn-based or pausable play later would mean reworking combat, the AI and the user interface.
