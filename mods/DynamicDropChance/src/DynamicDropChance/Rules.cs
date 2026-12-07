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
    /// The weight of one drop in its table. A drop whose chance per kill (<paramref name="baseDropChance"/>: the
    /// table's chance times the drop's share of the table) is at or below <paramref name="threshold"/> gets its weight
    /// multiplied by the number of times it was "due": kills × chance, rounded up, at least 1 and at most
    /// <paramref name="maxMultiplier"/>, then by <paramref name="customMultiplier"/>. With
    /// <paramref name="firstDropOnly"/>, a drop already found keeps its weight.
    /// </summary>
    public static int DropWeight(int baseWeight, double baseDropChance, double kills, bool found,
        double threshold, double maxMultiplier, double customMultiplier, bool firstDropOnly)
    {
        if (baseWeight <= 0 || baseDropChance > threshold || (firstDropOnly && found)) return baseWeight;
        double due = Math.Max(Math.Ceiling(kills * baseDropChance), 1);
        double weight = Math.Floor(baseWeight * Math.Min(due, Math.Max(1, maxMultiplier)) * Math.Max(1, customMultiplier));
        // The game adds the weights of a table up in an int.
        return (int)Math.Min(Math.Max(weight, baseWeight), Math.Max(baseWeight, int.MaxValue / 64));
    }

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
