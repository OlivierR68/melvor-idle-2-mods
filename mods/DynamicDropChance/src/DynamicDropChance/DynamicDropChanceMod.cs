using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.Components.CombatAreas;
using GamesByMalcs.Melvor2.Components.Experience;
using GamesByMalcs.Melvor2.Components.Pets;
using GamesByMalcs.Melvor2.Data.Items;
using GamesByMalcs.Melvor2.Entities;
using GamesByMalcs.Melvor2.Entities.Bank;
using GamesByMalcs.Melvor2.Entities.Combat;
using Godot;
using MelvorModLoader;

namespace DynamicDropChance;

/// <summary>
/// A port of the Melvor Idle mod "Dynamic Drop Chances": the rarer an enemy's drop and the more kills it took without
/// it, the likelier it gets (up to a cap); dungeon reward tables likewise by completions, skilling drops by the skill's
/// tries (Skilling.cs), containers' contents by times opened; skill pets get likelier as the skill's XP passes what
/// the pet's chance expects. The game's own numbers are changed, so the game's drop table
/// views show the new chances too. Settings and the raised chances are in the window (Mods menu).
/// </summary>
public partial class DynamicDropChanceMod : IMod
{
    ModContext _ctx = null!;
    string _file = "";
    Settings _settings = new();

    Game? _game;
    BankEntity? _bank;
    readonly Dictionary<Enemy, Source> _enemies = new();
    readonly Dictionary<Dungeon, Source> _dungeons = new();
    /// <summary>The skilling sources by their group (a skill's name), and the containers by their item.</summary>
    readonly Dictionary<string, List<Source>> _skills = new();
    readonly Dictionary<Item, Source> _containers = new();
    /// <summary>The skill pets still to find, with their skill's name and icon.</summary>
    readonly List<(Pet Pet, ChancePerExperienceTrigger Trigger, string Skill, Texture2D? Icon, ActivePet? Active)> _pets = new();
    /// <summary>The icon of each source group (a skill, combat, the bank for containers), shown next to its drops.</summary>
    readonly Dictionary<string, Texture2D?> _groupIcons = new();
    int _frame;

    // Filled by the game's thread, shown by Frame.
    readonly object _lock = new();
    readonly List<string> _messages = new();

    public void OnLoad(ModContext ctx)
    {
        _ctx = ctx;
        _file = Path.Combine(ctx.Directory, "dynamicdropchance.json");
        _settings = Settings.Load(_file);
        _settings.Save(_file);
        ctx.AddWindow("Dynamic drop chances", Toggle);
        ctx.Frame += OnFrame;
        ctx.Log("Ready.");
    }

    void OnFrame()
    {
        if (++_frame % 30 == 0) CharacterFrame();
        ShowMessages();
    }

    // ---------------------------------------------------------------- the open character

    void CharacterFrame()
    {
        Game? now = GameAccess.CurrentGame;
        if (now is not { IsSaveLoaded: true }) now = null;
        if (ReferenceEquals(now, _game)) return;
        _game = now;
        _enemies.Clear(); _dungeons.Clear(); _skills.Clear(); _containers.Clear(); _pets.Clear(); _groupIcons.Clear();
        lock (_lock) _messages.Clear();
        if (now == null) { CloseWindow(); return; }
        try { Attach(now); }
        catch (Exception e) { _ctx.Log("Could not start: " + e.Message); }
    }

    void Attach(Game game)
    {
        if (!game.Entities.TryGetObjectById("MelvorBase:Combat", out GameEntity? c) || c is not CombatEntity combat)
        {
            _ctx.Log("Combat was not found: drop chances stay as they are.");
            return;
        }
        _bank = game.Entities.TryGetObjectById("MelvorBase:Bank", out GameEntity? b) ? b as BankEntity : null;

        foreach (Enemy enemy in game.Data.GetDataRegistryOutput<Enemy>().GetAllObjects())
            if (enemy.Drops.ItemTables.Count > 0)
                _enemies[enemy] = new Source(enemy.DisplayName.Text, Settings.Combat, "kills",
                    () => combat.Statistics.EnemyKilled.GetValue(enemy), enemy.Drops.ItemTables.Select(Boosts.Of).ToList(), []);
        foreach (Dungeon dungeon in game.Data.GetDataRegistryOutput<Dungeon>().GetAllObjects())
            if (dungeon.Rewards.ItemTables.Count > 0)
                _dungeons[dungeon] = new Source(dungeon.DisplayName.Text, Settings.Dungeon, "completions",
                    () => combat.Statistics.DungeonCompleted.GetValue(dungeon), dungeon.Rewards.ItemTables.Select(Boosts.Of).ToList(), []);

        var active = new Dictionary<Pet, ActivePet>();
        foreach (var entity in game.PetEntities)
            foreach (var (pet, state) in entity.Pets.ActivePets) active.TryAdd(pet, state);
        var skills = new Dictionary<ExperienceComponent, (string Name, Texture2D? Icon)>();
        foreach (var skill in game.LeveledEntities) skills.TryAdd(skill.Experience, (skill.DisplayName.Text, (skill as GameEntity)?.Icon));
        foreach (Pet pet in game.Data.GetDataRegistryOutput<Pet>().GetAllObjects())
            if (pet.Trigger is ChancePerExperienceTrigger trigger && !Rules.IsMasterPet(pet.LocalId))
            {
                var (skill, icon) = skills.GetValueOrDefault(trigger.Component, ("", null));
                _pets.Add((pet, trigger, skill, icon, active.GetValueOrDefault(pet)));
            }

        _groupIcons[Settings.Combat] = _groupIcons[Settings.Dungeon] = combat.Icon;
        _groupIcons[Settings.Opening] = _bank?.Icon;
        foreach (string group in Settings.SkillGroups)
            if (group != Settings.Opening && game.Entities.TryGetObjectById("MelvorBase:" + group, out GameEntity? e))
                _groupIcons[group] = e.Icon;

        AttachSkills(game);
        AttachContainers(game);
        ApplyAll();

        combat.Loot.EnemyLooted += (_, e) =>
        {
            // Never let a problem here reach the game's own code.
            try { if (ReferenceEquals(game, _game) && _enemies.TryGetValue(e.Enemy, out Source? s)) Update(s); }
            catch (Exception) { }
        };
        combat.Loot.DungeonLooted += (_, e) =>
        {
            try { if (ReferenceEquals(game, _game) && _dungeons.TryGetValue(e.Dungeon, out Source? s)) Update(s); }
            catch (Exception) { }
        };
        foreach (var group in _pets.GroupBy(p => p.Trigger.Component))
        {
            var triggers = group.Select(p => p.Trigger).ToList();
            group.Key.XpChanged += (_, _) =>
            {
                try { if (ReferenceEquals(game, _game)) foreach (var t in triggers) Boosts.ApplyPet(t, _settings, _settings.PetsEnabled); }
                catch (Exception) { }
            };
        }
        _ctx.Log($"{_enemies.Count} enemies, {_dungeons.Count} dungeons with drop tables, " +
            string.Join(", ", _skills.Select(g => $"{g.Value.Count} {g.Key} sources")) +
            $", {_containers.Count} containers, {_pets.Count} skill pets.");
    }

    bool Found(Item item) => _bank != null && _bank.Statistics.ItemFound.GetValue(item) > 0;

    /// <summary>Every source the mod changes.</summary>
    IEnumerable<Source> Sources => _enemies.Values.Concat(_dungeons.Values).Concat(_skills.Values.SelectMany(g => g)).Concat(_containers.Values);

    /// <summary>After a kill, a dungeon, an action or an opening: the source's new chances, and a message for the ones that went up.</summary>
    void Update(Source source)
    {
        var up = Boosts.Apply(source, _settings, Found, _settings.IsOn(source.Group));
        if (!_settings.Notify || up.Count == 0) return;
        lock (_lock)
            foreach (Raised r in up)
                _messages.Add($"Better drop chance: {Name(r.Item)} from {source.Name} ({OneIn(r.BaseChance)} → {OneIn(r.Chance)})");
    }

    /// <summary>Every source and pet from the settings, without messages (a character opens, a setting changes).</summary>
    void ApplyAll()
    {
        foreach (Source s in Sources) Boosts.Apply(s, _settings, Found, _settings.IsOn(s.Group));
        foreach (var p in _pets) Boosts.ApplyPet(p.Trigger, _settings, _settings.PetsEnabled);
    }

    void SettingsChanged()
    {
        _settings.Save(_file);
        if (_game != null) ApplyAll();
        FillLists();
    }

    static string Name(Item item) => item.DisplayName.GetPluralText(1);

    /// <summary>A chance as the game players say it: "1 in 250".</summary>
    internal static string OneIn(double chance) =>
        chance <= 0 ? "never" : chance >= 1 ? "always" : $"1 in {Math.Max(1, Math.Round(1 / chance)):N0}";
}
