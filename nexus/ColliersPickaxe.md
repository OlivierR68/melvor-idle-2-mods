# Collier's Pickaxe

**Version:** 0.1.4

## Summary

A new Mining tool, like the game's special pickaxes: +1 Coal each time a rock breaks, +2 once repaired at Smithing
72. Found damaged in Geodes, about as rare as the Gold Nugget.

## Description

A new Mining tool, the **Collier's Pickaxe**. It works like the game's other special pickaxes (Stoner's, Essence
Imbued, Gemstone, Infernal): you find it damaged and repair it in Smithing.

| Item | Effect |
| --- | --- |
| Collier's Pickaxe (Damaged) | +1 Coal each time a rock breaks |
| Collier's Pickaxe | +2 Coal each time a rock breaks |

Put it in the toolbelt's Mining Tool slot. The coal comes when a rock breaks (or shatters), not on every hit.

- **Where to find it:** in the Geode's contents, at 9 in 943 (about 0.95%), between the Essence Imbued Pickaxe
  (0.85%) and the Stoner's Pickaxe (2.12%), just below the Gold Nugget (1.06%). Geodes come from Mining, from the
  Stone Mason in Thieving and from some enemies.
- **Repairing it:** Smithing level 72, Special / Unique → Mining Tools: 1 Collier's Pickaxe (Damaged) + 1,000 Coal +
  100 Runite Bars, for 5,000 Smithing XP.
- The game's own windows show it like any other item: the Geode's drop table, the bank, the completion log and the
  Smithing list.

**Installation**

1. Install [Melvor Mod Loader](https://www.nexusmods.com/melvoridle2/mods/2).
2. With the game closed, extract the zip into the game folder (in Steam: right-click Melvor Idle 2, then Manage, then
   Browse local files). It puts `ColliersPickaxe.dll` and its two pictures in `mods\ColliersPickaxe\`.
3. Start the game. The pickaxe is there for every character. The mod has no window.

**Before removing the mod:** without it the game does not know the Collier's Pickaxe, so **both pickaxes are gone
after the next save**. Sell them first if you want something for them. Then close the game and delete
`mods\ColliersPickaxe\`. If the game had crashed instead of closing, also delete
`%APPDATA%\Games By Malcs\Melvor Idle 2\local_data\MelvorBase.json`.

**How it works:** the mod loader cannot add items, so at each start the mod copies the game's base data, adds the two
items, the Smithing recipe and the Geode entry, and has the game load that copy. It is made again from the game's
data at every start (so it follows game updates) and deleted when the game closes.

Tested with Melvor Mod Loader 0.3.0 and game v0.11.8. Source code:
[GitHub](https://github.com/OlivierR68/melvor-idle-2-mods/tree/main/mods/ColliersPickaxe).

## Requirements

- Melvor Mod Loader

## File description

Collier's Pickaxe 0.1.4. Extract into the Melvor Idle 2 game folder (it holds `mods\ColliersPickaxe\`).

## Changelog

**0.1.4**

- Current version. Earlier changes are in the repository's history.
