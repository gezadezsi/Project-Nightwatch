# Project Nightwatch

A single-player, turn-based strategy game for personal use: bases, a world map and 3D tactical battles against an alien incursion, set in the 1990s.

## Layout

| Folder | Contents |
| --- | --- |
| `core/` | Game rules in plain C#, no Godot references |
| `game/` | Godot presentation |
| `data/` | Balance numbers |
| `locale/` | Player-facing text |
| `tests/` | Tests for `core/` |
| `docs/` | Plan, ruleset, issues, backlog |

## Requirements

- Godot 4.8, .NET edition
- .NET 10 SDK

## Tests

```
dotnet test tests/Nightwatch.Core.Tests
```

## Builds

Every pull request builds Windows and macOS. The Linux build is switched off while testing is on Windows. Open the run under the Actions tab and download the one you want.

- **Windows:** unzip it all and start `ProjectNightwatch.exe`.
- **macOS:** unzip down to `Project Nightwatch.app`. The app is not notarized, so the first start needs Control-click, then Open (on newer systems: System Settings, Privacy & Security, Open Anyway).

## Music and sound

The game ships no music. Open **Settings, Sound and music, Open music folder**, copy MP3 files there, then press **Look for new files**. Press a track to play it, and choose between repeating it and playing all in order. The folder is kept with your saves, so a new build finds it again.

To use your own effects, open **Settings, Sound and music, Open sound folder** and add files named as in [docs/SOUNDS.md](docs/SOUNDS.md).

Sound effects are made by `python3 tools/audio/sounds.py` (needs numpy).
