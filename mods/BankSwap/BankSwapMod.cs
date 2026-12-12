using System;
using System.IO;
using System.Reflection;
using GamesByMalcs.Melvor2.Components.Inventories;
using GamesByMalcs.Melvor2.CustomControls;
using GamesByMalcs.Melvor2.Entities.Bank;
using Godot;
using MelvorModLoader;
using GodotKey = Godot.Key;

namespace BankSwap;

/// <summary>
/// Drag an item onto another one in the bank and the two trade places (the "Swap" mode of Old School RuneScape and
/// RS3), instead of the game's own behaviour, which pulls the dragged item out and inserts it at the drop spot.
/// A "Rearrange mode: Swap / Insert" choice in the bank's Sort Items row switches between the two (the choice is kept in bankswap.json);
/// holding Alt while dropping does the other one just once. Dragging several selected items still inserts them.
/// </summary>
public class BankSwapMod : IMod
{
    const string ToggleName = "BankSwapToggle";
    const string HookedMeta = "bankswap_hooked";
    const string Setting = "bankswap.json";

    static readonly MethodInfo? s_gameHandler = typeof(ItemStackGridScroller).GetMethod("StackViewDragDroppedHandler", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly PropertyInfo? s_sortTab = typeof(BankInventoryComponentView).GetProperty("SortTabButton", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly PropertyInfo? s_inventory = typeof(ItemStackGridScroller).GetProperty("Inventory", BindingFlags.Instance | BindingFlags.NonPublic);

    ModContext _ctx = null!;
    BankInventoryComponentView? _bankView;
    Control? _toggle;
    Button? _swapButton, _insertButton;
    int _frame;
    bool _swap = true;

    public void OnLoad(ModContext ctx)
    {
        _ctx = ctx;
        if (s_gameHandler == null || s_inventory == null)
        {
            ctx.Log("The game's bank drag-and-drop code was not found where expected (the game may have been updated): nothing is changed.");
            return;
        }
        _swap = ReadSetting();
        ctx.Tree.NodeAdded += node =>
        {
            if (node is BankInventoryComponentView view) _bankView = view;
            else if (node is ItemStackButton button) Hook(button);
        };
        ctx.Frame += Tick;
        ctx.Log($"Ready. Dropping a bank item on another one now {(_swap ? "swaps them" : "inserts it, as the game does")}.");
    }

    /// <summary>Takes over the stack button's drop: the game's handler is kept, to call when no swap is wanted.</summary>
    void Hook(ItemStackButton button)
    {
        if (button.HasMeta(HookedMeta) || button.Parent is not { } scroller) return;
        button.SetMeta(HookedMeta, true);
        var game = (EventHandler<DragEventArgs>)Delegate.CreateDelegate(typeof(EventHandler<DragEventArgs>), scroller, s_gameHandler!);
        button.DragDropped -= game;    // the scroller subscribed when it created the button
        button.DragDropped += (sender, e) => Dropped(scroller, game, sender, e);
    }

    void Dropped(ItemStackGridScroller scroller, EventHandler<DragEventArgs> game, object? sender, DragEventArgs e)
    {
        try
        {
            bool alt = Input.IsPhysicalKeyPressed(GodotKey.Alt);
            if (_swap == alt || s_inventory!.GetValue(scroller) is not StackableInventory inventory || !Swap(inventory, e.From, e.To))
                game(sender, e);
        }
        catch (Exception ex)
        {
            _ctx.Log("The swap failed, the game's own move is used: " + ex.Message);
            game(sender, e);
        }
    }

    /// <summary>
    /// Trades the places of two stacks. False (nothing done) when the game's move should happen instead: the layout is
    /// locked, an index is out of range, or the dragged stack is one of several selected ones.
    /// </summary>
    public static bool Swap(StackableInventory inventory, int from, int to)
    {
        int count = inventory.StackCount;
        if (inventory.IsConfigurationLocked || from < 0 || to < 0 || from >= count || to >= count) return false;
        if (inventory.IsStackAtIndexSelected(from) && inventory.SelectedStackCount > 1) return false;
        if (from == to) return true;
        int low = Math.Min(from, to), high = Math.Max(from, to);
        inventory.MoveStack(high, low);          // the high one goes to the low place, the low one moves up by one...
        inventory.MoveStack(low + 1, high);      // ...and from there to the high place (a no-op when they were neighbours)
        return true;
    }

    void Tick()
    {
        if (_ctx.Tree.Paused) return;    // offline progress runs on its own thread: hands off
        if (++_frame % 10 != 0 || _bankView == null) return;
        if (!GodotObject.IsInstanceValid(_bankView)) { _bankView = null; _toggle = null; return; }
        if (_bankView.IsNodeReady() && (_toggle == null || !GodotObject.IsInstanceValid(_toggle))) AddToggle(_bankView);
    }

    void AddToggle(BankInventoryComponentView view)
    {
        // The "Sort Items:" row (label, "This Tab only", "All Tabs"): ours goes at the end of it, copying its look.
        var sortTab = s_sortTab?.GetValue(view) as Button;
        if (sortTab?.GetParent() is not BoxContainer row)
        {
            _ctx.Log("The bank's Sort Items row was not found where expected (the game may have been updated): no Rearrange mode buttons.");
            _bankView = null;
            return;
        }
        Label? title = null;
        foreach (Node child in row.GetChildren()) if (child is Label l) { title = l; break; }

        var box = new HBoxContainer { Name = ToggleName, SizeFlagsVertical = sortTab.SizeFlagsVertical };
        box.AddThemeConstantOverride("separation", row.GetThemeConstant("separation"));
        Label label = title != null ? (Label)title.Duplicate(0) : new Label();
        label.Name = "RearrangeLabel";
        label.Text = "Rearrange mode:";
        var group = new ButtonGroup();
        _swapButton = Mode(sortTab, group, "Swap", "Dropping an item on another one swaps them. Hold Alt while dropping to insert instead.");
        _insertButton = Mode(sortTab, group, "Insert", "Dropping an item on another one inserts it there (the game's own move). Hold Alt while dropping to swap instead.");
        (_swap ? _swapButton : _insertButton).ButtonPressed = true;
        _swapButton.Toggled += pressed => { if (pressed) Choose(true); };
        _insertButton.Toggled += pressed => { if (pressed) Choose(false); };
        box.AddChild(label);
        box.AddChild(_swapButton);
        box.AddChild(_insertButton);
        // a gap after "All Tabs", as wide as the one between the game's own groups
        var gap = new Control { CustomMinimumSize = new Vector2(24, 0) };
        row.AddChild(gap);
        row.AddChild(box);
        _toggle = box;
    }

    /// <summary>A button looking like the sort buttons (copied from one, without its signals), part of a radio group.</summary>
    static Button Mode(Button like, ButtonGroup group, string text, string tip)
    {
        var button = (Button)like.Duplicate(0);
        button.Name = "Rearrange" + text;
        button.Text = text;
        button.TooltipText = tip;
        button.Disabled = false;
        button.ToggleMode = true;
        button.ButtonGroup = group;
        return button;
    }

    void Choose(bool swap)
    {
        _swap = swap;
        WriteSetting();
    }

    string SettingPath => Path.Combine(_ctx.Directory, Setting);

    bool ReadSetting()
    {
        try { return !File.Exists(SettingPath) || !File.ReadAllText(SettingPath).Contains("false"); }
        catch (Exception e) { _ctx.Log("The setting could not be read: " + e.Message); return true; }
    }

    void WriteSetting()
    {
        try { File.WriteAllText(SettingPath, $"{{ \"swap\": {(_swap ? "true" : "false")} }}\n"); }
        catch (Exception e) { _ctx.Log("The setting could not be saved: " + e.Message); }
    }
}
