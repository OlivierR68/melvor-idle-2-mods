# Ntfy Me

A [Melvor Mod Loader](https://github.com/falorfrozen-cmd/MelvorModLoader) mod: a notification on your phone or
tablet when something you chose happens in the game: an item drops, you own a number of an item, only a number of
an item are left (food running out), a skill reaches a level, a Mastery Guild task is complete, a skill reaches a
Mastery Guild rank (Apprentice, Journeyman...). It sends through [ntfy](https://ntfy.sh), a free app
with no account to make.

Tested with loader 0.3.0 and game v0.11.8.

## Set up

1. On the tablet: install the **ntfy** app and subscribe to a topic. Pick a name nobody can guess
   (`melvor-drops-pick-your-own`), since anyone who knows it can read the messages.
2. Close the game and extract `releases/NtfyMe-<version>.zip` (from this repository, or Nexus Mods) into the game
   folder (in Steam: right-click Melvor Idle 2, then Manage, then Browse local files): it puts `NtfyMe.dll` in
   `mods\NtfyMe\`. Or build it yourself (the [.NET 10 SDK](https://dotnet.microsoft.com/download) is needed once),
   with the game closed:

   ```
   cd mods/NtfyMe
   dotnet build -c Release
   ```

   It builds into the game: `mods\NtfyMe\NtfyMe.dll`. Another Steam library:
   `dotnet build -c Release -p:GameDir="D:\SteamLibrary\steamapps\common\Melvor Idle 2"`.
3. In the game, open a character, then **Mods** (top bar, or F1) → **Ntfy Me**: type the same topic at
   the bottom and press **Send a test**.

## The window

- **Left: the notifications.** Each one with its item's icon, a pencil to edit it and a cross to remove it.
- **Right: add or edit one**, like Action Queue's "until": pick when ("an item drops", "I own this many of an
  item", "only this many of an item are left", "a skill reaches this level", "a mastery task is complete", "a
  Mastery Guild rank is reached"), the number, then the item (search it) or the skill. A mastery task: "Any
  skill" or one skill, then "Any tier" or one (Novice, Easy, Adept...), then "Any task" or one of its unfinished
  tasks with its count (8 / 20). A rank: "Any skill" or
  one, then "Any new rank" or one rank. The pencil fills the form with that notification; **Save changes** or **Cancel**.
- **Bottom:** the ntfy server (empty for the public ntfy.sh, or your own server's address, such as `https://ntfy.example.com`), the topic and **Send a test**.

## What it sends

- "an item drops": "1 Bird Nest", with the count now in the bank. Every gain counts, so taking off a watched item
  you wear (it goes back to the bank) sends one too.
- "I own this many": once when the bank gets to the number; again only after it went below it.
- "only this many are left": once when the bank falls to the number or below; again after it went above it.
- "a skill reaches this level": once, when the level is reached.
- "a mastery task is complete": "Fishing mastery task complete: Catch a Shrimp 50 times", one message per task.
- "a Mastery Guild rank is reached": "Fishing: Journeyman in the Mastery Guild"; a chosen rank sends once, when the
  guild gets to it (or past it); "Any new rank" sends every rank-up.
- The same notification again within `CooldownSeconds` (30 by default) waits and is added up into the next message,
  so a common drop does not flood the tablet. Several due at once go out as one message.
- What happens while the game computes offline progress arrives when the game is back.

## Settings

`mods\NtfyMe\ntfyme.json`, written by the window; it can be edited by hand with the game closed:

```json
{
  "Server": "https://ntfy.sh",
  "Topic": "melvor-drops-pick-your-own",
  "Priority": 4,
  "CooldownSeconds": 30,
  "Rules": [
    { "Id": "a1b2c3d4", "Kind": "Drop", "Item": "MelvorBase:BirdNest", "Skill": "", "Amount": 1 },
    { "Id": "e5f6a7b8", "Kind": "Left", "Item": "Shrimp", "Skill": "", "Amount": 20 },
    { "Id": "c9d0e1f2", "Kind": "Level", "Item": "", "Skill": "MelvorBase:Woodcutting", "Amount": 50 }
  ]
}
```

`Kind` is `Drop`, `Own`, `Left`, `Level`, `MasteryTask` (with `Skill`, `Tier`: 0 for the easiest, -1 for any, and `Task`, "" for any) or `MasteryRank`
(with `Skill` and `Rank`, "" for any). Items are game ids or item names. `Priority` goes from 1 (silent) to 5
(urgent). `Server` is the ntfy server (the window sets it too). Version 0.1.0's `"Items"` list is turned into `Drop` rules.

The log is `MelvorModLoader.log` in the game folder (lines starting with `[NtfyMe]`).

Uninstall: delete `mods\NtfyMe`.

Coming from Drop Notify (this mod's old name): build Ntfy Me, then delete `mods\DropNotify` with the game closed.
Ntfy Me takes over your topic and notifications from `dropnotify.json` the first time it starts. While both are
installed, every notification is sent twice, and the log says so.
