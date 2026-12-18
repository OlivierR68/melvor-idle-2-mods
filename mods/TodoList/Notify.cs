using System;
using System.Linq;
using System.Reflection;
using GamesByMalcs.Melvor2.Components.MasteryGuild;
using GamesByMalcs.Melvor2.Data.Items;
using GamesByMalcs.Melvor2.Notifications;
using Godot;
using MelvorModLoader;

namespace TodoList;

/// <summary>The game's own announcement (the banner of "Quest Complete!"), for a finished recipe pin.</summary>
sealed class DoneAnnouncement(Texture2D? icon, string title, string body) : AnnouncementConfig(icon)
{
    public override string Title => title;
    public override string Body => body;
}

public partial class TodoListMod
{
    /// <summary>
    /// Once a second, open or not: a recipe pin whose goal is met is announced once. Mastery Guild tasks are left
    /// to the game, which announces them itself.
    /// </summary>
    void CheckDone()
    {
        if (_game == null || GameAccess.IsComputingOffline) return;
        if (!Pins.Any(p => p.Kind == PinKind.Recipe)) return;
        ReadMakers();
        var bank = Bank(_game);
        long Have(Item item) => bank?.Inventory.GetQuantity(item) ?? 0;
        bool changed = false;
        foreach (Pin pin in Pins.Where(p => p.Kind == PinKind.Recipe))
        {
            PinPlan plan = Planner.Make(pin, _makers, _byProduct, Have);
            if (plan.Maker == null) continue;
            if (!plan.Done) { changed |= pin.Announced; pin.Announced = false; continue; }
            if (pin.Announced) continue;
            pin.Announced = true;
            changed = true;
            Announce(plan);
        }
        if (changed) Save();
    }

    void Announce(PinPlan plan)
    {
        Maker maker = plan.Maker!;
        Pin pin = plan.Pin;
        int count = (int)System.Math.Min(pin.Amount, int.MaxValue);
        string Name(Item? item) => item?.DisplayName.GetPluralText(count) ?? maker.Name;
        string goal = pin.Mode switch
        {
            PinMode.Gained => $"Gained {pin.Amount:N0} {Name(maker.Product)}",
            PinMode.Items => $"You own {pin.Amount:N0} {Name(maker.Product)}",
            PinMode.Spent => $"Spent {pin.Amount:N0} {Name(plan.Ingredient)}",
            PinMode.Left => $"Only {pin.Amount:N0} {Name(plan.Ingredient)} left",
            _ => $"Created {maker.Name} {pin.Amount:N0} time{(pin.Amount == 1 ? "" : "s")}",
        };
        Texture2D? icon = pin.Mode is PinMode.Spent or PinMode.Left ? plan.Ingredient?.Icon : maker.Product?.Icon ?? maker.Icon;
        if (GameAccess.FindNode<NotificationManager>() is { } notifications)
        {
            string skill = maker.Skill.DisplayName.Text;
            try { MasteryStyle(notifications, $"{skill} Todo", $"{goal} in {skill}", icon ?? _pinIcon); }
            catch (Exception e)
            {
                _ctx.Log("Mastery-style notification failed, using a banner: " + e.Message);
                var config = new DoneAnnouncement(icon ?? _pinIcon, "Todo Complete!", $"[b][color=green]{goal}[/color][/b] in {skill}");
                notifications.AddAnnouncement(new AnnouncementEventArgs(config));
            }
        }
        _ctx.Log($"Done: {goal}.");
    }

    const BindingFlags Inside = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    /// <summary>A property of the object or of a parent class (private ones of a parent are only found on that parent).</summary>
    static T Member<T>(object o, string name) where T : class
    {
        for (Type? t = o.GetType(); t != null; t = t.BaseType)
            if (t.GetProperty(name, Inside | BindingFlags.DeclaredOnly)?.GetValue(o) is T value) return value;
        throw new MissingMemberException(o.GetType().Name, name);
    }

    /// <summary>
    /// The game's "Mastery Guild task completed" notification, with its sound, showing the pin's goal: its scene is
    /// made like the game does, but its task card is filled by hand (a completed card) instead of bound to a task.
    /// </summary>
    static void MasteryStyle(NotificationManager manager, string title, string goal, Texture2D? icon)
    {
        var scene = Member<PackedScene>(manager, "MasteryGuildTaskCompletedAnnouncementScene");
        var note = scene.Instantiate<MasteryGuildTaskCompletedNotification>();
        note.NotificationAudioStreamPlayer = Member<AudioStreamPlayer>(manager, "NotificationCompleteAudioPlayer");
        manager.AddNotification(note);   // adds it to the tree: its _Ready runs first, then it is filled
        try { Fill(); }
        catch (Exception) { note.QueueFree(); throw; }

        void Fill()
        {
        Member<Label>(note, "Title").Text = title;
        var card = Member<MasteryGuildTaskView>(note, "TaskView");
        Member<TextureRect>(card, "TaskIcon").Texture = icon;
        Member<Control>(card, "ConditionsMainContainer").Visible = false;
        Member<Control>(card, "EventTimeLabel").Visible = false;
        Member<RichTextLabel>(card, "GoalDescription").Text = goal;
        Member<Control>(card, "TaskProgress").Visible = false;
        Member<Control>(card, "CompletedLabel").Visible = true;
        var percent = Member<Control>(card, "TaskProgressLabel");
        percent.Set("Value", 1.0);
        percent.SelfModulate = Colors.Green;
        card.Modulate = new Color(1, 1, 1, 0.625f);   // as the game shows a completed task
        }
    }
}
