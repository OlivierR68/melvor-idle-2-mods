using System;
using System.Collections.Generic;
using System.Linq;
using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.Data.Items;
using Godot;
using MelvorModLoader;

namespace NtfyMe;

/// <summary>
/// The window: the notifications on the left (each with edit and remove), the form that adds or edits one on the
/// right ("when" [kind], how many, which item or skill, like Action Queue's "until"), the ntfy topic at the bottom.
/// </summary>
public partial class NtfyMeMod
{
    static readonly Color Gold = new(0.9f, 0.75f, 0.35f), Dim = new(0.65f, 0.65f, 0.65f);
    static readonly (RuleKind Kind, string Text)[] Kinds =
    {
        (RuleKind.Drop, "an item drops"),
        (RuleKind.Own, "I own this many of an item"),
        (RuleKind.Left, "only this many of an item are left"),
        (RuleKind.Level, "a skill reaches this level"),
        (RuleKind.MasteryTask, "a mastery task is complete"),
        (RuleKind.MasteryRank, "a Mastery Guild rank is reached"),
    };

    CanvasLayer? _layer;
    Label? _listTitle, _formTitle, _amountLabel, _itemName, _formError, _status;
    VBoxContainer? _list, _itemBox;
    HBoxContainer? _amountRow, _skillRow, _tierRow, _taskRow, _rankRow;
    OptionButton? _kind, _skill, _tier, _task, _rank;
    // The ids behind the skill, task and rank lists ("" for "any"); the tier list is "any" then the tiers in order.
    List<string> _skillIds = new(), _taskIds = new(), _rankIds = new();
    SpinBox? _amount;
    TextureRect? _itemIcon;
    LineEdit? _search, _topic, _server;
    ItemList? _results;
    Button? _save, _cancel;

    Rule? _editing;          // the rule the form edits; null: the form adds a new one
    Item? _formItem;
    List<Item> _resultItems = new();

    void Toggle()
    {
        if (_layer is { Visible: true }) { _layer.Visible = false; return; }
        if (_game == null) { _ctx.Log("Open a character first."); return; }
        if (_layer == null) BuildPanel();
        _server!.Text = _settings.Server == Settings.DefaultServer ? "" : _settings.Server;
        _topic!.Text = _settings.Topic;
        NewForm();
        FillList();
        SetStatus("");
        _layer!.Visible = true;
    }

    void CloseWindow() { if (_layer != null) _layer.Visible = false; }

    void BuildPanel()
    {
        _layer = new CanvasLayer { Layer = 100, Visible = false };
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        var panel = new PanelContainer();
        var box = new StyleBoxFlat { BgColor = new Color(0.08f, 0.09f, 0.11f, 0.97f), BorderColor = Gold };
        box.SetBorderWidthAll(1);
        box.SetCornerRadiusAll(6);
        box.SetContentMarginAll(16);
        panel.AddThemeStyleboxOverride("panel", box);   // the game's own pop-up style is transparent

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 10);

        var head = new HBoxContainer();
        var title = new Label { Text = "NTFY ME", Modulate = Gold, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        title.AddThemeFontSizeOverride("font_size", 22);
        head.AddChild(title);
        var close = new Button { Text = "Close" };
        close.Pressed += CloseWindow;
        head.AddChild(close);
        column.AddChild(head);
        column.AddChild(new HSeparator());

        var columns = new HBoxContainer();
        columns.AddThemeConstantOverride("separation", 16);
        columns.AddChild(BuildList());
        columns.AddChild(new VSeparator());
        columns.AddChild(BuildForm());
        column.AddChild(columns);

        column.AddChild(new HSeparator());
        var server = new HBoxContainer();
        server.AddChild(new Label { Text = "ntfy server", CustomMinimumSize = new Vector2(90, 0) });
        // Empty: the public server. Your own: its address (https://ntfy.example.com).
        _server = new LineEdit { PlaceholderText = Settings.DefaultServer, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _server.TextChanged += text =>
        {
            text = text.Trim();
            _settings.Server = text == "" ? Settings.DefaultServer : text.Contains("://") ? text : "https://" + text;
            _settings.Save(_file);
        };
        server.AddChild(_server);
        column.AddChild(server);
        var bottom = new HBoxContainer();
        bottom.AddChild(new Label { Text = "ntfy topic", CustomMinimumSize = new Vector2(90, 0) });
        _topic = new LineEdit { PlaceholderText = "the topic your tablet subscribes to", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _topic.TextChanged += text => { _settings.Topic = text.Trim(); _settings.Save(_file); };
        bottom.AddChild(_topic);
        var test = new Button { Text = "Send a test" };
        test.Pressed += () =>
        {
            Ntfy.Send(_settings, "Melvor Idle 2", "Ntfy Me works.", "white_check_mark");
            SetStatus(_settings.Topic == "" ? "Set a topic first." : $"Test sent to \"{_settings.Topic}\" on {_settings.Server}.");
        };
        bottom.AddChild(test);
        column.AddChild(bottom);
        _status = new Label { Modulate = Dim };
        column.AddChild(_status);

        panel.AddChild(column);
        center.AddChild(panel);
        _layer.AddChild(center);
        _ctx.Tree.Root.AddChild(_layer);
    }

    // ---------------------------------------------------------------- left: the notifications

    Control BuildList()
    {
        var left = new VBoxContainer { CustomMinimumSize = new Vector2(430, 0) };
        _listTitle = new Label { Modulate = Gold };
        left.AddChild(_listTitle);
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(0, 420), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(_list);
        left.AddChild(scroll);
        return left;
    }

    void FillList()
    {
        if (_list == null || _game == null) return;
        foreach (Node old in _list.GetChildren()) old.QueueFree();
        _listTitle!.Text = $"Notifications ({_settings.Rules.Count})";
        List<Item> items = AllItems(_game);
        foreach (Rule rule in _settings.Rules)
        {
            var (icon, text) = Describe(rule, items);
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            row.AddChild(new TextureRect
            {
                Texture = icon, CustomMinimumSize = new Vector2(24, 24),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            });
            row.AddChild(new Label
            {
                Text = text, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, ClipText = true, TooltipText = text,
                Modulate = ReferenceEquals(rule, _editing) ? Gold : Colors.White,
            });
            var edit = new Button { Icon = Icons.Pencil, TooltipText = "Edit", Flat = true };
            edit.Pressed += () => EditForm(rule);
            var remove = new Button { Icon = Icons.Cross, TooltipText = "Remove", Flat = true };
            remove.Pressed += () => RemoveRule(rule);
            row.AddChild(edit);
            row.AddChild(remove);
            _list.AddChild(row);
        }
        if (_settings.Rules.Count == 0)
            _list.AddChild(new Label { Text = "Nothing yet: add one with the form on the right.", Modulate = Dim });
    }

    /// <summary>"When Bird Nest drops", "When I own 1 Phantasm Shield", ... with the item's (or skill's, task's) icon.</summary>
    (Texture2D? Icon, string Text) Describe(Rule rule, List<Item> items)
    {
        if (rule.Kind == RuleKind.Level)
        {
            var entity = _game?.LeveledEntities.FirstOrDefault(s => s.Id == rule.Skill);
            return (entity?.Icon, $"When {entity?.DisplayName.Text ?? rule.Skill} reaches level {rule.Amount}");
        }
        if (rule.Kind is RuleKind.MasteryTask or RuleKind.MasteryRank)
        {
            var guilds = Mastery.Guilds(_game!);
            var (entity, guild) = guilds.FirstOrDefault(g => g.Entity.Id == rule.Skill);
            string skill = rule.Skill == "" ? "any skill" : entity?.DisplayName.Text ?? rule.Skill;
            if (rule.Kind == RuleKind.MasteryTask)
            {
                var task = guilds.SelectMany(g => g.Guild.ActiveTasks.Values).FirstOrDefault(t => t.Task.Id == rule.Task);
                if (rule.Task != "")
                    return (entity?.Icon,$"When {skill}'s mastery task is complete: {(task == null ? rule.Task : Mastery.Text(task))}");
                var tiers = (guild ?? guilds.FirstOrDefault().Guild) is { } tg ? Mastery.Tiers(tg) : new();
                string tier = rule.Tier >= 0 && rule.Tier < tiers.Count ? tiers[rule.Tier].DisplayName.Text + " " : "";
                return (entity?.Icon, $"When a{(tier != "" && "AEIOU".Contains(char.ToUpperInvariant(tier[0])) ? "n" : "")} {tier}mastery task of {skill} is complete");
            }
            var rank = (guild ?? guilds.FirstOrDefault().Guild) is { } g ? Mastery.Ranks(g).FirstOrDefault(r => r.Id == rule.Rank) : null;
            return (entity?.Icon, rule.Rank == ""
                ? $"When {skill} gets a new Mastery Guild rank"
                : $"When {skill} reaches {rank?.DisplayName.Text ?? rule.Rank} in the Mastery Guild");
        }
        Item? item = FindItem(items, rule.Item);
        string one = item == null ? rule.Item : Name(item), many = item == null ? rule.Item : Name(item, rule.Amount);
        return (item?.Icon, rule.Kind switch
        {
            RuleKind.Own => $"When I own {rule.Amount:N0} {many}",
            RuleKind.Left => $"When only {rule.Amount:N0} {many} are left",
            _ => $"When {one} drops",
        });
    }

    void RemoveRule(Rule rule)
    {
        _settings.Rules.Remove(rule);
        Save();
        if (ReferenceEquals(rule, _editing)) NewForm();
        FillList();
    }

    // ---------------------------------------------------------------- right: add or edit one

    Control BuildForm()
    {
        var right = new VBoxContainer { CustomMinimumSize = new Vector2(400, 0) };
        right.AddThemeConstantOverride("separation", 8);
        _formTitle = new Label { Modulate = Gold };
        right.AddChild(_formTitle);

        var whenRow = new HBoxContainer();
        whenRow.AddChild(new Label { Text = "When", CustomMinimumSize = new Vector2(70, 0) });
        _kind = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        foreach (var (kind, text) in Kinds) _kind.AddItem(text, (int)kind);
        _kind.ItemSelected += _ => ShowFields(FormSkill);   // keeps the skill when it is in the new kind's list
        whenRow.AddChild(_kind);
        right.AddChild(whenRow);

        _amountRow = new HBoxContainer();
        _amountLabel = new Label { CustomMinimumSize = new Vector2(70, 0) };
        _amountRow.AddChild(_amountLabel);
        _amount = new SpinBox { MinValue = 0, MaxValue = 999_999_999, Step = 1, Rounded = true, Value = 1, CustomMinimumSize = new Vector2(140, 0) };
        _amountRow.AddChild(_amount);
        right.AddChild(_amountRow);

        _skillRow = new HBoxContainer();
        _skillRow.AddChild(new Label { Text = "Skill", CustomMinimumSize = new Vector2(70, 0) });
        _skill = SmallIcons(new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        _skill.ItemSelected += _ => { FillTiers(FormTier); FillTasks(""); FillRanks(""); };
        _skillRow.AddChild(_skill);
        right.AddChild(_skillRow);

        _tierRow = new HBoxContainer();
        _tierRow.AddChild(new Label { Text = "Tier", CustomMinimumSize = new Vector2(70, 0) });
        _tier = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _tier.ItemSelected += _ => FillTasks("");
        _tierRow.AddChild(_tier);
        right.AddChild(_tierRow);

        _taskRow = new HBoxContainer();
        _taskRow.AddChild(new Label { Text = "Task", CustomMinimumSize = new Vector2(70, 0) });
        _task = SmallIcons(new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, ClipText = true, FitToLongestItem = false, CustomMinimumSize = new Vector2(320, 0) });
        _taskRow.AddChild(_task);
        right.AddChild(_taskRow);

        _rankRow = new HBoxContainer();
        _rankRow.AddChild(new Label { Text = "Rank", CustomMinimumSize = new Vector2(70, 0) });
        _rank = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _rankRow.AddChild(_rank);
        right.AddChild(_rankRow);

        _itemBox = new VBoxContainer();
        var chosen = new HBoxContainer();
        chosen.AddChild(new Label { Text = "Item", CustomMinimumSize = new Vector2(70, 0) });
        _itemIcon = new TextureRect
        {
            CustomMinimumSize = new Vector2(24, 24),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        };
        chosen.AddChild(_itemIcon);
        _itemName = new Label { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, ClipText = true };
        chosen.AddChild(_itemName);
        _itemBox.AddChild(chosen);
        _search = new LineEdit { PlaceholderText = "Search an item...", ClearButtonEnabled = true };
        _search.TextChanged += FillResults;
        _itemBox.AddChild(_search);
        _results = new ItemList { CustomMinimumSize = new Vector2(0, 220), FixedIconSize = new Vector2I(24, 24) };
        _results.ItemSelected += index => PickItem(_resultItems[(int)index]);
        _itemBox.AddChild(_results);
        right.AddChild(_itemBox);

        var buttons = new HBoxContainer();
        _save = new Button();
        _save.Pressed += SaveForm;
        _cancel = new Button { Text = "Cancel" };
        _cancel.Pressed += () => { NewForm(); FillList(); };
        buttons.AddChild(_save);
        buttons.AddChild(_cancel);
        right.AddChild(buttons);
        _formError = new Label { Modulate = new Color(1f, 0.45f, 0.4f) };
        right.AddChild(_formError);
        return right;
    }

    const int IconSize = 20;

    /// <summary>Game icons are large pictures: a drop-down shows them at full size unless told (button and list).</summary>
    static OptionButton SmallIcons(OptionButton option)
    {
        option.AddThemeConstantOverride("icon_max_width", IconSize);
        option.GetPopup().AddThemeConstantOverride("icon_max_width", IconSize);
        return option;
    }

    static bool IsMastery(RuleKind kind) => kind is RuleKind.MasteryTask or RuleKind.MasteryRank;

    /// <summary>A level goal lists the skills with a level; a mastery goal "any skill" and the skills with a guild.</summary>
    void FillSkills(RuleKind kind, string selected)
    {
        _skill!.Clear();
        _skillIds = new List<string>();
        if (IsMastery(kind))
        {
            _skill.AddItem("Any skill");
            _skillIds.Add("");
            foreach (var (entity, _) in Mastery.Guilds(_game!)) { _skill.AddIconItem(entity.Icon, entity.DisplayName.Text); _skillIds.Add(entity.Id); }
        }
        else
            foreach (var skill in _game!.LeveledEntities) { _skill.AddIconItem(skill.Icon, skill.DisplayName.Text); _skillIds.Add(skill.Id); }
        _skill.Select(Math.Max(0, _skillIds.IndexOf(selected)));
    }

    string FormSkill => _skill!.Selected >= 0 && _skill.Selected < _skillIds.Count ? _skillIds[_skill.Selected] : "";

    int FormTier => _tier!.Selected - 1;   // the first entry is "Any tier"

    /// <summary>"Any tier" and the tiers (the first guild's for "any skill": every guild has the same).</summary>
    void FillTiers(int selected)
    {
        _tier!.Clear();
        _tier.AddItem("Any tier");
        var guilds = Mastery.Guilds(_game!);
        if ((guilds.FirstOrDefault(g => g.Entity.Id == FormSkill).Guild ?? guilds.FirstOrDefault().Guild) is { } guild)
            foreach (var tier in Mastery.Tiers(guild)) _tier.AddItem(tier.DisplayName.Text);
        _tier.Select(Math.Clamp(selected + 1, 0, _tier.ItemCount - 1));
    }

    /// <summary>"Any task" and the chosen skill's unfinished tasks of the chosen tier (and the edited rule's own task).</summary>
    void FillTasks(string selected)
    {
        _task!.Clear();
        _taskIds = new List<string> { "" };
        _task.AddItem("Any task");
        if (Mastery.Guilds(_game!).FirstOrDefault(g => g.Entity.Id == FormSkill).Guild is { } guild)
        {
            var tasks = Mastery.Tasks(guild, FormTier);
            if (selected != "" && tasks.All(t => t.Task.Id != selected) && guild.ActiveTasks.Values.FirstOrDefault(t => t.Task.Id == selected) is { } kept)
                tasks.Insert(0, kept);
            // No pictures: most tasks have none (the game's "missing picture" shows).
            foreach (var task in tasks) { _task.AddItem(Mastery.Label(task)); _taskIds.Add(task.Task.Id); }
        }
        _task.Select(Math.Max(0, _taskIds.IndexOf(selected)));
        _task.TooltipText = _task.GetItemText(_task.Selected);
    }

    /// <summary>"Any new rank" and the guild's ranks (the first guild's for "any skill": every guild has the same).</summary>
    void FillRanks(string selected)
    {
        _rank!.Clear();
        _rankIds = new List<string> { "" };
        _rank.AddItem("Any new rank");
        var guilds = Mastery.Guilds(_game!);
        if ((guilds.FirstOrDefault(g => g.Entity.Id == FormSkill).Guild ?? guilds.FirstOrDefault().Guild) is { } guild)
            foreach (var rank in Mastery.Ranks(guild).Skip(1)) { _rank.AddItem(rank.DisplayName.Text); _rankIds.Add(rank.Id); }
        _rank.Select(Math.Max(0, _rankIds.IndexOf(selected)));
    }

    RuleKind FormKind => (RuleKind)_kind!.GetItemId(_kind.Selected);

    /// <summary>Shows the fields of the chosen kind, with these choices (an edited rule's) or the first ones.</summary>
    void ShowFields(string skill = "", string task = "", string rank = "", int tier = -1)
    {
        RuleKind kind = FormKind;
        _amountRow!.Visible = kind is RuleKind.Own or RuleKind.Left or RuleKind.Level;
        _amountLabel!.Text = kind switch { RuleKind.Level => "Level", RuleKind.Left => "Left", _ => "How many" };
        _skillRow!.Visible = kind == RuleKind.Level || IsMastery(kind);
        _tierRow!.Visible = _taskRow!.Visible = kind == RuleKind.MasteryTask;
        _rankRow!.Visible = kind == RuleKind.MasteryRank;
        _itemBox!.Visible = kind is RuleKind.Drop or RuleKind.Own or RuleKind.Left;
        FillSkills(kind, skill);
        FillTiers(tier);
        FillTasks(task);
        FillRanks(rank);
        _formError!.Text = "";
    }

    void NewForm()
    {
        _editing = null;
        _formTitle!.Text = "New notification";
        _save!.Text = "Add notification";
        _cancel!.Visible = false;
        _kind!.Select(0);
        _amount!.Value = 1;
        PickItem(null);
        ShowFields();
    }

    void EditForm(Rule rule)
    {
        _editing = rule;
        _formTitle!.Text = "Edit notification";
        _save!.Text = "Save changes";
        _cancel!.Visible = true;
        _kind!.Select(Array.FindIndex(Kinds, k => k.Kind == rule.Kind));
        _amount!.Value = rule.Amount;
        PickItem(rule.Kind is RuleKind.Drop or RuleKind.Own or RuleKind.Left ? FindItem(AllItems(_game!), rule.Item) : null);
        ShowFields(rule.Skill, rule.Task, rule.Rank, rule.Tier);
        FillList();
    }

    void PickItem(Item? item)
    {
        _formItem = item;
        _itemIcon!.Texture = item?.Icon;
        _itemName!.Text = item == null ? "none picked: search below" : Name(item);
        _itemName.Modulate = item == null ? Dim : Colors.White;
        _search!.Text = "";
        FillResults("");
    }

    void FillResults(string text)
    {
        if (_results == null || _game == null) return;
        _results.Clear();
        _resultItems = new List<Item>();
        text = text.Trim();
        if (text.Length < 2) return;
        _resultItems = AllItems(_game)
            .Where(i => Name(i).Contains(text, StringComparison.OrdinalIgnoreCase))
            .OrderBy(i => !Name(i).StartsWith(text, StringComparison.OrdinalIgnoreCase)).ThenBy(i => Name(i).Length)
            .ThenBy(i => Name(i), StringComparer.OrdinalIgnoreCase).Take(40).ToList();
        foreach (Item item in _resultItems) _results.AddItem(Name(item), item.Icon);
    }

    void SaveForm()
    {
        RuleKind kind = FormKind;
        bool forItem = kind is RuleKind.Drop or RuleKind.Own or RuleKind.Left;
        if (forItem && _formItem == null) { _formError!.Text = "Pick an item first."; return; }
        if (kind == RuleKind.Level && FormSkill == "") { _formError!.Text = "Pick a skill first."; return; }
        Rule rule = _editing ?? new Rule();
        rule.Kind = kind;
        rule.Amount = (int)_amount!.Value;
        rule.Item = forItem ? _formItem!.Id : "";
        rule.Skill = forItem ? "" : FormSkill;
        rule.Task = kind == RuleKind.MasteryTask && _task!.Selected >= 0 ? _taskIds[_task.Selected] : "";
        rule.Tier = kind == RuleKind.MasteryTask ? FormTier : -1;
        rule.Rank = kind == RuleKind.MasteryRank && _rank!.Selected >= 0 ? _rankIds[_rank.Selected] : "";
        if (_editing == null) _settings.Rules.Add(rule);
        Save();
        SetStatus((_editing == null ? "Added: " : "Saved: ") + Describe(rule, AllItems(_game!)).Text + ".");
        NewForm();
        FillList();
    }

    void SetStatus(string text) { if (_status != null && GodotObject.IsInstanceValid(_status)) _status.Text = text; }
}
