# Project Nightwatch: ruleset

Dec 28, 2026 · @Geza

## How to read this

These are the Nightwatch rules, based on the 1994 mechanics with original names. Where a rule matters, it carries one of three statuses:

- **Checked:** confirmed on a linked Ufopaedia page on 28 December 2026.
- **Memory:** believed to match the original, but not confirmed.
- **Our call:** our own design choice.

A section’s status applies to every rule in it unless a line says otherwise. All numbers belong in data files. Fractions round down unless stated.

## Turns, time units, movement and energy

**Turn order** (Memory, search excerpt only): sides alternate. Before your turn, smoke and fire act, fatal wounds drain health, mind-controlled soldiers return, alien stun eases and time units (TU) refill. Civilians move after aliens (Our call).

### Tile costs

Costs are TU to enter a tile. Categories are our own grouping of the values on [walking costs](https://www.ufopaedia.org/index.php/Walking_Costs_(UFO)).

| Tile | TU | Status |
| --- | --- | --- |
| Flat floor, road, short grass | 4 | Checked |
| Rough ground, garden bed | 5 | Checked |
| Undergrowth, crops, shop clutter | 6 | Checked |
| Raised ground, doorway, outdoor stairs, craft ramp | 8 | Checked |
| Base stairs, broken heavy wall | 10 | Checked |
| Indoor stairs, hay bales, heavy door | 12 | Checked |
| Wall, large object, occupied tile | Blocked | Our call |

### Movement

| Rule | Value | Status |
| --- | --- | --- |
| Diagonal step | Tile cost x 1.5, rounded down (flat: 6) | +50% Checked; rounding Memory |
| Energy per step | Half the TU spent, rounded down ([energy](https://www.ufopaedia.org/index.php/Energy)) | Checked |
| Energy recovery per turn | Starting TU / 3, rounded down | Checked |
| Kneel / stand up | 4 / 8 TU, no energy ([time units](https://www.ufopaedia.org/index.php/Time_Units)) | TU Checked; energy Memory |
| Turn 45 degrees in place | 1 TU, no energy | Checked |
| Turning while walking | No extra cost | Memory |
| Walking while kneeling | Not possible; stand up first | Memory |
| Not enough TU or energy for the next step | The unit stops on its current tile | Our call |
| Diagonal past a wall corner | Not allowed | Our call |
| Change of level | By stairs (cost of the stair tile) or a lift at 4 TU | Our call |
| Inner doors | Open when walked through; cost is the doorway tile | Our call |

### M1 test soldier

TU 55, energy 55, so 18 energy returns per turn (Our call). TU refill to the maximum at the start of each turn.

### Later rules

Firing takes 18-80% of maximum TU (Checked). Inventory moves vary by slot (Checked). If load exceeds Strength, maximum TU scales by Strength / weight (Memory, M3).

## Soldiers

| Stat | Recruit range (Checked, [starting stats](https://new.ufopaedia.org/Starting_Stats)) | Improves by |
| --- | --- | --- |
| Time units | 50–60 | Any main action |
| Energy | 40–70 | Any main action |
| Health | 25–40 | Any main action |
| Strength | 20–40 | Any main action |
| Bravery | 10–60, steps of 10 | Resisting panic |
| Reactions | 30–60 | Reaction fire |
| Firing accuracy | 40–70 | Hits |
| Throwing accuracy | 50–80 | Throws |
| Psi strength | 0–100 | Never |
| Psi skill | 0 until trained | Lab training and psi use |

**Growth after a mission** (Checked, [experience](https://www.ufopaedia.org/index.php/Experience)):

| Actions of one kind | Gain to that stat |
| --- | --- |
| 1–2 | 0–1 |
| 3–5 | 1–3 |
| 6–10 | 1–4 |
| 11 or more | 2–6 |

- TU, energy, health and strength each gain 0–2 plus a tenth of the distance left to the cap. Throwing alone does not trigger this.
- A successful psi action counts as three.
- A rookie becomes a squaddie after gaining experience other than from throwing.

**Stat caps** (Memory): TU 80, energy 100, health 60, strength 70, bravery 100, reactions 100, firing 120, throwing 120, psi skill 100.

**Ranks** (Memory): rookie, squaddie, sergeant, captain, colonel, commander, with promotions limited by squad headcount.

## Shooting, sight and reaction fire

**Accuracy** (Checked, [accuracy formula](https://www.ufopaedia.org/index.php/Accuracy_formula)):

```latex
A = F \times M \times K \times \max(0.10,\ a \times (b + c))
```

| Term | Meaning |
| --- | --- |
| F | Firing accuracy stat |
| M | Accuracy of the weapon mode |
| K | 1.30 kneeling, 1.00 standing (Our call; the original has 1.15) |
| a | 0.8 for a two-handed weapon with the other hand occupied, else 1 |
| b | 0.75 + 0.25 × health ÷ maximum health |
| c | −0.10 per wound to the head or firing arm(s) |

Accuracy sets the spread of the shot, not a flat hit roll: about 28° worst error at 0% and 1.7° at 100%. Each bullet is traced and can hit anything in its path. Auto fire shoots three times (Memory).

**Throwing** (Our call): same structure using throwing accuracy; range depends on strength and item weight; the arc must be clear.

**Sight** (Checked, [line of sight](https://www.ufopaedia.org/index.php/Line_of_sight)): every unit sees a 90° cone. Humans see 20 tiles by day, dawn or dusk and 9 at night; aliens see 20 always. Terrain, smoke and units block sight. Line of fire is computed separately, so shots can pass through smoke.

**Reaction fire** (Checked, [reaction fire](https://www.ufopaedia.org/index.php/Reaction_fire_formula)):

```latex
R = \lfloor \text{Reactions} \times \text{TU}_{current} / \text{TU}_{max} \rfloor
```

1. After each action, every enemy that sees the actor compares scores.
2. A watcher with a score equal or higher, and enough TU, fires.
3. Your units use snap shots only. Aliens may use other modes (Our call).
- A soldier can be told to hold fire: no reaction shots until switched back (Our call).

### M2 choices (Our call)

- Shot spread: the worst error falls evenly from 28.4 degrees at 0% to 1.7 degrees at 100% (end points Checked), then 1.7 / accuracy. Small errors are likelier; height strays half as much.
- Walls block sight and bullets. Doorways and upstairs windows do not.
- Turning to fire costs 1 TU per 45 degrees (Memory).
- A soldier stops when a new alien comes into sight (Memory).
- A shot is aimed at a unit, not at an empty tile.
- Alien AI: shoot what it sees (auto up to 4 tiles, aimed from 10, else snap; from more than 7 tiles first step closer), else walk to where a soldier was seen or heard, else patrol. From turn 8 aliens with no lead go looking for the squad.

## Damage, armour, wounds and recovery

**Damage** (Checked, [damage](https://www.ufopaedia.org/index.php/Damage)):

1. Impact = weapon power × roll × resistance. The roll is 0–200% for firearms and 50–150% for explosives.
2. Health loss = impact − armour on the side hit.
3. That armour drops by a tenth of the health loss, rounded up.
4. A loss of 1–10 gives a rising chance (about 9–90%) of fatal wounds; 11 or more always does. There are 1–3 wounds.

Firearms damage walls and objects at 25–75% of power, explosives at 50%. Terrain breaks when damage exceeds its armour.

**Difficulty option** (Our call): the original 0–200% firearm roll is the default. An optional eased setting narrows it to 50–150%.

**Armour** (Checked, [armour](https://www.ufopaedia.org/index.php/Armour)):

| Suit | Front | Sides | Rear | Under | Protection |
| --- | --- | --- | --- | --- | --- |
| Field uniform | 12 | 8 | 5 | 2 | None |
| Personal armour | 50 | 40 | 30 | 30 | Fire immune, 10% stun resist |
| Powered suit | 100 | 80 | 70 | 60 | Fire and smoke immune, 20% stun resist |
| Flight suit | 110 | 90 | 80 | 70 | As powered suit, plus flight |

**Stun** (Checked, [stun](https://www.ufopaedia.org/index.php/Stun)): a unit falls unconscious when stun reaches its health. Stun fades by 1 per turn; a medikit stimulant removes 4. A stun baton deals 0–130.

**Medikit** (Memory): heals one wound and a little health on a chosen body part, or gives a stimulant or painkiller, each with limited doses.

**Recovery** (Our call): days in hospital = health lost × a random 0.5–1.5.

## Weapons and equipment

Each cell shows accuracy % / TU %. Conventional and laser values are Checked against the [weapons field manual](https://temp.ufopaedia.org/Field_Manual:_Weapons), except aimed TU: every aimed figure here is 90% of the original, rounded down (Our call).

| Weapon | Power | Snap | Aimed | Auto | Ammo |
| --- | --- | --- | --- | --- | --- |
| Pistol | 26 | 60 / 18 | 78 / 27 | – | 12 |
| Rifle | 30 | 60 / 25 | 110 / 72 | 35 / 35 | 20 |
| Heavy cannon | 56 AP, 52 HE, 60 fire | 60 / 33 | 90 / 72 | – | 6 |
| Auto cannon | 42 AP, 44 HE, 48 fire | 56 / 33 | 82 / 72 | 32 / 40 | 14 |
| Rocket launcher | 75 or 100 HE, 90 fire | 55 / 45 | 115 / 67 | – | 1 |
| Laser pistol | 46 | 40 / 20 | 68 / 49 | 28 / 25 | Unlimited |
| Laser rifle | 60 | 65 / 25 | 100 / 45 | 46 / 34 | Unlimited |
| Heavy laser | 85 | 50 / 33 | 84 / 67 | – | Unlimited |

**Alien-tech tier:**

| Weapon | Power | Snap | Aimed | Auto | Status |
| --- | --- | --- | --- | --- | --- |
| Plasma pistol | 52 | 65 / 30 | 85 / 54 | 50 / 30 | Checked, [plasma pistol](https://www.ufopaedia.org/index.php/Plasma_Pistol); 26 shots |
| Plasma rifle | 80 | 86 / 30 | 100 / 54 | 55 / 36 | Memory |
| Heavy plasma | 115 | 75 / 30 | 110 / 54 | 50 / 35 | Memory |

**Other equipment** (Memory): hand grenade (50 HE), proximity grenade (70 HE), demolition charge (110 HE), smoke grenade, flare, stun baton, medikit, motion scanner, psi scanner, psi amplifier, guided missile launcher, stun launcher, combat drone.

**To define** (Our call): item weight, grid size, price and reload TU. Suggested reload cost: 15 TU.

### M3: inventory

- Weights and move costs are Checked ([item weight](https://www.ufopaedia.org/index.php/Item_Weight), [inventory TU table](https://temp.ufopaedia.org/Inventory_TU_Table)). Slot and item sizes are Memory.
- Carrying more than Strength scales TU by Strength / weight (Checked, [time units](https://www.ufopaedia.org/index.php/Time_Units)). Strength 20-40 is Memory.
- Reload is 15 TU (Checked); what is left in the old clip is kept (Our call).
- A two-handed weapon with the other hand full has 80% accuracy (Checked).
- A squad with no ammunition can abort the mission, which counts as a defeat (Our call).
- Using an item from the pack or belt (medikit, stun rod, scanner, probe, psi amp) costs the move to a hand plus the action, and the item goes back afterwards at no extra cost (Our call). If the action fails, nothing is spent.

### M3: grenades and destruction

- Grenade: power 50, priming 50% and throwing 25% of TU (Checked, [grenade](https://www.ufopaedia.org/index.php/Grenade)). Blast falls 10 per tile and rolls 50-150% (Checked).
- A primed grenade goes off at the end of this turn or of the next side's turn, once on the ground.
- Throw range (2 x Strength / weight, at most 18), scatter and arc are Our call.
- Terrain hardness: wall 20, door 15, brush 8 (Our call). Broken walls leave rubble. Floors do not break yet.

### M3: smoke and fire

- A smoke grenade fills radius 3 for 15-20 rounds, puts out ground fire and hides what lies beyond about 4 smoke tiles (radius and sight limit Our call). Bullets pass.
- A blast sets each flammable tile alight with 10% chance. Fire lasts 2-5 rounds, spreads to each neighbour with 10% chance and does 5-10 damage a round (Our call).

### M3: wounds, stun, medikit and panic

- A hit of 1–10 damage gives 9% per point of 1–3 fatal wounds; 11 or more always does. Each wound drains 1 health per turn.
- Each head or arm wound takes 0.1 off accuracy. Leg and torso wounds only bleed. Accuracy never drops below 0.1 of normal (Our call).
- A unit is out when stun reaches health. It drops what it carries and gets up once stun fades below health, unless someone stands on the tile. Knocked-out aliens count towards victory.
- Smoke gives soldiers 1–3 stun when their side's turn comes round. Aliens take none.
- Medikit (Checked, [Medi-Kit](https://www.ufopaedia.org/index.php/Medi-Kit_(EU))): 10 TU per use, 10 doses of each. Heal closes a wound and gives 3 health; stimulant removes 4 stun and gives 10 energy; painkiller restores morale up to the health lost. Our call: it works on yourself or anyone next to you, and heal picks the wound (aim first).
- Stun rod: 0–130 stun, 30% of TU (Memory for the cost), only against an adjacent enemy.
- Morale: a death costs comrades (110 − bravery) ÷ 5. An enemy death gives 10, and 20 more to the killer (Memory).
- Panic is checked for each side as its turn starts: freeze, flee up to 6 tiles, or fire wildly. The unit loses the turn and regains 15 morale.

### M3: night and flares

- Day or night is chosen on the title screen.
- At night soldiers see 9 tiles (Memory) and aliens 20. Anything lit is seen at up to 20.
- A flare (weight 3, Checked) is thrown without priming and lights 5 tiles around it for the rest of the mission. Fire lights 3 tiles (both radii Our call).

### M3: alien behaviour (all Our call)

- From turn 3 an alien throws its grenade (50 HE) when two or more soldiers it sees stand within 2 tiles and no alien is in the blast.
- After shooting it moves out of sight if it can. It steps out of fire.
- At half health or less it stops advancing until the hunt starts (turn 8).
- It ends its turn facing the nearest soldier it knows of.

## Morale and psionics

**Morale** (Checked, [morale](https://www.ufopaedia.org/index.php/Morale)): starts at 100 each mission and stays within 0–100.

- Below 50, the chance of losing control each turn is 100 − 2 × morale.
- The result is freeze, flee or berserk, equally likely. The unit loses its turn and regains 15 morale.
- Death of a comrade costs (110 − bravery) ÷ 5, adjusted by officer leadership and the rank of the dead.
- Wounds cost (110 − bravery) × health lost ÷ 100.
- An alien death gives the squad 10 and the killer 20 more.

| Rank | Leadership bonus | Loss multiplier if killed |
| --- | --- | --- |
| Sergeant | 10% | 1.2 |
| Captain | 15% | 1.3 |
| Colonel | 25% | 1.5 |
| Commander | 50% | 1.75 |

**Psionics** (Checked, [psionics](https://www.ufopaedia.org/index.php/Psionics)):

```latex
\text{Attack} = \frac{S \times K}{50} - \frac{d}{2} + \text{rand}(0,55)
```

```latex
\text{Defence} = S_t + \frac{K_t}{5} + D
```

S is psi strength, K psi skill, d distance in tiles; the t values belong to the target. D is 30 for mind control and 10 for panic. The attack works if it beats the defence. Panic removes 110 − bravery morale. Soldiers need at least a month in the psi lab before using a psi amplifier.

Psi TU cost (Memory): 25% of maximum per attempt.

## Battlefield

**Explosions** (Checked, [explosions](https://www.ufopaedia.org/index.php/Explosions)):

- Average unit damage falls by 10 per tile from the centre; minimum by 5, maximum by 15.
- A power 50 grenade does 25–75 at the centre and reaches 5 tiles.
- Strong walls stop the blast. Blasts stay on one level.
- Ordinary blasts rarely start fires; incendiaries do.

**Smoke** (Checked, [smoke](https://www.ufopaedia.org/index.php/Smoke)):

- A smoke grenade cloud clears in about 15–20 turns and does not spread upward.
- It limits sight to a few tiles for both sides.
- Unarmoured humans ending a turn in it take 1–3 stun. Aliens take none.
- It puts out ground fire but not a burning unit.

**Fire** (Our call): a burning tile lasts 2–5 turns, may spread to flammable neighbours, damages units without fire immunity and blocks sight like light smoke.

**Light** (Our call): flares and fires light a small radius at night.

### M4: generated maps (all Our call)

- A map is a grid of hand-made 10×10 blocks (`data/blocks.json`), 40×40 tiles, turned at random.
- The transport is at the south edge with 8 soldiers. The alien craft is in the north half.
- Half the aliens start in their craft, the rest around the map. They go hunting from turn 12.
- The same seed gives the same map.

- Landed craft come in three sizes (scout, harvester, destroyer); larger ones carry more aliens.
- A crashed craft has a torn hull, debris and fires. Fewer aliens survive, and those in the craft are hurt by up to 40%.

### M4: alien species (all Our call)

| Species | TU | Health | Armour front/side/rear | Fights with |
| --- | --- | --- | --- | --- |
| Wisp | 55 | 30 | 4/3/2 | Plasma pistol, grenade |
| Carapace | 60 | 70 | 14/10/8 | Plasma pistol |
| Skitter | 90 | 45 | 8/6/4 | Claws (50, 50–150%), 25% of TU a strike |

- One species leads each mission and makes up about 70% of the crew.
- Skitters run at the nearest soldier they know of and do not implant victims yet.

### M4: terror missions (our call unless stated)

- A town map with 8–12 civilians. Aliens attack them when no soldier is in sight.
- Civilians flee from aliens within 8 tiles and otherwise drift. They never fight and soldiers never react-fire at them; stray shots and blasts can still hit them.
- Victory needs every alien neutralised. The result screen counts the civilians saved.
- A civilian death does not shake the squad. Scoring comes with the campaign.

## Aliens and missions

**Alien species** (Our call, names are working titles):

| Species | Role | TU | Health | Armour | Special |
| --- | --- | --- | --- | --- | --- |
| Wisp | Basic infantry, leaders use psi | 55 | 30 | Low | Mind attacks |
| Carapace | Heavy trooper | 60 | 90 | High | Ignores morale loss easily |
| Skitter | Fast melee | 90 | 45 | Medium | Implants victims |
| Drifter | Flying support | 65 | 40 | Medium | Levitates |
| Husk | Slow terror unit | 40 | 120 | Medium | Regenerates, weak to fire |

Each species has ranks: soldier, medic, navigator, engineer, leader, commander. Captured ranks unlock research.

**Missions** (Memory unless stated):

| Mission | Win by |
| --- | --- |
| Crashed craft | Neutralise all aliens |
| Landed craft | Neutralise all aliens |
| Terror attack | Neutralise all aliens, save civilians |
| Alien base | Destroy the command room or all aliens |
| Base defence | Hold your own base |
| Final assault | Destroy the alien command core |

Terror sites hold up to 16 civilians. You can abort by returning to the transport; anyone left outside is lost. [Terror missions](https://www.ufopaedia.org/index.php/Terror_Mission) (Checked for civilians and abort).

**Alien AI** (Our call): patrol, ambush, attack and retreat states; it uses only what aliens have seen or heard.

## Bases, research and manufacturing

A base is a 6×6 grid (Memory), up to 8 bases (Memory). New facilities must touch an existing one (Memory). Build costs, times and upkeep are in the build plan and on [base facilities](https://www.ufopaedia.org/index.php/Base_Facilities) (Checked).

| Personnel (Memory unless stated) | Hire ($) | Per month ($) |
| --- | --- | --- |
| Soldier | 40,000 | 20,000 |
| Scientist | 60,000 | 30,000 |
| Engineer | 50,000 (Checked) | 25,000 |

**Research** (Checked, [research](https://www.ufopaedia.org/index.php/Research)): a lab holds 50 scientists, a project takes up to 255, and each project’s cost varies by ±50% when started. Our call: one scientist gives one point per day.

**Manufacturing** (Checked, [manufacturing](https://www.ufopaedia.org/index.php/Manufacturing)): a workshop has 50 space, shared by the item and its engineers. Money and materials are taken when a unit starts; production stops when they run out.

**Research tree** (Our call on names): the shape of the original tree under our own names. The full tree is below.

### In the game now (M5)

The numbers are in `data/campaign.json`.

**Base.** One base on a 6×6 grid, starting with the lift, living quarters, laboratory, workshop, stores, hangar and small radar. Everything must stay linked to the lift. Living quarters and stores hold 50 (Checked, [living quarters](https://www.ufopaedia.org/index.php/Living_Quarters), [stores](https://www.ufopaedia.org/index.php/General_Stores)). A second hangar holds the transport. Containment holds captured aliens (from M7).

**Start** (Our call): $3,000,000, 10 soldiers, 15 scientists, 10 engineers, one interceptor and one transport.

**Research** (scientist-days, Checked, [research details](https://new.ufopaedia.org/Research_Technical_Details)): laser weapons 50, laser pistol 100, laser rifle 300, alien alloys 400, personal armour 180, plasma pistol 600, plasma clip 400, alien grenade 200. Captured weapons cannot be used until researched.

**Buying and selling** (Checked, [buying](https://temp.ufopaedia.org/Buying)); personnel arrive in 3 days, goods in 1. How much room each item takes is our call.

**Manufacture** (Checked, [profitability](https://temp.ufopaedia.org/Manufacturing_Profitability)): laser pistol $8,000 and 300 engineer-hours, laser rifle $20,000 and 400, personal armour $22,000, 800 hours and 4 alien alloys (the count is Memory). Engineers work around the clock.

**Laser weapons** (Memory): pistol power 46, rifle 60, no ammunition.

**Armour** (Memory): soldiers without armour 12 front, 8 sides, 5 rear; personal armour 50, 40, 30.

**Sites** (Our call): a won mission brings home what lies on the field and alien alloys from the craft. Wounds keep a soldier out for half the lost health in days, plus 5 per fatal wound.

**Losing** (Our call, after the original): debt over $1,000,000 at two month ends in a row, or a score of −500 or worse two months in a row.

## World map, radar and interception

### In the game now (M6)

The numbers are in `data/world.json`; the coastlines in `data/coast.json` are drawn by hand for this game.

- **Funding** (Checked, [country funding](https://www.ufopaedia.org/index.php/Country_Funding)): 16 countries, starting amounts rolled within the listed ranges, raised or cut 5–20%. The thresholds for a country's mood are our call.
- **Radar** (Checked): small 1,500 miles at 10%, large 2,250 at 20%, every half hour; your craft see 600.
- **Craft:** interceptor speed 2,100, hull 100, $600,000 to buy and per month (Checked, [interceptor](https://www.ufopaedia.org/index.php/Interceptor)). Transport speed 760, 14 seats, $500,000 (Memory). Repair 1% an hour (Checked); refuel 6 and rearm 4 hours (Our call). Fuel range is not modelled.
- **Weapons** (Checked, [craft weapons](https://www.ufopaedia.org/index.php/Craft_Weapons)): damage, range, accuracy and shots. Reload timing is simplified, and ammunition is free (Our call).
- **UFOs** (Our call, mapped from [the UFO table](https://www.ufopaedia.org/index.php/UFOs)): scout as Small Scout, harvester as Large Scout, destroyer in between Large Scout and Abductor.
- **Air combat** (Our call, after the original): more than half damage brings a UFO down, full damage destroys it; one that falls into the sea leaves nothing.
- **UFO traffic** (Our call): about one every other day, half of it near your base; reconnaissance, harvesting (often lands) and terror attacks.


**Detection** (Checked, [UFO detection](https://www.ufopaedia.org/index.php/UFO_Detection)): checks run every 30 game minutes.

| Sensor | Range (nautical miles) | Chance per check |
| --- | --- | --- |
| Small radar | 1,500 | 10% |
| Large radar | 2,250 | 20% |
| Signal decoder | 2,400 | 100% |
| Your craft | 600 | 100% |

Small and large radar at one base add to 30% within 1,500. Duplicates add nothing.

**Interception** (Checked, [air combat](https://www.ufopaedia.org/index.php/Air_Combat_Mechanics)):

- The combat window opens at 75 km. Modes are aggressive, standard, cautious, standoff and break off.
- Missiles fire about 1.5× slower on standard and 2× slower on cautious. Cannons do not change.
- Your weapons deal 50–100% of listed damage; enemy weapons 0–100%.
- Enemy accuracy is 60%. Yours is weapon accuracy × (1 + 3 ÷ target size) ÷ 2.

**Craft** (Our call): a starting interceptor and troop transport (14 seats), then faster alien-tech craft. Fuel, repair and rearm take time. A craft at home can be sold for nothing, which ends its monthly fee (Checked, [buying](https://temp.ufopaedia.org/Buying)); where its weapons and crew go is our call.

## Funding, score, winning and losing

**Funding** (Checked, [country funding](https://www.ufopaedia.org/index.php/Country_Funding)): each month a satisfied country holds its payment; a happy one raises it 5–20% and an unhappy one cuts it 5–20%. A country that signs a pact with the aliens pays nothing from then on.

**Score** (Checked, [scoring](https://www.ufopaedia.org/index.php/Scoring)):

| Event | Points |
| --- | --- |
| Monthly bonus, from month 2 | +400 |
| Enemy craft destroyed | +100 to +1,400 by size; half if only downed |
| Own craft lost | −200 to −400 |
| Civilian saved | +30 |
| Civilian killed by aliens / by you | −30 / −50 |
| Alien base destroyed | +500 |
| Basic alien killed / captured | 10 / 20 |

Mission rating: Excellent 501+, Good 201–500, OK 1–200, Poor −199 to 0, Terrible −200 or less.

**Win:** complete the final assault.

**Lose:**

- Debt over $1 million at month end on a second warning.
- Two bad months in a row; the limit runs from −900 (easiest) to −500 (hardest).
- All bases lost.
- The final assault fails.

## Open points

The ruleset is enough to build M1 and most of M2. These points need checking or a decision before the milestone shown.

| Open point | Needed by |
| --- | --- |
| Recruit ranges and stat caps | M2 |
| Auto fire and plasma mode values | M2 |
| Item weights, inventory slot costs, reload cost | M3 |
| Medikit, fire and light details | M3 |
| Alien stats by rank and difficulty | M4 |
| Personnel costs, facility capacities, item prices, research costs | M5 |
| Craft, craft weapons and UFO stats | M6 |
| Alien campaign timing and difficulty levels | M7 |

Two Ufopaedia pages failed to load (the main weapons list and wound recovery), and several others are brief or marked incomplete. A further check against a second source, such as the open-source [OpenXcom](https://openxcom.org) rules, would settle most Memory items.

### In the game now (M7)

Everything here is our call unless marked. The numbers are in `data/campaign.json`, `combat.json` and `units.json`.

- **Difficulty:** five levels, chosen at New campaign. They change the number of aliens (-1 to +3), their firing and reaction skill (85% to 130%) and the monthly score that loses the campaign if reached twice running (-900 to -500). The default, Experienced, now uses -800; earlier builds used -500.
- **Escalation:** one extra alien every 2 months (at most 3). Leaders appear from the second month. From the third, alien bases can be founded and your base can be attacked.
- **Alien bases:** at most 2. They cost score every day until destroyed; radar-equipped craft and daily chance reveal them.
- **Base defence:** fought at your base with no retreat. Losing it ends the campaign.
- **Countries** (Memory): a badly infiltrated country can sign its own pact and stop paying.
- **Psionics** (Memory formula, simplified): attack = skill x strength / 50, against the target's strength + skill / 5, less distance, plus a random roll. Fear drains morale. Control makes the target shoot at its own side if it can, and it loses its next turn. An attack costs 25% of TU. Soldiers gain skill monthly in the psi lab.
- **Captives:** stunned aliens are kept if containment has room. A captive leader unlocks psionics; a captive commander unlocks the alien command research.
- **Final mission:** after the alien command research, launched from the world map. Winning it wins the campaign; losing it ends it.
- **Old saves** load; their soldiers are given a mind strength on loading.

## The full research tree

The numbers are in `data/campaign.json`, `items.json`, `weapons.json`, `units.json`, `combat.json` and `world.json`. It has the shape of the 1994 tree with our own names. This section replaces the older research, manufacturing and base defence lines above where they differ.

**Lines:** lasers (up to the laser cannon and laser battery); plasma weapons, clips, cannon and battery; grenade, mind probe, stun launcher and shells; guided launcher and bombs; sunfire torpedo and battery; alien alloys, umbrite, reactor and flight core; personal, powered and flight armour; Shrike, Petrel and Albatross aircraft, gravity shield; psionics, psi amplifier, mind screen; deep-signal decoder; the three steps to the final mission.

### Checked

Confirmed on Ufopaedia pages during this work:

- Research days for the laser line.
- Weapon figures for the heavy laser, plasma rifle, heavy plasma, stun launcher and guided launcher.
- Armour values.
- Manufacturing money costs and sale prices.
- Speed, damage, weapon pods and seats of the three new aircraft; craft weapon figures.
- Plasma hovertank: TU 100, health 90, armour 130, damage 110, $850,000, 1,200 engineer-hours, 30 umbrite and 5 alloys.
- Cannon tank: TU 70, health 90, armour 90/75/60, $420,000, damage 60.
- Base facility costs, building days and upkeep.

### Memory

Believed to match the original, not confirmed:

- Most research days outside the laser line.
- Most engineer-hours and materials.
- Strength and hit chance of the base defences.
- Rocket tank, laser tank and fusion hovertank figures.
- How much a shot-down craft yields.
- Fuel used per sortie.
- Alien navigator figures.

### Our call

- A vehicle takes 2 of the 8 places, and at most 2 go. It fills one tile.
- A guided bomb finds its own way round walls; there are no waypoints to set.
- Aliens do not fire stun or guided launchers; these come from shot-down craft.
- Aliens carry rifles from the first month and heavy plasma from the third.
- The medical kit can still be bought.
- Psionic attacks need a psi amplifier in hand. Vehicles cannot be affected.
- The final mission needs the Albatross and 15 umbrite.

**Ranks** (Our call): everyone starts as a private. 2, 4, 8 and 16 alien kills over a career make a corporal, sergeant, master sergeant and major; each promotion adds 1-3 to one stat at random. A soldier who comes home after losing health gets the Purple Heart, once.

**Melee against armour** (Our call): a claw or bite always gets something through a suit: at random 1% up to 10% of the blow (at least 1 health) through personal armour, up to 5% through the power and flight suits.
