using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using GamesByMalcs.Melvor2.Components.CombatLoot;
using GamesByMalcs.Melvor2.Components.Experience;
using GamesByMalcs.Melvor2.Data.DropTables;
using GamesByMalcs.Melvor2.Data.Items;
using GamesByMalcs.Melvor2.Random;

namespace DynamicDropChance;

/// <summary>Something that drops from item tables: an enemy (counted in kills) or a dungeon (in completions).</summary>
public sealed record Source(string Name, CombatDrops Drops, Func<double> Count, bool IsDungeon);

/// <summary>A drop whose chance the mod changed, for the window.</summary>
public sealed record Raised(Source Source, Item Item, double BaseChance, double Chance);

/// <summary>
/// Changes the game's own data in place: a drop table's chance, its drops' weights, a pet trigger's scale factor
/// (all private setters, so through reflection). The first value seen is kept as the base, so every change is
/// computed from the game's numbers and settings can be changed (or the mod turned off) without drift.
/// </summary>
public static class Boosts
{
    static readonly MethodInfo s_setChance = Setter(typeof(ItemDropTableChance), nameof(ItemDropTableChance.Chance));
    static readonly MethodInfo s_setWeight = Setter(typeof(WeightedItemDrop), nameof(WeightedItemDrop.Weight));
    static readonly MethodInfo s_setTotal = Setter(typeof(WeightedTable<WeightedItemDrop>), nameof(WeightedTable<WeightedItemDrop>.TotalWeight));
    static readonly MethodInfo s_setScale = Setter(typeof(ChancePerExperienceTrigger), nameof(ChancePerExperienceTrigger.ScaleFactor));
    static readonly FieldInfo s_table = typeof(ItemDropTableChance).GetField("_table", BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new MissingFieldException(nameof(ItemDropTableChance), "_table");

    sealed record TableBase(double Chance, int[] Weights);
    static readonly ConditionalWeakTable<ItemDropTableChance, TableBase> s_tables = new();
    static readonly ConditionalWeakTable<ChancePerExperienceTrigger, StrongBox<double>> s_scales = new();

    static MethodInfo Setter(Type type, string property) =>
        type.GetProperty(property, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetSetMethod(true)
        ?? throw new MissingMethodException(type.Name, "set_" + property);

    static WeightedTable<WeightedItemDrop> Table(ItemDropTableChance table) => (WeightedTable<WeightedItemDrop>)s_table.GetValue(table)!;

    static TableBase Base(ItemDropTableChance table) =>
        s_tables.GetValue(table, t => new TableBase(t.Chance, Table(t).Items.Select(d => d.Weight).ToArray()));

    /// <summary>
    /// Sets the source's tables from its count and the items found. <paramref name="enabled"/> false puts the game's
    /// numbers back. Returns the drops whose chance went up.
    /// </summary>
    public static List<Raised> Apply(Source source, Settings s, Func<Item, bool> found, bool enabled = true)
    {
        var up = new List<Raised>();
        double count = enabled ? source.Count() : 0;
        foreach (ItemDropTableChance table in source.Drops.ItemTables)
        {
            TableBase b = Base(table);
            WeightedTable<WeightedItemDrop> weighted = Table(table);
            var drops = weighted.Items;
            if (drops.Count != b.Weights.Length) continue;   // not the table we saw: leave it alone
            double oldTotal = weighted.TotalWeight, oldChance = table.Chance;
            double chance = enabled ? Rules.TableChance(b.Chance, s.LootChanceMultiplier) : b.Chance;
            if (chance != table.Chance) s_setChance.Invoke(table, new object[] { chance });

            int baseTotal = b.Weights.Sum(), total = 0;
            var before = new double[drops.Count];
            for (int i = 0; i < drops.Count; i++)
            {
                before[i] = oldTotal > 0 ? oldChance * drops[i].Weight / oldTotal : 0;
                int weight = enabled && baseTotal > 0
                    ? Rules.DropWeight(b.Weights[i], b.Chance * b.Weights[i] / baseTotal, count, found(drops[i].Item),
                        s.Threshold, s.MaxMultiplier, s.CustomMultiplier, s.FirstDropOnly)
                    : b.Weights[i];
                if (weight != drops[i].Weight) s_setWeight.Invoke(drops[i], new object[] { weight });
                total += weight;
            }
            if (total != weighted.TotalWeight) s_setTotal.Invoke(weighted, new object[] { total });

            for (int i = 0; i < drops.Count; i++)
            {
                double now = total > 0 ? chance * drops[i].Weight / total : 0;
                if (b.Weights[i] != drops[i].Weight && now > before[i] * 1.000001)
                    up.Add(new Raised(source, drops[i].Item, baseTotal > 0 ? b.Chance * b.Weights[i] / baseTotal : 0, now));
            }
        }
        return up;
    }

    /// <summary>The source's drops whose chance differs from the game's, as they are now.</summary>
    public static IEnumerable<Raised> Changed(Source source)
    {
        foreach (ItemDropTableChance table in source.Drops.ItemTables)
        {
            if (!s_tables.TryGetValue(table, out TableBase? b)) continue;
            var weighted = Table(table);
            if (weighted.Items.Count != b.Weights.Length) continue;
            int baseTotal = b.Weights.Sum();
            for (int i = 0; i < b.Weights.Length; i++)
            {
                var drop = weighted.Items[i];
                double was = baseTotal > 0 ? b.Chance * b.Weights[i] / baseTotal : 0;
                double now = weighted.TotalWeight > 0 ? table.Chance * drop.Weight / weighted.TotalWeight : 0;
                if (Math.Abs(now - was) > 1e-12) yield return new Raised(source, drop.Item, was, now);
            }
        }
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
