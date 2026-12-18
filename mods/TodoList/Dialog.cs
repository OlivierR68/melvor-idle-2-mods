using System;
using System.Collections.Generic;
using System.Linq;
using GamesByMalcs.Melvor2.Data.Items;
using GamesByMalcs.Melvor2.Entities;
using GamesByMalcs.Melvor2.Entities.Bank;
using Godot;

namespace TodoList;

/// <summary>
/// The dialog that adds a recipe to the Todo list or changes a pin. From the list's "+ Todo" it shows a skill list, a
/// search and the skill's recipes; from a recipe page's "+ Todo" (or Edit) only that recipe. The goal is one of the
/// game's own stop options: Recipe Creations, Products Gained, Products Owned, Ingredients Spent, Ingredients
/// Remaining (the last two with the ingredient to count).
/// </summary>
public partial class TodoListMod
{
    static readonly (PinMode Mode, string Text)[] Goals =
    {
        (PinMode.Actions, "Recipe Creations"),
        (PinMode.Gained, "Products Gained"),
        (PinMode.Items, "Products Owned"),
        (PinMode.Spent, "Ingredients Spent"),
        (PinMode.Left, "Ingredients Remaining"),
    };

    CanvasLayer? _dialog;
    Label? _dialogTitle, _dialogError, _fixedName, _fixedSkill, _amountLabel;
    TextureRect? _fixedIcon;
    Control? _pickBox, _fixedBox, _ingredientRow;
    OptionButton? _skillList, _goal, _ingredient;
    LineEdit? _search;
    ItemList? _recipes;
    SpinBox? _amount;
    Button? _confirm;
    List<GameEntity> _skills = new();
    List<Maker> _shownRecipes = new();
    Maker? _fixed;
    Pin? _editing;
    Button? _moveFirst, _moveLast;
    bool _gatheringSkill;

    /// <summary>
    /// Adds a recipe: <paramref name="recipe"/> given (a recipe page), only that one; otherwise picked in the dialog.
    /// With <paramref name="editing"/>, changes that pin's goal.
    /// </summary>
    void OpenDialog(string? skill, string? recipe, Pin? editing, string? product = null)
    {
        if (_game == null) return;
        if (_dialog == null) BuildDialog();
        ReadMakers(force: true);
        _editing = editing;
        _fixed = recipe == null ? null
            : recipe == "" ? Catalog.ItemSource(_makers, _game, skill ?? "", editing?.Product ?? product ?? "")
            : _makers.FirstOrDefault(m => m.Skill.Id == skill && m.Id == recipe && (editing?.Product is { Length: > 0 } p ? m.Product?.Id == p : m.Main))
              ?? _makers.FirstOrDefault(m => m.Skill.Id == skill && m.Id == recipe);
        _pickBox!.Visible = _fixed == null;
        _fixedBox!.Visible = _fixed != null;
        if (_fixed != null)
        {
            bool item = _fixed.Gathering && recipe == "";
            _fixedIcon!.Texture = item ? _fixed.Product?.Icon : _fixed.Icon ?? _fixed.Product?.Icon;
            _fixedName!.Text = (item ? _fixed.Product!.DisplayName.GetPluralText(2) : _fixed.Name) + (_fixed.Unlocked ? "" : "  (locked)");
            _fixedSkill!.Text = _fixed.Skill.DisplayName.Text;
        }
        else
        {
            _skills = Catalog.Skills(_makers, _game);
            _skillList!.Clear();
            foreach (GameEntity s in _skills) _skillList.AddIconItem(s.Icon, s.DisplayName.Text);
            if (_skills.Count > 0) _skillList.Select(Math.Max(0, _skills.FindIndex(s => s.Id == (skill ?? ActiveSkill()))));
            _search!.Text = "";
            FillRecipes(null);
        }
        _dialogError!.Text = "";
        _dialogTitle!.Text = editing == null ? "Add to Todo" : "Change the goal";
        _confirm!.Text = editing == null ? "Add" : "Save";
        UpdateMoveButtons();
        _amount!.MinValue = 0;
        _amount.MaxValue = int.MaxValue;
        _amount.Value = editing?.Amount ?? 1;   // the game's stop options start at 1
        UpdateGoal(editing?.Mode ?? PinMode.Actions, editing?.Ingredient);
        _dialog!.Visible = true;
        _amount.GetLineEdit().GrabFocus();
        _amount.GetLineEdit().SelectAll();
    }

    /// <summary>The skill being trained now, to open the dialog on it.</summary>
    string? ActiveSkill() => _game?.ActionManager.ActiveActions.FirstOrDefault()?.Entity.Id;

    void BuildDialog()
    {
        _dialog = new CanvasLayer { Layer = 106, Visible = false };
        var shade = new ColorRect { Color = new Color(0, 0, 0, 0.45f) };   // blocks clicks under the dialog
        shade.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _dialog.AddChild(shade);
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        var column = new VBoxContainer { CustomMinimumSize = new Vector2(500, 0) };
        column.AddThemeConstantOverride("separation", 8);

        // Picking a recipe: the skill, a search, the skill's recipes.
        var pick = new VBoxContainer();
        pick.AddThemeConstantOverride("separation", 8);
        _skillList = Look.Option();
        _skillList.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _skillList.AddThemeConstantOverride("icon_max_width", 24);
        _skillList.ItemSelected += _ => FillRecipes(null);
        // the skill and the search side by side
        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 8);
        _skillList.SizeFlagsStretchRatio = 1;
        top.AddChild(_skillList);
        _search = new LineEdit { PlaceholderText = "Search...", ClearButtonEnabled = true, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1 };
        _search.TextChanged += _ => FillRecipes(null);
        top.AddChild(_search);
        pick.AddChild(top);
        _recipes = new ItemList { CustomMinimumSize = new Vector2(0, 280), FixedIconSize = new Vector2I(28, 28), SelectMode = ItemList.SelectModeEnum.Single };
        _recipes.ItemSelected += _ => UpdateGoal(CurrentGoal(), CurrentIngredient()?.Id);
        _recipes.ItemActivated += _ => Confirm();
        pick.AddChild(_recipes);
        _pickBox = pick;
        column.AddChild(pick);

        // One recipe, given.
        var fixedRow = new HBoxContainer();
        fixedRow.AddThemeConstantOverride("separation", 10);
        _fixedIcon = Picture(null, 40);
        fixedRow.AddChild(_fixedIcon);
        var names = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        names.AddThemeConstantOverride("separation", 0);
        _fixedName = Text("", null, 18);
        _fixedSkill = Text("", Dim, 13);
        names.AddChild(_fixedName);
        names.AddChild(_fixedSkill);
        fixedRow.AddChild(names);
        _fixedBox = fixedRow;
        column.AddChild(fixedRow);

        var goalRow = new HBoxContainer();
        goalRow.AddThemeConstantOverride("separation", 8);
        goalRow.AddChild(Width(Text("Goal")));
        _goal = Look.Option();
        _goal.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        foreach ((_, string text) in Goals) _goal.AddItem(text);
        _goal.ItemSelected += _ => UpdateGoal(CurrentGoal(), CurrentIngredient()?.Id);
        goalRow.AddChild(_goal);
        column.AddChild(goalRow);

        var ingredientRow = new HBoxContainer();
        ingredientRow.AddThemeConstantOverride("separation", 8);
        ingredientRow.AddChild(Width(Text("Ingredient")));
        _ingredient = Look.Option();
        _ingredient.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _ingredient.AddThemeConstantOverride("icon_max_width", 24);
        _ingredient.ItemSelected += _ => ApplyCap();
        ingredientRow.AddChild(_ingredient);
        _ingredientRow = ingredientRow;
        column.AddChild(ingredientRow);

        var amountRow = new HBoxContainer();
        amountRow.AddThemeConstantOverride("separation", 8);
        _amountLabel = Width(Text("How many"));
        amountRow.AddChild(_amountLabel);
        _amount = new SpinBox { MinValue = 0, MaxValue = int.MaxValue, Step = 1, Rounded = true, Value = 1, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _amount.GetLineEdit().TextSubmitted += _ => Confirm();
        amountRow.AddChild(_amount);
        column.AddChild(amountRow);

        _dialogError = Text("", Bad);
        column.AddChild(_dialogError);

        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 8);
        // editing only: move the card to the top or the bottom of the list, at once
        _moveFirst = Look.Button("Move first");
        _moveFirst.TooltipText = "Put this card at the top of the list";
        _moveFirst.Pressed += () => MoveEdited(first: true);
        buttons.AddChild(_moveFirst);
        _moveLast = Look.Button("Move last");
        _moveLast.TooltipText = "Put this card at the bottom of the list";
        _moveLast.Pressed += () => MoveEdited(first: false);
        buttons.AddChild(_moveLast);
        buttons.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        Button cancel = Look.Button("Cancel");
        cancel.Pressed += () => _dialog!.Visible = false;
        buttons.AddChild(cancel);
        _confirm = Look.Button("Add", Look.GreenButton);
        _confirm.Pressed += Confirm;
        buttons.AddChild(_confirm);
        column.AddChild(buttons);

        center.AddChild(Look.Window("Add to Todo", column, () => _dialog!.Visible = false, out Label title));
        _dialogTitle = title;
        _dialog.AddChild(center);
        _ctx.Tree.Root.AddChild(_dialog);
    }

    static Label Width(Label label)
    {
        label.CustomMinimumSize = new Vector2(90, 0);
        return label;
    }

    void FillRecipes(string? select)
    {
        if (_recipes == null || _skillList == null || _skills.Count == 0) return;
        GameEntity skill = _skills[Math.Clamp(_skillList.Selected, 0, _skills.Count - 1)];
        string search = _search?.Text.Trim() ?? "";
        string? keep = select ?? (_recipes.GetSelectedItems() is { Length: > 0 } sel && sel[0] < _shownRecipes.Count
            ? (_shownRecipes[sel[0]].Gathering ? _shownRecipes[sel[0]].Product?.Id : _shownRecipes[sel[0]].Id) : null);
        var skillMakers = _makers.Where(m => m.Skill == skill && !m.Quest).ToList();
        // A gathering skill has no recipes: its products (logs, nests, seeds, gems, fish), each from its best place.
        bool gathering = _gatheringSkill = skillMakers.Count > 0 && skillMakers.All(m => m.Gathering);
        // Without recipes, the search also finds a place (a monster, an area, a dungeon, a tree): only what comes
        // from there, naming only those places.
        bool Has(string? text) => text != null && text.Contains(search, StringComparison.OrdinalIgnoreCase);
        if (gathering && search != "")
            skillMakers = skillMakers.Where(x => Has(x.Name) || Has(x.Area) || Has(x.Product?.DisplayName.GetPluralText(1)) || Has(x.Product?.DisplayName.GetPluralText(2))).ToList();
        IEnumerable<Maker> rows = gathering
            ? skillMakers.Where(m => m.Product != null).Select(m => m.Product!).Distinct()
                .Select(p => Catalog.BestSource(skillMakers, skill.Id, p.Id)!)
            : skillMakers.Where(m => m.Main);
        _shownRecipes = rows
            .Where(m => search == "" || gathering || Has(m.Name) || Has(m.Product?.DisplayName.GetPluralText(1)))
            // by unlock level, as the game lists them (a gathered item by its lowest place)
            .OrderBy(m => gathering ? skillMakers.Where(x => x.Product == m.Product).Min(x => x.Level) : m.Level)
            .ToList();
        _recipes.Clear();
        foreach (Maker m in _shownRecipes)
        {
            // a gathered item names every place it comes from, the best first
            string[] sources = gathering
                ? skillMakers.Where(x => x.Product == m.Product).OrderByDescending(x => x == m).Select(x => x.Name).Distinct().ToArray()
                : Array.Empty<string>();
            string name = gathering ? $"{m.Product!.DisplayName.GetPluralText(2)} ({string.Join(", ", sources)})"
                : m.Product != null && m.Product.DisplayName.GetPluralText(1) != m.Name ? $"{m.Name} ({m.Product.DisplayName.GetPluralText(1)})" : m.Name;
            // too low a level (for every place, for a gathered item): greyed out and not selectable
            bool levelLocked = gathering ? skillMakers.Where(x => x.Product == m.Product).All(x => x.LevelLocked) : m.LevelLocked;
            int level = gathering ? skillMakers.Where(x => x.Product == m.Product).Min(x => x.Level) : m.Level;
            string label = levelLocked ? $"{name}  (level {level})" : m.Unlocked ? name : name + "  (locked)";
            int i = _recipes.AddItem(label, gathering ? m.Product!.Icon : m.Icon ?? m.Product?.Icon);
            if (!m.Unlocked || levelLocked) _recipes.SetItemCustomFgColor(i, Dim);
            if (levelLocked) _recipes.SetItemSelectable(i, false);
            _recipes.SetItemTooltip(i, name);
        }
        int at = keep == null ? -1 : _shownRecipes.FindIndex(m => (gathering ? m.Product?.Id : m.Id) == keep);
        if (at >= 0 && !_recipes.IsItemSelectable(at)) at = -1;
        if (at < 0) for (int j = 0; j < _shownRecipes.Count; j++) if (_recipes.IsItemSelectable(j)) { at = j; break; }   // something is always picked, so the goals fit it
        if (at >= 0) { _recipes.Select(at); _recipes.EnsureCurrentIsVisible(); }
        UpdateGoal(CurrentGoal(), CurrentIngredient()?.Id);
    }

    Maker? SelectedRecipe() => _fixed ??
        (_recipes?.GetSelectedItems() is { Length: > 0 } sel && sel[0] < _shownRecipes.Count ? _shownRecipes[sel[0]] : null);

    PinMode CurrentGoal() => _goal == null ? PinMode.Actions : Goals[Math.Clamp(_goal.Selected, 0, Goals.Length - 1)].Mode;

    Item? CurrentIngredient()
    {
        Maker? maker = SelectedRecipe();
        return maker != null && _ingredient != null && _ingredient.Selected >= 0 && _ingredient.Selected < maker.Costs.Count
            ? maker.Costs[_ingredient.Selected].Item : null;
    }

    /// <summary>Shows the goals the selected recipe allows (products need a product, ingredients an ingredient) and the ingredient list.</summary>
    void UpdateGoal(PinMode want, string? ingredient)
    {
        if (_goal == null || _ingredient == null) return;
        Maker? maker = SelectedRecipe();
        bool products = maker?.Product != null, ingredients = maker?.Costs.Count > 0;
        bool gathering = maker?.Gathering ?? (_fixed == null && _gatheringSkill);   // no recipe to create: only the products count
        for (int i = 0; i < Goals.Length; i++)
            _goal.SetItemDisabled(i, Goals[i].Mode switch
            {
                PinMode.Items or PinMode.Gained => !products,
                PinMode.Spent or PinMode.Left => !ingredients,
                _ => gathering,
            });
        int at = Array.FindIndex(Goals, g => g.Mode == want);
        if (at < 0 || _goal.IsItemDisabled(at))
        {
            at = 0;
            for (int i = 0; i < Goals.Length; i++) if (!_goal.IsItemDisabled(i)) { at = i; break; }
        }
        _goal.Select(at);

        _ingredient.Clear();
        if (maker != null)
            foreach ((Item item, int quantity) in maker.Costs)
                _ingredient.AddIconItem(item.Icon, $"{item.DisplayName.GetPluralText(2)} ({quantity} per action)");
        int pick = maker == null ? -1 : maker.Costs.FindIndex(c => c.Item.Id == ingredient);
        if (_ingredient.ItemCount > 0) _ingredient.Select(Math.Max(0, pick));
        PinMode goal = Goals[at].Mode;
        _ingredientRow!.Visible = goal is PinMode.Spent or PinMode.Left;
        _amountLabel!.Text = goal == PinMode.Left ? "Until left" : "How many";
        ApplyCap();
    }

    /// <summary>
    /// The limits of the game's stop options (ItemCurrencyQuantityStopOptionView.UpdateCap): Recipe Creations at least 1;
    /// Products Owned more than the bank holds; Ingredients Remaining fewer than it holds; the number moves into them.
    /// </summary>
    void ApplyCap()
    {
        if (_amount == null || _game == null) return;
        Maker? maker = SelectedRecipe();
        BankEntity? bank = Bank(_game);
        long Have(Item? item) => item == null ? 0 : bank?.Inventory.GetQuantity(item) ?? 0;
        double min = 0, max = int.MaxValue;
        switch (CurrentGoal())
        {
            case PinMode.Actions: min = 1; break;
            case PinMode.Items: min = Math.Min(int.MaxValue, Have(maker?.Product) + 1); break;
            case PinMode.Left: max = Math.Max(0, Have(CurrentIngredient()) - 1); break;
        }
        double value = Math.Clamp(_amount.Value, min, max);
        _amount.MinValue = 0;
        _amount.MaxValue = int.MaxValue;
        _amount.SetValueNoSignal(value);
        _amount.MinValue = min;
        _amount.MaxValue = max;
    }

    /// <summary>
    /// The number in the box as typed: the SpinBox takes typed text in only when it loses focus or after its own Enter,
    /// and Enter here (or the Add button, which takes no focus) comes first, so its Value would still be the old one.
    /// </summary>
    long TypedAmount()
    {
        string typed = new string(_amount!.GetLineEdit().Text.Where(char.IsDigit).ToArray());
        if (typed.Length > 0 && long.TryParse(typed, out long n))
        {
            n = Math.Clamp(n, (long)_amount.MinValue, (long)_amount.MaxValue);
            _amount.SetValueNoSignal(n);
            return n;
        }
        return (long)Math.Max(0, _amount.Value);
    }

    void Confirm()
    {
        if (_game == null || _dialog is not { Visible: true }) return;
        Maker? maker = SelectedRecipe();
        if (maker == null) { _dialogError!.Text = "Choose a recipe first."; return; }
        PinMode mode = CurrentGoal();
        Item? ingredient = mode is PinMode.Spent or PinMode.Left ? CurrentIngredient() : null;
        if (mode is PinMode.Spent or PinMode.Left && ingredient == null) { _dialogError!.Text = "Choose an ingredient."; return; }
        long amount = TypedAmount();

        BankEntity? bank = Bank(_game);
        long Have(Item? item) => item == null ? 0 : bank?.Inventory.GetQuantity(item) ?? 0;
        // a gathering pin keeps only its item, from the best place each time
        Pin pin = _editing ?? new Pin { Skill = maker.Skill.Id, Recipe = maker.Gathering ? "" : maker.Id, Product = maker.Product?.Id ?? "" };
        // Gained and Spent count from now, unless the goal stays what it was (only the number changed).
        bool sameGoal = _editing != null && _editing.Mode == mode && _editing.Ingredient == (ingredient?.Id ?? "");
        if (!sameGoal)
            pin.Baseline = mode switch
            {
                PinMode.Gained or PinMode.Actions => maker.Product != null ? Have(maker.Product) : 0,
                PinMode.Spent or PinMode.Left => Have(ingredient),
                _ => 0,
            };
        if (!sameGoal) (pin.Got, pin.Used) = (0, 0);
        pin.Counting = true;
        pin.Tracked = true;
        pin.Mode = mode;
        pin.Ingredient = ingredient?.Id ?? "";
        pin.Amount = amount;
        if (_editing == null) Pins.Add(pin);
        Save();
        _dialog.Visible = false;
        _shown = "";
        if (_layer is not { Visible: true }) Toggle();
        else RefreshWindow();
    }

    void UpdateMoveButtons()
    {
        int at = _editing == null ? -1 : Pins.IndexOf(_editing);
        _moveFirst!.Visible = _moveLast!.Visible = at >= 0;
        _moveFirst.Disabled = at <= 0;
        _moveLast.Disabled = at < 0 || at == Pins.Count - 1;
    }

    void MoveEdited(bool first)
    {
        if (_editing == null) return;
        int at = Pins.IndexOf(_editing);
        if (at >= 0) Move(_editing, first ? -at : Pins.Count - 1 - at);
        UpdateMoveButtons();
    }
}
