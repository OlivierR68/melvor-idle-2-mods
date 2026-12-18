using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GamesByMalcs.Melvor2.Conditions;
using GamesByMalcs.Melvor2.Data;
using GamesByMalcs.Melvor2.Data.DropTables;
using GamesByMalcs.Melvor2.Data.Items;
using GamesByMalcs.Melvor2.Entities;
using GamesByMalcs.Melvor2.Components.CombatAreas;
using GamesByMalcs.Melvor2.Components.CombatLoot;
using GamesByMalcs.Melvor2.Entities.Astrology;
using GamesByMalcs.Melvor2.Entities.Combat;
using GamesByMalcs.Melvor2.Entities.Farming;
using GamesByMalcs.Melvor2.Entities.Hunting;
using GamesByMalcs.Melvor2.Entities.Ranching;
using GamesByMalcs.Melvor2.Entities.Thieving;
using Godot;
using MelvorModLoader;

namespace TodoList;

/// <summary>
/// The skills that give items without a recipe: Hunting (animals), Thieving (NPCs, stalls, chests), Astrology
/// (constellations' events), Farming (crops, from seeds) and Ranching (animals' products). Their products are listed
/// like gathered ones; the times come from the data's base intervals, without bonuses, so they are rougher.
/// </summary>
public static partial class Catalog
{
    static void Others(GameEntity skill, object component, List<Maker> list)
    {
        switch (component)
        {
            case HuntingActionComponent c:
                foreach (HuntingAnimal a in c.Animals.Keys)
                {
                    double steps = (a.BaseMinTrackingSteps + a.BaseMaxTrackingSteps) / 2.0;
                    double seconds = (steps * (a.BaseMinTrackInterval + a.BaseMaxTrackInterval) / 2.0 + (a.BaseMinTrapInterval + a.BaseMaxTrapInterval) / 2.0) / 1000.0;
                    double success = Chance(a.BaseTrapSuccessChance);
                    var drops = a.Products.Select(p => (p.Item, Chance(p.Chance) * Math.Max(1, p.Quantity) * success)).ToList();
                    double rare = Chance(a.BaseRareSpeciesChance) * success;
                    int weights = a.RareSpecies.Sum(w => w.Weight);
                    if (weights > 0)
                        foreach (WeightedHuntingAnimalSpecies w in a.RareSpecies)
                            foreach (HuntingAnimalSpeciesProduct p in w.Species.ExtraProducts)
                                drops.Add((p.Item, rare * w.Weight / weights * Chance(p.Chance) * Math.Max(1, p.Quantity)));
                    Source(list, skill, a, seconds, drops);
                }
                break;

            case ThievingActionComponent c:
                foreach (ThievingRecipe r in c.ActiveRecipes.Keys)
                {
                    var drops = new List<(Item, double)>();
                    Table(drops, r.CommonDropTable, Chance(r.BaseCommonLootChance));
                    Table(drops, r.RareDropTable, Chance(r.BaseRareLootChance));
                    Table(drops, r.CompletionDropTable, 1.0 / Math.Max(1, r.Stages));
                    Source(list, skill, r, r.BaseInterval / 1000.0, drops);
                }
                break;

            case AstrologyActionComponent c:
            {
                // The constellations' own events are only words; the items come from Astrology's item events
                // (falling stars, meteor showers...), which can happen while studying any constellation.
                var studied = c.ActiveConstellations.Keys.ToList();
                double seconds = studied.Count > 0 ? studied.Average(k => k.BaseInterval) / 1000.0 : 0;
                if (GameAccess.CurrentGame?.Data.Database.GetDataClassRegistry<AstrologyItemEvent>().GetAllObjects() is { } events)
                    foreach (AstrologyItemEvent e in events)
                        Source(list, skill, e, seconds, new() { (e.Item, Chance(e.Chance) * Math.Max(1, e.BaseQuantity)) });
                break;
            }

            case CombatAreasComponent c:
            {
                // Monsters' loot by area; a dungeon gives only its chest at the end.
                foreach (ActiveCombatAreaCategory category in c.ActiveCategories.Values)
                    foreach (ActiveCombatArea active in category.Areas)
                    {
                        BaseCombatArea area = active.Area;
                        string where = area.DisplayName.Text;
                        bool open = area.UnlockRequirements.AreMet, quest = QuestRecipe(area);
                        if (area is Dungeon d)
                            Source(list, skill, d, 0, Drops(d.Rewards), where, open, quest);
                        else if (area is CombatArea a)
                            foreach (Enemy e in a.Enemies)
                                Source(list, skill, e, 0, Drops(e.Drops), where, open, quest);
                    }
                break;
            }

            case FarmingPassiveComponent c:
                foreach (FarmingRecipe r in c.ActiveCategories.Values.SelectMany(a => a.Recipes).Distinct())
                {
                    if (r.Product?.Item == null) continue;
                    // a harvest: the product from its seeds, once grown (one plot)
                    list.Add(new Maker
                    {
                        Skill = skill, Id = r.Id, Name = Text(r), Icon = r.Icon, Gathering = true,
                        Product = r.Product.Item, PerAction = Math.Max(1, r.Product.Quantity), Seconds = r.BaseInterval / 1000.0,
                        Costs = r.Ingredients?.Items.Select(i => (i.Item, i.Quantity)).ToList() ?? new(),
                        Unlocked = Met(r), Quest = QuestRecipe(r), Level = LevelOf(r), LevelLocked = !LevelMet(r),
                    });
                }
                break;

            case RanchingPassiveComponent:
                if (GameAccess.CurrentGame?.Data.Database.GetDataClassRegistry<RanchingAnimal>().GetAllObjects() is { } animals)
                    foreach (RanchingAnimal a in animals)
                        Source(list, skill, a, a.ProductInterval / 1000.0,
                            a.Products.Select(p => (p.Item, (double)Math.Max(1, p.Quantity))).ToList());
                break;
        }
    }

    static void Table(List<(Item, double)> drops, IEnumerable table, double chance)
    {
        var rows = table.OfType<WeightedItemDrop>().ToList();
        int total = rows.Sum(r => r.Weight);
        if (total <= 0 || chance <= 0) return;
        foreach (WeightedItemDrop r in rows)
            drops.Add((r.Item, chance * r.Weight / total * (r.MinQuantity + r.MaxQuantity) / 2.0));
    }

    /// <summary>A monster's or a chest's drops, on average per kill or chest.</summary>
    static List<(Item, double)> Drops(CombatDrops drops)
    {
        var list = new List<(Item, double)>();
        foreach (var f in drops.FixedItems) list.Add((f.Item, (f.MinQuantity + f.MaxQuantity) / 2.0));
        foreach (var t in drops.ItemTables) Table(list, t.Table, Chance(t.Chance));
        return list;
    }

    /// <summary>One maker per item a source gives; the most given is its main one.</summary>
    static void Source(List<Maker> list, GameEntity skill, NamespacedObject source, double seconds, List<(Item Item, double Each)> drops,
        string? area = null, bool? open = null, bool? quest = null)
    {
        var merged = drops.Where(d => d.Item != null && d.Each > 0).GroupBy(d => d.Item).Select(g => (Item: g.Key, Each: g.Sum(d => d.Each)))
            .OrderByDescending(d => d.Each).ToList();
        bool first = true;
        foreach ((Item item, double each) in merged)
        {
            list.Add(new Maker
            {
                Skill = skill, Id = source.Id, Name = Text(source), Icon = Picture(source), Gathering = true, Main = first,
                Product = item, PerAction = each, Seconds = seconds,
                Unlocked = open ?? Met(source), Quest = quest ?? QuestRecipe(source), Level = LevelOf(source), LevelLocked = !LevelMet(source),
                Area = area,
            });
            first = false;
        }
    }

    /// <summary>The name of any game data: its DisplayName, plain (LocalizedString) or plural (PluralString).</summary>
    static string Text(object o)
    {
        object? name = o.GetType().GetProperty("DisplayName")?.GetValue(o);
        if (name?.GetType().GetMethod("GetPluralText", new[] { typeof(int) }) is { } plural) return plural.Invoke(name, new object[] { 1 }) as string ?? "";
        return name?.GetType().GetProperty("Text")?.GetValue(name) as string ?? (o as NamespacedObject)?.Id ?? "?";
    }

    static Texture2D? Picture(object o) =>
        (o.GetType().GetProperty("Icon")?.GetValue(o) ?? o.GetType().GetProperty("Media")?.GetValue(o) ?? o.GetType().GetProperty("Sprite")?.GetValue(o)) as Texture2D;

    static bool Met(object o) => o.GetType().GetProperty("Requirements")?.GetValue(o) is not ConditionGroup g || g.AreMet;

    /// <summary>The skill level a recipe needs: the Level of the LevelCondition in its requirements (0 when none).</summary>
    static bool LevelMet(object recipe) =>
        recipe.GetType().GetProperty("Requirements")?.GetValue(recipe) is not ConditionGroup g
        || g.Conditions.Where(c => c.GetType().Name == "LevelCondition").All(c => c.IsMet);

    static int LevelOf(object recipe)
    {
        if (recipe.GetType().GetProperty("Requirements")?.GetValue(recipe) is not ConditionGroup g) return 0;
        foreach (var c in g.Conditions)
            if (c.GetType().Name == "LevelCondition" && c.GetType().GetProperty("Level")?.GetValue(c) is int level) return level;
        return 0;
    }
}
