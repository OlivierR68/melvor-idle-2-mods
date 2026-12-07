using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NtfyMe;

/// <summary>What a notification waits for, like Action Queue's "until" goals.</summary>
public enum RuleKind
{
    /// <summary>The item goes into the bank (every drop, added up over the cooldown).</summary>
    Drop,
    /// <summary>The bank reaches <see cref="Rule.Amount"/> of the item (again after it went below).</summary>
    Own,
    /// <summary>The bank falls to <see cref="Rule.Amount"/> or fewer of the item (food running out).</summary>
    Left,
    /// <summary>The skill reaches level <see cref="Rule.Amount"/>.</summary>
    Level,
    /// <summary>A Mastery Guild task is complete: <see cref="Rule.Task"/>, or any task of the skill ("" for any skill).</summary>
    MasteryTask,
    /// <summary>A skill's Mastery Guild reaches <see cref="Rule.Rank"/> (Apprentice, Journeyman...), or any new rank.</summary>
    MasteryRank,
}

/// <summary>
/// One notification. <see cref="Item"/> is a game id or an item name; <see cref="Skill"/> a skill's id ("" for any
/// skill in the mastery kinds); <see cref="Task"/> and <see cref="Rank"/> a Mastery Guild task's and rank's ids ("" for any).
/// </summary>
public sealed class Rule
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public RuleKind Kind { get; set; } = RuleKind.Drop;
    public string Item { get; set; } = "";
    public string Skill { get; set; } = "";
    public string Task { get; set; } = "";
    public string Rank { get; set; } = "";
    /// <summary>A mastery task's tier, from the easiest (0: Novice); -1 for any tier.</summary>
    public int Tier { get; set; } = -1;
    public int Amount { get; set; } = 1;
}

/// <summary>ntfyme.json next to the DLL: where to send (an ntfy server and topic) and the notifications.</summary>
public sealed class Settings
{
    public const string DefaultServer = "https://ntfy.sh";
    /// <summary>The ntfy server: the public one, or your own (self-hosted).</summary>
    public string Server { get; set; } = DefaultServer;
    public string Topic { get; set; } = "";
    /// <summary>ntfy priority, 1 (min) to 5 (max); 4 makes the phone buzz.</summary>
    public int Priority { get; set; } = 4;
    /// <summary>At most one message per notification in this time: more drops are added up into the next one.</summary>
    public int CooldownSeconds { get; set; } = 30;
    public List<Rule> Rules { get; set; } = new();
    /// <summary>0.1.0's watched items: read once and turned into <see cref="RuleKind.Drop"/> rules.</summary>
    public List<string>? Items { get; set; }

    static readonly JsonSerializerOptions s_json = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };

    public static Settings Load(string file)
    {
        Settings settings;
        try { settings = JsonSerializer.Deserialize<Settings>(File.ReadAllText(file), s_json) ?? new Settings(); }
        catch (Exception) { return new Settings(); }   // no file yet, or a broken one: the defaults
        if (settings.Items != null)
        {
            foreach (string item in settings.Items) settings.Rules.Add(new Rule { Kind = RuleKind.Drop, Item = item });
            settings.Items = null;
        }
        return settings;
    }

    public void Save(string file) => File.WriteAllText(file, JsonSerializer.Serialize(this, s_json));
}
