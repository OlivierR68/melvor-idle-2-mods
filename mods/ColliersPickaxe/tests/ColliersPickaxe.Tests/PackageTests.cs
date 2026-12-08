using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using ColliersPickaxe;
using Xunit;

// base-package.json is the game's MelvorBase.json cut down to what the mod touches (the Stoner's and Essence Imbued
// pickaxes, their recipes, the Geode, the ingredients, the Smithing list and the completion log).
public class PackageTests
{
    static JsonNode Base() => JsonNode.Parse(File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, "base-package.json")))!;
    static JsonNode Added() => Package.AddColliersPickaxe(Base());

    static JsonArray List(JsonNode p, string name) => p["Objects"]![name]!.AsArray();
    static JsonNode? Find(JsonArray list, string id) => list.FirstOrDefault(n => (string?)n!["Id"] == id);
    static string Id(string local) => Package.Namespace + local;

    [Fact]
    public void Both_pickaxes_are_mining_tools_showing_their_coal_as_their_only_bonus()
    {
        JsonArray items = List(Added(), "Item");
        foreach (var (id, coal) in new[] { (Package.Damaged, Package.DamagedCoal), (Package.Repaired, Package.RepairedCoal) })
        {
            JsonNode item = Find(items, id)!;
            Assert.StartsWith("Collier's Pickaxe", (string)item["DisplayName"]!["Singular"]!);
            Assert.Equal(item["DisplayName"]!["Singular"]!.ToString(), item["DisplayName"]!["Plural"]!.ToString());
            JsonNode toolbelt = item["Capabilities"]!["MelvorBase:Toolbelt"]!;
            Assert.Equal(Id("MiningTool"), (string)toolbelt["FitsInSlot"]!);
            JsonNode bonus = Assert.Single(toolbelt["Bonuses"]!["Component"]!.AsArray())!;
            Assert.Equal(Package.BonusStat, (string)bonus["Stat"]!["Name"]!);
            Assert.Equal(coal, (int)bonus["Value"]!);
            Assert.Equal("MelvorBase:Mining", (string)bonus["LocalContext"]!["Component"]!["Entity"]!);
            Assert.Equal(Id(Package.BonusItem), (string)bonus["LocalContext"]!["Item"]!);
        }
        // The descriptions are the Stoner's ones: "repair this" on the damaged one, none on the repaired one.
        Assert.Equal("Maybe you should repair this in Smithing.", (string)Find(items, Package.Damaged)!["Description"]!);
        Assert.Null(Find(items, Package.Repaired)!["Description"]);
        // The Stoner's Pickaxe it is cloned from keeps its own bonus.
        Assert.NotEmpty(Find(items, "StonersPickaxe")!["Capabilities"]!["MelvorBase:Toolbelt"]!["Bonuses"]!["Component"]!.AsArray());
    }

    [Fact]
    public void The_bonus_changes_nothing_in_mining_since_no_rock_gives_its_item()
    {
        string bonusItem = Id(Package.BonusItem);
        foreach (JsonNode rock in List(Added(), "MiningRecipe"))
        {
            string rockItems = rock.ToJsonString();
            Assert.DoesNotContain(bonusItem + "\"", rockItems);   // product, bar, stone, essence or per-hit item
        }
        Assert.NotEqual("Coal", Package.BonusItem);   // the Coal rock's own product: +1 there would be real
    }

    [Fact]
    public void The_bonus_has_a_text_of_its_own_saying_the_coal()
    {
        JsonNode before = Base(), after = Added();
        static string Key(JsonNode d) => d["Key"]!.ToJsonString();
        var old = before["ComponentModifierDescriptions"]!.AsArray().Select(Key).ToHashSet();
        var added = after["ComponentModifierDescriptions"]!.AsArray().Where(d => !old.Contains(Key(d!))).ToList();
        JsonNode text = Assert.Single(added)!;
        Assert.Equal(Package.BonusStat, (string)text["Key"]!["Stat"]!["Name"]!);
        Assert.Equal(new[] { "Component", "Item" }, text["Key"]!["LocalContextObjectCombination"]!.AsArray().Select(n => (string)n!));
        Assert.Contains("Coal per Rock Break", (string)text["TemplateString"]!);
    }

    [Fact]
    public void The_repaired_one_gives_more_coal() => Assert.True(Package.RepairedCoal > Package.DamagedCoal);

    [Fact]
    public void Smithing_repairs_it_at_level_72_with_the_damaged_one_coal_and_runite()
    {
        JsonNode p = Added();
        JsonNode recipe = Find(List(p, "ArtisanRecipe"), Package.Repaired)!;
        Assert.Equal("Collier's Pickaxe", (string)recipe["DisplayName"]!);
        Assert.Equal(72, (int)recipe["Requirements"]![0]!["Data"]!["Level"]!);
        Assert.Equal("MelvorBase:SmithingMiningTools", (string)recipe["Subcategory"]!);
        Assert.Equal(Id(Package.Repaired), (string)recipe["Products"]![0]!["Item"]!);
        var ingredients = recipe["Ingredients"]!["Items"]!.AsArray().Select(i => (string)i!["Item"]!).ToList();
        Assert.Equal(new[] { Package.Damaged, "Coal", "RuniteBar" }.Select(Id), ingredients);
        // Every ingredient is an item of the game (or the damaged pickaxe).
        Assert.All(ingredients, i => Assert.NotNull(Find(List(p, "Item"), i[Package.Namespace.Length..])));
    }

    [Fact]
    public void The_recipe_is_listed_between_the_stoners_and_the_essence_imbued_pickaxes()
    {
        var recipes = Added()["EntityConfig"]!["MelvorBase:Smithing"]!["Recipes"]!.AsArray();
        int Priority(string id) => (int)recipes.First(r => (string)r!["Id"]! == Id(id))!["Priority"]!;
        Assert.InRange(Priority(Package.Repaired), Priority("StonersPickaxe") + 1, Priority("EssenceImbuedPickaxe") - 1);
    }

    [Fact]
    public void The_geode_drops_it_between_the_two_pickaxes_and_below_the_gold_nugget()
    {
        var table = Find(List(Added(), "Item"), "Geode")!["Capabilities"]!["MelvorBase:Openable"]!["DropTable"]!.AsArray();
        int Weight(string id) => (int)table.Single(d => (string)d!["Item"]! == Id(id))!["Weight"]!;
        int colliers = Weight(Package.Damaged);
        Assert.InRange(colliers, Weight("EssenceImbuedPickaxeDamaged") + 1, Weight("StonersPickaxeDamaged") - 1);
        Assert.True(colliers < Weight("GoldNugget"));
        Assert.Equal(1, (int)table.Single(d => (string)d!["Item"]! == Id(Package.Damaged))!["MaxQuantity"]!);
    }

    [Fact]
    public void The_completion_log_has_each_one_after_its_stoners_pickaxe()
    {
        var order = Added()["EntityConfig"]!["MelvorBase:CompletionLog"]!["ItemCompletionOrder"]!.AsArray()
            .Select(n => (string)n!["Id"]!).ToList();
        Assert.Equal(order.IndexOf(Id("StonersPickaxeDamaged")) + 1, order.IndexOf(Id(Package.Damaged)));
        Assert.Equal(order.IndexOf(Id("StonersPickaxe")) + 1, order.IndexOf(Id(Package.Repaired)));
    }

    [Fact]
    public void Adding_it_twice_changes_nothing()
    {
        string once = Added().ToJsonString();
        Assert.Equal(once, Package.AddColliersPickaxe(JsonNode.Parse(once)!).ToJsonString());
    }

    [Fact]
    public void A_package_without_the_stoners_pickaxe_is_refused() =>
        Assert.Throws<System.FormatException>(() => Package.AddColliersPickaxe(JsonNode.Parse("""{"Objects":{"Item":[],"ArtisanRecipe":[]},"EntityConfig":{}}""")!));
}
