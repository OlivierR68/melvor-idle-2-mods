using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using GamesByMalcs.Melvor2.Components.CombatLoot;
using GamesByMalcs.Melvor2.Components.Experience;
using GamesByMalcs.Melvor2.Data.DropTables;
using GamesByMalcs.Melvor2.Data.Items;
using GamesByMalcs.Melvor2.Entities.Thieving;
using GamesByMalcs.Melvor2.Random;
using GamesByMalcs.Melvor2.Stats;
using GamesByMalcs.Melvor2.Stats.Nodes;

namespace DynamicDropChance;

/// <summary>
/// A weighted table that gives one of its drops with <see cref="Chance"/>: an enemy's loot, a pickpocket's rare
/// drops, a container's contents. <see cref="Owner"/> is the combat table whose chance to give anything can be raised
/// too (<see cref="Settings.LootChanceMultiplier"/>).
/// </summary>
public sealed record Table(WeightedTable<WeightedItemDrop> Drops, double Chance, ItemDropTableChance? Owner = null);

/// <summary>
/// Something that drops, counted in tries: an enemy (kills), a dungeon (completions), a tree or a fishing spot
/// (actions), a pickpocket, a container (times opened). Its drops are weighted <see cref="Tables"/> and drops rolled
/// on their own (<see cref="Chances"/>); <see cref="Refresh"/> makes the game compute its stats again after those
/// change. <see cref="Group"/> is the settings switch it follows.
/// </summary>
public sealed record Source(string Name, string Group, string Unit, Func<double> Count,
    IReadOnlyList<Table> Tables, IReadOnlyList<ItemQuantityChance> Chances, Action? Refresh = null);

/// <summary>A drop whose chance the mod changed, for the window.</summary>
public sealed record Raised(Source Source, Item Item, double BaseChance, double Chance);

/// <summary>
/// Changes the game's own data in place: a drop table's chance, its drops' weights, a skilling drop's chance, a pet
/// trigger's scale factor (all private setters, so through reflection). The first value seen is kept as the base, so
/// every change is computed from the game's numbers and settings can be changed (or the mod turned off) without drift.
/// </summary>
public static class Boosts
{
    static readonly MethodInfo s_setChance = Setter(typeof(ItemDropTableChance), nameof(ItemDropTableChance.Chance));
    static readonly MethodInfo s_setWeight = Setter(typeof(WeightedItemDrop), nameof(WeightedItemDrop.Weight));
    static readonly MethodInfo s_setTotal = Setter(typeof(WeightedTable<WeightedItemDrop>), nameof(WeightedTable<WeightedItemDrop>.TotalWeight));
    static readonly MethodInfo s_setDropChance = Setter(typeof(ItemQuantityChance), nameof(ItemQuantityChance.Chance));
    static readonly MethodInfo s_setScale = Setter(typeof(ChancePerExperienceTrigger), nameof(ChancePerExperienceTrigger.ScaleFactor));
    static readonly FieldInfo s_table = Field(typeof(ItemDropTableChance), "_table");
    static readonly FieldInfo s_rareTable = Field(typeof(ThievingRecipe), "_rareDropTable");
    static readonly FieldInfo s_commonTable = Field(typeof(ThievingRecipe), "_commonDropTable");
    static readonly FieldInfo s_completionTable = Field(typeof(ThievingRecipe), "_completionDropTable");
    static readonly FieldInfo s_openTable = Field(typeof(OpenableCapability), "_dropTable");

    static readonly ConditionalWeakTable<WeightedTable<WeightedItemDrop>, int[]> s_weights = new();
    static readonly ConditionalWeakTable<ItemDropTableChance, StrongBox<double>> s_tableChances = new();
    static readonly ConditionalWeakTable<ItemQuantityChance, StrongBox<double>> s_dropChances = new();
    static readonly ConditionalWeakTable<ChancePerExperienceTrigger, StrongBox<double>> s_scales = new();

    static MethodInfo Setter(Type type, string property) =>
        type.GetProperty(property, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetSetMethod(true)
        ?? throw new MissingMethodException(type.Name, "set_" + property);

    static FieldInfo Field(Type type, string name) =>
        type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new MissingFieldException(type.Name, name);

    /// <summary>A combat drop table, with its chance to give anything.</summary>
    public static Table Of(ItemDropTableChance table) => new((WeightedTable<WeightedItemDrop>)s_table.GetValue(table)!, table.Chance, table);

    /// <summary>A pickpocket's rare drops, rolled after its rare loot chance.</summary>
    public static Table RareDrops(ThievingRecipe recipe) => new((WeightedTable<WeightedItemDrop>)s_rareTable.GetValue(recipe)!, recipe.BaseRareLootChance);

    /// <summary>A Heist's common drops, rolled after its common loot chance at each successful step.</summary>
    public static Table CommonDrops(ThievingRecipe recipe) => new((WeightedTable<WeightedItemDrop>)s_commonTable.GetValue(recipe)!, recipe.BaseCommonLootChance);

    /// <summary>A Heist's completion drops: one roll each time all its stages are done.</summary>
    public static Table CompletionDrops(ThievingRecipe recipe) => new((WeightedTable<WeightedItemDrop>)s_completionTable.GetValue(recipe)!, 1);

    /// <summary>What opening a container gives: one roll of its table each time.</summary>
    public static Table Contents(OpenableCapability openable) => new((WeightedTable<WeightedItemDrop>)s_openTable.GetValue(openable)!, 1);

    /// <summary>Makes a skill's per-action stats (built from its recipe) be computed again, from the changed chances.</summary>
    public static Action Recompute(ComponentStats stats, string input) => () => stats.GetNode<StatNode>(input).QueueUpdate();

    static int[] BaseWeights(WeightedTable<WeightedItemDrop> table) => s_weights.GetValue(table, t => t.Items.Select(d => d.Weight).ToArray());

    static double BaseChance(Table table) =>
        table.Owner == null ? table.Chance : s_tableChances.GetValue(table.Owner, t => new StrongBox<double>(t.Chance)).Value;

    static double BaseChance(ItemQuantityChance drop) => s_dropChances.GetValue(drop, d => new StrongBox<double>(d.Chance)).Value;

    /// <summary>
    /// Sets the source's drops from its count and the items found. <paramref name="enabled"/> false puts the game's
    /// numbers back. Returns the drops whose chance went up.
    /// </summary>
    public static List<Raised> Apply(Source source, Settings s, Func<Item, bool> found, bool enabled = true)
    {
        var up = new List<Raised>();
        double count = enabled ? source.Count() : 0;
        foreach (Table table in source.Tables)
        {
            int[] weights = BaseWeights(table.Drops);
            var drops = table.Drops.Items;
            if (drops.Count != weights.Length) continue;   // not the table we saw: leave it alone
            double baseChance = BaseChance(table);
            double oldChance = table.Owner?.Chance ?? baseChance, oldTotal = table.Drops.TotalWeight;
            double chance = enabled && table.Owner != null ? Rules.TableChance(baseChance, s.LootChanceMultiplier) : baseChance;
            if (table.Owner != null && chance != table.Owner.Chance) s_setChance.Invoke(table.Owner, new object[] { chance });

            int baseTotal = weights.Sum(), total = 0;
            var before = new double[drops.Count];
            for (int i = 0; i < drops.Count; i++) before[i] = oldTotal > 0 ? oldChance * drops[i].Weight / oldTotal : 0;
            int[] raised = enabled
                ? Rules.TableWeights(weights, baseChance, count, drops.Select(d => found(d.Item)).ToArray(),
                    s.Threshold, s.MaxMultiplier, s.CustomMultiplier, s.FirstDropOnly)
                : weights;
            for (int i = 0; i < drops.Count; i++)
            {
                if (raised[i] != drops[i].Weight) s_setWeight.Invoke(drops[i], new object[] { raised[i] });
                total += raised[i];
            }
            if (total != table.Drops.TotalWeight) s_setTotal.Invoke(table.Drops, new object[] { total });

            for (int i = 0; i < drops.Count; i++)
            {
                double now = total > 0 ? chance * drops[i].Weight / total : 0;
                double was = baseTotal > 0 ? baseChance * weights[i] / baseTotal : 0;
                if (now > before[i] * Noticeably && now > was * Noticeably) up.Add(new Raised(source, drops[i].Item, was, now));
            }
        }

        bool changed = false;
        foreach (ItemQuantityChance drop in source.Chances)
        {
            double baseChance = BaseChance(drop), before = drop.Chance;
            double chance = enabled
                ? Rules.DropChance(baseChance, count, found(drop.Item), s.Threshold, s.MaxMultiplier, s.CustomMultiplier, s.FirstDropOnly)
                : baseChance;
            if (chance == before) continue;
            s_setDropChance.Invoke(drop, new object[] { chance });
            changed = true;
            if (chance > before * 1.000001) up.Add(new Raised(source, drop.Item, baseChance, chance));
        }
        if (changed) source.Refresh?.Invoke();
        return up;
    }

    /// <summary>
    /// A chance counts as raised past this ratio: a rare drop kept at its chance by a whole-number weight can end up a
    /// hair above it, and the common drops of a table go down.
    /// </summary>
    const double Noticeably = 1.001;

    /// <summary>The source's drops whose chance is raised above the game's, as they are now.</summary>
    public static IEnumerable<Raised> Changed(Source source)
    {
        foreach (Table table in source.Tables)
        {
            if (!s_weights.TryGetValue(table.Drops, out int[]? weights) || table.Drops.Items.Count != weights.Length) continue;
            double baseChance = BaseChance(table), chance = table.Owner?.Chance ?? baseChance;
            int baseTotal = weights.Sum(), total = table.Drops.TotalWeight;
            for (int i = 0; i < weights.Length; i++)
            {
                var drop = table.Drops.Items[i];
                double was = baseTotal > 0 ? baseChance * weights[i] / baseTotal : 0;
                double now = total > 0 ? chance * drop.Weight / total : 0;
                if (now > was * Noticeably) yield return new Raised(source, drop.Item, was, now);
            }
        }
        foreach (ItemQuantityChance drop in source.Chances)
            if (s_dropChances.TryGetValue(drop, out StrongBox<double>? b) && drop.Chance > b.Value * Noticeably)
                yield return new Raised(source, drop.Item, b.Value, drop.Chance);
    }

    /// <summary>The game's scale factor of a pet trigger.</summary>
    public static double BaseScale(ChancePerExperienceTrigger trigger) =>
        s_scales.GetValue(trigger, t => new StrongBox<double>(t.ScaleFactor)).Value;

    /// <summary>Sets a skill pet's scale factor from the skill's XP; <paramref name="enabled"/> false puts the game's back.</summary>
    public static void ApplyPet(ChancePerExperienceTrigger trigger, Settings s, bool enabled)
    {
        double b = BaseScale(trigger);
        double scale = enabled ? Rules.PetScaleFactor(b, trigger.Component.Xp, s.PetMultiplier) : b;
        if (scale != trigger.ScaleFactor) s_setScale.Invoke(trigger, new object[] { scale });
    }
}
