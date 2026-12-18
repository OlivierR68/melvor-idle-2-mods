using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GamesByMalcs.Melvor2.Components.ArtisanAction;
using GamesByMalcs.Melvor2.Components.ItemOpening;
using GamesByMalcs.Melvor2.Data.Items;
using GamesByMalcs.Melvor2.Entities;
using GamesByMalcs.Melvor2.Entities.Cooking;
using GamesByMalcs.Melvor2.Entities.Farming;
using GamesByMalcs.Melvor2.Entities.Herblore;
using GamesByMalcs.Melvor2.Entities.Mining;
using GamesByMalcs.Melvor2.InfoTables;
using Godot;

namespace TodoList;

/// <summary>
/// A see-through pin on the game's item rows: drop tables (a monster's or a dungeon's drops, Thieving's rewards) and
/// skill outputs (Fishing, Hunting, Agility...). It turns solid while the item is pinned; a click opens the goal
/// dialog for that item. Mining's rock panel gets a "+ Todo" button next to Modifiers.
/// </summary>
public partial class TodoListMod
{
    const string RowPinName = "TodoListRowPin";
    const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    readonly List<Control> _pendingRows = new();
    readonly List<(Control Row, TextureButton Pin)> _rowPins = new();
    readonly HashSet<TextureButton> _solidPins = new();

    void WatchRows(SceneTree tree) =>
        tree.NodeAdded += node =>
        {
            if (node is ItemDropView or ProducesItemRow or ActiveRockView or FarmingActionView) lock (_pendingRows) _pendingRows.Add((Control)node);
        };

    /// <summary>The item a row shows now (rows are reused, so read it each time).</summary>
    static Item? ItemOf(Control row)
    {
        try { return GodotObject.IsInstanceValid(row) ? row.GetType().GetField("_item", Hidden)?.GetValue(row) as Item : null; }
        catch (Exception) { return null; }
    }

    void HookRows()
    {
        lock (_pendingRows)
        {
            for (int i = _pendingRows.Count - 1; i >= 0; i--)
            {
                Control row = _pendingRows[i];
                if (!GodotObject.IsInstanceValid(row)) { _pendingRows.RemoveAt(i); continue; }
                if (!row.IsNodeReady()) continue;
                _pendingRows.RemoveAt(i);
                try
                {
                    if (row is ActiveRockView rock) AddRockButton(rock);
                    else if (row is FarmingActionView farming) AddSeedPin(farming);
                    else if (!HasRecipeButton(row) && row.FindChild(RowPinName, true, false) == null) _rowPins.Add((row, AddRowPin(row)));
                }
                catch (Exception e) { _ctx.Log("Could not pin a row: " + e.Message); }
            }
        }
        _rowPins.RemoveAll(p => !GodotObject.IsInstanceValid(p.Row) || !GodotObject.IsInstanceValid(p.Pin));
        _solidPins.RemoveWhere(p => !GodotObject.IsInstanceValid(p));
        _seedPins.RemoveAll(p => !GodotObject.IsInstanceValid(p.View) || !GodotObject.IsInstanceValid(p.Pin));
        foreach ((Control view, Button pin) in _seedPins) pin.Visible = SeedOf(view) != null;   // not for compost
        foreach ((Control row, TextureButton pin) in _rowPins)
        {
            Item? item = ItemOf(row);
            pin.Visible = item != null;
            bool pinned = item != null && ItemPin(item) != null;
            if (pinned) _solidPins.Add(pin); else _solidPins.Remove(pin);
            pin.TooltipText = pinned ? "Todo List: change this goal" : "Todo List: add this item, with a goal";
        }
    }

    /// <summary>
    /// Every frame: a pin that is pinned (an item, a mastery task) is solid; the others show, see-through, only while
    /// the mouse is over their row or card (hidden by colour, not by Visible, so the layout does not move).
    /// </summary>
    void HoverPins()
    {
        // untyped: some of the game's views under the mouse (Hunting's TraplessHuntingToggleView) do not cast to Control
        Control? hovered = _ctx.Tree.Root.Call(Viewport.MethodName.GuiGetHoveredControl).AsGodotObject() as Control;
        foreach ((Control row, TextureButton pin) in _rowPins.Concat(_taskPins))
        {
            if (!GodotObject.IsInstanceValid(row) || !GodotObject.IsInstanceValid(pin) || !pin.Visible || !row.IsVisibleInTree()) continue;
            bool over = hovered != null && (hovered == row || row.IsAncestorOf(hovered))
                || row.GetGlobalRect().HasPoint(row.GetGlobalMousePosition());
            float alpha = _solidPins.Contains(pin) ? 1 : over ? Unpinned + 0.2f : 0;
            pin.SelfModulate = new Color(1, 1, 1, alpha);
            pin.MouseFilter = alpha > 0 ? Control.MouseFilterEnum.Stop : Control.MouseFilterEnum.Ignore;
        }
    }

    /// <summary>Recipe pages have their own "+ Todo"; opened chests' results are not worth a pin.</summary>
    static bool HasRecipeButton(Node row)
    {
        for (Node? n = row.GetParent(); n != null; n = n.GetParent())
            if (n is ArtisanSelectedRecipeContainer or CookingSelectedRecipeContainer or HerbloreSelectedRecipeContainer or ItemOpeningResultsView) return true;
        return false;
    }

    TextureButton AddRowPin(Control row)
    {
        var pin = new TextureButton
        {
            Name = RowPinName,
            TextureNormal = _pinIcon,
            IgnoreTextureSize = true,
            StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(22, 22),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            SelfModulate = new Color(1, 1, 1, 0),
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            FocusMode = Control.FocusModeEnum.None,
            Visible = false,
        };
        pin.Pressed += () => PinRow(row);
        // a drop row is a line of boxes: the pin goes last; an output row is a panel around one
        Control line = row is BoxContainer ? row : row.FindChildren("*", "HBoxContainer", true, false).OfType<Control>().FirstOrDefault() ?? row;
        line.AddChild(pin);
        return pin;
    }

    Pin? ItemPin(Item item) => Pins.FirstOrDefault(p => p.Kind == PinKind.Recipe && p.Recipe == "" && p.Product == item.Id);

    void PinRow(Control row)
    {
        if (_game == null || ItemOf(row) is not { } item) return;
        ReadMakers();
        if (ItemPin(item) is { } pinned) { OpenDialog(pinned.Skill, "", pinned); return; }
        string? skill = SkillAround(row, item);
        if (skill == null) { _ctx.Log($"No skill found for {item.Id}"); return; }
        OpenDialog(skill, "", null, item.Id);
    }

    /// <summary>
    /// The skill a row belongs to, from the screen holding it: the game's types are in a namespace per skill
    /// (Entities.Thieving, Entities.Fishing...), combat's in Components.Combat*. Otherwise any skill that gives the item.
    /// </summary>
    string? SkillAround(Node row, Item item)
    {
        for (Node? n = row.GetParent(); n != null; n = n.GetParent())
        {
            string space = n.GetType().Namespace ?? "";
            if (!space.StartsWith("GamesByMalcs.Melvor2.")) continue;
            if (space.Contains(".Combat"))
                return _makers.FirstOrDefault(m => m.Area != null)?.Skill.Id;
            if (space.StartsWith("GamesByMalcs.Melvor2.Entities."))
            {
                string name = space["GamesByMalcs.Melvor2.Entities.".Length..].Split('.')[0];
                GameEntity? entity = _game!.Entities.GetAllObjects().FirstOrDefault(e => e.Id.EndsWith(":" + name));
                if (entity != null) return entity.Id;
            }
        }
        return _makers.FirstOrDefault(m => m.Product == item && !m.Quest)?.Skill.Id ?? ActiveSkill();
    }

    /// <summary>The mined rock's panel: "+ Todo" between Modifiers and Stop Mining, for the rock's ore.</summary>
    void AddRockButton(ActiveRockView view)
    {
        if (view.GetType().GetProperty("StopMiningButton", Hidden)?.GetValue(view) is not Control stop
            || stop.GetParent()?.GetNodeOrNull(PinButtonName) != null) return;
        var button = new Button
        {
            Name = PinButtonName,
            Text = "+ Todo",
            ThemeTypeVariation = Look.GreenButton,
            SizeFlagsVertical = stop.SizeFlagsVertical,
            CustomMinimumSize = new Vector2(0, stop.Size.Y),
            TooltipText = "Todo List: add this rock's ore, with a goal",
            FocusMode = Control.FocusModeEnum.None,
        };
        button.Pressed += () =>
        {
            if (view.GetType().GetProperty("Rock", Hidden)?.GetValue(view) is not MiningRock rock) return;
            ReadMakers();
            Maker? maker = _makers.FirstOrDefault(m => m.Id == rock.Recipe.Id && m.Main && m.Gathering);
            if (maker != null) OpenDialog(maker.Skill.Id, maker.Id, null);
        };
        stop.AddSibling(button);
        stop.GetParent().MoveChild(button, stop.GetIndex());
    }

    readonly List<(Control View, Button Pin)> _seedPins = new();

    static FarmingRecipe? SeedOf(Control view) =>
        GodotObject.IsInstanceValid(view) ? view.GetType().GetProperty("ContextMenuSeedRecipe", Hidden)?.GetValue(view) as FarmingRecipe : null;

    /// <summary>Farming's right-click menu on a seed: "Pin" under "Set for all unlocked Plots", for that crop.</summary>
    void AddSeedPin(FarmingActionView view)
    {
        if (view.GetType().GetProperty("SetAllPlotsButton", Hidden)?.GetValue(view) is not Button setAll
            || setAll.GetParent()?.GetNodeOrNull(PinButtonName) != null) return;
        var pin = new Button
        {
            Name = PinButtonName,
            Text = "Pin",
            ThemeTypeVariation = setAll.ThemeTypeVariation,
            SizeFlagsHorizontal = setAll.SizeFlagsHorizontal,
            TooltipText = "Todo List: add this crop, with a goal",
            FocusMode = Control.FocusModeEnum.None,
        };
        pin.Pressed += () =>
        {
            if (SeedOf(view) is not { } recipe) return;
            view.GetType().GetMethod("ResetContextMenu", Hidden)?.Invoke(view, null);   // closes the menu
            ReadMakers();
            Maker? maker = _makers.FirstOrDefault(m => m.Id == recipe.Id && m.Main && !m.Quest);
            if (maker != null) OpenDialog(maker.Skill.Id, maker.Id, null);
            else _ctx.Log("No farming source for " + recipe.Id);
        };
        setAll.AddSibling(pin);
        _seedPins.Add((view, pin));
    }
}
