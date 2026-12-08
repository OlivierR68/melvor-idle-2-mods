# Dynamic Drop Chances for Melvor Idle 2

A [Melvor Mod Loader](https://github.com/falorfrozen-cmd/MelvorModLoader) mod for Melvor Idle 2, ported from
[Dynamic Drop Chances](https://mod.io/g/melvoridle/m/dynamic-drop-chances) for Melvor Idle by Isaac Oldwood
([source](https://github.com/IsaacOldwood/melvor-idle-mods/tree/main/dynamic-drop-chance)). It rewrites the original
JavaScript as C# for Melvor Idle 2's engine.

Bad luck does not last forever: the more kills, actions or openings a rare drop takes, the more likely it gets.

Tested with loader 0.3.0 and game v0.11.8.

## What it does

- **Enemy drops.** A drop whose chance per kill is at most 1% (you can change this limit) gets its weight in the
  drop table multiplied by *kills × its chance*, rounded up. Example: a 1 in 1,000 drop becomes twice as likely
  after 1,000 kills and three times as likely after 2,000, up to a maximum of ×5. By default this applies only until
  the item is found for the first time. After that, the drop goes back to its usual chance.
  The table's own chance does not change, so a raised drop takes its share from the others: the common drops give it
  up, but a rare drop never ends up below the game's chance. A rare drop raised less than the others in its table is
  raised just enough to keep its chance. In a table of rare drops only (a pickpocket's rare drops), raising one could
  only lower another, so with "Raise only drops not found yet" off and every drop due, nothing there moves.
- **Dungeon rewards.** The same rule applies to dungeon reward tables (Wurm Hunt, Shiftsand Ruins, Glowsquid Caverns),
  counted in completions.
- **Skilling drops.** The same rule applies to the skills' rare extra items, counted in that skill's tries. A drop
  rolled on its own (a bird nest per hit) gets its chance multiplied; a pickpocket's or a Heist's drop gets its weight
  multiplied, like an enemy drop. Each skill has its own switch, all on by default:

  | Skill | Rare drops | Counted in |
  | --- | --- | --- |
  | Woodcutting | bird, eagle and drake nests, tree seeds | Woodcutting hits (nests), trees cut (seeds) |
  | Fishing | special items (chests, rings, glowstones, coral...) | catches |
  | Mining | geodes | rocks hit |
  | Firemaking | cinders | fires lit |
  | Thieving | each target's rare drops | successful pickpockets of that target |
  | Thieving (Heists) | common drops (silver keys, staves...), completion drops (Winged Boots, Aphiros Medallion...) | successful steps of that Heist (common), Heists completed (completion) |
  | Hunting | torag cores, belra crystals | catches of that animal |

  The game counts Woodcutting, Fishing, Mining and Firemaking for the whole skill, not per tree, fishing spot, rock or
  log, so those drops use the skill's total. The game does not count Heists completed either: the mod takes that
  Heist's successful steps divided by its stages, rounded down (a skipped stage makes it count a little less than
  were done, never more). Agility marks and Astrology's events are never rare enough (or are not
  item drops), so they are left alone.
- **Opening containers.** Geodes, nests, chests and every other item you open in the bank: a rare item in its
  contents gets likelier with the number of times you have opened that container (the game's own "Times Opened"
  count, kept in your save). A stack opened at once is rolled with the chances from before; the next opening uses the
  new ones. This one has its own switch too.
- **Skill pets.** Melvor Idle 2's pets come from skill XP: the chance per action is *XP gained / scale factor*, and
  the scale factor is about the XP needed for level 99. The pet's chance doubles each time the skill's XP passes that
  amount again: ×2 past 1× the scale factor, ×3 past 2×, and so on. In the original mod, dungeon and slayer area
  pets get likelier with clears in the same way. Melvor Idle 2 does not have those pets yet.
- **Loot chance.** An optional multiplier for each drop table's chance to give anything (up to 100%).
- The mod changes the game's own drop tables, so the game's "view drops" windows show the new chances.
- A short message at the top of the screen when a drop's chance goes up. The original mod showed a game
  notification for this.

The original mod's stronghold gem setting is not ported because Melvor Idle 2 has no strongholds yet.

## Install

1. Install [Melvor Mod Loader](https://github.com/falorfrozen-cmd/MelvorModLoader).
2. Extract `releases/DynamicDropChance-<version>.zip` (from this repository, or Nexus Mods) into the game folder (in Steam: right-click Melvor Idle 2, then Manage, then Browse local files): it
   puts `DynamicDropChance.dll` in `mods\DynamicDropChance\`. Or build it yourself (below).
3. In the game, open a character, then **Mods** (top bar, or F1) → **Dynamic drop chances**.

## Build

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download). Close the game first, then run this from `mods/DynamicDropChance`:

```
dotnet build src/DynamicDropChance -c Release
```

The build writes the mod straight into the game folder: `mods\DynamicDropChance\DynamicDropChance.dll`. If the game is
in another Steam library, add
`-p:GameDir="D:\SteamLibrary\steamapps\common\Melvor Idle 2"`.

To run the tests (they cover the drop and pet calculations and do not need the game installed):

```
dotnet test tests/DynamicDropChance.Tests
```

## The window

- **Left: settings.** They take effect as soon as you change them.
  - Raise only drops not found yet (on by default)
  - Raise drops rarer than (%) (default 1%)
  - Maximum multiplier (default 5)
  - Loot chance multiplier (default 1)
  - Custom multiplier (default 1): applied after the maximum
  - Dungeon reward tables too (on by default)
  - Message when a drop's chance goes up (on by default)
  - Skills and containers, in one column: one check each for Opening (geodes, nests, chests), Woodcutting, Fishing,
    Mining, Firemaking, Thieving and Hunting, all on by default
  - Pets get likelier with the skill's XP (on by default)
  - Pet multiplier (default 1)
- **Right:** every drop whose chance is raised now, as the game's chance and the current one in percent
  ("Redwood Tree Seed: 0.08% → 0.80%"), with the small icon of its skill (combat for enemies and dungeons, the bank
  for opened containers). Hover a drop to see where it comes from and the count behind it
  (kills, completions, catches, times opened...).
  Below it are the skill pets you have not found yet, with their skill's icon and their chance per XP gained in
  percent; hover one for its skill and XP. The skills' Master Pets are left out
  for now: the game has no artwork or bonus for them yet, so their chance stays as the game has it.

The settings are kept in `mods\DynamicDropChance\dynamicdropchance.json`. The skill switches are its `Skills` list:

```json
"Skills": { "Woodcutting": true, "Fishing": true, "Mining": true, "Firemaking": true, "Thieving": true, "Hunting": true, "Opening": true }
```

## How it works

Melvor Mod Loader has no method patching, so the mod changes the game's data in place. That data is the drop tables'
chances, their items' weights, the skills' extra item chances and the pet triggers' scale factors. After a skill's
chance changes, the mod asks the game to compute that action's stats again, so toolbelt items, upgrades and
astrology still add to the raised chance as usual. The mod keeps the game's first values and
computes every change from them. This means changing a setting, or turning a part off, restores the game's own
numbers exactly. Nothing is written to your save: remove the mod folder, and the next start uses the game's chances.

A drop is updated after each kill of its enemy (or each completion of its dungeon), after each action of its skill
(when the skill gains XP), after each opening of its container, and every drop is updated when a character opens. Pets are updated whenever their skill gains XP.

## Credits

The idea and the rules come from Isaac Oldwood's Dynamic Drop Chances for Melvor Idle. This port is written from
scratch for Melvor Idle 2.
