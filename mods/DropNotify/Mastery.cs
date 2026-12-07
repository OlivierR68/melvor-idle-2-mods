using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.Components.MasteryGuild;
using GamesByMalcs.Melvor2.Entities;

namespace DropNotify;

/// <summary>The Mastery Guild as the notifications see it: every skill's guild, its tasks and its ranks.</summary>
internal static class Mastery
{
    /// <summary>Every skill (entity) with a Mastery Guild, in the game's order.</summary>
    public static List<(GameEntity Entity, MasteryGuildComponent Guild)> Guilds(Game game) =>
        game.Entities.GetAllObjects()
            .SelectMany(e => e.Components.Values.OfType<MasteryGuildComponent>().Select(g => (e, g)))
            .ToList();

    /// <summary>A guild's ranks from the lowest (Novice, Apprentice, Journeyman...).</summary>
    public static List<MasteryGuildRank> Ranks(MasteryGuildComponent guild)
    {
        var ranks = new List<MasteryGuildRank>();
        for (MasteryGuildRank? rank = guild.GetRankForPoints(0); rank != null && !ranks.Contains(rank); rank = guild.GetNextRank(rank))
            ranks.Add(rank);
        return ranks;
    }

    /// <summary>A guild's tasks, easiest tier first.</summary>
    /// <summary>A guild's tiers from the easiest (Novice, Easy, Adept...): the points a task of the tier is worth.</summary>
    public static List<MasteryGuildCategory> Tiers(MasteryGuildComponent guild) =>
        guild.Categories.Keys.OrderBy(c => c.BasePoints).ToList();

    /// <summary>The task's tier as a place from the easiest (0), the same in every skill's guild.</summary>
    public static int TierOf(MasteryGuildComponent guild, ActiveMasteryGuildTask task) => Tiers(guild).IndexOf(task.Task.Category);

    /// <summary>A guild's unfinished tasks of a tier (-1: every tier), easiest tier first.</summary>
    public static List<ActiveMasteryGuildTask> Tasks(MasteryGuildComponent guild, int tier) =>
        guild.ActiveTasks.Values.Where(t => !t.IsComplete && (tier < 0 || TierOf(guild, t) == tier))
            .OrderBy(t => t.Task.Category.BasePoints).ToList();

    static readonly Regex s_pictures = new(@"\[img[^\]]*\].*?\[/img\]", RegexOptions.IgnoreCase | RegexOptions.Singleline);
    static readonly Regex s_markup = new(@"\[/?[a-z_]+[^\]]*\]", RegexOptions.IgnoreCase);
    static readonly Regex s_spaces = new(@"\s+");
    /// <summary>The count the game writes into a goal's words ("Gain 8 / 20 Drake Nests"): only the target stays.</summary>
    static readonly Regex s_count = new(@"\b[\d.,]+\s*/\s*([\d.,]+)\b");
    /// <summary>The game's placeholder for a task whose words were never written.</summary>
    const string Placeholder = "This is a custom description";

    static string Plain(string? text) =>
        text == null ? "" : s_spaces.Replace(s_markup.Replace(s_pictures.Replace(text, ""), ""), " ").Trim();

    /// <summary>
    /// The task's words without markup or count ("Gain 20 Drake Nests from Woodcutting"): its goal's, condition's or
    /// trigger's own words, the task's custom words when it has nothing else (and they are not the placeholder).
    /// </summary>
    public static string Text(ActiveMasteryGuildTask active)
    {
        try
        {
            string words = s_count.Replace(Plain(active.ActiveGoal?.GetLocalDescription()), "$1");
            if (words == "") words = Plain(active.ConditionGoal?.GetTaskDescription(false, false));
            if (words == "") words = Plain(active.TriggerGoal?.GetLocalDescription());
            if (Plain(active.Task.CustomDescription?.Text) is { Length: > 0 } custom && !custom.StartsWith(Placeholder, StringComparison.OrdinalIgnoreCase))
                words = custom;   // a real custom text says it best
            return words == "" ? active.Task.Id : words;
        }
        catch (Exception) { return active.Task.Id; }
    }

    /// <summary>"done", "8 / 20" for a counted task, or "" (not done, nothing counted).</summary>
    public static string Progress(ActiveMasteryGuildTask active)
    {
        if (active.IsComplete) return "done";
        try
        {
            if (active.ActiveGoal is { MaxProgress: > 0 } goal)
                return $"{Math.Floor(Math.Min(goal.CurrentProgress, goal.MaxProgress)):N0} / {goal.MaxProgress:N0}";
        }
        catch (Exception) { }
        return "";
    }

    /// <summary>"[Adept] Gain 20 Drake Nests from Woodcutting (0 / 20)".</summary>
    public static string Label(ActiveMasteryGuildTask active) =>
        $"[{active.Task.Category.DisplayName.Text}] {Text(active)}" + (Progress(active) is { Length: > 0 } p ? $" ({p})" : "");
}
