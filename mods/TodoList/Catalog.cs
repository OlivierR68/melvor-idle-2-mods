using System;
using System.Collections.Generic;
using System.Linq;
using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.Components.Actions;
using GamesByMalcs.Melvor2.Components.ArtisanAction;
using GamesByMalcs.Melvor2.Components.CraftingAction;
using GamesByMalcs.Melvor2.Data;
using GamesByMalcs.Melvor2.Data.Items;
using GamesByMalcs.Melvor2.Entities;
using GamesByMalcs.Melvor2.Entities.Cooking;
using GamesByMalcs.Melvor2.Entities.Firemaking;
using GamesByMalcs.Melvor2.Entities.Fishing;
using GamesByMalcs.Melvor2.Entities.Herblore;
using GamesByMalcs.Melvor2.Entities.Mining;
using GamesByMalcs.Melvor2.Entities.Woodcutting;
using Godot;

namespace TodoList;

/// <summary>
/// One thing a skill does that can be pinned: a tree, a rock, a fishing spot, a recipe. Numbers are per action, with
/// the character's bonuses as they are now. A fishing spot gives one maker per fish it can catch (only the likeliest
/// is <see cref="Main"/>), so any of them can be found as the source of an ingredient.
/// </summary>
public sealed class Maker
{
    public required GameEntity Skill { get; init; }
    public required string Id { get; init; }
    /// <summary>Only there during a quest (left out of the list).</summary>
    public bool Quest { get; init; }
    /// <summary>The skill level it needs (its requirements' LevelCondition), for sorting the dialog's list.</summary>
    public int Level { get; init; }
    /// <summary>The character's level is below <see cref="Level"/>: shown greyed out, not selectable.</summary>
    public bool LevelLocked { get; init; }
    public required string Name { get; init; }
    public Texture2D? Icon { get; init; }
    /// <summary>What it makes (null for an action without a product, such as burning logs).</summary>
    public Item? Product { get; init; }
    /// <summary>How many <see cref="Product"/> one action gives on average.</summary>
    public double PerAction { get; init; }
    /// <summary>Seconds per action at normal speed; 0 when not known.</summary>
    public double Seconds { get; init; }
    public List<(Item Item, int Quantity)> Costs { get; init; } = new();
    /// <summary>Woodcutting, Mining, Fishing: takes nothing, only time.</summary>
    public bool Gathering { get; init; }
    public bool Main { get; init; } = true;
    /// <summary>Combat: the area or dungeon it is fought in, for the dialog's second list.</summary>
    public string? Area { get; init; }
    public bool Unlocked { get; init; } = true;

    /// <summary>Products per second; 0 when the time is not known.</summary>
    public double Rate => Seconds > 0 ? PerAction / Seconds : 0;
}

public static partial class Catalog
{
    /// <summary>Every maker of every supported skill, in the game's order.</summary>
    /// <summary>
    /// A recipe that is there only during a quest: its requirements ask for an active quest step or task
    /// (a finished quest, QuestCompleteCondition, only unlocks lasting recipes).
    /// </summary>
    static bool QuestOnly(GamesByMalcs.Melvor2.Conditions.ConditionGroup? group, int depth = 0)
    {
        if (group == null || depth > 4) return false;
        foreach (var c in group.Conditions)
        {
            if (c is GamesByMalcs.Melvor2.Entities.Quests.QuestActiveStepCondition or GamesByMalcs.Melvor2.Entities.Quests.QuestActiveTaskGoalCondition) return true;
            foreach (var prop in c.GetType().GetProperties())
                if (prop.PropertyType == typeof(GamesByMalcs.Melvor2.Conditions.ConditionGroup) && prop.GetIndexParameters().Length == 0
                    && QuestOnly(prop.GetValue(c) as GamesByMalcs.Melvor2.Conditions.ConditionGroup, depth + 1)) return true;
        }
        return false;
    }

    /// <summary>
    /// A quest's recipe (Wood Debris, Fortress Wall...): in the Quests category, or shown only during a quest step
    /// (DisplayRequirements), whatever the recipe's type.
    /// </summary>
    static bool QuestRecipe(object recipe)
    {
        Type t = recipe.GetType();
        if (t.GetProperty("Category")?.GetValue(recipe) is GamesByMalcs.Melvor2.Data.NamespacedObject category
            && category.Id.EndsWith(":Quests", StringComparison.Ordinal)) return true;
        foreach (string name in new[] { "Requirements", "DisplayRequirements" })
            if (t.GetProperty(name)?.GetValue(recipe) is GamesByMalcs.Melvor2.Conditions.ConditionGroup g && QuestOnly(g)) return true;
        return false;
    }

    static Action<string>? s_log;

    public static List<Maker> All(Game game, Action<string> log)
    {
        s_log = log;
        var list = new List<Maker>();
        foreach (GameEntity entity in game.Entities.GetAllObjects())
            foreach (object action in entity.Components.Values)
            {
                try { Collect(entity, action, list); }
                catch (Exception e) { log($"{entity.DisplayName.Text} could not be read: {e.Message}"); }
            }
        log($"Catalog: {list.Count} makers in {list.Select(m => m.Skill).Distinct().Count()} skills, {list.Count(m => m.LevelLocked)} locked by level ({string.Join(", ", list.Where(m => m.LevelLocked).GroupBy(m => m.Skill.DisplayName.Text).Select(g => $"{g.Key} {g.Count()}"))}).");
        // Quest recipes (a quest's trees, rocks, items) stay only for pins made before: the dialog, the skill list
        // and the ingredient tree leave them out.
        return list;
    }

    /// <summary>
    /// A gathering skill's best place for an item (a log, a nest, a gem): unlocked first, then the fastest.
    /// Gathering pins keep only the item, so they follow the player to better trees and rocks.
    /// </summary>
    public static Maker? BestSource(IEnumerable<Maker> makers, string skill, string product) =>
        makers.Where(m => !m.Quest && m.Skill.Id == skill && m.Product?.Id == product)
            .OrderByDescending(m => m.Unlocked).ThenByDescending(m => m.Rate).ThenByDescending(m => m.Main).FirstOrDefault();

    /// <summary>
    /// An item pinned from a drop or output row: its best source, or, for an item no source here gives (an Agility
    /// reward box), a maker of the item alone, so the pin still counts the bank.
    /// </summary>
    public static Maker? ItemSource(IEnumerable<Maker> makers, Game game, string skill, string product)
    {
        if (BestSource(makers, skill, product) is { } best) return best;
        if (!game.Entities.TryGetObjectById(skill, out GameEntity? entity)
            || !game.Data.Database.GetDataClassRegistry<Item>().TryGetObjectById(product, out Item? item)) return null;
        return new Maker { Skill = entity, Id = "", Name = item.DisplayName.GetPluralText(2), Icon = item.Icon, Product = item, Gathering = true };
    }

    /// <summary>Random products of a tree or a rock (nests, seeds, gems): one maker each, its average per action.</summary>
    static void Extras(List<Maker> list, Maker main, IEnumerable<ItemQuantityChance> chances, double times)
    {
        foreach (ItemQuantityChance c in chances)
        {
            if (c.Item == null || c.Item == main.Product || c.Chance <= 0) continue;
            list.Add(new Maker
            {
                Skill = main.Skill, Id = main.Id, Name = main.Name, Icon = main.Icon, Gathering = true, Main = false,
                Product = c.Item, PerAction = times * Chance(c.Chance) * Math.Max(1, c.Quantity), Seconds = main.Seconds,
                Unlocked = main.Unlocked, Quest = main.Quest, Level = main.Level, LevelLocked = main.LevelLocked,
            });
        }
    }

    /// <summary>The skills that have something to pin, for the dialog's list, in the sidebar's order (Combat first).</summary>
    public static List<GameEntity> Skills(IEnumerable<Maker> makers, Game game)
    {
        var order = new List<object?>();
        try { order = game.Layout.Sidebar.LegacyOptions.Select(o => (object?)o.Entity).ToList(); }
        catch { }
        return makers.Where(m => !m.Quest).Select(m => m.Skill).Distinct()
            .OrderBy(s => order.IndexOf(s)).ToList();   // not in the sidebar (Combat): -1, first
    }

    static void Collect(GameEntity skill, object action, List<Maker> list)
    {
        switch (action)
        {
            case WoodcuttingActionComponent c:
                // One hit per point of the tree's health (weak spots and double damage only make it faster), then its logs.
                foreach ((WoodcuttingRecipe recipe, WoodcuttingTree tree) in c.Trees)
                {
                    double doubling = Chance(tree.Stats.DoublingChance.Total.Value);
                    var tree1 = new Maker
                    {
                        Skill = skill, Id = recipe.Id, Name = recipe.DisplayName.Text, Icon = recipe.Icon, Gathering = true,
                        Product = recipe.Product.Item, PerAction = tree.Stats.ProductQuantity.Value * (1 + doubling),
                        Seconds = tree.Stats.MaxHealth.Value * tree.Stats.Interval.Value / 1000.0,
                        Unlocked = recipe.Requirements.AreMet, Quest = QuestRecipe(recipe), Level = LevelOf(recipe), LevelLocked = !LevelMet(recipe),
                    };
                    list.Add(tree1);
                    // base chances, without bonuses: per hit (one per point of health) and per tree cut
                    Extras(list, tree1, recipe.RandomProductsPerHit, Math.Max(1, tree.Stats.MaxHealth.Value));
                    Extras(list, tree1, recipe.RandomProductsPerCut, 1);
                }
                break;

            case MiningActionComponent c:
                foreach ((MiningRecipe recipe, MiningRock rock) in c.Rocks)
                {
                    var s = rock.Stats;
                    double hits = Gather.MiningHits(s.RockBreakChance.Value, s.MinimumProspecting.Value);
                    double quantity = (s.ProductQuantity.Value + Chance(s.AdditionalProductQuantityChance.Total.Value))
                        * (1 + Chance(s.DoublingChance.Total.Value)) * (1 + 2 * Chance(s.ShatterChance.Total.Value));
                    var rock1 = new Maker
                    {
                        Skill = skill, Id = recipe.Id, Name = recipe.DisplayName.Text, Icon = recipe.Icon, Gathering = true,
                        Product = recipe.Product.Item, PerAction = quantity, Seconds = hits * s.Interval.Value / 1000.0,
                        Unlocked = recipe.Requirements.AreMet, Quest = QuestRecipe(recipe), Level = LevelOf(recipe), LevelLocked = !LevelMet(recipe),
                    };
                    list.Add(rock1);
                    Extras(list, rock1, recipe.RandomProductsPerHit, hits);
                }
                break;

            case FishingActionComponent c:
                foreach (ActiveFishingRecipe active in c.Recipes.Values)
                {
                    FishingRecipe recipe = active.Recipe;
                    var products = recipe.RandomProducts.Items;
                    double weights = products.Sum(p => (double)p.Weight);
                    if (weights <= 0) continue;
                    (double min, double max) = active.Stats.Interval.Value;
                    double catches = Chance(active.Stats.FishChance.Value) * (1 + Chance(active.Stats.DoublingChance.Total.Value));
                    int top = products.Max(p => p.Weight);
                    bool first = true;
                    foreach (FishingProduct p in products.OrderByDescending(p => p.Weight))
                    {
                        list.Add(new Maker
                        {
                            Skill = skill, Id = recipe.Id, Name = recipe.DisplayName.Text, Icon = recipe.Icon, Gathering = true,
                            Product = p.Item, PerAction = catches * p.Weight / weights * (p.MinQuantity + p.MaxQuantity) / 2.0,
                            Seconds = (min + max) / 2000.0, Main = first && p.Weight == top,
                            Unlocked = recipe.Requirements.AreMet, Quest = QuestRecipe(recipe), Level = LevelOf(recipe), LevelLocked = !LevelMet(recipe),
                        });
                        first = false;
                    }
                }
                break;

            case ArtisanActionComponent c: Crafting(skill, c, list, r => Math.Max(1, r.Stats.Steps.Value), _ => 1); break;
            case CookingActionComponent c: Crafting(skill, c, list, _ => 1, r => Chance(r.Stats.SuccessChance.Value)); break;
            case FiremakingActionComponent c: Crafting(skill, c, list, _ => 1, _ => 1); break;
            case HerbloreActionComponent c: Crafting(skill, c, list, _ => 1, _ => 1); break;
            default: Others(skill, action, list); break;
        }
    }

    static void Crafting<TRecipe, TActive>(GameEntity skill, CraftingActionComponent<TRecipe, TActive> c, List<Maker> list,
        Func<TActive, double> steps, Func<TActive, double> success)
        where TRecipe : class, ICraftingRecipe, INamespacedDataClass<TRecipe> where TActive : class, IActiveCraftingRecipe
    {
        foreach ((TRecipe recipe, TActive active) in c.ActiveRecipes)
        {
            ICraftingActionStats stats = active.Stats;
            var products = new List<(Item Item, double Quantity)>();
            if (stats.Product?.Value is { } one) products.Add((one.Item, one.Quantity));
            if (stats.Products != null)
                foreach (var node in stats.Products.Values)
                    products.Add((node.Value.Item, node.Value.Quantity * Chance(node.Value.Chance)));
            double works = success(active);
            var costs = stats.ItemCost.Values.Select(v => (v.Value.Item, v.Value.Quantity)).ToList();
            double seconds = stats.Interval.Value * steps(active) / 1000.0;
            bool unlocked = recipe.Requirements.AreMet, quest = QuestRecipe(recipe);
            if (products.Count == 0)
            {
                list.Add(new Maker { Skill = skill, Id = recipe.Id, Name = recipe.DisplayName.Text, Icon = recipe.Icon, Costs = costs, Seconds = seconds, Unlocked = unlocked, Quest = quest, Level = LevelOf(recipe), LevelLocked = !LevelMet(recipe) });
                continue;
            }
            double best = products.Max(p => p.Quantity);
            bool first = true;
            foreach ((Item item, double quantity) in products.OrderByDescending(p => p.Quantity))
            {
                list.Add(new Maker
                {
                    Skill = skill, Id = recipe.Id, Name = recipe.DisplayName.Text, Icon = recipe.Icon, Costs = costs,
                    Product = item, PerAction = quantity * works, Seconds = seconds, Main = first && quantity >= best,
                    Unlocked = unlocked, Quest = quest, Level = LevelOf(recipe), LevelLocked = !LevelMet(recipe),
                });
                first = false;
            }
        }
    }

    /// <summary>The game keeps chances as 0..1; a few bonuses may read as percent.</summary>
    static double Chance(double v) => Math.Clamp(v > 1 ? v / 100 : v, 0, 1);
}

public static class Gather
{
    /// <summary>
    /// Mining: each hit breaks the rock early with the given chance; one that does not adds that chance to the rock's
    /// progress (from the minimum prospecting), and the hit that fills it breaks it for sure. Average hits per break.
    /// </summary>
    public static double MiningHits(double chance, double start)
    {
        if (chance <= 0) return 0;
        if (chance >= 1) return 1;
        int sure = Math.Max(1, (int)Math.Ceiling((0.9999 - start) / chance));
        double average = 0, whole = 1;   // whole: the chance the rock is still standing before this hit
        for (int hit = 1; hit < sure; hit++)
        {
            average += hit * whole * chance;
            whole *= 1 - chance;
        }
        return average + sure * whole;
    }
}
