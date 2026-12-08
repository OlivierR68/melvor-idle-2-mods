using DynamicDropChance;
using Xunit;

public class RulesTests
{
    // The original mod's defaults: first drop only, 1% threshold, x5 at most, no custom multiplier.
    static int Weight(int weight, double chance, double kills, bool found = false, double max = 5, double custom = 1, bool firstOnly = true) =>
        Rules.DropWeight(weight, chance, kills, found, 0.01, max, custom, firstOnly);

    [Fact]
    public void A_common_drop_keeps_its_weight() => Assert.Equal(10, Weight(10, 0.2, 10_000));

    [Fact]
    public void A_rare_drop_is_raised_by_kills_times_its_chance()
    {
        Assert.Equal(1, Weight(1, 0.001, 0));       // no kills: as the game has it
        Assert.Equal(1, Weight(1, 0.001, 1000));    // once due
        Assert.Equal(2, Weight(1, 0.001, 1001));    // past it: twice
        Assert.Equal(3, Weight(1, 0.001, 2500));
    }

    [Fact]
    public void The_raise_stops_at_the_maximum_then_takes_the_custom_multiplier()
    {
        Assert.Equal(5, Weight(1, 0.001, 1_000_000));
        Assert.Equal(10, Weight(1, 0.001, 1_000_000, custom: 2));
        Assert.Equal(20, Weight(1, 0.001, 1_000_000, max: 20));
    }

    [Fact]
    public void A_found_drop_goes_back_unless_every_drop_is_raised()
    {
        Assert.Equal(1, Weight(1, 0.001, 3000, found: true));
        Assert.Equal(3, Weight(1, 0.001, 3000, found: true, firstOnly: false));
    }

    [Fact]
    public void A_weight_never_goes_down_nor_overflows()
    {
        Assert.Equal(0, Weight(0, 0, 10_000));
        Assert.True(Weight(int.MaxValue / 128, 0.001, 1_000_000, custom: 1000) >= int.MaxValue / 128);
        Assert.True(Weight(int.MaxValue / 128, 0.001, 1_000_000, custom: 1000) <= int.MaxValue / 64);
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
            Assert.Equal(Weight(1000, 0.001, tries) / 1000.0, Chance(0.001, tries) / 0.001, 9);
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
        double chance = 1 / 1001.0;
        Assert.Equal(1, Weight(1, chance, Rules.HeistsCompleted(25 * 1001, 25)));
        Assert.Equal(2, Weight(1, chance, Rules.HeistsCompleted(25 * 1002, 25)));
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
