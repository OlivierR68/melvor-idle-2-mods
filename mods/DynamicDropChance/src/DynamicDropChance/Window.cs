using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace DynamicDropChance;

/// <summary>
/// The window: the settings on the left (combat drops, pets), on the right the drops whose chance is raised now and
/// the skill pets still to find with their chance. Also the short messages shown when a drop's chance goes up.
/// </summary>
public partial class DynamicDropChanceMod
{
    static readonly Color Gold = new(0.9f, 0.75f, 0.35f), Dim = new(0.65f, 0.65f, 0.65f);

    CanvasLayer? _layer;
    VBoxContainer? _drops, _petList;
    Label? _dropsTitle;

    void Toggle()
    {
        if (_layer is { Visible: true }) { _layer.Visible = false; return; }
        if (_game == null) { _ctx.Log("Open a character first."); return; }
        if (_layer == null) BuildPanel();
        FillLists();
        _layer!.Visible = true;
    }

    void CloseWindow() { if (_layer != null) _layer.Visible = false; }

    void BuildPanel()
    {
        _layer = new CanvasLayer { Layer = 100, Visible = false };
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", Box(0.97f));   // the game's own pop-up style is transparent

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 10);
        var head = new HBoxContainer();
        var title = new Label { Text = "DYNAMIC DROP CHANCES", Modulate = Gold, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        title.AddThemeFontSizeOverride("font_size", 22);
        head.AddChild(title);
        var close = new Button { Text = "Close" };
        close.Pressed += CloseWindow;
        head.AddChild(close);
        column.AddChild(head);
        column.AddChild(new HSeparator());

        var columns = new HBoxContainer();
        columns.AddThemeConstantOverride("separation", 16);
        columns.AddChild(BuildSettings());
        columns.AddChild(new VSeparator());
        columns.AddChild(BuildLists());
        column.AddChild(columns);

        panel.AddChild(column);
        center.AddChild(panel);
        _layer.AddChild(center);
        _ctx.Tree.Root.AddChild(_layer);
    }

    static StyleBoxFlat Box(float alpha)
    {
        var box = new StyleBoxFlat { BgColor = new Color(0.08f, 0.09f, 0.11f, alpha), BorderColor = Gold };
        box.SetBorderWidthAll(1);
        box.SetCornerRadiusAll(6);
        box.SetContentMarginAll(16);
        return box;
    }

    // ---------------------------------------------------------------- left: the settings

    Control BuildSettings()
    {
        var left = new VBoxContainer { CustomMinimumSize = new Vector2(380, 0) };
        left.AddThemeConstantOverride("separation", 8);
        left.AddChild(new Label { Text = "Rare drops", Modulate = Gold });
        left.AddChild(Check("Raise only drops not found yet", _settings.FirstDropOnly, v => _settings.FirstDropOnly = v));
        left.AddChild(Number("Raise drops rarer than (%)", _settings.Threshold * 100, 0.01, 99.99, 0.01, v => _settings.Threshold = v / 100));
        left.AddChild(Number("Maximum multiplier", _settings.MaxMultiplier, 1, 1000, 1, v => _settings.MaxMultiplier = v));
        left.AddChild(Number("Loot chance multiplier", _settings.LootChanceMultiplier, 1, 100, 0.1, v => _settings.LootChanceMultiplier = v));
        left.AddChild(Number("Custom multiplier", _settings.CustomMultiplier, 1, 1000, 0.1, v => _settings.CustomMultiplier = v));
        left.AddChild(Check("Dungeon reward tables too (by completions)", _settings.Dungeons, v => _settings.Dungeons = v));
        left.AddChild(Check("Message when a drop's chance goes up", _settings.Notify, v => _settings.Notify = v));
        left.AddChild(new HSeparator());
        left.AddChild(new Label { Text = "Skills and containers", Modulate = Gold });
        var skills = new VBoxContainer();
        foreach (string group in Settings.SkillGroups.OrderBy(g => g != Settings.Opening))
            skills.AddChild(Check(group == Settings.Opening ? "Opening (geodes, nests, chests)" : group,
                _settings.IsOn(group), v => _settings.Skills[group] = v));
        left.AddChild(skills);
        left.AddChild(new HSeparator());
        left.AddChild(new Label { Text = "Skill pets", Modulate = Gold });
        left.AddChild(Check("Pets get likelier with the skill's XP", _settings.PetsEnabled, v => _settings.PetsEnabled = v));
        left.AddChild(Number("Pet multiplier", _settings.PetMultiplier, 1, 1000, 0.1, v => _settings.PetMultiplier = v));
        left.AddChild(new Label
        {
            Text = "A drop rarer than the limit is multiplied by tries × its chance (rounded up), up to the maximum, " +
                   "then by the custom multiplier. A pet's chance doubles, triples... each time the skill's XP passes " +
                   "what the pet expects again.",
            Modulate = Dim, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(380, 0),
        });
        return left;
    }

    Control Check(string text, bool value, Action<bool> set)
    {
        var box = new CheckBox { Text = text, ButtonPressed = value };
        box.Toggled += v => { set(v); SettingsChanged(); };
        return box;
    }

    Control Number(string text, double value, double min, double max, double step, Action<double> set)
    {
        var row = new HBoxContainer();
        row.AddChild(new Label { Text = text, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        var spin = new SpinBox { MinValue = min, MaxValue = max, Step = step, Value = value, CustomMinimumSize = new Vector2(110, 0) };
        spin.ValueChanged += v => { set(v); SettingsChanged(); };
        row.AddChild(spin);
        return row;
    }

    // ---------------------------------------------------------------- right: what is raised now

    Control BuildLists()
    {
        var right = new VBoxContainer { CustomMinimumSize = new Vector2(520, 0) };
        _dropsTitle = new Label { Modulate = Gold };
        right.AddChild(_dropsTitle);
        right.AddChild(List(260, out _drops));
        right.AddChild(new Label { Text = "Skill pets not found yet", Modulate = Gold });
        right.AddChild(List(200, out _petList));
        return right;
    }

    static Control List(float height, out VBoxContainer rows)
    {
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(520, height), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        rows = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scroll.AddChild(rows);
        return scroll;
    }

    /// <summary>A line of a list: the skill's icon, the item's or pet's icon (same size, spaced), the text; the rest in its tooltip.</summary>
    static void AddRow(VBoxContainer rows, Texture2D? skill, Texture2D? icon, string text, string tooltip)
    {
        var row = new HBoxContainer { TooltipText = tooltip, MouseFilter = Control.MouseFilterEnum.Stop };
        row.AddThemeConstantOverride("separation", 8);
        row.AddChild(Icon(skill, 32));
        row.AddChild(Icon(icon, 32));
        row.AddChild(new Label { Text = text, ClipText = true, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Pass });
        rows.AddChild(row);
    }

    static TextureRect Icon(Texture2D? texture, int size) => new()
    {
        Texture = texture, CustomMinimumSize = new Vector2(size, size), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        MouseFilter = Control.MouseFilterEnum.Pass,
    };

    void FillLists()
    {
        if (_drops == null || _petList == null || _dropsTitle == null) return;
        foreach (Node row in _drops.GetChildren()) row.QueueFree();
        foreach (Node row in _petList.GetChildren()) row.QueueFree();
        var raised = Sources.SelectMany(Boosts.Changed)
            .OrderBy(r => r.BaseChance).ToList();
        _dropsTitle.Text = $"Drops with a raised chance ({raised.Count})";
        foreach (Raised r in raised)
            AddRow(_drops, _groupIcons.GetValueOrDefault(r.Source.Group), r.Item.Icon,
                $"{Name(r.Item)}: {Rules.Percent(r.BaseChance)} → {Rules.Percent(r.Chance)}",
                $"From {r.Source.Name} ({r.Source.Count():N0} {r.Source.Unit})");
        foreach (var (pet, trigger, skill, icon, active) in _pets.OrderBy(p => p.Skill))
        {
            if (active is { IsUnlocked: true }) continue;
            AddRow(_petList, icon, pet.Icon,
                $"{pet.DisplayName.Text}: {Rules.Percent(1 / Boosts.BaseScale(trigger))} → {Rules.Percent(1 / trigger.ScaleFactor)}",
                $"{skill}: chance per XP gained ({trigger.Component.Xp:N0} XP)");
        }
    }

    // ---------------------------------------------------------------- messages

    VBoxContainer? _toasts;

    /// <summary>The messages the game's thread queued, each shown for a few seconds at the top of the screen.</summary>
    void ShowMessages()
    {
        List<string> lines;
        lock (_lock)
        {
            if (_messages.Count == 0) return;
            lines = _messages.ToList();
            _messages.Clear();
        }
        // Offline progress can raise many at once: a few lines and a count.
        if (lines.Count > 4) lines = lines.Take(3).Append($"… and {lines.Count - 3} more drop chances went up").ToList();
        if (_toasts == null)
        {
            var layer = new CanvasLayer { Layer = 99 };
            _toasts = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            _toasts.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
            _toasts.Position += new Vector2(-260, 80);
            layer.AddChild(_toasts);
            _ctx.Tree.Root.AddChild(layer);
        }
        foreach (string line in lines)
        {
            var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(520, 0) };
            var box = Box(0.9f);
            box.SetContentMarginAll(8);
            panel.AddThemeStyleboxOverride("panel", box);
            panel.AddChild(new Label { Text = line, AutowrapMode = TextServer.AutowrapMode.WordSmart });
            _toasts.AddChild(panel);
            _ctx.Tree.CreateTimer(6).Timeout += panel.QueueFree;
            _ctx.Log(line);
        }
        if (_layer is { Visible: true }) FillLists();
    }
}
