# M0 Foundations: issues

Goal: a downloaded Windows build opens. Do the issues in order.

## 1. Repository layout

Create `core/`, `game/`, `data/`, `locale/`, `tests/` and `docs/`, plus `.gitignore`, `README.md`, `CREDITS.md` and `docs/BACKLOG.md`. Add `CLAUDE.md`, `docs/PLAN.md` and `docs/RULES.md`.

Done when: the layout matches `CLAUDE.md`.

## 2. Godot and C# project

Set up Godot 4.8 with C#. `core` is a separate library that `game` references. Show a title screen with the project name and a Quit button.

Done when: it runs, and `core` builds without Godot.

## 3. Tests

Add a test project for `core`, with a seeded random generator and a test proving the same seed gives the same results.

Done when: one command runs all tests.

## 4. Translations

Load title screen text from `locale/` in English and Hungarian, with a language switch.

Done when: switching changes the text and Hungarian accents display correctly.

## 5. Data loading

Define the data file format. Load a sample weapon list and reject invalid files with a clear message.

Done when: tests cover a valid and an invalid file.

## 6. Automated Windows build

On each pull request, run the tests and produce a downloadable Windows build.

Done when: you download it, unzip it and the title screen opens.

## 7. Rules review

The first Ufopaedia check is done. Review `docs/RULES.md` for gaps that block M1, especially walking costs by terrain, and propose values.

Done when: every M1 rule has a value and a status.
