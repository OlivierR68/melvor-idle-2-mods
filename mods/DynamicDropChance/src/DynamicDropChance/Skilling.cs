using System;
using System.Collections.Generic;
using System.Linq;
using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.Components.Experience;
using GamesByMalcs.Melvor2.Components.Statistics;
using GamesByMalcs.Melvor2.Data;
using GamesByMalcs.Melvor2.Data.Items;
using GamesByMalcs.Melvor2.Entities;
using GamesByMalcs.Melvor2.Entities.Bank;
using GamesByMalcs.Melvor2.Entities.Firemaking;
using GamesByMalcs.Melvor2.Entities.Fishing;
using GamesByMalcs.Melvor2.Entities.Hunting;
using GamesByMalcs.Melvor2.Entities.Mining;
using GamesByMalcs.Melvor2.Entities.Thieving;
using GamesByMalcs.Melvor2.Entities.Thieving.Statistics;
using GamesByMalcs.Melvor2.Entities.Woodcutting;

namespace DynamicDropChance;

/// <summary>
/// The skilling drops and the containers. Each skill's rare extra items (bird nests and tree seeds, geodes, fishing
/// special items, cinders, torag cores, pickpocket rare drops) are counted in that skill's tries: the game's own
/// statistics, per pickpocket and per hunted animal, for the whole skill elsewhere (Woodcutting, Mining, Fishing and
/// Firemaking keep no count per tree, rock, fish or log). Containers (geodes, nests, chests) by their times opened.
/// </summary>
public partial class DynamicDropChanceMod
{
    void AttachSkills(Game game)
    {
        if (Entity<WoodcuttingEntity>(game, "Woodcutting") is { } woodcutting)
        {
            Func<double> hits = Count(game, "WoodcuttingActions"), cuts = Count(game, "WoodcuttingCuts");
            foreach (var (recipe, tree) in woodcutting.Action.Trees)
            {
                Action refresh = Boosts.Recompute(tree.Stats, "Recipe");
                AddSkill("Woodcutting", recipe.DisplayName.Text, "Woodcutting hits", hits, recipe.RandomProductsPerHit, refresh);
                AddSkill("Woodcutting", recipe.DisplayName.Text, "trees cut", cuts, recipe.RandomProductsPerCut, refresh);
            }
            Watch(game, woodcutting.Experience, "Woodcutting");
        }
        if (Entity<MiningEntity>(game, "Mining") is { } mining)
        {
            Func<double> hits = Count(game, "MiningRocksHit");
            foreach (var (recipe, rock) in mining.Action.Rocks)
                AddSkill("Mining", recipe.DisplayName.Text, "rocks hit", hits, recipe.RandomProductsPerHit, Boosts.Recompute(rock.Stats, "Recipe"));
            Watch(game, mining.Experience, "Mining");
        }
        if (Entity<FishingEntity>(game, "Fishing") is { } fishing)
        {
            Func<double> catches = Count(game, "FishingTotalCatches");
            foreach (var (recipe, active) in fishing.Action.Recipes)
                AddSkill("Fishing", recipe.DisplayName.Text, "catches", catches, recipe.SpecialProducts, Boosts.Recompute(active.Stats, "Recipe"));
            Watch(game, fishing.Experience, "Fishing");
        }
        if (Entity<FiremakingEntity>(game, "Firemaking") is { } firemaking)
        {
            Func<double> fires = Count(game, "FiremakingFiresLit");
            foreach (var (recipe, active) in firemaking.Action.ActiveRecipes)
                AddSkill("Firemaking", recipe.DisplayName.Text, "fires lit", fires, recipe.Products, Boosts.Recompute(active.Stats, "Recipe"));
            Watch(game, firemaking.Experience, "Firemaking");
        }
        if (Entity<HuntingEntity>(game, "Hunting") is { } hunting)
        {
            foreach (var (animal, active) in hunting.Action.Animals)
                AddSkill("Hunting", animal.DisplayName.Text, "trapped", () => hunting.Statistics.AnimalTrapped.GetValue(animal),
                    animal.Products, Boosts.Recompute(active.Stats, "Animal"));
            Watch(game, hunting.Experience, "Hunting");
        }
        if (Entity<ThievingEntity>(game, "Thieving") is { } thieving)
        {
            ThievingRecipeStatistic? stolen = Statistic<ThievingRecipeStatistic>(game, "ThievingSuccessfulAction");
            foreach (ThievingRecipe recipe in game.Data.GetDataRegistryOutput<ThievingRecipe>().GetAllObjects())
            {
                Func<double> successes = () => stolen?.GetValue(recipe) ?? 0;
                if (recipe.RareDropTable.Items.Count > 0)
                    Group("Thieving").Add(new Source(recipe.DisplayName.Text, "Thieving", "pickpockets", successes, [Boosts.RareDrops(recipe)], []));
                if (recipe.RecipeType?.LocalId != "Heist") continue;
                // A Heist: its common drops by successful steps, its completion drops by Heists completed.
                if (recipe.CommonDropTable.Items.Count > 0)
                    Group("Thieving").Add(new Source(recipe.DisplayName.Text, "Thieving", "Heist steps", successes, [Boosts.CommonDrops(recipe)], []));
                if (recipe.CompletionDropTable.Items.Count > 0)
                    Group("Thieving").Add(new Source(recipe.DisplayName.Text + " (completion)", "Thieving", "Heists completed",
                        () => Rules.HeistsCompleted(successes(), recipe.Stages), [Boosts.CompletionDrops(recipe)], []));
            }
            Watch(game, thieving.Experience, "Thieving");
        }
    }

    void AttachContainers(Game game)
    {
        if (_bank == null) return;
        ItemStatistic? opened = Statistic<ItemStatistic>(game, "BankItemOpened");
        foreach (Item item in game.Data.GetDataRegistryOutput<Item>().GetAllObjects())
            if (item.Capabilities.TryGet(out OpenableCapability? openable) && openable.DropTable.Items.Count > 0)
                _containers[item] = new Source(Name(item), Settings.Opening, "opened",
                    () => opened?.GetValue(item) ?? 0, [Boosts.Contents(openable)], []);
        // A whole stack is opened at once: its chances go up for the next opening.
        _bank.ItemOpening.ItemsOpened += (_, e) =>
        {
            try { if (ReferenceEquals(game, _game) && _containers.TryGetValue(e.Item, out Source? s)) Update(s); }
            catch (Exception) { }
        };
    }

    List<Source> Group(string group) => _skills.TryGetValue(group, out var list) ? list : _skills[group] = new();

    void AddSkill(string group, string name, string unit, Func<double> count, IReadOnlyList<ItemQuantityChance> chances, Action refresh)
    {
        if (chances.Count > 0) Group(group).Add(new Source(name, group, unit, count, [], chances, refresh));
    }

    /// <summary>Every action of the skill gives XP: its sources are updated then, on the game's thread.</summary>
    void Watch(Game game, ExperienceComponent experience, string group)
    {
        experience.XpChanged += (_, _) =>
        {
            try { if (ReferenceEquals(game, _game) && _skills.TryGetValue(group, out var sources)) foreach (Source s in sources) Update(s); }
            catch (Exception) { }
        };
    }

    T? Entity<T>(Game game, string id) where T : GameEntity
    {
        if (game.Entities.TryGetObjectById("MelvorBase:" + id, out GameEntity? e) && e is T entity) return entity;
        _ctx.Log($"{id} was not found: its drop chances stay as they are.");
        return null;
    }

    T? Statistic<T>(Game game, string id) where T : class, INamespacedObject
    {
        if (game.Data.TryGetObject("MelvorBase:" + id, out T? statistic)) return statistic;
        _ctx.Log($"The statistic {id} was not found: it counts as 0.");
        return null;
    }

    /// <summary>A count the game keeps for the whole skill.</summary>
    Func<double> Count(Game game, string id)
    {
        SimpleStatistic? statistic = Statistic<SimpleStatistic>(game, id);
        return () => statistic?.Value ?? 0;
    }
}
