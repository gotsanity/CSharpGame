# Terminal UI options and D&D SRD licensing for the CSharpGame roguelike

Researched on 2026-12-01 from primary sources only (NuGet API, official GitHub repos and docs, Microsoft Learn, D&D Beyond / Wizards of the Coast SRD PDFs, the Creative Commons licence text). Bracketed numbers such as [S1] refer to the Sources list at the end.

The game: single-player real-time roguelike, `net10.0`, runs in a terminal, hotkeys and menus only, panels for a status bar, the map, a scrolling event log and menus. It needs a fixed ~10 ticks/second loop, non-blocking key input and partial redraws.

## Summary

- **Terminal.Gui v2 is now a stable release on NuGet.** The latest is **2.6.0, published 2026-11-21**, MIT, and it targets **`net10.0` only** [S1][S2]. The first listed stable v2 was 2.0.1 on 2026-04-29 [S1]. Caveat: the maintainers say "v2 still accepts planned API breaks" in minor versions [S2].
- **Spectre.Console 0.57.2 (2026-07-02)** is still a 0.x library for **output**, not a real-time UI. Its docs say Live display "is not thread safe" and is not supported together with other interactive components [S6][S7].
- **SadConsole 10.10.1 (2026-05-30)**, MIT, targets net8.0/net9.0/net10.0. It **does not run in a terminal**. It draws through a MonoGame or SFML host in its own window [S9][S10].
- **Raw ANSI over `System.Console`** works on Windows 10+ and all modern terminals, but you write everything yourself. `Console.KeyAvailable` and `ReadKey` never report key releases, and `KeyAvailable` silently throws away resize events [S12][S13].
- **Recommendation: Terminal.Gui 2.6.0, pinned to an exact version.** Drive the 10 Hz tick with `app.AddTimeout`.
- **SRD 5.1** is available under **OGL 1.0a or CC-BY-4.0**, whichever you choose. **SRD 5.2.1** (the 2024/2025 rules, released 2025-05-01) is **CC-BY-4.0 only** [S15][S16][S17][S18].
- **For a new project, use SRD 5.2.1 under CC-BY-4.0** and paste its one-paragraph attribution (below). Never use "Dungeons & Dragons", "D&D" or Wizards' logos. Product Identity creatures such as the beholder and mind flayer are in neither SRD [S16][S17][S18].

## Part A: terminal UI options

### Comparison table

| Library | Latest stable (date) | Targets | Runs in real terminal? | Real-time loop support | Licence |
|---|---|---|---|---|---|
| Terminal.Gui | 2.6.0 (2026-11-21) [S1] | net10.0 [S1] | Yes [S4] | Yes: `AddTimeout` timers on main loop, `Invoke`/`InvokeAsync` [S3] | MIT [S1][S2] |
| Spectre.Console | 0.57.2 (2026-07-02) [S6] | netstandard2.0, net8.0, net9.0, net10.0 [S6] | Yes | Weak: Live display plus your own key polling; not thread safe [S7][S8] | MIT [S6] |
| SadConsole | 10.10.1 (2026-05-30) [S9] | net8.0, net9.0, net10.0 [S9][S10] | **No**, own window via MonoGame or SFML host [S10] | Yes (game-engine style) | MIT [S9][S10] |
| Spectre.Tui (preview) | 0.14.0 (2026-05-12) [S11] | net10.0 [S11] | Yes | You write the loop [S11] | MIT [S11] |
| Raw ANSI + System.Console | n/a (BCL) | any | Yes | You write everything [S12][S13][S14] | n/a |

### 1. Terminal.Gui (gui-cs/Terminal.Gui)

**Status and versions**
- NuGet stable versions: 2.0.0 (unlisted), **2.0.1 on 2026-04-29** (the first listed stable v2), then 2.1 to 2.4.x through May to July 2026, **2.5.0 on 2026-09-11** and **2.6.0 on 2026-11-21** [S1].
- Prereleases continue as `2.6.1-develop.N` [S1].
- The last v1 release is 1.19.0 (2025-06-12). It targets net472, netstandard2.0/2.1, net6.0 and net8.0 [S1].
- The GitHub releases page marks v2.6.0 as "Latest" and not a pre-release [S2].
- The 2.5.0 notes say: "This is a minor bump because v2 still accepts planned API breaks." Expect breaking changes between minor versions, so pin the exact version [S2].
- 2.5.0 and 2.6.0 target **`net10.0` only**. Licence: MIT [S1].
- Repo activity: last push 2026-11-30, default branch `develop` [S2].

**Game loop and timers**
- All UI work runs on one main thread with an event loop [S3].
- Timers: `app.AddTimeout(TimeSpan, Func<bool>)`. Return `true` to keep the timer running. Remove it with `RemoveTimeout(token)`. "the application loop runs them on the main thread" [S3]. A 100 ms timeout gives you the 10 Hz monster tick without any locking.
- Cross-thread: `app.Invoke(...)` and `app.InvokeAsync(...)` marshal work onto the main loop. `Run` installs a synchronization context, so `await` resumes on the UI thread [S3].
- The static `Application` class is marked obsolete. The recommended pattern is `using IApplication app = Application.Create().Init();` [S5].
- The docs do not describe a user-owned "game loop" that replaces the main loop. The supported pattern is timers or `Invoke` inside `app.Run(...)` [S3][S5].

**Input**
- A dedicated input thread reads the console and queues events into a `ConcurrentQueue`. The main thread drains it each iteration, so input never blocks the UI [S4]. The input thread polls at about 20 ms (~50 polls/s) [S5].
- Key handling, preferred first:
  - `KeyBindings.Add(Key.CursorUp, Command.ScrollUp)` with `AddCommand`. There are application-scoped bindings through `Application.Keyboard.KeyBindings`, and HotKey bindings that work regardless of focus.
  - `KeyDown`/`KeyUp` events, and an app-wide `Application.KeyDown` [S4b].
  - `Shortcut.BindKeyToApplication = true` makes a menu shortcut fire even while its menu is closed [S4b].
- `KeyUp` and key-repeat are only available when the terminal grants the kitty keyboard protocol's `ReportEventTypes` flag. Windows Terminal is listed as a supporting terminal [S4b].

**Drivers**
- `windows` is the default on Windows. It uses `ReadConsoleInputW`/`WriteConsoleW` with double buffering and gets resize events immediately [S4].
- `ansi` is the default on Unix/macOS and can also be used on Windows [S4].
- `dotnet` uses `Console.ReadKey`. The docs say "`System.ReadKey` has bugs on Windows" [S4].

**Partial redraw**
- Rendering is deferred. "The driver caches all changed Cells and efficiently outputs them to the terminal each iteration" [S5b].
- Views call `SetNeedsDraw()`, and only views marked dirty are redrawn on the next main-loop iteration [S5b].

**Built-in widgets** relevant to this game: MenuBar, PopoverMenu, StatusBar/Shortcut, Dialog, ListView, TableView and FrameView with borders [S2][S5].

### 2. Spectre.Console

**Versions**
- Latest stable: **0.57.2, published 2026-07-02**. Targets netstandard2.0, net8.0, net9.0 and net10.0. MIT [S6].
- Prereleases: `0.57.3-alpha.0.N` [S6]. Repo last pushed 2026-11-22 [S8].

**What it is for**
- The README describes it as "A .NET library that makes it easier to create beautiful, cross platform, console applications", "heavily inspired by ... Rich". Its features are about output: tables, grids, panels, markup and colour [S8].

**Live display and input**
- Live display redraws a renderable when you call `ctx.Refresh()` after changing mutable widgets [S7].
- The docs warn: "Live display is not thread safe. Using it together with other interactive components such as prompts, progress displays, or status displays is not supported" [S7]. The same caveat appears for Progress, Status and prompts in the async-patterns page [S7b].
- You *can* poll keys yourself with `IAnsiConsoleInput.IsKeyAvailable()`/`ReadKey()`/`ReadKeyAsync()` inside a Live loop [S8b]. But there is no event loop, focus, menus, timers or dirty-cell diffing.

**Verdict:** mainly an output library. Workable for a demo, but you would rebuild most of a TUI framework on top.

### 3. SadConsole

**Versions:** latest **10.10.1, published 2026-05-30**. SadConsole, SadConsole.Host.MonoGame and SadConsole.Host.SFML all target net8.0, net9.0 and net10.0. MIT [S9][S10].

**Where it runs**
- "SadConsole is a C#-based .NET cross-platform terminal, ascii, console, game engine. It simulates these types of programs" [S10].
- Rendering comes from host packages, **SadConsole.Host.MonoGame** or **SadConsole.Host.SFML**. MonoGame also needs a renderer package such as MonoGame.Framework.DesktopGL [S10].
- The SFML host depends on `SFML.Net 3.0.0` [S9].
- So it **opens its own graphics window** and is not a real terminal.

**Strengths:** it is a tile-based game engine with a GUI controls library, keyboard and mouse support, and entities [S10].

**Verdict:** a strong roguelike engine, but it breaks the "runs in the terminal" requirement.

### 4. Other options and .NET console input limitations

**Spectre.Tui** (spectreconsole/spectre.tui)
- 0.14.0 (2026-05-12), net10.0, MIT [S11].
- The README warns: "This library is currently under construction and may change at any time." Its sample shows a user-written loop that polls `Console.KeyAvailable` [S11]. Too immature to recommend.

**Raw ANSI renderer over System.Console**
- Keep a cell back-buffer, diff it against the front buffer, and write one batched string per frame.
- Useful sequences [S14]:
  - CUP `ESC[y;xH` to move the cursor
  - SGR `ESC[...m` for colours, including 24-bit `38;2;r;g;b`
  - `ESC[?25l` to hide the cursor
  - `ESC[?1049h` to switch to the alternate screen buffer
  - synchronized output `ESC[?2026h` / `ESC[?2026l` to avoid flicker
- Windows conhost needs `ENABLE_VIRTUAL_TERMINAL_PROCESSING` set through `SetConsoleMode` [S14].
- This is the most control and the fewest dependencies, but you build menus, focus, the scrolling log and resize handling yourself.

**.NET input limitations that affect real-time input**
- `Console.KeyAvailable` does not block and returns immediately [S12]. It throws `InvalidOperationException` when stdin is redirected [S12], so it won't work under some IDE consoles or test runners.
- On Windows, `KeyAvailable` peeks the console input queue and **reads and discards** every event that is not a "read key" event [S13]. That covers:
  - all key-up events, except the Alt+numpad/IME case
  - modifier-only presses (Shift, Ctrl, Alt)
  - Caps/Num/Scroll Lock
  - mouse events and window-resize events

  So with `System.Console` you get **no key-release information** (you can't do "hold to move") and **no resize events**. You must poll `Console.WindowWidth`/`WindowHeight` instead [S13].
- Terminal.Gui's own docs list "`System.ReadKey` has bugs on Windows" as a disadvantage of its `dotnet` driver. That is why it defaults to the native `windows` driver there [S4].
- Key repeat arrives as repeated key-down events at the OS repeat rate. Debounce movement per tick in game logic rather than per event. (This is a design inference from the above, not a documented guarantee.)

### Recommendation

**Use Terminal.Gui 2.6.0 and pin `Version="2.6.0"` exactly.**

Why:
- It runs in a real terminal and is stable on NuGet, targeting `net10.0` [S1].
- It has the panels you need built in: StatusBar, FrameView for the map, ListView for the log, MenuBar/PopoverMenu and Dialog for menus.
- Input is non-blocking on its own thread [S4].
- `AddTimeout` runs the ~100 ms monster tick on the UI thread, so there is no locking [S3].
- Redraws are already limited to changed cells and dirty views [S5b].

Suggested structure:
- Draw the map in a custom `View` that overrides drawing and calls `SetNeedsDraw()` only when its contents change.
- Inside the timer callback, use a `Stopwatch` accumulator so the simulation steps at a fixed 10 Hz even if a callback runs late.

Risks:
- v2 still allows planned API breaks in minor releases, so read the notes before upgrading past 2.6.x [S2].
- Key-up events depend on the terminal supporting the kitty protocol [S4b], so design controls around key-down only.

Fallback: a small hand-written ANSI renderer, if Terminal.Gui's view model gets in the way of the map rendering.

## Part B: D&D System Reference Document licensing

### Versions and licences

| Version | Released | Licence(s) | Download |
|---|---|---|---|
| SRD 5.1 | original 2016 (OGL copyright notice) [S16]; CC release January 2023 [S15] | **OGL 1.0a** or **CC-BY-4.0**, your choice [S15] | CC: [S17]; OGL: [S16] |
| SRD 5.2 | 2025-04-22 [S15] | CC-BY-4.0 [S19] | superseded |
| **SRD 5.2.1** | **2025-05-01** [S15] | **CC-BY-4.0** only [S15][S18] | [S18] |

Notes from the D&D Beyond SRD page:
- 5.2.1 includes "all second-printing errata as of its release".
- Translations of 5.2.1 (DE/ES/FR/IT) were added 2025-12-08.
- 5.1 and 5.2 content may be combined "as long as proper attribution is provided".
- Wizards moved to CC "so that creators have certainty that Wizards can never revoke or deauthorize SRD 5.1 content" [S15].

### Required attribution text

**SRD 5.2.1 (CC-BY-4.0)**, verbatim from the SRD's Legal Information page [S18]:

> This work includes material from the System Reference Document 5.2.1 ("SRD 5.2.1") by Wizards of the Coast LLC, available at https://www.dndbeyond.com/srd. The SRD 5.2.1 is licensed under the Creative Commons Attribution 4.0 International License, available at https://creativecommons.org/licenses/by/4.0/legalcode.

The same page adds: "Please do not include any other attribution to Wizards or its parent or affiliates other than that provided above. You may, however, include a statement on your work indicating that it is "compatible with fifth edition" or "5E compatible."" [S18]

**SRD 5.1 (CC-BY-4.0)**, verbatim [S17]:

> This work includes material taken from the System Reference Document 5.1 ("SRD 5.1") by Wizards of the Coast LLC and available at https://dnd.wizards.com/resources/systems-reference-document. The SRD 5.1 is licensed under the Creative Commons Attribution 4.0 International License available at https://creativecommons.org/licenses/by/4.0/legalcode.

**SRD 5.1 (OGL 1.0a)**
- You must include the **full OGL 1.0a text** in your product [S15].
- Section 15 must carry the copyright notice [S16]:

  > Open Game License v 1.0a Copyright 2000, Wizards of the Coast, LLC. System Reference Document 5.1 Copyright 2016, Wizards of the Coast, Inc.; Authors Mike Mearls, Jeremy Crawford, Chris Perkins, Rodney Thompson, Peter Lee, James Wyatt, Robert J. Schwalb, Bruce R. Cordell, Chris Sims, and Steve Townshend, based on original material by E. Gary Gygax and Dave Arneson.

- You also add your own work's notice.
- OGL Section 7 forbids using Product Identity, including to indicate compatibility [S16].

**CC-BY-4.0 general conditions**
- When you share the material you must credit the creator, keep notices, link the licence, and **indicate if you modified the material** [S20].
- "Patent and trademark rights are not licensed under this Public License" [S20].

Practical note: in a game, put the 5.2.1 attribution in an About/Credits screen and in the repo (for example a `NOTICE` or `README` section). Say that the material has been adapted.

### What each SRD contains

Counts were taken by text extraction from the official PDFs [S17][S18]:
- Spells: "Casting Time:" entries in 5.1, and spell header lines in 5.2.1.
- Creatures: stat-block type lines (for example "Large Dragon, Chaotic Evil") within the monster chapters.

Treat the counts as approximate (±a few).

| | SRD 5.1 [S17] | SRD 5.2.1 [S18][S21] |
|---|---|---|
| Classes | 12: Barbarian, Bard, Cleric, Druid, Fighter, Monk, Paladin, Ranger, Rogue, Sorcerer, Warlock, Wizard | Same 12 |
| Subclasses | **One per class:** Path of the Berserker, College of Lore, Life Domain, Circle of the Land, Champion, Way of the Open Hand, Oath of Devotion, Hunter, Thief, Draconic Bloodline, The Fiend, School of Evocation | **One per class:** Path of the Berserker, College of Lore, Life Domain, Circle of the Land, Champion, Warrior of the Open Hand, Oath of Devotion, Hunter, Thief, Draconic Sorcery, Fiend Patron, Evoker |
| Races / species | 9 "races": Dwarf (Hill), Elf (High), Halfling (Lightfoot), Human, Dragonborn, Gnome (Rock), Half-Elf, Half-Orc, Tiefling | 9 "species": Dragonborn, Dwarf, Elf, Gnome, **Goliath**, Halfling, Human, **Orc**, Tiefling (no Half-Elf/Half-Orc). Species give no ability score increases or languages [S21] |
| Backgrounds | 1 (Acolyte) | 4 (Acolyte, Criminal, Sage, Soldier) |
| Feats | 1 (Grappler) | 17: Origin (Alert, Magic Initiate, Savage Attacker, Skilled); General (Ability Score Improvement, Grappler); Fighting Style (Archery, Defense, Great Weapon Fighting, Two-Weapon Fighting); 7 Epic Boons |
| Spells | ~319 | ~339 |
| Creatures | ~317 (about 201 in Monsters A–Z, 95 in Appendix MM-A Miscellaneous Creatures, 21 NPCs in Appendix MM-B) | ~330 (about 235 in Monsters A–Z and 95 in Animals) |
| Other | Equipment, magic items, rules | Adds Weapon Mastery, the Rules Glossary, a Gameplay Toolbox (traps, poison, curses, environmental effects, creating backgrounds), Heroic Inspiration, and new actions (Influence, Study, Magic, Utilize) [S18][S21] |

5.2.1 drops some 5.1 monsters and names stand-ins [S21]:
- Duergar becomes Spy
- Drow becomes Priest Acolyte
- Deep Gnome becomes Scout
- Lizardfolk becomes Scout
- Orc becomes Tough

Some items were renamed to avoid trademarks [S15][S17][S18]:
- "Deck of Many Things" is now "Mysterious Deck"
- "Orb of Dragonkind" is now "Dragon Orb"

### Trademarks and terms to avoid

**Product Identity named in SRD 5.1 (OGL version)** [S16]. These are explicitly not open content:
- Brands and books: "Dungeons & Dragons, D&D, Player's Handbook, Dungeon Master, Monster Manual, d20 System, Wizards of the Coast, d20 (when used as a trademark)"
- Settings and places: Forgotten Realms, Faerûn, Underdark, Red Wizard of Thay, the City of Union, the named Outer Planes (for example Nine Hells of Baator, Infinite Layers of the Abyss), Sigil, Lady of Pain
- Other books: Book of Exalted Deeds, Book of Vile Darkness
- Names: proper names, "including those used in the names of spells or items"
- Creatures: **beholder, gauth, carrion crawler, tanar'ri, baatezu, displacer beast, githyanki, githzerai, mind flayer, illithid, umber hulk, yuan-ti**

None of those creatures has a stat block in either SRD. 5.2.1 mentions "yuan-ti" once, in a magic-item rules example [S18].

**Under CC-BY-4.0**
- Trademark rights are not licensed at all [S20].
- Wizards asks for no attribution beyond the given statement, and allows only "compatible with fifth edition" / "5E compatible" [S17][S18].
- The SRD FAQ says named characters such as "Strahd, Orcus, and Tiamat won't appear in SRD 5.2" [S15].

**Practical list for this game.** Do not use any of these:
- "Dungeons & Dragons", "D&D", "Dungeon Master", "Player's Handbook", "Monster Manual", "Wizards of the Coast" as branding
- D&D logos or the ampersand mark
- Forgotten Realms or other setting names and named NPCs or deities
- beholder, mind flayer/illithid, displacer beast, githyanki/githzerai, umber hulk, yuan-ti, carrion crawler, gauth, tanar'ri, baatezu, kuo-toa, slaad/slaadi (these last two are not named in the OGL list above, but neither SRD has them and they are treated as Product Identity here)
- old item names such as "Deck of Many Things"

Use "5E compatible" at most.

The SRD and Creative Commons do not cover streaming, fan art, cosplay or other fan content [S15]. That does not matter for a game built only from SRD text.

## Sources

- [S1] NuGet API, Terminal.Gui versions and catalog entries (publish dates, target frameworks, licence): https://api.nuget.org/v3-flatcontainer/terminal.gui/index.json, https://api.nuget.org/v3/registration5-gz-semver2/terminal.gui/index.json. Package page: https://www.nuget.org/packages/Terminal.Gui
- [S2] Terminal.Gui repo and releases: https://github.com/gui-cs/Terminal.Gui, https://github.com/gui-cs/Terminal.Gui/releases (v2.6.0 "Latest"; v2.5.0 notes on planned API breaks)
- [S3] Terminal.Gui multitasking/timers doc: https://github.com/gui-cs/Terminal.Gui/blob/develop/docfx/docs/multitasking.md
- [S4] Terminal.Gui drivers doc: https://github.com/gui-cs/Terminal.Gui/blob/develop/docfx/docs/drivers.md
- [S4b] Terminal.Gui keyboard doc: https://github.com/gui-cs/Terminal.Gui/blob/develop/docfx/docs/keyboard.md
- [S5] Terminal.Gui application doc: https://github.com/gui-cs/Terminal.Gui/blob/develop/docfx/docs/application.md
- [S5b] Terminal.Gui drawing doc: https://github.com/gui-cs/Terminal.Gui/blob/develop/docfx/docs/drawing.md
- [S6] NuGet API, Spectre.Console: https://api.nuget.org/v3/registration5-gz-semver2/spectre.console/index.json. Package page: https://www.nuget.org/packages/Spectre.Console
- [S7] Spectre.Console Live display doc source: https://github.com/spectreconsole/website/blob/main/Spectre.Docs/Content/console/live/live-display.md (rendered at https://spectreconsole.net)
- [S7b] Spectre.Console async patterns doc: https://github.com/spectreconsole/website/blob/main/Spectre.Docs/Content/console/explanation/async-patterns.md
- [S8] Spectre.Console repo/README: https://github.com/spectreconsole/spectre.console
- [S8b] `IAnsiConsoleInput`: https://github.com/spectreconsole/spectre.console/blob/main/src/Spectre.Console/IAnsiConsoleInput.cs
- [S9] NuGet API, SadConsole and hosts: https://api.nuget.org/v3/registration5-semver1/sadconsole/10.10.1.json, https://api.nuget.org/v3/registration5-semver1/sadconsole.host.monogame/10.10.1.json, https://api.nuget.org/v3/registration5-semver1/sadconsole.host.sfml/10.10.1.json
- [S10] SadConsole README: https://github.com/SadConsole/SadConsole
- [S11] Spectre.Tui README and NuGet: https://github.com/spectreconsole/spectre.tui, https://www.nuget.org/packages/Spectre.Tui
- [S12] `Console.KeyAvailable` docs: https://learn.microsoft.com/en-us/dotnet/api/system.console.keyavailable?view=net-10.0
- [S13] .NET runtime Windows console implementation (`KeyAvailable`, `IsReadKeyEvent`): https://github.com/dotnet/runtime/blob/main/src/libraries/System.Console/src/System/ConsolePal.Windows.cs
- [S14] Console Virtual Terminal Sequences (Microsoft Learn): https://learn.microsoft.com/en-us/windows/console/console-virtual-terminal-sequences
- [S15] D&D Beyond SRD page and FAQ: https://www.dndbeyond.com/srd
- [S16] SRD 5.1 (OGL 1.0a) PDF, Legal Information and OGL §15: https://media.dndbeyond.com/compendium-images/srd/5.1/SRD-OGL_V5.1.pdf
- [S17] SRD 5.1 (CC-BY-4.0) PDF: https://media.dndbeyond.com/compendium-images/srd/5.1/SRD_CC_v5.1.pdf
- [S18] SRD 5.2.1 (CC-BY-4.0) PDF: https://media.dndbeyond.com/compendium-images/srd/5.2/SRD_CC_v5.2.1.pdf
- [S19] SRD 5.2 (CC-BY-4.0) PDF: https://media.dndbeyond.com/compendium-images/srd/5.2/SRD_CC_v5.2.pdf
- [S20] Creative Commons Attribution 4.0 legal code: https://creativecommons.org/licenses/by/4.0/legalcode
- [S21] Converting to SRD 5.2.1 guide (Wizards): https://media.dndbeyond.com/compendium-images/srd/guide/converting-to-srd-5.2.1.pdf
