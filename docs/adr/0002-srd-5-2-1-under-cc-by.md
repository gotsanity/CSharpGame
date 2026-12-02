# ADR-0002: Base the rules and content on SRD 5.2.1 under CC-BY-4.0

Status: accepted (2026-12-01)

## Context

The player and the monsters use 5e-style mechanics. Two System Reference Documents are available:
- **SRD 5.1** (2014 rules), licensed under OGL 1.0a or CC-BY-4.0.
- **SRD 5.2.1** (2024 rules, released 2025-05-01), licensed under CC-BY-4.0 only.

SRD 5.2.1 has more player options: 4 backgrounds, 17 feats and Weapon Mastery. It also has more content, with about 339 spells and about 330 creatures. Details and sources are in `docs/research/tui-and-srd.md`.

## Decision

- Use **SRD 5.2.1** under **CC-BY-4.0**, faithfully. Departures from it are only those required by real-time play (ADR-0001).
- Include the required attribution, quoted word for word, in `NOTICE.md` and on a credits screen.
- Never use "Dungeons & Dragons", "D&D", Wizards of the Coast logos, or Product Identity creatures and names.
- Say "5E compatible" at most.
- Convert content into JSON data files. Each entry keeps its SRD page reference.

## Consequences

- Content is limited to what SRD 5.2.1 contains. Each class has only one subclass.
- Any content from outside the SRD must be original.
- Moving to another edition later would mean converting the content again.
