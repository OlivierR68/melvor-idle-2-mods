# Todo List

**Version:** 0.1.2

## Summary

Pin recipes, items and Mastery Guild tasks with a goal. A Todo tab next to Guide lists each one with its progress,
the ingredients the bank still lacks, ingredient by ingredient, and a rough time to gather or make what is missing.

## Description

Pin what you want to make or gather, then see what it still needs. A **Todo** tab sits right of the skill page's
**Guide** tab and opens the list, in the style of the Mastery Guild window.

**Pin things**

- **Recipes:** **+ Todo** next to Create on a recipe page (Smithing, Crafting, Fletching, Runecrafting, Beastcrafting,
  Cooking, Herblore), or from the list's **+ Todo**: every skill in the sidebar's order, with a search, sorted by
  unlock level. Recipes above your level are greyed out.
- **Gathering skills** (Woodcutting, Mining, Fishing, Hunting, Thieving, Astrology, Farming, Ranching): what they give,
  logs, nests, seeds, gems, fish, each with every place it comes from.
- **Combat:** the monsters' loot; search an area, a dungeon or a monster. A dungeon gives its chest.
- **From the game's screens:** a see-through pin appears on item rows when the mouse is over them: a monster's drops
  and loot tab, Thieving's possible rewards, Fishing, Hunting and Agility outputs. Mining's rock panel has a
  **+ Todo**, and Farming's right-click menu on a crop has **Pin**.
- **Mastery Guild tasks:** a pin in the top-right corner of each task card, shown on hover.

**Goals** are the game's own stop options: Recipe Creations, Products Gained, Products Owned, Ingredients Spent,
Ingredients Remaining (gathered and dropped items: Gained or Owned).

**The list**

- Each goal has the Mastery Guild's progress bar, with bold numbers, orange until done, then green.
- Below it, the ingredients as a tree: `have / need`, green when the bank holds enough, red otherwise. What is missing
  is made the best way the game offers (an ore under its bar, with the rock and the mining time).
- Actions left and a rough total time, with your current bonuses.
- When a goal is reached, the game's Mastery Guild notification and sound tell you, even with the list closed.
- **Edit** changes the goal, ▲ ▼ reorder, ✕ unpins. Pins are kept per character.

**Installation**

1. Install [Melvor Mod Loader](https://www.nexusmods.com/melvoridle2/mods/2).
2. With the game closed, extract the zip into the game folder (in Steam: right-click Melvor Idle 2, then Manage, then
   Browse local files). It puts `TodoList.dll` in `mods\TodoList\`.
3. In the game, open a character and press the **Todo** tab at the top, right of **Guide**. The list is also in the
   **Mods** menu (F1).

**Uninstall:** delete `mods\TodoList\` (your pins are in `todolist.json` there).

Times are rough: today's bonuses, average luck, no preservation. Tested with Melvor Mod Loader 0.3.2 and game v0.11.9.
Source code: [GitHub](https://github.com/OlivierR68/melvor-idle-2-mods/tree/main/mods/TodoList).

## Images

Upload these from [`img/TodoList`](img/TodoList), in this order, with their caption:

| Image | Caption |
| --- | --- |
| ![](img/TodoList/02-todo-window.png) `02-todo-window.png` | The Todo List: recipe goals and Mastery Guild tasks, with their progress |
| ![](img/TodoList/01-todo-tab.png) `01-todo-tab.png` | The Todo tab, right of Guide |
| ![](img/TodoList/03-add-recipe.png) `03-add-recipe.png` | + Todo: pick a skill, a recipe and one of the game's goals |
| ![](img/TodoList/04-add-combat-loot.png) `04-add-combat-loot.png` | Combat lists the monsters' loot, with the monsters that drop it |
| ![](img/TodoList/05-edit-goal.png) `05-edit-goal.png` | Edit a goal, or move its card first or last |
| ![](img/TodoList/06-recipe-page-button.png) `06-recipe-page-button.png` | + Todo on a recipe page |
| ![](img/TodoList/07-combat-drops-pin.png) `07-combat-drops-pin.png` | A monster's drops: a pin shows on the row under the mouse; pinned items keep theirs |
| ![](img/TodoList/08-enemy-loot-pin.png) `08-enemy-loot-pin.png` | The same pin on the enemy's loot tab |
| ![](img/TodoList/09-thieving-rewards-pin.png) `09-thieving-rewards-pin.png` | Thieving's possible rewards |
| ![](img/TodoList/10-fishing-output-pin.png) `10-fishing-output-pin.png` | Fishing's output |
| ![](img/TodoList/11-hunting-output-pin.png) `11-hunting-output-pin.png` | Hunting's output |
| ![](img/TodoList/12-agility-output-pin.png) `12-agility-output-pin.png` | Agility's reward box |
| ![](img/TodoList/13-mining-button.png) `13-mining-button.png` | + Todo next to Modifiers on the rock being mined |
| ![](img/TodoList/14-farming-pin-menu.png) `14-farming-pin-menu.png` | Pin in Farming's right-click menu on a crop |
| ![](img/TodoList/15-mastery-task-pin.png) `15-mastery-task-pin.png` | A Mastery Guild task's pin, shown on hover |
| ![](img/TodoList/16-goal-complete-notification.png) `16-goal-complete-notification.png` | A finished goal, announced like a Mastery Guild task |

## Requirements

- Melvor Mod Loader

## File description

Todo List 0.1.2. Extract into the Melvor Idle 2 game folder (it holds `mods\TodoList\TodoList.dll`).

## Changelog

**0.1.2**

- Fixed: hovering Hunting's trapless toggle crashed the mod, which then stopped adding its buttons and pins (such as
  + Todo on Runecrafting) until the game restarted.
- If one part of the mod ever fails, it is logged and the rest keeps working.

**0.1.1**

- Products Gained (and Recipe Creations) add up what the bank receives, so using the product elsewhere no longer
  lowers the progress.
- Ingredients Spent counts only what the pin's skill uses up, as the game's own stop option does.
- An item with no known amount per action (Charcoal in Firemaking) is no longer shown completed at 0.

**0.1.0**

- First release.
