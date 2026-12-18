using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GamesByMalcs.Melvor2.Data.Items;
using GamesByMalcs.Melvor2.Entities;
using GamesByMalcs.Melvor2.Entities.Bank;
using Godot;
using MelvorModLoader;

namespace TodoList;

/// <summary>
/// The list window (each pin as a card: what it makes, how far along, its ingredients as a tree with have / need and
/// the time to make what is missing) and the dialog that pins a recipe or changes a pin's amount.
/// </summary>
public partial class TodoListMod
{
    static readonly Color Gold = Look.Gold, Dim = Look.Dim, Good = Look.Good, Bad = Look.Bad,
        Panel = new(0.08f, 0.09f, 0.11f, 0.97f);

    CanvasLayer? _layer;
    VBoxContainer? _list;
    Label? _empty;
    string _shown = "";

    void Toggle()
    {
        if (_layer is { Visible: true }) { _layer.Visible = false; return; }
        if (_game == null) { _ctx.Log("Open a character first."); return; }
        if (_layer == null) BuildWindow();
        ReadMakers(force: true);
        _shown = "";
        _layer!.Visible = true;
        RefreshWindow();
    }

    void CloseAll()
    {
        if (_layer != null) _layer.Visible = false;
        if (_dialog != null) _dialog.Visible = false;
    }

    static StyleBoxFlat Box(Color background, Color? border = null, int margin = 16)
    {
        var box = new StyleBoxFlat { BgColor = background, BorderColor = border ?? background };
        box.SetBorderWidthAll(border == null ? 0 : 1);
        box.SetCornerRadiusAll(6);
        box.SetContentMarginAll(margin);
        return box;
    }

    static Label Text(string text, Color? color = null, int size = 0, bool expand = false)
    {
        var label = new Label { Text = text, VerticalAlignment = VerticalAlignment.Center };
        if (color != null) label.AddThemeColorOverride("font_color", color.Value);
        if (size > 0) label.AddThemeFontSizeOverride("font_size", size);
        if (expand) label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        return label;
    }

    static TextureRect Picture(Texture2D? texture, int size) => new()
    {
        Texture = texture, CustomMinimumSize = new Vector2(size, size),
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
    };

    void BuildWindow()
    {
        _layer = new CanvasLayer { Layer = 105, Visible = false };
        var shade = new ColorRect { Color = new Color(0, 0, 0, 0.5f) };   // like the game's own windows: the page dims, clicks stop here
        shade.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        shade.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) _layer!.Visible = false; };
        _layer.AddChild(shade);
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 10);

        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 8);
        head.AddChild(Picture(_pinIcon, 26));
        var hint = Text("Recipes from a skill or a recipe page, Mastery Guild tasks from their pin.", Dim, 13, expand: true);
        head.AddChild(hint);
        var add = Look.Button("+ Todo", Look.GreenButton);
        add.Pressed += () => OpenDialog(null, null, null);
        head.AddChild(add);
        column.AddChild(head);

        var inside = new VBoxContainer();
        inside.AddThemeConstantOverride("separation", 6);
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(720, 520), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(_list);
        _empty = Text("Nothing pinned yet. Press \"+ Todo\" here or next to Create on a recipe page, or the pin on a Mastery Guild task.", Dim);
        _empty.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _empty.CustomMinimumSize = new Vector2(600, 0);
        inside.AddChild(_empty);
        inside.AddChild(scroll);
        column.AddChild(Look.Column("Pinned", inside));
        column.AddChild(Text("Times are rough: today's bonuses, average luck, without preservation; the bank is shared inside a pin, not between pins.", Dim, 12));

        center.AddChild(Look.Window("Todo List", column, () => _layer!.Visible = false, out _));
        _layer.AddChild(center);
        _ctx.Tree.Root.AddChild(_layer);
    }

    /// <summary>Rebuilds the cards when anything shown changed (called every second while the window is open).</summary>
    void RefreshWindow()
    {
        if (_layer is not { Visible: true } || _list == null || _game == null) return;
        ReadMakers();
        BankEntity? bank = Bank(_game);
        long Have(Item item) => bank?.Inventory.GetQuantity(item) ?? 0;
        List<Pin> pins = Pins;
        // Pins from before Recipe Creations and Ingredients Remaining counted: they start counting now.
        bool started = false;
        foreach (Pin p in pins.Where(p => p.Kind == PinKind.Recipe && !p.Counting))
        {
            Maker? m = _makers.FirstOrDefault(x => x.Skill.Id == p.Skill && x.Id == p.Recipe);
            if (m == null) continue;
            Item? counted = p.Mode == PinMode.Left ? m.Costs.FirstOrDefault(c => c.Item.Id == p.Ingredient).Item
                : p.Mode == PinMode.Actions ? m.Product : null;
            if (counted != null) p.Baseline = Have(counted);
            p.Counting = true;
            started = true;
        }
        if (started) Save();
        // A recipe pin's plan, or a task pin's task (null when this game has no such task).
        var entries = pins.Select(p => p.Kind == PinKind.Task
            ? (Plan: (PinPlan?)null, Task: FindTask(p.Task))
            : (Plan: Planner.Make(p, _makers, _byProduct, Have), Task: null)).ToList();

        var key = new StringBuilder();
        for (int i = 0; i < pins.Count; i++)
        {
            if (entries[i].Plan is { } plan) Describe(plan, key);
            else key.Append(pins[i].Task).Append('|').Append(entries[i].Task is { } t ? TaskText(t.Task) + t.Task.IsComplete : "?").Append(';');
        }
        if (key.ToString() == _shown) return;
        _shown = key.ToString();

        foreach (Node old in _list.GetChildren()) { _list.RemoveChild(old); old.QueueFree(); }
        _empty!.Visible = pins.Count == 0;
        for (int i = 0; i < pins.Count; i++)
            _list.AddChild(entries[i].Plan is { } plan ? CardOf(plan, i, pins.Count) : TaskCard(pins[i], entries[i].Task, i, pins.Count));
    }

    Control TaskCard(Pin pin, (GameEntity Skill, GamesByMalcs.Melvor2.Components.MasteryGuild.ActiveMasteryGuildTask Task)? found, int index, int count)
    {
        bool done = found?.Task.IsComplete ?? false;
        VBoxContainer column = NewCard(done, out PanelContainer card);
        RichTextLabel sentence = Look.Sentence();
        if (found is not { } f) sentence.AppendText($"[color=#{Bad.ToHtml(false)}]{pin.Task} (not found in this game version)[/color]");
        else sentence.AppendText(TaskWords(f.Task));
        column.AddChild(TopRow(sentence, pin));
        if (found is { } g) column.AddChild(done ? Completed() : Look.Progress(TaskProgress(g.Task)));
        string info = found is { } h ? $"{h.Skill.DisplayName.Text} Mastery Guild · {h.Task.Task.Category.DisplayName.Text}" : "";
        column.AddChild(InfoRow(info, Dim, pin, index, count, edit: false));
        return card;
    }

    static void Describe(PinPlan plan, StringBuilder key)
    {
        key.Append(plan.Pin.Skill).Append(plan.Pin.Recipe).Append(plan.Pin.Mode).Append(plan.Pin.Amount)
            .Append('|').Append(plan.Status).Append(plan.Owned).Append('|').Append(plan.Actions).Append('|').Append(Planner.Time(plan.TotalSeconds)).Append(';');
        void Walk(Line l) { key.Append(l.Item.Id).Append(l.Need).Append('/').Append(l.Covered).Append(l.Maker?.Id).Append(','); foreach (Line c in l.Children) Walk(c); }
        foreach (Line l in plan.Ingredients) Walk(l);
    }

    Control CardOf(PinPlan plan, int index, int count)
    {
        Pin pin = plan.Pin;
        Maker? maker = plan.Maker;
        VBoxContainer column = NewCard(plan.Done, out PanelContainer card);
        RichTextLabel sentence = Look.Sentence();
        if (maker == null) sentence.AppendText($"[color=#{Bad.ToHtml(false)}]{pin.Recipe} (not found in this game version)[/color]");
        else Words(sentence, plan, maker);
        column.AddChild(TopRow(sentence, pin));
        if (maker == null) return card;

        if (plan.Done) column.AddChild(Completed());
        else if (plan.Progress >= 0) column.AddChild(Look.Progress(plan.Progress));

        string info = $"{maker.Skill.DisplayName.Text} · {maker.Name}";
        if (!plan.Done)
        {
            if (plan.Actions > 0) info += $" · {plan.Actions:N0} action{(plan.Actions == 1 ? "" : "s")}";   // none: its yield per action is unknown
            string own = Planner.Time(plan.OwnSeconds), total = Planner.Time(plan.TotalSeconds);
            if (own != "" && plan.Ingredients.Any(l => l.Seconds > 0)) info += $" ({own})";
            if (total != "") info += $" · total {total}{(plan.Partial ? "+" : "")}";
            if (!maker.Unlocked) info += " · locked";
        }
        column.AddChild(InfoRow(info, maker.Unlocked ? Dim : Bad, pin, index, count, edit: true));
        if (!plan.Done)
            foreach (Line line in plan.Ingredients) AddLine(column, line, 0);
        return card;
    }

    /// <summary>The goal in the game's words: "Gain 12 / 100 [icon] Bronze Bars from Smithing".</summary>
    static void Words(RichTextLabel t, PinPlan plan, Maker maker)
    {
        Pin pin = plan.Pin;
        string skill = maker.Skill.DisplayName.Text;
        // as the game writes a goal's numbers: bold, orange until done, then green
        Color number = plan.Done ? Colors.Green : Colors.Orange;
        void Gold(string text) { t.PushBold(); t.PushColor(number); t.AddText(text); t.Pop(); t.Pop(); }
        void Thing(Item? item, string name)
        {
            if (item?.Icon != null) { t.AddText(" "); t.AddImage(item.Icon, 20, 20, null, InlineAlignment.Center); }
            t.AddText(" ");
            t.PushBold(); t.AddText(name); t.Pop();
        }
        string Plural(Item? item) => item?.DisplayName.GetPluralText(2) ?? maker.Name;
        switch (pin.Mode)
        {
            case PinMode.Gained:
                t.AddText("Gain "); Gold($"{Math.Min(plan.Count, pin.Amount):N0} / {pin.Amount:N0}"); Thing(maker.Product, Plural(maker.Product)); t.AddText($" from {skill}");
                break;
            case PinMode.Items:
                t.AddText("Own "); Gold($"{Math.Min(plan.Count, pin.Amount):N0} / {pin.Amount:N0}"); Thing(maker.Product, Plural(maker.Product));
                break;
            case PinMode.Spent when plan.Ingredient != null:
                t.AddText("Spend "); Gold($"{Math.Min(plan.Count, pin.Amount):N0} / {pin.Amount:N0}"); Thing(plan.Ingredient, Plural(plan.Ingredient)); t.AddText($" in {skill}");
                break;
            case PinMode.Left when plan.Ingredient != null:
                t.AddText("Use"); Thing(plan.Ingredient, Plural(plan.Ingredient)); t.AddText($" in {skill} until "); Gold($"{pin.Amount:N0}"); t.AddText(" are left (");
                Gold($"{plan.Count:N0}"); t.AddText(" now)");
                break;
            case PinMode.Actions:
                t.AddText("Create "); Gold($"{pin.Amount:N0}"); t.AddText(" ×"); Thing(maker.Product ?? null, maker.Name); t.AddText($" in {skill}");
                break;
            default:
                t.AddText($"{maker.Name}: {plan.Status}");
                break;
        }
    }

    /// <summary>The task's own words with the game's markup (its gold numbers), like its card.</summary>
    static string TaskWords(GamesByMalcs.Melvor2.Components.MasteryGuild.ActiveMasteryGuildTask task)
    {
        try
        {
            string? words = task.ActiveGoal?.GetBaseLocalDescription();
            if (string.IsNullOrWhiteSpace(words)) words = task.ConditionGoal?.GetTaskDescription(false, false);
            if (string.IsNullOrWhiteSpace(words)) words = task.TriggerGoal?.GetLocalDescription();
            return string.IsNullOrWhiteSpace(words) ? TaskText(task) : words;
        }
        catch (Exception) { return TaskText(task); }
    }

    static VBoxContainer NewCard(bool done, out PanelContainer card)
    {
        card = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        card.AddThemeStyleboxOverride("panel", Look.Card());
        if (done) card.Modulate = Look.DoneFade;
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 4);
        card.AddChild(column);
        return column;
    }

    /// <summary>The sentence, and the solid pin in the corner that unpins.</summary>
    Control TopRow(RichTextLabel sentence, Pin pin)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        row.AddChild(sentence);
        var unpin = new TextureButton
        {
            TextureNormal = _pinIcon, IgnoreTextureSize = true, StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(24, 24), SizeFlagsVertical = Control.SizeFlags.ShrinkBegin,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand, FocusMode = Control.FocusModeEnum.None, TooltipText = "Unpin",
        };
        unpin.Pressed += () => { Pins.Remove(pin); Save(); _shown = ""; RefreshWindow(); };
        row.AddChild(unpin);
        return row;
    }

    static Label Completed()
    {
        var label = new Label { Text = "Completed" };
        label.AddThemeColorOverride("font_color", Good);
        label.AddThemeFontSizeOverride("font_size", 16);
        return label;
    }

    /// <summary>A dim line (skill, times) with small move and edit buttons on its right.</summary>
    Control InfoRow(string info, Color color, Pin pin, int index, int count, bool edit)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 2);
        row.AddChild(Text(info, color, 13, expand: true));
        row.AddChild(SmallButton("▲", "Move up", index > 0, () => Move(pin, -1)));
        row.AddChild(SmallButton("▼", "Move down", index < count - 1, () => Move(pin, 1)));
        if (edit) row.AddChild(SmallButton("Edit", "Change the goal", true, () => OpenDialog(pin.Skill, pin.Recipe, pin)));
        return row;
    }

    void AddLine(VBoxContainer column, Line line, int depth)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        row.AddChild(new Control { CustomMinimumSize = new Vector2(12 + depth * 22, 0) });
        row.AddChild(Picture(line.Item.Icon, 24));
        row.AddChild(Text(line.Item.DisplayName.GetPluralText(2), null, 14, expand: true));
        bool enough = line.Missing <= 0;
        row.AddChild(Text($"{line.Covered:N0} / {line.Need:N0}", enough ? Good : Bad, 14));
        string how;
        if (enough) how = "✓";
        else if (line.Maker == null) how = $"missing {line.Missing:N0}";
        else
        {
            string time = Planner.Time(line.Seconds);
            how = $"{line.Maker.Skill.DisplayName.Text}: {line.Maker.Name} ×{line.Actions:N0}" + (time == "" ? "" : $" {time}");
            if (!line.Maker.Unlocked) how += " (locked)";
        }
        var label = Text(how, enough ? Good : Dim, 13);
        label.CustomMinimumSize = new Vector2(260, 0);
        label.HorizontalAlignment = HorizontalAlignment.Right;
        label.ClipText = true;
        label.TooltipText = how;
        label.MouseFilter = Control.MouseFilterEnum.Pass;
        row.AddChild(label);
        column.AddChild(row);
        foreach (Line child in line.Children) AddLine(column, child, depth + 1);
    }

    static Button SmallButton(string text, string tip, bool enabled, Action pressed)
    {
        var button = new Button { Text = text, Flat = true, FocusMode = Control.FocusModeEnum.None, MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        button.AddThemeFontSizeOverride("font_size", 13);
        button.AddThemeColorOverride("font_color", Dim);
        button.TooltipText = tip;
        button.Disabled = !enabled;
        button.Pressed += pressed;
        return button;
    }

    void Move(Pin pin, int by)
    {
        List<Pin> pins = Pins;
        int at = pins.IndexOf(pin), to = at + by;
        if (at < 0 || to < 0 || to >= pins.Count) return;
        pins.RemoveAt(at);
        pins.Insert(to, pin);
        Save();
        _shown = "";
        RefreshWindow();
    }

}
