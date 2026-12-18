# Dynamic Drop Chances

**Version:** 0.4.1

## Summary

Bad luck does not last forever: the longer a rare drop takes, the more likely it gets. Enemy and dungeon drops,
skilling drops (nests, geodes, fishing specials, pickpocket rares, Heists) and the contents of geodes, nests and
chests. Skill pets get likelier as XP grows. Port of Isaac Oldwood's mod.

## Description

Bad luck does not last forever: the more kills, actions or openings a rare drop takes, the more likely it gets.

Ported from [Dynamic Drop Chances](https://mod.io/g/melvoridle/m/dynamic-drop-chances) for Melvor Idle by Isaac
Oldwood, rewritten in C# for Melvor Idle 2.

**What it changes**

- **Enemy drops:** a drop whose chance per kill is at most 1% (you can change this limit) gets its weight multiplied
  by *kills × its chance*, rounded up. A 1 in 1,000 drop becomes twice as likely after 1,000 kills, three times
  after 2,000, up to ×5. By default only until the item is found for the first time. The raised drop takes its share
  from the common drops; a rare drop never ends up below the game's chance.
- **Dungeon rewards** (Wurm Hunt, Shiftsand Ruins, Glowsquid Caverns): the same, counted in completions.
- **Skilling drops**, each skill with its own switch:
  - Woodcutting: bird, eagle and drake nests, tree seeds;
  - Fishing: special items (chests, rings, glowstones, coral...);
  - Mining: geodes;
  - Firemaking: cinders;
  - Thieving: each target's rare drops, and Heist drops (silver keys, staves, Winged Boots, Aphiros Medallion...);
  - Hunting: torag cores, belra crystals.
- **Opening containers:** geodes, nests, chests and every other item opened in the bank, counted with the game's own
  "Times Opened".
- **Skill pets:** the chance doubles each time the skill's XP passes the pet's scale factor again (×2, ×3...).
- **Loot chance:** an optional multiplier for each drop table's chance to give anything.

The game's own "view drops" windows show the new chances, and a short message appears when a drop's chance goes up.
Settings are in the game's **Mods** menu (F1) → **Dynamic drop chances**, with the list of drops currently raised.

**Installation**

1. Install [Melvor Mod Loader](https://www.nexusmods.com/melvoridle2/mods/2).
2. With the game closed, extract the zip into the game folder (in Steam: right-click Melvor Idle 2, then Manage, then
   Browse local files). It puts `DynamicDropChance.dll` in `mods\DynamicDropChance\`.
3. In the game, open a character, then **Mods** (top bar, or F1) → **Dynamic drop chances**.

**Uninstall:** delete `mods\DynamicDropChance\`. Drop chances go back to the game's.

Tested with Melvor Mod Loader 0.3.0 and game v0.11.8. Source code:
[GitHub](https://github.com/OlivierR68/melvor-idle-2-mods/tree/main/mods/DynamicDropChance).

## Requirements

- Melvor Mod Loader

## File description

Dynamic Drop Chances 0.4.1. Extract into the Melvor Idle 2 game folder (it holds
`mods\DynamicDropChance\DynamicDropChance.dll`).

## Changelog

**0.4.1**

- Window: the skill icon is the same size as the item's, with space between the icons and the text.

**0.4.0**

- A rare drop never ends up below the game's chance when others in its table are raised: only common drops give up
  their share.
- The window lists only drops raised above the game's chance, each with its skill's icon; pets in percent per XP.

**0.3.3**

- The skills' Master Pets keep the game's chance until the game finishes them.

**0.3.2**

- The skills' Master Pets are left out of the window's pet list for now.
