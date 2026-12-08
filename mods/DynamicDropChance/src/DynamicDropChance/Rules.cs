using System;

namespace DynamicDropChance;

/// <summary>
/// The arithmetic of the mod, apart from the game so it can be tested on its own. It follows the Melvor Idle mod
/// "Dynamic Drop Chances": a rare drop gets more likely the longer it has not dropped, a pet the more XP the skill has
/// past what the pet's chance expects.
/// </summary>
public static class Rules
{
    /// <summary>
    /// A drop table's chance to give anything, raised by <paramref name="multiplier"/> (at most 100%).
    /// </summary>
    public static double TableChance(double baseChance, double multiplier) => Math.Min(baseChance * Math.Max(1, multiplier), 1);

    /// <summary>
    /// How many times a drop with <paramref name="chance"/> per try was "due" after <paramref name="count"/> tries:
    /// count × chance, rounded up, at least 1 and at most <paramref name="maxMultiplier"/>, then times
    /// <paramref name="customMultiplier"/>.
    /// </summary>
    public static double Multiplier(double chance, double count, double maxMultiplier, double customMultiplier)
    {
        double due = Math.Max(Math.Ceiling(Math.Max(0, count) * chance), 1);
        return Math.Min(due, Math.Max(1, maxMultiplier)) * Math.Max(1, customMultiplier);
    }

    /// <summary>
    /// A drop's chance is raised only when it is at or below <paramref name="threshold"/>, and with
    /// <paramref name="firstDropOnly"/> only while it was never found.
    /// </summary>
    static bool Raises(double chance, bool found, double threshold, bool firstDropOnly) =>
        chance > 0 && chance <= threshold && !(firstDropOnly && found);

    /// <summary>
    /// The weight of one drop in its table. A drop whose chance per kill (<paramref name="baseDropChance"/>: the
    /// table's chance times the drop's share of the table) is at or below <paramref name="threshold"/> gets its weight
    /// multiplied by <see cref="Multiplier"/>. With <paramref name="firstDropOnly"/>, a drop already found keeps its
    /// weight.
    /// </summary>
    public static int DropWeight(int baseWeight, double baseDropChance, double kills, bool found,
        double threshold, double maxMultiplier, double customMultiplier, bool firstDropOnly)
    {
        if (baseWeight <= 0 || !Raises(baseDropChance, found, threshold, firstDropOnly)) return baseWeight;
        double weight = Math.Floor(baseWeight * Multiplier(baseDropChance, kills, maxMultiplier, customMultiplier));
        // The game adds the weights of a table up in an int.
        return (int)Math.Min(Math.Max(weight, baseWeight), Math.Max(baseWeight, int.MaxValue / 64));
    }

    /// <summary>
    /// A skilling drop rolled on its own (a bird nest per hit, a fishing special item per catch): its chance per try,
    /// raised like <see cref="DropWeight"/> (at most 100%).
    /// </summary>
    public static double DropChance(double baseChance, double tries, bool found,
        double threshold, double maxMultiplier, double customMultiplier, bool firstDropOnly)
    {
        if (!Raises(baseChance, found, threshold, firstDropOnly)) return baseChance;
        return Math.Min(baseChance * Multiplier(baseChance, tries, maxMultiplier, customMultiplier), 1);
    }

    /// <summary>
    /// A chance as a percentage with two decimals ("0.15%"), more for the rarest so they never show as 0.00%.
    /// </summary>
    public static string Percent(double chance)
    {
        double p = Math.Max(0, chance) * 100;
        string format = p == 0 || p >= 0.01 ? "0.00" : "0.00" + new string('#', Math.Min(8, (int)Math.Ceiling(-Math.Log10(p)) - 1));
        return p.ToString(format, System.Globalization.CultureInfo.InvariantCulture) + "%";
    }

    /// <summary>
    /// A skill's Master Pet (WoodcuttingMasterPet...): not finished in the game yet (no artwork, no bonus), so its
    /// chance is left as the game has it and the window does not list it.
    /// </summary>
    public static bool IsMasterPet(string localId) => localId.EndsWith("MasterPet", StringComparison.Ordinal);

    /// <summary>
    /// How many times a Heist was completed, from its successful steps: the game keeps no count of completions, and
    /// each success moves the Heist one stage on (two when a stage is skipped), so this is never more than were done.
    /// </summary>
    public static double HeistsCompleted(double successes, int stages) =>
        stages <= 0 ? 0 : Math.Floor(Math.Max(0, successes) / stages);

    /// <summary>
    /// A skill pet's scale factor (its chance per XP gained is XP / scale factor). Each time the skill's XP passes the
    /// base scale factor again the chance goes up: XP / base, rounded up, times <paramref name="customMultiplier"/>
    /// (at least 1), so the pet comes at the latest around when twice the expected XP is reached.
    /// </summary>
    public static double PetScaleFactor(double baseScaleFactor, double xp, double customMultiplier)
    {
        if (baseScaleFactor <= 0) return baseScaleFactor;
        double multiplier = Math.Max(Math.Ceiling(Math.Max(0, xp) / baseScaleFactor) * Math.Max(1, customMultiplier), 1);
        return baseScaleFactor / multiplier;
    }
}
