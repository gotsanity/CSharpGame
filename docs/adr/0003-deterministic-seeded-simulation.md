# ADR-0003: Make the simulation deterministic and seeded, independent of the user interface

Status: accepted (2026-12-01)

## Context

Several things depend on being able to reproduce a run exactly:
- **Debugging:** procedurally generated floors and real-time combat are hard to debug unless a run can be reproduced.
- **Seeds:** roguelike players expect to be able to view and share a run's seed.
- **Future front ends:** multiplayer or another front end may come later.

## Decision

- **Project boundary:** `Game.Core` is a pure simulation, advanced in fixed ticks (10 per second). It has **no dependency on any user-interface library**.
  - Input goes in as commands, each stamped with its tick.
  - Output comes out as events and state that the front end reads.
- **One random source:** each run uses **a single seeded random-number generator**. Nothing in the simulation may read wall-clock time or any other source of randomness.
- **Input log:** every input is recorded with its tick. The seed plus the input log replays the same game.
- **Seeds are visible:** the run seed is shown to the player and appears in death summaries.

## Consequences

- Recorded inputs can be attached to bug reports and replayed in tests.
- The generators and the rules can be tested without a terminal.
- Engine code has to avoid hidden sources of nondeterminism. Examples:
  - iterating over unordered collections
  - parallel updates
  - wall-clock timers
  - floating-point operations whose results differ between platforms
- The terminal front end converts real time into ticks. It sends no game time of its own.
- *Amendment (2026-12-02):* **the loaded content is an input to a run, alongside the seed and the input log.** A run is created from a seed and a `ContentCatalog`, and the same seed and log replay the same game only with the same content; `RunRecord` does not carry the content. Content is Game.Core's own model (`ContentCatalog` and its definitions): Game.Content loads JSON into it, and Game.Core never references Game.Content or a JSON library. The catalog keeps every list sorted by id (ordinal), so what the seed picks from it never depends on file order or hashing.
