# Collier's Pickaxe for Melvor Idle 2

A [Melvor Mod Loader](https://github.com/falorfrozen-cmd/MelvorModLoader) mod for Melvor Idle 2 that adds a new
Mining tool, the Collier's Pickaxe. It works like the game's other special pickaxes (Stoner's, Essence Imbued,
Gemstone, Infernal): you find it damaged and repair it in Smithing.

Tested with loader 0.3.0 and game v0.11.8.

## What it does

| Item | Effect |
| --- | --- |
| Collier's Pickaxe (Damaged) | +1 Coal each time a rock breaks |
| Collier's Pickaxe | +2 Coal each time a rock breaks |

Put it in the toolbelt's Mining Tool slot. The coal comes when a rock breaks (or shatters), not on every hit. The
item's Bonuses show it like the game's own pickaxes do: "+1 Coal per Rock Break in Mining".

- **Where to find it.** It is in the Geode's contents, at 9 in 943 (about 0.95%). That is between the Essence Imbued Pickaxe
  (0.85%) and the Stoner's Pickaxe (2.12%), just below the Gold Nugget (1.06%). Geodes come from Mining, from the Stone Mason in
  Thieving and from some enemies.
- **Repairing it.** Smithing level 72, Special / Unique → Mining Tools, right after the Stoner's Pickaxe:
  1 Collier's Pickaxe (Damaged) + 1,000 Coal + 100 Runite Bars, for 5,000 Smithing XP.
- The game's own windows show it like any other item: the Geode's drop table, the bank, the completion log and the
  Smithing list.

## Install

1. Install [Melvor Mod Loader](https://github.com/falorfrozen-cmd/MelvorModLoader).
2. Extract `releases/ColliersPickaxe-<version>.zip` (from this repository, or Nexus Mods) into the game folder (in
   Steam: right-click Melvor Idle 2, then Manage, then Browse local files): it puts `ColliersPickaxe.dll` and the two
   pictures in `mods\ColliersPickaxe\`. Or build it yourself (below).
3. Start the game. The pickaxe is there for every character. The mod has no window.

## Removing the mod

Your save keeps items by their id. Without the mod, the game does not know the Collier's Pickaxe: it skips it when it
loads the save, and **both pickaxes are gone after the next save**. Sell them or keep the mod if you want them.

To remove it, close the game, then delete `mods\ColliersPickaxe\`. The mod deletes its data file each time the game
closes, so the next start uses the game's own data. If the game crashed instead of closing, delete
`%APPDATA%\Games By Malcs\Melvor Idle 2\local_data\MelvorBase.json` too.

## Build

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download). Close the game first, then run this from `mods/ColliersPickaxe`:

```
dotnet build src/ColliersPickaxe -c Release
```

The build writes the mod straight into the game folder: `mods\ColliersPickaxe\ColliersPickaxe.dll`, with
`ColliersPickaxe.png` and `ColliersPickaxeDamaged.png` from `assets/`. If the game is in another Steam library, add
`-p:GameDir="D:\SteamLibrary\steamapps\common\Melvor Idle 2"`.

To run the tests (they cover the changes to the game's data and do not need the game installed):

```
dotnet test tests/ColliersPickaxe.Tests
```

## How it works

Melvor Mod Loader cannot add items. The game has a debug setting, `LoadLocalDataPackages`, that makes it load its
base data (`MelvorBase.json`) from `%APPDATA%\Games By Malcs\Melvor Idle 2\local_data\` instead of from the game files.
At each start, the mod reads the game's own `MelvorBase.json` and adds the two items (copies of the Stoner's Pickaxe
items), the Smithing recipe and the Geode entry. It writes the result there and turns the setting on. The game then
loads the pickaxe like any of its own items, before your save is read. The file is made again from the game's data at
every start, so it follows game updates, and it is deleted when the game closes.

The coal bonus line is a Mining bonus of +1 (or +2) base product quantity for Yew Logs, which no rock gives, so it
changes nothing by itself. The mod adds a text for that bonus, "+1 Coal per Rock Break in Mining", since the game
picks a bonus's text by its stat and context.

Once a character is open, the mod shows its own pictures in place of the Stoner's ones, and adds the coal to the bank
when a rock breaks with either pickaxe equipped.

Limits:
- The item text is in English only.
- The coal does not count in the Mining statistics.
- Offline progress may give no coal: the mod only counts breaks once the character is open.
- The local data setting is a debug option of the game. An update could change it.
