using System;
using System.Collections.Generic;
using System.Linq;
using GamesByMalcs.Melvor2.Data.Items;
using MelvorModLoader;

namespace TodoList;

/// <summary>One ingredient of a plan: how many are needed, how many the bank covers, and how the rest is made.</summary>
public sealed class Line
{
    public required Item Item { get; init; }
    public long Need { get; init; }
    /// <summary>How many of <see cref="Need"/> the bank covers (after the lines before it took their share).</summary>
    public long Covered { get; init; }
    public long Missing => Need - Covered;
    /// <summary>What makes the missing ones; null when nothing does (a drop, the shop...).</summary>
    public Maker? Maker { get; set; }
    public long Actions { get; set; }
    public double Seconds => Maker == null ? 0 : Actions * Maker.Seconds;
    public List<Line> Children { get; } = new();
}

/// <summary>What a pin still needs: its own actions, then its ingredients, as a tree.</summary>
public sealed class PinPlan
{
    public required Pin Pin { get; init; }
    public Maker? Maker { get; init; }
    /// <summary>How many of the product the bank holds now.</summary>
    public long Owned { get; init; }
    /// <summary>The goal's ingredient (Spent, Remaining), when the recipe still uses it.</summary>
    public Item? Ingredient { get; init; }
    /// <summary>How far the goal is: "gained 12 / 100", "spent 40 / 500", "1,200 left, until 0"; "" for Recipe Creations.</summary>
    public string Status { get; init; } = "";
    /// <summary>How far the goal is, 0 to 1; -1 when it is not counted (Recipe Creations, Ingredients Remaining).</summary>
    public double Progress { get; init; } = -1;
    /// <summary>The goal's count: owned, gained, spent, or how many of the ingredient are left.</summary>
    public long Count { get; init; }
    public long Actions { get; init; }
    public List<Line> Ingredients { get; } = new();
    public double OwnSeconds => Maker == null ? 0 : Actions * Maker.Seconds;
    public double TotalSeconds => OwnSeconds + Ingredients.Sum(Sum);
    /// <summary>The goal is met.</summary>
    public bool Met { get; init; }
    public bool Done => Maker != null && Met;
    /// <summary>Some time could not be told (no maker, or one whose time is unknown).</summary>
    public bool Partial => Ingredients.Any(Unknown);

    static double Sum(Line l) => l.Seconds + l.Children.Sum(Sum);
    static bool Unknown(Line l) => l.Missing > 0 && (l.Maker == null || l.Maker.Seconds <= 0) || l.Children.Any(Unknown);
}

public static class Planner
{
    const int MaxDepth = 6;

    /// <summary>
    /// Plans a pin. <paramref name="bank"/> gives how many of an item the bank holds; each item is counted once inside
    /// the pin (two ingredients that need the same ore share it). Ingredients the bank lacks are made by their best
    /// maker: unlocked first, then the main product of its action, then the most per second.
    /// </summary>
    public static PinPlan Make(Pin pin, IReadOnlyList<Maker> makers, ILookup<Item, Maker> byProduct, Func<Item, long> bank)
    {
        Maker? maker = pin.Recipe == "" ? Catalog.BestSource(makers, pin.Skill, pin.Product) : makers.FirstOrDefault(m => m.Skill.Id == pin.Skill && m.Id == pin.Recipe && (pin.Product == "" ? m.Main : m.Product?.Id == pin.Product))
            ?? makers.FirstOrDefault(m => m.Skill.Id == pin.Skill && m.Id == pin.Recipe);
        if (maker == null && pin.Recipe == "" && GameAccess.CurrentGame is { } game) maker = Catalog.ItemSource(makers, game, pin.Skill, pin.Product);
        if (maker == null) return new PinPlan { Pin = pin };
        if (pin.Product == "" && maker.Product != null) pin.Product = maker.Product.Id;   // what TodoListMod.Track counts

        long owned = maker.Product != null ? bank(maker.Product) : 0;
        (Item Item, int Quantity) cost = maker.Costs.FirstOrDefault(c => c.Item.Id == pin.Ingredient);
        long stock = cost.Item != null ? bank(cost.Item) : 0;
        long ToMake(long products) => maker.PerAction > 0 ? (long)Math.Ceiling(Math.Max(0, products) / maker.PerAction) : 0;
        long ToSpend(long items) => cost.Quantity > 0 ? (long)Math.Ceiling(Math.Max(0, items) / (double)cost.Quantity) : 0;
        // what came in and what went out since the goal was set, counted as it happened (TodoListMod.Track)
        long gained = pin.Tracked ? pin.Got : Math.Max(0, owned - pin.Baseline), spent = pin.Tracked ? pin.Used : Math.Max(0, pin.Baseline - stock);
        // Recipe Creations counts the products gained since, in actions (the bank cannot tell creations apart)
        long made = maker.PerAction > 0 ? (long)Math.Floor(gained / maker.PerAction) : 0;
        (long actions, string status) = pin.Mode switch
        {
            PinMode.Items => (ToMake(pin.Amount - owned), $"{owned:N0} / {pin.Amount:N0} owned"),
            PinMode.Gained => (ToMake(pin.Amount - gained), $"gained {Math.Min(gained, pin.Amount):N0} / {pin.Amount:N0}"),
            PinMode.Spent => (ToSpend(pin.Amount - spent), $"spent {Math.Min(spent, pin.Amount):N0} / {pin.Amount:N0}"),
            PinMode.Left => (ToSpend(stock - pin.Amount), $"{stock:N0} left, until {pin.Amount:N0}"),
            _ => (Math.Max(0, pin.Amount - made), $"{Math.Min(made, pin.Amount):N0} / {pin.Amount:N0} created"),
        };
        if (pin.Mode is PinMode.Spent or PinMode.Left && cost.Item == null) (actions, status) = (0, "the recipe no longer uses this ingredient");
        double Part(long done) => pin.Amount <= 0 ? 1 : Math.Clamp(done / (double)pin.Amount, 0, 1);
        double progress = pin.Mode switch
        {
            PinMode.Items => Part(owned),
            PinMode.Gained => Part(gained),
            PinMode.Spent when cost.Item != null => Part(spent),
            PinMode.Actions => Part(made),
            PinMode.Left when cost.Item != null => stock <= pin.Amount ? 1 : pin.Baseline <= pin.Amount ? 0
                : Math.Clamp((pin.Baseline - stock) / (double)(pin.Baseline - pin.Amount), 0, 1),
            _ => -1,
        };
        // done when the goal is met, not when no action is left: an item whose yield per action is unknown has none to count
        bool met = pin.Mode switch
        {
            PinMode.Items => owned >= pin.Amount,
            PinMode.Gained => gained >= pin.Amount,
            PinMode.Spent => cost.Item == null || spent >= pin.Amount,
            PinMode.Left => cost.Item == null || stock <= pin.Amount,
            _ => made >= pin.Amount,
        };
        var plan = new PinPlan { Pin = pin, Maker = maker, Owned = owned, Actions = met ? 0 : actions, Met = met, Ingredient = cost.Item, Status = status, Progress = progress,
            Count = pin.Mode switch { PinMode.Items => owned, PinMode.Gained => gained, PinMode.Spent => spent, PinMode.Left => stock, _ => made } };
        if (plan.Actions <= 0) return plan;

        var left = new Dictionary<Item, long>();
        var path = new HashSet<Item>();
        if (maker.Product != null) path.Add(maker.Product);
        foreach ((Item item, int quantity) in maker.Costs)
            plan.Ingredients.Add(Expand(item, actions * quantity, 1, byProduct, bank, left, path));
        return plan;
    }

    static Line Expand(Item item, long need, int depth, ILookup<Item, Maker> byProduct, Func<Item, long> bank,
        Dictionary<Item, long> left, HashSet<Item> path)
    {
        if (!left.TryGetValue(item, out long stock)) stock = bank(item);
        long covered = Math.Min(stock, need);
        left[item] = stock - covered;
        var line = new Line { Item = item, Need = need, Covered = covered };
        if (line.Missing <= 0 || depth > MaxDepth || path.Contains(item)) return line;

        Maker? maker = Best(byProduct[item]);
        if (maker == null || maker.PerAction <= 0) return line;
        line.Maker = maker;
        line.Actions = (long)Math.Ceiling(line.Missing / maker.PerAction);
        path.Add(item);
        foreach ((Item cost, int quantity) in maker.Costs)
            line.Children.Add(Expand(cost, line.Actions * quantity, depth + 1, byProduct, bank, left, path));
        path.Remove(item);
        return line;
    }

    static Maker? Best(IEnumerable<Maker> makers) =>
        makers.Where(m => m.PerAction > 0)
            .OrderByDescending(m => m.Unlocked)
            .ThenByDescending(m => m.Main)
            .ThenByDescending(m => m.Rate)
            .FirstOrDefault();

    /// <summary>"~2h 05m", "~12m", "~40s".</summary>
    public static string Time(double seconds)
    {
        if (seconds <= 0) return "";
        if (seconds < 60) return $"~{Math.Ceiling(seconds)}s";
        long minutes = (long)Math.Ceiling(seconds / 60);
        if (minutes < 60) return $"~{minutes}m";
        long hours = minutes / 60;
        if (hours < 48) return $"~{hours}h {minutes % 60:00}m";
        return $"~{hours / 24}d {hours % 24}h";
    }
}
