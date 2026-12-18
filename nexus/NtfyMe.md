# Ntfy Me

**Version:** 0.3.0

## Summary

Get a notification on your phone or tablet through ntfy (free, no account) when an item drops, the bank reaches or
falls to an amount, a skill levels up, a Mastery Guild task completes or a Mastery Guild rank is reached.

## Description

A notification on your phone or tablet when something you chose happens in the game. It sends through
[ntfy](https://ntfy.sh), a free app with no account to make, on the public server or your own.

**What it can tell you**

- **An item drops:** "1 Bird Nest", with the count now in the bank.
- **You own a number of an item:** once when the bank gets there.
- **Only a number of an item are left:** food running out, for example.
- **A skill reaches a level.**
- **A Mastery Guild task is complete:** any skill or one, any tier or one, any task or one.
- **A skill reaches a Mastery Guild rank:** Apprentice, Journeyman...

The same notification again within 30 seconds (you can change it) is added up into the next message, so a common
drop does not flood your phone. What happens during offline progress arrives when the game is back.

**Setup**

1. Install [Melvor Mod Loader](https://www.nexusmods.com/melvoridle2/mods/2).
2. With the game closed, extract the zip into the game folder (in Steam: right-click Melvor Idle 2, then Manage, then
   Browse local files). It puts `NtfyMe.dll` in `mods\NtfyMe\`.
3. On your phone or tablet, install the **ntfy** app and subscribe to a topic. Pick a name nobody can guess, since
   anyone who knows it can read the messages.
4. In the game, open a character, then **Mods** (top bar, or F1) → **Ntfy Me**: type the same topic at the bottom and
   press **Send a test**.
5. Add your notifications on the right of the window; the left lists them, with a pencil to edit and a cross to remove.

**Uninstall:** delete `mods\NtfyMe\` (your settings are in `ntfyme.json` there).

Tested with Melvor Mod Loader 0.3.0 and game v0.11.8. Source code:
[GitHub](https://github.com/OlivierR68/melvor-idle-2-mods/tree/main/mods/NtfyMe).

## Requirements

- Melvor Mod Loader
- The [ntfy](https://ntfy.sh) app on your phone or tablet (Android, iOS)

## File description

Ntfy Me 0.3.0. Extract into the Melvor Idle 2 game folder (it holds `mods\NtfyMe\NtfyMe.dll`). If you used the older
Drop Notify, delete `mods\DropNotify\`.

## Changelog

**0.3.0**

- Current version. Earlier changes are in the repository's history.
