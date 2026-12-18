using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.Components.MasteryGuild;
using GamesByMalcs.Melvor2.Entities;
using Godot;
using MelvorModLoader;

namespace TodoList;

/// <summary>
/// Mastery Guild tasks: a see-through pin in the top-right corner of each task card (Mastery Guild page, the skill
/// page's task widget); a click pins the task to the Todo list and the pin turns solid, a second click unpins it.
/// Completed tasks have no pin.
/// </summary>
public partial class TodoListMod
{
    const string TaskPinName = "TodoListTaskPin";
    const float Unpinned = 0.3f;

    readonly List<Control> _pendingTasks = new();
    readonly List<(Control View, TextureButton Pin)> _taskPins = new();

    static readonly PropertyInfo? s_activeTask =
        typeof(MasteryGuildTaskView).GetProperty("ActiveTask", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

    static ActiveMasteryGuildTask? TaskOf(Control view)
    {
        try { return GodotObject.IsInstanceValid(view) ? s_activeTask?.GetValue(view) as ActiveMasteryGuildTask : null; }
        catch (Exception) { return null; }
    }

    void WatchTasks(SceneTree tree) =>
        tree.NodeAdded += node => { if (node is MasteryGuildTaskView view) lock (_pendingTasks) _pendingTasks.Add(view); };

    /// <summary>Puts a pin on new task cards and keeps every pin solid or see-through as its task is pinned or not.</summary>
    void HookTasks()
    {
        lock (_pendingTasks)
        {
            for (int i = _pendingTasks.Count - 1; i >= 0; i--)
            {
                Control view = _pendingTasks[i];
                if (!GodotObject.IsInstanceValid(view)) { _pendingTasks.RemoveAt(i); continue; }
                if (!view.IsNodeReady()) continue;
                _pendingTasks.RemoveAt(i);
                if (view.GetNodeOrNull(TaskPinName) != null) continue;
                try { _taskPins.Add((view, AddTaskPin(view))); }
                catch (Exception e) { _ctx.Log("Could not pin a mastery task card: " + e.Message); }
            }
        }
        _taskPins.RemoveAll(p => !GodotObject.IsInstanceValid(p.View) || !GodotObject.IsInstanceValid(p.Pin));
        foreach ((Control view, TextureButton pin) in _taskPins)
        {
            ActiveMasteryGuildTask? task = TaskOf(view);
            pin.Visible = task is { IsComplete: false };   // nothing left to do: no pin (a pinned one is unpinned from the list)
            bool pinned = task != null && IsPinned(task);
            if (pinned) _solidPins.Add(pin); else _solidPins.Remove(pin);
            pin.TooltipText = pinned ? "Todo List: unpin this task" : "Todo List: pin this task";
        }
    }

    TextureButton AddTaskPin(Control view)
    {
        // The card is a PanelContainer, which stretches its children over it: a plain Control covering it (that lets
        // clicks through) holds the pin, anchored to the top-right corner.
        var layer = new Control { Name = TaskPinName, MouseFilter = Control.MouseFilterEnum.Ignore };
        var pin = new TextureButton
        {
            TextureNormal = _pinIcon,
            IgnoreTextureSize = true,
            StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered,
            SelfModulate = new Color(1, 1, 1, 0),   // shown on hover (HoverPins)
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            FocusMode = Control.FocusModeEnum.None,
            TooltipText = "Todo List: pin this task",
        };
        pin.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        pin.OffsetLeft = -26;
        pin.OffsetRight = -4;
        pin.OffsetTop = 4;
        pin.OffsetBottom = 26;
        pin.Pressed += () => ToggleTask(view, pin);
        layer.AddChild(pin);
        view.AddChild(layer);
        return pin;
    }

    bool IsPinned(ActiveMasteryGuildTask task) => Pins.Any(p => p.Kind == PinKind.Task && p.Task == task.Task.Id);

    void ToggleTask(Control view, TextureButton pin)
    {
        if (_game == null || TaskOf(view) is not { } task) return;
        List<Pin> pins = Pins;
        int at = pins.FindIndex(p => p.Kind == PinKind.Task && p.Task == task.Task.Id);
        if (at >= 0) pins.RemoveAt(at);
        else pins.Add(new Pin { Kind = PinKind.Task, Task = task.Task.Id, Skill = SkillOf(task)?.Id ?? "" });
        Save();
        if (at >= 0) _solidPins.Remove(pin); else _solidPins.Add(pin);
        _shown = "";
        RefreshWindow();
    }

    /// <summary>Every skill's Mastery Guild, with the skill it belongs to.</summary>
    List<(GameEntity Skill, MasteryGuildComponent Guild)> Guilds() =>
        _game == null ? new()
            : _game.Entities.GetAllObjects().SelectMany(e => e.Components.Values.OfType<MasteryGuildComponent>().Select(g => (e, g))).ToList();

    GameEntity? SkillOf(ActiveMasteryGuildTask task) =>
        Guilds().FirstOrDefault(g => g.Guild.ActiveTasks.Values.Contains(task)).Skill;

    (GameEntity Skill, ActiveMasteryGuildTask Task)? FindTask(string id)
    {
        foreach ((GameEntity skill, MasteryGuildComponent guild) in Guilds())
            foreach (ActiveMasteryGuildTask task in guild.ActiveTasks.Values)
                if (task.Task.Id == id) return (skill, task);
        return null;
    }

    // ---------------------------------------------------------------- a task's words and progress

    static readonly Regex s_pictures = new(@"\[img[^\]]*\].*?\[/img\]", RegexOptions.IgnoreCase | RegexOptions.Singleline);
    static readonly Regex s_markup = new(@"\[/?[a-z_]+[^\]]*\]", RegexOptions.IgnoreCase);
    static readonly Regex s_spaces = new(@"\s+");

    static string Plain(string? text) =>
        text == null ? "" : s_spaces.Replace(s_markup.Replace(s_pictures.Replace(text, ""), ""), " ").Trim();

    /// <summary>The task's words as its card shows them ("Observe 2,154 / 2,250 Starfalls in Astrology").</summary>
    static string TaskText(ActiveMasteryGuildTask task)
    {
        try
        {
            string words = Plain(task.ActiveGoal?.GetBaseLocalDescription());
            if (words == "") words = Plain(task.ConditionGoal?.GetTaskDescription(false, false));
            if (words == "") words = Plain(task.TriggerGoal?.GetLocalDescription());
            return words == "" ? task.Task.Id : words;
        }
        catch (Exception) { return task.Task.Id; }
    }

    /// <summary>How far along, 0 to 1.</summary>
    static double TaskProgress(ActiveMasteryGuildTask task)
    {
        if (task.IsComplete) return 1;
        try
        {
            if (task.ActiveGoal is { MaxProgress: > 0 } goal) return Math.Clamp(goal.CurrentProgress / goal.MaxProgress, 0, 1);
            if (task.ConditionGoal != null) return Math.Clamp(task.ConditionGoal.ProgressPercent, 0, 1);
        }
        catch (Exception) { }
        return 0;
    }
}
