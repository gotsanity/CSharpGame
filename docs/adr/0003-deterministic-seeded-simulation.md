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
- *Amendment (2026-12-02):* **content is a versioned input to a run, pinned by fingerprint.** A run is created from a seed and a `ContentCatalog`. Its `RunRecord` carries the catalog's `ContentFingerprint` (a hand-written 64-bit FNV-1a over the canonical, id-sorted catalog, behavior scripts by name), not the content itself. **The seed, the input log and content with a matching fingerprint replay the run.** Replaying against content with any other fingerprint, or without content when the run had some, is refused with an error instead of silently diverging. Content is Game.Core's own model (`ContentCatalog` and its definitions): Game.Content loads JSON into it, and Game.Core never references Game.Content or a JSON library. The catalog keeps every list sorted by id (ordinal), so what the seed picks from it never depends on file order or hashing.
- *Amendment (2026-12-02):* **the created character is an input to a run, recorded in full.** A run is created from a seed, a `ContentCatalog` and a `Character` (made by `CharacterCreation.Create`, pure rules over the content). The `RunRecord` holds the character itself, its choices and the values derived from them. `Run.Create` rebuilds the character from its choices against the content and refuses one that does not match, so a record cannot carry a character that the rules and the content would not produce. **A record with a character therefore replays only while the character-creation rules are unchanged:** if a later build changes how a character is derived (a new feature that alters AC, say), a record from an earlier build is refused rather than replayed differently. Records from earlier builds are not guaranteed to replay. This is acceptable before release, and it is how every change to the simulation's rules already behaves: the seed, the input log and the content fingerprint only reproduce a run under the same rules.
