# Project Nightwatch: build plan

Dec 28, 2026 · @Geza

## The game and scope

Project Nightwatch is a single-player strategy game for your own use: a global defence agency against an alien incursion, with turn-based 3D battles. It keeps the classic 1994 mechanics but has its own name, aliens, art, sound, maps and text.

- **Two layers:** a world map (bases, radar, interception, money) and tactical battles.
- **Camera:** free rotate, zoom and pan, with a level-by-level cutaway for buildings.
- **Platforms:** Windows first, then Linux and macOS.
- **First playable goal:** one squad, one map, three enemy types, a full turn loop.
- **Out of scope:** multiplayer, mobile, voice acting, store release.

## Game mechanics specification

These rules are the starting balance. All numbers live in editable data files, so you can tune them without code changes.

### Tactical battle

| System | Rule to build | Source |
| --- | --- | --- |
| Time units (TU) | Refill each turn. Walking costs 4–18 per tile by terrain, diagonal +50%. Kneel 4, stand up 8, turn 45° 1 | [Time units](https://www.ufopaedia.org/index.php/Time_Units) |
| Firing cost | A percentage of maximum TU, 18–80% by weapon and mode (snap, aimed, auto) | [Time units](https://www.ufopaedia.org/index.php/Time_Units) |
| Energy | Only movement drains it. Recovery per turn = starting TU ÷ 3 | [Time units](https://www.ufopaedia.org/index.php/Time_Units) |
| Accuracy | Skill × weapon mode × kneeling (1.15) × penalties for wounds, health and one-handed use. Accuracy sets how far a shot strays, so misses can hit others | [Accuracy formula](https://www.ufopaedia.org/index.php/Accuracy_formula) |
| Reaction fire | Score = Reactions × current TU ÷ max TU. A watcher with a higher or equal score and enough TU interrupts. Your units use snap shots | [Reaction fire](https://www.ufopaedia.org/index.php/Reaction_fire_formula) |
| Damage | Firearms roll 0–200% of weapon power, explosives 50–150%, then subtract armour. Armour wears down | [Damage](https://www.ufopaedia.org/index.php/Damage) |
| Wounds and stun | Hits can cause 1–3 fatal wounds that bleed each turn. Stun knocks out without wounding | [Damage](https://www.ufopaedia.org/index.php/Damage) |
| Morale | Starts at 100. Below 50, panic chance = 100 − 2 × morale: freeze, flee or berserk | [Morale](https://www.ufopaedia.org/index.php/Morale) |

Also required: fog of war, night and light, smoke and fire, destructible walls and floors, several height levels, grenades, inventory with TU costs, psionics, alien capture, loot recovery and soldier stat growth.

### Bases

Plan for a 6×6 facility grid per base (confirm during M0). Starting values from [Ufopaedia](https://www.ufopaedia.org/index.php/Base_Facilities):

| Facility | Build cost ($) | Days | Upkeep per month ($) |
| --- | --- | --- | --- |
| Access lift | 300,000 | 1 | 4,000 |
| Living quarters | 400,000 | 16 | 10,000 |
| Laboratory | 750,000 | 26 | 30,000 |
| Workshop | 800,000 | 32 | 35,000 |
| Stores | 150,000 | 10 | 5,000 |
| Containment | 400,000 | 18 | 15,000 |
| Hangar | 200,000 | 25 | 25,000 |
| Small radar | 500,000 | 12 | 10,000 |
| Large radar | 800,000 | 25 | 15,000 |
| Missile defence | 200,000 | 16 | 5,000 |
| Psi lab | 750,000 | 24 | 16,000 |

Advanced defences, shields and a signal decoder come in a later milestone.

### World map

- A rotatable globe with adjustable time speed that stops on key events ([Geoscape](<https://www.ufopaedia.org/index.php/Geoscape_(EU)>)).
- Missions: crash sites, landed craft, terror attacks, alien bases, defence of your own base.
- Radar detection, interception combat, troop transport.
- Research tree, manufacturing, buying, selling, hiring.
- Countries fund you monthly by performance. Win by completing the final mission; lose through bankruptcy or repeated bad scores.

## Engine and platforms

Use Godot 4.8 with C#. It is free, open source, and builds for Windows, Linux and macOS from one project. Version 4.8 became [stable on 10 December 2026](https://phoronix.com/news/Godot-4.8-Released); pin it and take only patch updates.

| Option | For | Against |
| --- | --- | --- |
| **Godot 4.8 (recommended)** | Text-based project files suit an AI developer; light; no fees | Fewer ready-made 3D assets |
| Unity | Large asset store, mature | Heavier setup, licence terms to track |
| Unreal | Best visuals | Large, binary assets, hard to review |

- **Art:** military, late-1990s tactics look: muted colours and a high camera. Our own models, made by `tools/art/`.
- **Target hardware:** a mid-range PC at 1080p and 60 fps.
- **macOS:** builds may need a Mac for testing and will show an unsigned-app warning.

## Architecture

*Diagram: All game rules live in one core with no engine code (architecture · rules core and its neighbours)*

3D presentation (Godot) · Camera, models, animation, UI\
Automated tests · Fixed random seeds, replays\
Rules core (plain C#) · Tactics, bases, economy, alien AI, map generation\
Data files · Weapons, aliens, research, maps\
Save games · Versioned, reloadable

The 3D layer only displays what the core decides. This lets the developer test combat rules without opening the game, and lets you replay any bug from its seed.

## Milestones and tasks

Build the battle first, because it decides whether the game is fun. Each milestone ends with a Windows build you play and approve. Size is relative effort: S, M, L, XL.

| Milestone | Size | Tasks | You accept it when |
| --- | --- | --- | --- |
| M0 Foundations | S | Repository, Godot project, automated build, test setup, rules spec checked against Ufopaedia | A downloaded build opens |
| M1 Grid and camera | M | Multi-level tile map, rotate/zoom/pan camera, level cutaway, selection, pathfinding, TU movement | You walk a soldier through a two-floor building |
| M2 First fight | L | Turns, shooting, accuracy, damage, line of sight, fog of war, reaction fire, basic alien AI, win/lose | You finish a 4 v 3 battle |
| M3 Full tactics | XL | Inventory, grenades, destruction, smoke and fire, wounds, stun, morale, night, better AI | A night mission feels tense and fair |
| M4 Maps and missions | L | Random map generator from hand-made blocks, mission types, alien and UFO variety | Ten battles in a row feel different |
| M5 Base and economy | L | Base building, hiring, stores, research, manufacturing, monthly finances, save/load | You equip a squad with something you researched |
| M6 World map | L | Globe, time control, radar, UFO movement, interception, transport, country funding | You detect, shoot down and recover a UFO |
| M7 Campaign | L | Alien escalation, psionics, alien bases, base defence, final mission, difficulty levels | A campaign can be won and lost |
| M8 Polish and ports | M | Sound, effects, tutorial hints, balancing, performance, Linux and macOS builds | You play a week without a blocking bug |

The game is first worth playing at M2, and becomes a full loop at M6.

## How you run it as project manager

This plan assumes Claude Code is the developer and you decide, test and accept.

1. Put this plan in the repository as `docs/PLAN.md`, with a short `CLAUDE.md` of working rules.
2. Turn one milestone at a time into issues. Each issue states what you should see when it is done.
3. The developer works on a branch, writes tests, and opens a pull request with screenshots or a clip.
4. You play the build, then approve or return it with notes.
5. Close the milestone with a tagged release and a short list of what changed.

**Your part:** choose priorities, play each build, report bugs with the save file, and keep new ideas in a backlog until the milestone closes.

**Definition of done:** tests pass, the build runs on Windows, numbers sit in data files, old saves load or the break is announced.

**First instruction to the developer:**

```
Read docs/PLAN.md. Do milestone M0 only. List your questions first,
then propose the issues. Do not start M1 until I approve.
```

## Risks and decisions for you

| Risk | Response |
| --- | --- |
| Scope grows and nothing gets finished | One milestone at a time; M2 is a playable stopping point |
| Art and animation take over | Placeholder shapes until M3; our own models after |
| Alien AI feels stupid | Budget AI work in M2, M3 and M7; test with replays |
| Line of sight and destruction bugs | Test these in the rules core from M1 |
| Some Ufopaedia pages are incomplete | Decide our own rule and record it in the data files |

Decisions before M0, each with a suggested default:

- [ ] Name: decided, Project Nightwatch.
- [ ] Setting: decided, 1990s.
- [ ] Faithfulness: decided, original harsh rules by default, with an option to ease them.
- [ ] Art style: decided, low-poly with a cartoon look of our own.
- [ ] Interface language: decided, multilingual, starting with English and Hungarian, all text in translation files.

An alternative if you only want to play the original sooner: [OpenXcom](https://openxcom.org) is an open-source engine that runs it using your own copy of the game files, without the rotatable 3D view.
