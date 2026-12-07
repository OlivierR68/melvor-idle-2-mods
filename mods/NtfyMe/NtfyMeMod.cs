using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.Data.Items;
using GamesByMalcs.Melvor2.Entities;
using GamesByMalcs.Melvor2.Entities.Bank;
using Godot;
using MelvorModLoader;

namespace NtfyMe;

/// <summary>
/// Sends a notification to the phone or tablet (through ntfy) when one of the player's rules is met: an item goes
/// into the bank, the bank reaches a number of an item, only a number of an item are left, a skill reaches a level.
/// Messages of the same rule close together are added up (<see cref="Settings.CooldownSeconds"/>), and the ones met
/// during offline progress arrive together when the game is back. The window (Mods menu) edits the rules.
/// </summary>
public partial class NtfyMeMod : IMod
{
    ModContext _ctx = null!;
    string _file = "";
    Settings _settings = new();

    /// <summary>The rules of the open character, with their items and skills found; replaced whole on every change,
    /// since the game's (maybe offline) thread reads it.</summary>
    sealed record Watch(Dictionary<string, List<(Rule Rule, Item Item)>> ByItem, Dictionary<string, List<Rule>> BySkill, List<Rule> Mastery);
    Watch _watch = new(new(), new(), new());

    Game? _game;
    int _frame;
    ulong _lastFlush;

    /// <summary>
    /// A message waiting to be sent: a drop adds up <see cref="Count"/>, a goal has its own text. <see cref="Key"/> is
    /// what the cooldown counts: the rule, or the rule and the task or rank ("any task" sends each task).
    /// </summary>
    sealed record Note(Rule Rule, Item? Item, int Count, string Text, string Tag, string? Key = null)
    {
        public string Id => Key ?? Rule.Id;
    }

    // Filled by the game's thread, emptied by Frame.
    readonly object _lock = new();
    readonly Dictionary<string, Note> _pending = new();
    readonly Dictionary<string, ulong> _lastSent = new();

    public void OnLoad(ModContext ctx)
    {
        _ctx = ctx;
        _file = Path.Combine(ctx.Directory, "ntfyme.json");
        // The mod was called Drop Notify: its settings come along the first time.
        string old = Path.Combine(ctx.Directory, "..", "DropNotify", "dropnotify.json");
        _settings = Settings.Load(File.Exists(_file) || !File.Exists(old) ? _file : old);
        _settings.Save(_file);
        if (File.Exists(Path.Combine(ctx.Directory, "..", "DropNotify", "DropNotify.dll")))
            ctx.Log("mods\\DropNotify is still installed: delete it, or every notification is sent twice.");
        ctx.AddWindow("Ntfy Me", Toggle);
        ctx.Frame += OnFrame;
        ctx.Log($"Ready: {_settings.Rules.Count} notification(s), topic {(_settings.Topic == "" ? "not set" : "set")}.");
    }

    void OnFrame()
    {
        while (Ntfy.Errors.TryDequeue(out string? error)) { _ctx.Log(error); SetStatus(error); }
        if (++_frame % 30 == 0) CharacterFrame();
        ulong now = Time.GetTicksMsec();
        if (now - _lastFlush >= 1000) { _lastFlush = now; Flush(now); }
    }

    // ---------------------------------------------------------------- the open character

    void CharacterFrame()
    {
        Game? now = GameAccess.CurrentGame;
        if (now is not { IsSaveLoaded: true }) now = null;
        if (ReferenceEquals(now, _game)) return;
        _game = now;
        lock (_lock) _pending.Clear();
        if (now == null) { CloseWindow(); return; }
        _watch = Resolve(now);
        Game game = now;

        if (Bank(game) is { } bank)
            bank.Inventory.ItemQuantityChanged += (_, e) =>
            {
                // Never let a problem here reach the game's own code.
                try
                {
                    if (!ReferenceEquals(game, _game) || !_watch.ByItem.TryGetValue(e.Item.Id, out var rules)) return;
                    foreach (var (rule, item) in rules) ItemChanged(rule, item, (long)e.OldValue, (long)e.NewValue);
                }
                catch (Exception) { }
            };
        else _ctx.Log("The bank was not found: no item notifications for this character.");

        foreach (var skill in game.LeveledEntities)
        {
            var entity = skill;
            entity.Experience.LevelChanged += (_, e) =>
            {
                try
                {
                    if (!ReferenceEquals(game, _game) || !_watch.BySkill.TryGetValue(entity.Id, out var rules)) return;
                    foreach (Rule rule in rules)
                        if (e.OldValue < rule.Amount && e.NewValue >= rule.Amount)
                            Add(new Note(rule, null, 1, $"{entity.DisplayName.Text} reached level {e.NewValue}", "star"));
                }
                catch (Exception) { }
            };
        }

        foreach (var (entity, guild) in Mastery.Guilds(game))
        {
            var skill = entity;
            guild.TaskCompleted += (_, e) =>
            {
                try
                {
                    if (!ReferenceEquals(game, _game)) return;
                    foreach (Rule rule in _watch.Mastery)
                        if (rule.Kind == RuleKind.MasteryTask && (rule.Skill == "" || rule.Skill == skill.Id) && (rule.Task == "" || rule.Task == e.Task.Task.Id)
                            && (rule.Tier < 0 || Mastery.TierOf(guild, e.Task) == rule.Tier))
                            Add(new Note(rule, null, 1, $"{skill.DisplayName.Text} mastery task complete: {Mastery.Text(e.Task)}", "trophy",
                                rule.Id + ":" + e.Task.Task.Id));
                }
                catch (Exception) { }
            };
            guild.CurrentRankChanged += (_, e) =>
            {
                try
                {
                    // Loading a save sets the rank from nothing: not a rank-up.
                    if (!ReferenceEquals(game, _game) || e.OldValue == null || e.NewValue == null) return;
                    double before = e.OldValue.PointPercentRequired, after = e.NewValue.PointPercentRequired;
                    if (after <= before) return;
                    foreach (Rule rule in _watch.Mastery)
                    {
                        if (rule.Kind != RuleKind.MasteryRank || (rule.Skill != "" && rule.Skill != skill.Id)) continue;
                        double? target = rule.Rank == "" ? null : Mastery.Ranks(guild).FirstOrDefault(r => r.Id == rule.Rank)?.PointPercentRequired;
                        if (target is { } t && !(before < t && after >= t)) continue;
                        Add(new Note(rule, null, 1, $"{skill.DisplayName.Text}: {e.NewValue.DisplayName.Text} in the Mastery Guild", "medal",
                            rule.Id + ":" + skill.Id + ":" + e.NewValue.Id));
                    }
                }
                catch (Exception) { }
            };
        }
    }

    void ItemChanged(Rule rule, Item item, long before, long after)
    {
        switch (rule.Kind)
        {
            case RuleKind.Drop when after > before:
                Add(new Note(rule, item, (int)(after - before), "", "gift"));
                break;
            case RuleKind.Own when before < rule.Amount && after >= rule.Amount:
                Add(new Note(rule, item, 1, $"You own {after:N0} {Name(item, (int)after)}", "tada"));
                break;
            case RuleKind.Left when before > rule.Amount && after <= rule.Amount:
                Add(new Note(rule, item, 1, $"Only {after:N0} {Name(item, (int)after)} left", "warning"));
                break;
        }
    }

    void Add(Note note)
    {
        lock (_lock)
            _pending[note.Id] = _pending.TryGetValue(note.Id, out Note? before) && note.Rule.Kind == RuleKind.Drop
                ? note with { Count = before.Count + note.Count }
                : note;
    }

    static BankEntity? Bank(Game game) =>
        game.Entities.TryGetObjectById("MelvorBase:Bank", out GameEntity? e) ? e as BankEntity : null;

    static List<Item> AllItems(Game game) => game.Data.GetDataRegistryOutput<Item>().GetAllObjects().ToList();

    static string Name(Item item, int count = 1) => item.DisplayName.GetPluralText(Math.Max(1, count));

    /// <summary>The rule's item: its id, or its name for a hand-written one.</summary>
    static Item? FindItem(List<Item> items, string entry) =>
        items.FirstOrDefault(i => i.Id == entry)
        ?? items.FirstOrDefault(i => string.Equals(Name(i), entry, StringComparison.OrdinalIgnoreCase));

    Watch Resolve(Game game)
    {
        List<Item> items = AllItems(game);
        var byItem = new Dictionary<string, List<(Rule, Item)>>();
        var bySkill = new Dictionary<string, List<Rule>>();
        var mastery = new List<Rule>();
        foreach (Rule rule in _settings.Rules)
        {
            if (rule.Kind is RuleKind.MasteryTask or RuleKind.MasteryRank) mastery.Add(rule);
            else if (rule.Kind == RuleKind.Level)
            {
                if (game.LeveledEntities.Any(s => s.Id == rule.Skill)) Group(bySkill, rule.Skill).Add(rule);
                else _ctx.Log($"\"{rule.Skill}\" is not a skill: that notification is off.");
            }
            else if (FindItem(items, rule.Item) is { } item) Group(byItem, item.Id).Add((rule, item));
            else _ctx.Log($"\"{rule.Item}\" is not an item: that notification is off.");
        }
        return new Watch(byItem, bySkill, mastery);
    }

    static List<T> Group<T>(Dictionary<string, List<T>> groups, string key) =>
        groups.TryGetValue(key, out List<T>? list) ? list : groups[key] = new List<T>();

    /// <summary>Sends what is due (rules whose last message is older than the cooldown) in one notification.</summary>
    void Flush(ulong now)
    {
        if (_game is not { } game) return;
        var due = new List<Note>();
        lock (_lock)
        {
            foreach (var (id, note) in _pending.ToList())
            {
                if (_lastSent.TryGetValue(id, out ulong last) && now - last < (ulong)Math.Max(0, _settings.CooldownSeconds) * 1000) continue;
                due.Add(note);
                _pending.Remove(id);
                _lastSent[id] = now;
            }
        }
        if (due.Count == 0) return;

        BankEntity? bank = Bank(game);
        string Line(Note n) => n.Text != "" ? n.Text
            : $"{n.Count:N0} {Name(n.Item!, n.Count)}" + (bank == null ? "" : $" (bank: {bank.Inventory.GetQuantity(n.Item!):N0})");
        string title = due.Count == 1 ? (due[0].Text != "" ? due[0].Text : $"{due[0].Count:N0} {Name(due[0].Item!, due[0].Count)}")
            : $"{due.Count} notifications";
        string message = string.Join("\n", due.Select(Line)) + $"\n{game.CharacterName}";
        Ntfy.Send(_settings, title, message, due.Count == 1 ? due[0].Tag : "bell");
        _ctx.Log("Sent: " + string.Join(", ", due.Select(Line)));
    }

    void Save()
    {
        _settings.Save(_file);
        if (_game != null) _watch = Resolve(_game);
    }
}
