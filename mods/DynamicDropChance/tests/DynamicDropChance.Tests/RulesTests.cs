using System;
using System.Linq;
using DynamicDropChance;
using Xunit;

public class RulesTests
{
    // The original mod's defaults: first drop only, 1% threshold, x5 at most, no custom multiplier.
    static int[] Weights(int[] weights, double tableChance, double tries, bool[]? found = null, double max = 5, double custom = 1, bool firstOnly = true) =>
        Rules.TableWeights(weights, tableChance, tries, found ?? new bool[weights.Length], 0.01, max, custom, firstOnly);

    static double[] Chances(int[] weights, double tableChance) => weights.Select(w => tableChance * w / weights.Sum(x => (double)x)).ToArray();

    // A rare drop with this chance next to a common one: how many times likelier it gets.
    static double Raise(double chance, double tries, bool found = false, double max = 5, double custom = 1, bool firstOnly = true)
    {
        int rare = (int)Math.Round(chance * 1_000_000);
        int[] before = { rare, 1_000_000 - rare }, after = Weights(before, 1, tries, new[] { found, false }, max, custom, firstOnly);
        return Chances(after, 1)[0] / Chances(before, 1)[0] * (Chances(before, 1)[1] / Chances(after, 1)[1]);
    }

    [Fact]
    public void A_table_of_common_drops_keeps_its_weights() => Assert.Equal(new[] { 10, 40 }, Weights(new[] { 10, 40 }, 1, 10_000));

    [Fact]
    public void A_rare_drop_is_raised_by_kills_times_its_chance()
    {
        Assert.Equal(1, Raise(0.001, 0), 6);       // no kills: as the game has it
        Assert.Equal(1, Raise(0.001, 1000), 6);    // once due
        Assert.Equal(2, Raise(0.001, 1001), 6);    // past it: twice
        Assert.Equal(3, Raise(0.001, 2500), 6);
    }

    [Fact]
    public void The_raise_stops_at_the_maximum_then_takes_the_custom_multiplier()
    {
        Assert.Equal(5, Raise(0.001, 1_000_000), 6);
        Assert.Equal(10, Raise(0.001, 1_000_000, custom: 2), 6);
        Assert.Equal(20, Raise(0.001, 1_000_000, max: 20), 6);
    }

    [Fact]
    public void A_found_drop_goes_back_unless_every_drop_is_raised()
    {
        Assert.Equal(1, Raise(0.001, 3000, found: true), 6);
        Assert.Equal(3, Raise(0.001, 3000, found: true, firstOnly: false), 6);
    }

    [Fact]
    public void A_rare_drop_never_ends_up_below_its_chance_when_others_are_raised()
    {
        // Palace Citizen's rare drops (1% per pickpocket) with a common drop next to them: the diamond ring and amulet
        // are due many times, the Fancy Top once.
        int[] table = { 540, 455, 5, 9000 };
        int[] after = Weights(table, 0.1, 10_000, max: 100, firstOnly: false);
        double[] was = Chances(table, 0.1), now = Chances(after, 0.1);
        for (int i = 0; i < 3; i++) Assert.True(now[i] >= was[i], $"drop {i}: {now[i]} < {was[i]}");
        Assert.True(now[0] > 5 * was[0]);        // the ring is raised
        Assert.True(now[3] < was[3]);            // the common drop gives up the share
    }

    [Fact]
    public void A_table_of_rare_drops_only_cannot_move()
    {
        // The same rare drops without a common one (the real rare table): raising one would lower the others.
        int[] table = { 540, 455, 5 };
        Assert.Equal(table, Weights(table, 0.01, 10_000, max: 100, firstOnly: false));
        // While the ring and amulet are found (first drop only), the Fancy Top takes from them.
        int[] after = Weights(table, 0.01, 1_000_000, new[] { true, true, false });
        Assert.Equal(5, (double)after[2] / after[0] / (5.0 / 540), 3);   // five times its odds against the ring
    }

    [Fact]
    public void Weights_never_overflow()
    {
        Assert.Equal(new[] { 0, 10 }, Weights(new[] { 0, 10 }, 1, 10_000));
        int[] after = Weights(new[] { 1, int.MaxValue / 128 }, 1, 1e12, custom: 1000);
        Assert.True(after.Sum(x => (long)x) <= Rules.MaxTotalWeight);
        Assert.True(after[0] > 1);
    }

    // A skilling drop rolled on its own, with the same defaults.
    static double Chance(double chance, double tries, bool found = false, double max = 5, double custom = 1, bool firstOnly = true) =>
        Rules.DropChance(chance, tries, found, 0.01, max, custom, firstOnly);

    [Fact]
    public void A_common_skilling_drop_keeps_its_chance() => Assert.Equal(0.25, Chance(0.25, 1_000_000));

    [Fact]
    public void A_rare_skilling_drop_is_raised_like_a_weight()
    {
        Assert.Equal(0.0008, Chance(0.0008, 0), 12);            // no tries: the game's chance
        Assert.Equal(0.0016, Chance(0.0008, 1300), 12);         // 1.04 times due: twice
        Assert.Equal(0.004, Chance(0.0008, 1_000_000), 12);     // at most five times
        Assert.Equal(0.008, Chance(0.0008, 1_000_000, custom: 2), 12);
        Assert.Equal(0.0008, Chance(0.0008, 1_000_000, found: true), 12);
        Assert.Equal(0.004, Chance(0.0008, 1_000_000, found: true, firstOnly: false), 12);
    }

    [Fact]
    public void A_skilling_drop_never_goes_past_always() => Assert.Equal(1, Chance(0.01, 1_000_000, max: 1000, custom: 1000));

    [Fact]
    public void A_skilling_drop_and_a_table_drop_get_the_same_multiplier()
    {
        foreach (double tries in new[] { 0.0, 500, 1001, 2600, 1e7 })
            Assert.Equal(Raise(0.001, tries), Chance(0.001, tries) / 0.001, 6);
    }

    [Fact]
    public void A_table_chance_is_multiplied_up_to_always()
    {
        Assert.Equal(0.3, Rules.TableChance(0.3, 1), 9);
        Assert.Equal(0.6, Rules.TableChance(0.3, 2), 9);
        Assert.Equal(1, Rules.TableChance(0.75, 4));
        Assert.Equal(0.3, Rules.TableChance(0.3, 0.5), 9);   // never below the game's
    }

    [Fact]
    public void A_chance_shows_as_a_percentage_never_rounded_to_zero()
    {
        Assert.Equal("0.08%", Rules.Percent(1 / 1250.0));
        Assert.Equal("0.80%", Rules.Percent(1 / 125.0));
        Assert.Equal("100.00%", Rules.Percent(1));
        Assert.Equal("0.00%", Rules.Percent(0));
        Assert.Equal("0.001%", Rules.Percent(0.00001));
        Assert.Equal("0.0000077%", Rules.Percent(1 / 13_034_431.0));
    }

    [Fact]
    public void Only_the_master_pets_are_hidden()
    {
        Assert.True(Rules.IsMasterPet("CookingMasterPet"));
        Assert.True(Rules.IsMasterPet("RanchingMasterPet"));
        Assert.False(Rules.IsMasterPet("Nibbles"));
        Assert.False(Rules.IsMasterPet("MasterPetFriend"));
    }

    [Fact]
    public void Heists_completed_are_whole_runs_of_successful_steps()
    {
        Assert.Equal(0, Rules.HeistsCompleted(24, 25));     // not done yet
        Assert.Equal(1, Rules.HeistsCompleted(25, 25));
        Assert.Equal(3, Rules.HeistsCompleted(99, 25));     // never more than were done
        Assert.Equal(0, Rules.HeistsCompleted(-5, 25));
        Assert.Equal(0, Rules.HeistsCompleted(100, 0));     // no stages: nothing to count
    }

    [Fact]
    public void A_heist_completion_drop_is_raised_by_heists_completed()
    {
        // Palace Vault: Aphiros Medallion is 1 in 1,001 per completion, 25 stages.
        int[] table = { 995, 5, 1 };
        double Odds(int[] w) => (double)w[2] / w[0];   // the medallion against the amulet
        // Not due yet: the Winged Boots are raised, the medallion keeps its chance.
        Assert.Equal(Chances(table, 1)[2], Chances(Weights(table, 1, Rules.HeistsCompleted(25 * 1001, 25)), 1)[2], 6);
        Assert.Equal(2 * Odds(table), Odds(Weights(table, 1, Rules.HeistsCompleted(25 * 1002, 25))), 6);
    }

    [Fact]
    public void A_pet_gets_likelier_each_time_the_xp_passes_its_scale_again()
    {
        const double scale = 13_034_431;
        Assert.Equal(scale, Rules.PetScaleFactor(scale, 0, 1));
        Assert.Equal(scale, Rules.PetScaleFactor(scale, scale, 1));
        Assert.Equal(scale / 2, Rules.PetScaleFactor(scale, scale + 1, 1));
        Assert.Equal(scale / 3, Rules.PetScaleFactor(scale, 2.5 * scale, 1));
        Assert.Equal(scale / 4, Rules.PetScaleFactor(scale, 1, 4));
    }
}
