# Bank Swap (mod for Melvor Idle 2)

Drag a bank item onto another one and the two trade places, as in Old School RuneScape and RS3.
The game's own drag and drop pulls the item out and inserts it at the drop spot.

- A **Rearrange mode: Swap | Insert** choice at the end of the bank's Sort Items row switches between the two. The choice is kept in
  `mods\BankSwap\bankswap.json`.
- Hold **Alt** while dropping to use the other mode just once.
- Dragging several selected items always inserts them (the game's move), and so does a locked bank configuration.

Requires [Melvor Mod Loader](https://www.nexusmods.com/melvoridle2/mods/2). Written against game 0.11.7.

## Build

Needs the .NET 10 SDK. From this folder:

```
dotnet build -c Release
```

It builds straight into the game, `mods\BankSwap\BankSwap.dll` (pass `-p:GameDir="..."` if the game is not in the
default Steam folder). Close the game first. To remove the mod, delete its folder under `mods`.
