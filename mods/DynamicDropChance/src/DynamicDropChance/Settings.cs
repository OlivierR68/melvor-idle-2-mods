using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace DynamicDropChance;

/// <summary>dynamicdropchance.json next to the DLL, written by the window. The defaults are the original mod's.</summary>
public sealed class Settings
{
    /// <summary>Raise only the drops never found yet (once found, a drop goes back to its usual chance).</summary>
    public bool FirstDropOnly { get; set; } = true;
    /// <summary>Only drops with a chance per kill at or below this one are raised (0.01 = 1%).</summary>
    public double Threshold { get; set; } = 0.01;
    /// <summary>The most a drop's weight is multiplied by the kill count.</summary>
    public double MaxMultiplier { get; set; } = 5;
    /// <summary>Multiplies each drop table's chance to give anything (at most 100%).</summary>
    public double LootChanceMultiplier { get; set; } = 1;
    /// <summary>Multiplies the raised drops once more.</summary>
    public double CustomMultiplier { get; set; } = 1;
    /// <summary>Dungeon reward tables are raised too, by the dungeon's completions.</summary>
    public bool Dungeons { get; set; } = true;
    /// <summary>
    /// The skills whose rare drops are raised too, each counted in its own tries (trees hit, catches, pickpockets...),
    /// and opening containers (geodes, nests, chests: by times opened). Missing ones are on.
    /// </summary>
    public Dictionary<string, bool> Skills { get; set; } = new();
    /// <summary>A message in the game when a drop's chance goes up.</summary>
    public bool Notify { get; set; } = true;

    /// <summary>Skill pets get more likely with the skill's XP.</summary>
    public bool PetsEnabled { get; set; } = true;
    public double PetMultiplier { get; set; } = 1;

    /// <summary>The <see cref="Skills"/> switches, in the window's order.</summary>
    public static readonly string[] SkillGroups = { "Woodcutting", "Fishing", "Mining", "Firemaking", "Thieving", "Hunting", Opening };
    public const string Combat = "Combat", Dungeon = "Dungeons", Opening = "Opening";

    /// <summary>Whether a source of <paramref name="group"/> (<see cref="Source.Group"/>) gets raised.</summary>
    public bool IsOn(string group) => group switch
    {
        Combat => true,
        Dungeon => Dungeons,
        _ => !Skills.TryGetValue(group, out bool on) || on,
    };

    static readonly JsonSerializerOptions s_json = new() { WriteIndented = true };

    public static Settings Load(string file)
    {
        try { return Clean(JsonSerializer.Deserialize<Settings>(File.ReadAllText(file), s_json) ?? new Settings()); }
        catch (Exception) { return Clean(new Settings()); }   // no file yet, or a broken one: the defaults
    }

    /// <summary>Hand-written values out of range go back in it.</summary>
    static Settings Clean(Settings s)
    {
        if (!(s.Threshold > 0 && s.Threshold < 1)) s.Threshold = 0.01;
        s.MaxMultiplier = Math.Max(1, s.MaxMultiplier);
        s.LootChanceMultiplier = Math.Max(1, s.LootChanceMultiplier);
        s.CustomMultiplier = Math.Max(1, s.CustomMultiplier);
        s.PetMultiplier = Math.Max(1, s.PetMultiplier);
        s.Skills ??= new();
        foreach (string group in SkillGroups) s.Skills.TryAdd(group, true);   // so the file lists every switch
        return s;
    }

    public void Save(string file) => File.WriteAllText(file, JsonSerializer.Serialize(this, s_json));
}
