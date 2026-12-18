# Melvor Idle 2 mods

C# mods for Melvor Idle 2, loaded by [Melvor Mod Loader](https://github.com/falorfrozen-cmd/MelvorModLoader).

| Mod | Version | What it does |
| --- | --- | --- |
| [Bank Swap](mods/BankSwap) | 1.0.0 | Drag a bank item onto another one and the two swap places, like Old School RuneScape and RS3. A Rearrange mode Swap / Insert choice in the bank's Sort Items row goes back to the game's own insert; Alt flips it for one drop. |
| [Collier's Pickaxe](mods/ColliersPickaxe) | 0.1.4 | A new Mining tool: +1 Coal each time a rock breaks (+2 once repaired at Smithing 72). Found damaged in Geodes, about as rare as the Gold Nugget. |
| [Dynamic Drop Chances](mods/DynamicDropChance) | 0.4.1 | The longer a rare drop takes, the more likely it gets: enemy and dungeon drops, skilling drops (nests, geodes, fishing specials, pickpocket rares, Heist drops...) and the contents of geodes, nests and chests. Skill pets get likelier as the skill's XP grows. Ported from Isaac Oldwood's Melvor Idle mod. |
| [Ntfy Me](mods/NtfyMe) | 0.3.0 | Sends a notification to your phone or tablet through [ntfy](https://ntfy.sh) (the public server or your own) when an item drops, the bank reaches or falls to an amount, a skill levels up, a mastery task completes or a Mastery Guild rank is reached. |
| [Todo List](mods/TodoList) | 0.1.1 | Pin recipes with one of the game's goals (Recipe Creations, Products Gained or Owned, Ingredients Spent or Remaining) from a recipe page or any skill's list, and Mastery Guild tasks from their card's pin; a Todo tab right of Guide shows what each still needs from the bank, ingredient by ingredient, and the rough time to gather or make what is missing. |

## Install a mod

1. Install Melvor Mod Loader. Its README covers this.
2. Take the mod's zip from [`releases/`](releases) (or Nexus Mods) and extract it into the game folder (in Steam: right-click Melvor Idle 2, then Manage, then Browse local files),
   with the game closed: it holds `mods\<ModName>\<ModName>.dll`. Or build the mod yourself (below): the build writes it straight
   into the game's `mods\<ModName>\` folder.
3. In the game, open a character, then **Mods** (top bar, or F1) and pick the mod's window.

From a clone of this repository, `install.ps1` does step 2 for every mod at once, and only for the mods whose version
changed: it reads the version of each installed DLL and copies a zip's mod only when it differs. Close the game
first (it locks the mods). Settings files in the game's mod folders are kept.

```
.\install.ps1                  # every mod whose version changed
.\install.ps1 NtfyMe           # only the ones named
.\install.ps1 -Release         # make the zips first (release.ps1), then install
.\install.ps1 -Force           # reinstall even when the version is the same
```

It also warns when the old `mods\DropNotify` is still installed next to Ntfy Me.

## Build

Each mod builds against the game's own DLLs. You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).
Close the game first, since it locks the mod's DLL while it runs.

```
cd mods/NtfyMe
dotnet build -c Release
```

The project files assume the default Steam folder. If the game is in another Steam library, add
`-p:GameDir="D:\SteamLibrary\steamapps\common\Melvor Idle 2"`. Each mod's README has its details.

## Release

The text of each mod's Nexus Mods page (summary, description, requirements, changelog) is in [`nexus/`](nexus).

`release.ps1` makes the zips in `releases/`, ready to upload to Nexus Mods: for each mod it runs its tests (a
failing test stops it), builds it in Release into a temporary folder (so the game can stay open) and writes
`releases/<ModName>-<version>.zip`, replacing that mod's older zip. The version is the project's `<Version>`.

```
.\release.ps1                  # every mod
.\release.ps1 NtfyMe           # only the ones named
.\release.ps1 -GameDir "D:\SteamLibrary\steamapps\common\Melvor Idle 2"
```

If Windows refuses to run scripts: `powershell -ExecutionPolicy Bypass -File .\release.ps1`. Bump `<Version>` in the
mod's project (and in the table above) before a new release, then commit the new zip: `install.ps1` installs a
mod again only when that version changed.

## Preview

`tools/Preview/preview.ps1` shows a mod in the game without restarting it: it builds the mods named into a copy of
the game (`C:\Projets\melvor-idle-2\preview-game`, made on the first run), runs that copy on a hidden Windows
desktop with no sound, opens the most recent character, follows a steps file and writes screenshots. The real game
can stay open.

```
.\tools\Preview\preview.ps1 TodoList -Steps .\tools\Preview\steps\todolist.txt
.\tools\Preview\preview.ps1 TodoList -Character Beryth -Refresh   # -Refresh: copy the game again after an update
```

The copy has its own user folder (`%APPDATA%\Games By Malcs\Melvor Idle 2 Preview`). It reads the saves from Steam
Cloud when it starts, and its `_Preview` mod then unlinks Steam Cloud, so nothing it saves reaches the real saves.
The steps are listed in [tools/Preview/steps/README.md](tools/Preview/steps/README.md); screenshots and
`preview.txt` go to `%TEMP%\mi2-preview`.

## Layout

```
mods/
  <ModName>/        one folder per mod: its project, README and any tests
tools/Preview/      off-screen preview of mods in a copy of the game (preview.ps1)
releases/           the built mods, one zip each (release.ps1)
release.ps1         makes the zips
install.ps1         installs the zips whose version changed into the game
```

Each new mod goes into its own folder under `mods/` and gets a row in the table above.

Tested with Melvor Mod Loader 0.3.0 and game v0.11.8.
