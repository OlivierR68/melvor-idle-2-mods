# Melvor Idle 2 mods

C# mods for Melvor Idle 2, loaded by [Melvor Mod Loader](https://github.com/falorfrozen-cmd/MelvorModLoader).

| Mod | What it does |
| --- | --- |
| [Dynamic Drop Chances](mods/DynamicDropChance) | The longer a rare drop takes, the more likely it gets: enemy and dungeon drops, skilling drops (nests, geodes, fishing specials, pickpocket rares...) and the contents of geodes, nests and chests. Skill pets get likelier as the skill's XP grows. Ported from Isaac Oldwood's Melvor Idle mod. |
| [Ntfy Me](mods/NtfyMe) | Sends a notification to your phone or tablet through [ntfy](https://ntfy.sh) (the public server or your own) when an item drops, the bank reaches or falls to an amount, a skill levels up, a mastery task completes or a Mastery Guild rank is reached. |

## Install a mod

1. Install Melvor Mod Loader. Its README covers this.
2. Take the mod's zip from [`releases/`](releases) (or Nexus Mods) and extract it into the game folder, with the game
   closed: it holds `mods\<ModName>\<ModName>.dll`. Or build the mod yourself (below): the build writes it straight
   into the game's `mods\<ModName>\` folder.
3. In the game, open a character, then **Mods** (top bar, or F1) and pick the mod's window.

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

`release.ps1` makes the zips in `releases/`, ready to upload to Nexus Mods: for each mod it runs its tests (a
failing test stops it), builds it in Release into a temporary folder (so the game can stay open) and writes
`releases/<ModName>-<version>.zip`, replacing that mod's older zip. The version is the project's `<Version>`.

```
.\release.ps1                  # every mod
.\release.ps1 NtfyMe           # only the ones named
.\release.ps1 -GameDir "D:\SteamLibrary\steamapps\common\Melvor Idle 2"
```

If Windows refuses to run scripts: `powershell -ExecutionPolicy Bypass -File .\release.ps1`. Bump `<Version>` in the
mod's project before a new release, then commit the new zip.

## Layout

```
mods/
  <ModName>/        one folder per mod: its project, README and any tests
releases/           the built mods, one zip each (release.ps1)
release.ps1
```

Each new mod goes into its own folder under `mods/` and gets a row in the table above.

Tested with Melvor Mod Loader 0.3.0 and game v0.11.8.
