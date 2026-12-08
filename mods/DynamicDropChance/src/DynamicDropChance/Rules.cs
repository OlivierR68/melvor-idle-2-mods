using System;
using System.Linq;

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

    /// <summary>The most a table's weights may add up to: the game adds them up in an int.</summary>
    public const int MaxTotalWeight = int.MaxValue / 64;

    /// <summary>
    /// The weights of a drop table rolled with <paramref name="tableChance"/>. A drop whose chance per try (the
    /// table's chance times its share of the table) is at or below <paramref name="threshold"/> gets its weight
    /// multiplied by <see cref="Multiplier"/>; with <paramref name="firstDropOnly"/>, a drop already found keeps its
    /// weight. The table's chance stays the same, so a raised drop takes its share from the others: the common drops
    /// give it up, but a rare drop never ends up below the game's chance. A rare drop raised less than the others is
    /// raised as much as it takes to keep its chance (in a table of rare drops only, nothing can move). The weights are
    /// scaled up (up to ×1000) so the shares stay exact in whole numbers.
    /// </summary>
    public static int[] TableWeights(int[] weights, double tableChance, double tries, bool[] found,
        double threshold, double maxMultiplier, double customMultiplier, bool firstDropOnly)
    {
        double total = 0;
        foreach (int w in weights) total += Math.Max(0, w);
        if (total <= 0) return (int[])weights.Clone();

        // Each rare drop's multiplier; 0 for the drops left as they are (the common ones).
        var multipliers = new double[weights.Length];
        double common = 0;
        for (int i = 0; i < weights.Length; i++)
        {
            double chance = tableChance * weights[i] / total;
            if (weights[i] > 0 && Raises(chance, found[i], threshold, firstDropOnly))
                multipliers[i] = Multiplier(chance, tries, maxMultiplier, customMultiplier);
            else common += Math.Max(0, weights[i]);
        }

        // The table's growth: the common weight and the most raised drops (each at its multiplier), while a drop's
        // multiplier is above the growth so far. The other rare drops grow with the table, keeping their chance.
        double grown = common, before = common;
        foreach (int i in Enumerable.Range(0, weights.Length).Where(i => multipliers[i] > 0).OrderByDescending(i => multipliers[i]))
        {
            if (before > 0 && multipliers[i] <= grown / before) break;
            grown += weights[i] * multipliers[i];
            before += weights[i];
        }
        double growth = before > 0 ? grown / before : 1;

        var factors = multipliers.Select(m => m > 0 ? Math.Max(m, growth) : 1).ToArray();
        if (factors.All(f => f == factors[0])) return (int[])weights.Clone();   // nothing moves

        double newTotal = 0;
        for (int i = 0; i < weights.Length; i++) newTotal += Math.Max(0, weights[i]) * factors[i];
        double scale = Math.Clamp(Math.Floor(MaxTotalWeight / newTotal), 1, 1000);
        if (newTotal > MaxTotalWeight) scale = MaxTotalWeight / newTotal;
        var result = new int[weights.Length];
        for (int i = 0; i < weights.Length; i++)
            result[i] = weights[i] <= 0 ? weights[i]
                : multipliers[i] > 0 ? (int)Math.Max(1, Math.Ceiling(weights[i] * factors[i] * scale))   // never below its chance
                : (int)Math.Max(1, Math.Floor(weights[i] * scale));
        return result;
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
