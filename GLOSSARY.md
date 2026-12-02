# Glossary

The project's domain terms. Use these words in code, tests, issues and docs; see `docs/agents/domain.md`.

## Floors

**Chamber**
A room of a cave floor: one open region of cave, grown by the cellular automaton inside its own zone of the map. Its floor is irregular; its bounds are the largest rectangle of clear floor inside it. Chambers are joined by narrow tunnels, which are the edges of the room graph.
_Avoid_: cavern, region (a region is any open area before it is kept as a chamber).

## Movement

**Difficult terrain**
Ground where every 5 ft moved into it costs 10 ft (SRD 5.2.1), so a creature crosses it at half speed. Only the tile entered counts. The extra 5 ft is owed after the step, so a step from rest is still immediate (ADR-0001).
_Avoid_: slow ground, rough terrain.

**Rubble**
The tile that is difficult terrain: loose stone strewn over cave chamber floor, drawn as `:`. Creatures can walk on it, and it does not block sight. It never lies in tunnels or within a chamber's bounds.
_Avoid_: debris, gravel.
