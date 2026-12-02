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
  - *Amendment (2026-12-02):* **a step into difficult terrain costs 10 ft instead of 5** (SRD 5.2.1). The step is taken as soon as a normal step is paid for, and the extra 5 ft is owed: the movement budget goes below zero, and the next step waits until it is paid off. So a 30-ft creature crosses rubble one tile every 20 ticks, its first step from rest is still immediate, and stopping on difficult terrain does not skip the debt. Only the tile entered counts; leaving difficult terrain costs the usual 5 ft.
  - The action and the bonus action each have their own independent 6-second cooldown.
  - The reaction refreshes every 6 seconds and triggers automatically.
  - Extra Attack spreads its attacks across the action cooldown.
- **Initiative** is rolled when combat starts and sets how much of the first action cooldown is already done. Surprise means starting with a full cooldown.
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
