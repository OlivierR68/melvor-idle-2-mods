using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TodoList;

/// <summary>The goal, like the game's own stop options (their names in the dialog).</summary>
public enum PinMode
{
    /// <summary>Recipe Creations: do the action this many times (crafts, logs cut, fish caught...).</summary>
    Actions,
    /// <summary>Products Owned: until the bank holds this many of the product.</summary>
    Items,
    /// <summary>Products Gained: receive this many of the product (<see cref="Pin.Got"/>).</summary>
    Gained,
    /// <summary>Ingredients Spent: use up this many of <see cref="Pin.Ingredient"/> (<see cref="Pin.Used"/>).</summary>
    Spent,
    /// <summary>Ingredients Remaining: until only this many of <see cref="Pin.Ingredient"/> are left in the bank.</summary>
    Left,
}

public enum PinKind
{
    Recipe,
    /// <summary>A Mastery Guild task (<see cref="Pin.Task"/>), pinned from its card.</summary>
    Task,
}

/// <summary>One pin: a recipe (a skill's entity id, the recipe's id, how many and of what) or a Mastery Guild task.</summary>
public sealed class Pin
{
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public PinKind Kind { get; set; } = PinKind.Recipe;
    /// <summary>The Mastery Guild task's id, for <see cref="PinKind.Task"/>.</summary>
    public string Task { get; set; } = "";
    public string Skill { get; set; } = "";
    public string Recipe { get; set; } = "";
    /// <summary>For a recipe with several products (a fishing spot): which one counts in <see cref="PinMode.Items"/>.</summary>
    public string Product { get; set; } = "";
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public PinMode Mode { get; set; } = PinMode.Actions;
    public long Amount { get; set; } = 1;
    /// <summary>The ingredient's id, for <see cref="PinMode.Spent"/> and <see cref="PinMode.Left"/>.</summary>
    public string Ingredient { get; set; } = "";
    /// <summary>What the bank held when the goal was set: the product (Gained, Recipe Creations) or the ingredient (Spent, Remaining).</summary>
    public long Baseline { get; set; }
    /// <summary>Whether <see cref="Baseline"/> is set for Recipe Creations (the product) and Ingredients Remaining (the ingredient).</summary>
    public bool Counting { get; set; }
    /// <summary>
    /// Products Gained and Recipe Creations: how many of the product the bank received since the goal was set, added up
    /// as they come, so using them elsewhere takes nothing away.
    /// </summary>
    public long Got { get; set; }
    /// <summary>Ingredients Spent: how many of the ingredient left the bank since the goal was set.</summary>
    public long Used { get; set; }
    /// <summary>Whether <see cref="Got"/> and <see cref="Used"/> are counted (pins from before start from their bank difference).</summary>
    public bool Tracked { get; set; }
    /// <summary>Its completion was announced (cleared when the goal is no longer met, so a new goal announces again).</summary>
    public bool Announced { get; set; }
}

/// <summary>todolist.json next to the DLL: the pins of each character, by character name.</summary>
public sealed class Store
{
    public Dictionary<string, List<Pin>> Characters { get; set; } = new();

    static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public List<Pin> For(string character)
    {
        if (!Characters.TryGetValue(character, out List<Pin>? pins)) Characters[character] = pins = new List<Pin>();
        return pins;
    }

    public static Store Load(string file)
    {
        try { return File.Exists(file) ? JsonSerializer.Deserialize<Store>(File.ReadAllText(file), Options) ?? new Store() : new Store(); }
        catch (Exception) { return new Store(); }
    }

    public void Save(string file)
    {
        string temp = file + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(this, Options));
        File.Move(temp, file, overwrite: true);
    }
}
