# Melvor Idle 2 mods

C# mods for Melvor Idle 2, loaded by [Melvor Mod Loader](https://github.com/falorfrozen-cmd/MelvorModLoader).

| Mod | What it does |
| --- | --- |
| [Dynamic Drop Chances](mods/DynamicDropChance) | The longer a rare drop takes, the more likely it gets: enemy and dungeon drops, skilling drops (nests, geodes, fishing specials, pickpocket rares...) and the contents of geodes, nests and chests. Skill pets get likelier as the skill's XP grows. Ported from Isaac Oldwood's Melvor Idle mod. |
| [Ntfy Me](mods/NtfyMe) | Sends a notification to your phone or tablet through [ntfy](https://ntfy.sh) (the public server or your own) when an item drops, the bank reaches or falls to an amount, a skill levels up, a mastery task completes or a Mastery Guild rank is reached. |

## Install a mod

1. Install Melvor Mod Loader. Its README covers this.
2. Build the mod (below). The build writes it straight into the game's `mods\<ModName>\` folder.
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

## Layout

```
mods/
  <ModName>/        one folder per mod: its project, README and any tests
```

Each new mod goes into its own folder under `mods/` and gets a row in the table above.

Tested with Melvor Mod Loader 0.3.0 and game v0.11.8.
