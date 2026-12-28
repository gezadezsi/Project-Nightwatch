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

## Windows build

Every pull request builds one. Open the run under the Actions tab, download `ProjectNightwatch-windows`, unzip it all and start `ProjectNightwatch.exe`.
