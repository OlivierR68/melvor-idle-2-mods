# Todo List

A [Melvor Mod Loader](https://github.com/falorfrozen-cmd/MelvorModLoader) mod: pin recipes, then see what they
still need. A **Todo** tab (with a pin) sits right of the skill page's **Guide** tab and opens the list: each pinned
recipe with its ingredients, how many the bank holds against how many are needed, and how long it takes to gather
or make what is missing.

Tested with loader 0.3.2 and game v0.11.9.

## Add a recipe

- **On a recipe page** (Smithing, Crafting, Fletching, Runecrafting, Beastcrafting, Cooking, Herblore): **+ Todo**,
  next to Create, opens the dialog on that recipe only.
- **From the list**: **+ Todo** opens the dialog with a skill list, a search and the skill's recipes, Firemaking logs
  included, sorted by the level they need. Those above your level are greyed out with their level and cannot be
  picked; ones locked otherwise are greyed out.
- **Skills without recipes** (Woodcutting, Mining, Fishing, Hunting, Thieving, Astrology, Farming, Ranching): they list what they give, logs, nests, seeds,
  gems, fish, each with every place it comes from, the best first (unlocked first, then the fastest); the search
  also finds an item by one of its places. Outside Woodcutting, Mining and Fishing, times come from the base
  intervals and chances, without bonuses, so they are rougher (Farming counts one plot; Astrology's items are its
  sighting events, which can happen while studying any constellation).
- **Combat** lists the monsters' loot, each item with the monsters that drop it. Searching an area, a dungeon or a
  monster shows only what drops there; a dungeon gives only its chest. Combat items have no time estimate, and stay out of ingredient trees.
- Skills are listed in the sidebar's order, Combat first. Their goals are Products Gained
  and Products Owned, and the card keeps following the best place as you unlock better ones.

Quest recipes (a quest's trees and items, such as Wood Debris or Fortress Wall) are left out, also from the
ingredient trees.

The goal is one of the game's own stop options:

| Goal | Done when |
| --- | --- |
| Recipe Creations | the recipe is done that many times (counted from the products gained since it was added) |
| Products Gained | the bank has received that many of the product since it was added; using them elsewhere takes nothing away |
| Products Owned | the bank holds that many of the product |
| Ingredients Spent | the skill's actions have used up that many of the chosen ingredient since it was added (selling does not count) |
| Ingredients Remaining | only that many of the chosen ingredient are left in the bank |

The number starts at 1 and keeps the game's limits: at least 1 for Recipe Creations, more than the bank holds for
Products Owned, fewer than it holds for Ingredients Remaining.

Every goal shows the Mastery Guild's gold progress bar and fades once done; its numbers are bold, orange until done,
then green, as on the Mastery cards. A finished recipe goal is announced once with the game's Mastery Guild
notification and its sound ("Smithing Todo", the goal, "Completed"), even with the list closed; Mastery Guild tasks
are left to the game's own notification. A double-click on a recipe or Enter in the number adds
it. **Edit** on a card changes the goal (Gained and Spent count again from then, unless only the number changed).

## Pin an item from the game's screens

Item rows show a see-through pin while the mouse is over them: a monster's drops (**View all Stats & Drops**, the
enemy's loot tab), a dungeon's chest, Thieving's **View Possible Rewards**, and the outputs of Fishing, Hunting,
Agility and other skills (recipe pages keep their **+ Todo**). A click opens the goal dialog for that item (Products
Gained or Owned); once pinned, the row's pin stays solid, and a click changes the goal. Gold and other currencies have
no pin. Mining's rock panel has a **+ Todo** next to **Modifiers**, for the rock's ore. In Farming, right-clicking a crop in a plot's
**Product** picker adds **Pin** under **Set for all unlocked Plots**. An item no skill here gives
(an Agility reward box) still counts the bank, without a time.

## Pin a Mastery Guild task

Each task card (the Mastery Guild page, the task list on a skill page) shows a see-through pin in its top-right
corner while the mouse is over it. A click pins the task to the list and the pin turns solid; another click unpins it. Completed tasks have no pin. In the list the task shows
its words as the game writes them ("Observe 2,154 / 2,250 Starfalls in Astrology"), its skill and tier, and a
progress bar. It turns green once done.

## The list

The window looks like the game's Mastery Guild window: its textured panel, title tab, red X and task cards, taken
from the game itself (a game update that changes them brings back a plain dark style). Each card shows the product, the
skill and recipe, how far the goal is, how many actions are left and the total time. Below it come
the ingredients as a tree:

- `have / need`: green when the bank holds enough, red otherwise.
- what is missing is made by the best way the game offers: an unlocked action first, then the one whose main product
  it is, then the most per second. A bar needs ore, so the bar's line shows Smithing and, under it, the ore's line
  shows the rock and the mining time. Something no skill makes (a drop, the shop) says "missing N".
- **Gathering** (Woodcutting, Mining, Fishing) shows its time: a tree takes one hit per point of health, a rock the
  average hits until it breaks, a fishing spot the average of its interval and its chance to catch this fish.

**Edit** changes the goal, and its dialog's **Move first** and **Move last** put the card at the top or the bottom; ▲ ▼ reorder, ✕ unpins. The list refreshes every second while open. It is also
in the **Mods** menu (F1) as Todo List.

The times are rough: the character's bonuses as they are now (double items, interval, quantity), average luck, no
preservation. Inside one pin the bank is counted once (two ingredients that need the same ore share it); two pins
each count the whole bank.

Pins (recipes and tasks) are kept per character in `mods\TodoList\todolist.json`.

## Build

```
cd mods/TodoList
dotnet build -c Release
```

It builds into the game: `mods\TodoList\TodoList.dll` (the pin icon is inside the DLL). Close the game first if the mod
is already installed (the game locks its DLL).
