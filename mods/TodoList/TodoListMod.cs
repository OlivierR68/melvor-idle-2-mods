using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.Components.Actions;
using GamesByMalcs.Melvor2.Components.ArtisanAction;
using GamesByMalcs.Melvor2.CustomControls;
using GamesByMalcs.Melvor2.Data.Items;
using GamesByMalcs.Melvor2.Entities;
using GamesByMalcs.Melvor2.Entities.Bank;
using GamesByMalcs.Melvor2.Entities.Cooking;
using GamesByMalcs.Melvor2.Entities.Herblore;
using GamesByMalcs.Melvor2.GameMenus.Header;
using Godot;
using MelvorModLoader;

namespace TodoList;

/// <summary>
/// A todo list of recipes. A "Todo" tab right of the skill page's Guide tab (and the Mods menu) opens the list: each
/// pinned recipe with what it still needs from the bank, ingredient by ingredient, and the rough time to gather or
/// make what is missing. Recipes are pinned from the list's "Pin a recipe" dialog (any skill: trees, rocks, fishing
/// spots, recipes) or the "Pin" button next to Create on Smithing, Crafting, Fletching, Runecrafting, Beastcrafting,
/// Cooking and Herblore pages; the dialog asks how many actions, or how many items to own. Mastery Guild tasks are
/// pinned with the see-through pin in their card's top-right corner (Tasks.cs).
/// </summary>
public partial class TodoListMod : IMod
{
    const string TabName = "TodoListTab";
    const string PinButtonName = "TodoListPinButton";

    ModContext _ctx = null!;
    string _file = "";
    Store _store = new();
    Game? _game;
    int _frame;
    Texture2D? _pinIcon;

    List<Maker> _makers = new();
    ILookup<Item, Maker> _byProduct = Array.Empty<Maker>().ToLookup(m => m.Product!);
    ulong _makersRead;

    readonly List<Control> _pendingPages = new();
    bool _tabFailed;

    public void OnLoad(ModContext ctx)
    {
        _ctx = ctx;
        _file = Path.Combine(ctx.Directory, "todolist.json");
        _store = Store.Load(_file);
        _pinIcon = LoadPin();
        Look.Log = ctx.Log;
        ctx.AddWindow("Todo List", Toggle);
        ctx.Tree.NodeAdded += node =>
        {
            if (node is ArtisanSelectedRecipeContainer or CookingSelectedRecipeContainer or HerbloreSelectedRecipeContainer)
                lock (_pendingPages) _pendingPages.Add((Control)node);
        };
        WatchTasks(ctx.Tree);
        WatchRows(ctx.Tree);
        ctx.Frame += OnFrame;
        ctx.Log("Ready.");
    }

    List<Pin> Pins => _game == null ? new List<Pin>() : _store.For(_game.CharacterName);

    void Save()
    {
        try { _store.Save(_file); }
        catch (Exception e) { _ctx.Log("Could not save: " + e.Message); }
    }

    void OnFrame()
    {
        if (_game != null) Safely(HoverPins);
        if (++_frame % 20 != 0) return;
        CharacterFrame();
        if (_game == null) return;
        // one part failing (a game update, a view the mod did not expect) must not switch the others off
        Safely(EnsureTab);
        Safely(HookPages);
        Safely(HookTasks);
        Safely(HookRows);
        if (_frame % 60 == 0) { Safely(RefreshWindow); Safely(CheckDone); }
        if (_countsChanged && _frame % 300 == 0) { _countsChanged = false; Save(); }   // every 5 seconds at most
    }

    readonly HashSet<string> _failed = new();

    /// <summary>Runs one part of the frame; an error is logged once per part, and the part is tried again next time.</summary>
    void Safely(Action part)
    {
        try { part(); }
        catch (Exception e) { if (_failed.Add(part.Method.Name)) _ctx.Log($"{part.Method.Name} failed: {e}"); }
    }

    void CharacterFrame()
    {
        Game? now = GameAccess.CurrentGame;
        if (now is not { IsSaveLoaded: true }) now = null;
        if (ReferenceEquals(now, _game)) return;
        _game = now;
        _makers = new();
        _makersRead = 0;
        CloseAll();
        if (now != null) Track(now);
    }

    bool _countsChanged;

    /// <summary>
    /// Counts each pin's gains and spending as they happen: Products Gained (and Recipe Creations) add what the bank
    /// receives, so using the product in another recipe takes nothing away; Ingredients Spent adds what the pin's skill
    /// uses up in its actions, as the game's own stop option counts it (selling or another skill's use does not count).
    /// </summary>
    void Track(Game game)
    {
        if (Bank(game) is not { } bank) { _ctx.Log("The bank was not found: Gained and Spent count the bank's difference."); return; }
        // pins from before: they start from what their bank difference shows now
        foreach (Pin pin in _store.For(game.CharacterName).Where(p => p.Kind == PinKind.Recipe && !p.Tracked))
        {
            long Have(string id) => id != "" && game.Data.Database.GetDataClassRegistry<Item>().TryGetObjectById(id, out Item? item)
                ? bank.Inventory.GetQuantity(item) : 0;
            pin.Got = pin.Mode is PinMode.Gained or PinMode.Actions ? Math.Max(0, Have(pin.Product) - pin.Baseline) : 0;
            pin.Used = pin.Mode == PinMode.Spent ? Math.Max(0, pin.Baseline - Have(pin.Ingredient)) : 0;
            pin.Tracked = true;
            _countsChanged = true;
        }
        bank.Inventory.ItemQuantityChanged += (_, e) =>
        {
            // never let a problem here reach the game's own code
            try
            {
                if (!ReferenceEquals(game, _game) || e.Item == null) return;
                long change = (long)e.NewValue - (long)e.OldValue;
                if (change == 0) return;
                foreach (Pin pin in _store.For(game.CharacterName))
                {
                    if (pin.Kind != PinKind.Recipe || !pin.Tracked) continue;
                    if (change > 0 && pin.Mode is PinMode.Gained or PinMode.Actions && pin.Product == e.Item.Id) { pin.Got += change; _countsChanged = true; }
                }
            }
            catch (Exception) { }
        };
        // each skill's actions take their ingredients through their own inventory: a negative ItemAdded is a use
        foreach (GameEntity entity in game.Entities.GetAllObjects())
            foreach (IInventoryWalletComponent action in entity.Components.Values.OfType<ActionComponent>().OfType<IInventoryWalletComponent>())
            {
                string skill = entity.Id;
                action.Inventory.ItemAdded += (_, e) =>
                {
                    try
                    {
                        if (!ReferenceEquals(game, _game) || e.Item == null || e.Quantity >= 0) return;
                        foreach (Pin pin in _store.For(game.CharacterName))
                            if (pin.Kind == PinKind.Recipe && pin.Tracked && pin.Mode == PinMode.Spent && pin.Skill == skill && pin.Ingredient == e.Item.Id)
                            { pin.Used -= e.Quantity; _countsChanged = true; }
                    }
                    catch (Exception) { }
                };
            }
    }

    /// <summary>The makers, read again every 30 seconds (bonuses, levels and unlocks change).</summary>
    void ReadMakers(bool force = false)
    {
        if (_game == null) return;
        ulong now = Time.GetTicksMsec();
        if (!force && _makers.Count > 0 && now - _makersRead < 30_000) return;
        _makers = Catalog.All(_game, _ctx.Log);
        // combat drops stay out of ingredient trees: no time to give, and a skill is the usual way
        _byProduct = _makers.Where(m => m.Product != null && !m.Quest && m.Area == null).ToLookup(m => m.Product!);
        _makersRead = now;
    }

    static BankEntity? Bank(Game game) => game.Entities.TryGetObjectById("MelvorBase:Bank", out GameEntity? e) ? e as BankEntity : null;

    // ---------------------------------------------------------------- the "Todo" tab next to Guide

    PanelButtonContainer? _tab;

    void EnsureTab()
    {
        if (_tab != null && GodotObject.IsInstanceValid(_tab) && _tab.IsInsideTree())
        {
            if (_tab.Disabled) _tab.Disabled = false;   // the game disables its own tabs on pages without them
            return;
        }
        _tab = null;
        if (_tabFailed) return;
        GameHeader? header = GameAccess.FindNode<GameHeader>();
        if (header == null || !header.IsNodeReady()) return;
        try
        {
            PanelButtonContainer? guide = header.Get("TutorialButton").As<PanelButtonContainer>();
            if (guide == null) throw new InvalidOperationException("the Guide tab was not found");
            if (guide.GetParent()?.GetNodeOrNull(TabName) is PanelButtonContainer existing) { _tab = existing; return; }

            // A copy of the Guide tab looks like the game's own tabs; its events are not copied, so it does nothing of the game's.
            var tab = (PanelButtonContainer)guide.Duplicate();
            tab.Name = TabName;
            tab.Disabled = false;
            tab.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
            tab.TooltipText = "Todo List: the recipes you pinned and what they still need";
            tab.Pressed += Toggle;
            guide.AddSibling(tab);
            foreach (Label label in Descendants(tab).OfType<Label>())
            {
                label.AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled;
                label.Text = "Todo";
            }
            if (_pinIcon != null && Descendants(tab).OfType<TextureRect>().FirstOrDefault() is { } icon) icon.Texture = _pinIcon;
            _tab = tab;
        }
        catch (Exception e)
        {
            _tabFailed = true;
            _ctx.Log("No Todo tab in the header (open the list from the Mods menu): " + e.Message);
        }
    }

    static IEnumerable<Node> Descendants(Node root)
    {
        foreach (Node child in root.GetChildren(includeInternal: true))
        {
            yield return child;
            foreach (Node below in Descendants(child)) yield return below;
        }
    }

    Texture2D? LoadPin()
    {
        try
        {
            using Stream? stream = typeof(TodoListMod).Assembly.GetManifestResourceStream("TodoList.pin.webp");
            if (stream == null) return null;
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            var image = new Image();
            if (image.LoadWebpFromBuffer(memory.ToArray()) != Error.Ok) return null;
            image.Resize(64, 64, Image.Interpolation.Lanczos);
            return ImageTexture.CreateFromImage(image);
        }
        catch (Exception e) { _ctx.Log("The pin icon could not be read: " + e.Message); return null; }
    }

    // ---------------------------------------------------------------- "Pin" next to the recipe pages' Create button

    void HookPages()
    {
        lock (_pendingPages)
        {
            for (int i = _pendingPages.Count - 1; i >= 0; i--)
            {
                Control page = _pendingPages[i];
                if (!GodotObject.IsInstanceValid(page)) { _pendingPages.RemoveAt(i); continue; }
                if (!page.IsNodeReady()) continue;
                _pendingPages.RemoveAt(i);
                try
                {
                    Button? create = page.Get("CreateRecipeButton").As<Button>();
                    if (create == null || create.GetParent()?.GetNodeOrNull(PinButtonName) != null) continue;
                    var pin = new Button
                    {
                        Name = PinButtonName,
                        Text = "+ Todo",
                        ThemeTypeVariation = create.ThemeTypeVariation,
                        SizeFlagsVertical = create.SizeFlagsVertical,
                        CustomMinimumSize = new Vector2(0, create.Size.Y),
                        TooltipText = "Todo List: add this recipe, with a goal",
                        FocusMode = Control.FocusModeEnum.None,
                    };
                    pin.Pressed += () => PinFromPage(page);
                    create.AddSibling(pin);
                }
                catch (Exception e) { _ctx.Log("Could not add Pin to a recipe page: " + e.Message); }
            }
        }
    }

    void PinFromPage(Control page)
    {
        if (_game == null || !GodotObject.IsInstanceValid(page)) return;
        object? action = page.GetType().GetProperty("Action",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)?.GetValue(page);
        (GameEntity? skill, string? recipe) = action switch
        {
            ArtisanActionComponent c => (c.Entity, c.SelectedRecipe?.Recipe.Id),
            CookingActionComponent c => (c.Entity, c.SelectedRecipe?.Recipe.Id),
            HerbloreActionComponent c => (c.Entity, c.SelectedRecipe?.Recipe.Id),
            _ => (null, null),
        };
        if (skill == null || recipe == null) return;
        OpenDialog(skill.Id, recipe, null);
    }
}
