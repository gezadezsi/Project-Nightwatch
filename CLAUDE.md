# Project Nightwatch

A single-player, turn-based strategy game for personal use: base management, a world map and 3D tactical battles against an alien incursion. Mechanics follow the classic 1994 genre template. Names, aliens, art, sound, maps and text are original. Never copy assets or text from other games.

## Roles

- The user is the project manager: sets priorities, plays builds, accepts milestones.
- You are the developer: propose, implement, test, explain.

## Decisions

- Engine: Godot 4.8 with C#. Pin the version; take patch updates only.
- Platforms: Windows first, then Linux and macOS.
- Setting: 1990s.
- Art: military, in the spirit of late-1990s tactics games: muted colours, a high orthographic camera, our own models made by `tools/art/`.
- Rules: harsh original values by default. An optional eased setting narrows firearm damage from 0-200% to 50-150%.
- Languages: multilingual, starting with English and Hungarian.

## Documents

- `docs/PLAN.md`: build plan and milestones.
- `docs/RULES.md`: ruleset. Each rule is marked Checked, Memory or Our call.
- If code needs a Memory rule, say so in the pull request. Do not present it as verified.

## Architecture

- `core/`: all game rules in plain C#, with no Godot references.
- `game/`: Godot presentation (camera, models, UI). It displays what the core decides.
- `data/`: balance numbers. No balance constants in code.
- `locale/`: all player-facing text. No hard-coded strings.
- `tests/`: core tests. Randomness is seeded so every battle can be replayed.

## Working rules

- Work on one milestone at a time. Do not start the next without approval.
- One branch and pull request per issue. Never push directly to `main`.
- List questions before starting a milestone.
- Each pull request states what to check by playing, with a screenshot or clip if visual.
- Ask before adding a dependency or third-party asset. Record its source and licence in `CREDITS.md`.
- Put new ideas in `docs/BACKLOG.md`.

## Definition of done

Tests pass, the Windows build runs, text is translatable, numbers are in `data/`, and old saves load or the break is announced.
