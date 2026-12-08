using System;
using System.Linq;
using System.Text.Json.Nodes;

namespace ColliersPickaxe;

/// <summary>
/// Adds the Collier's Pickaxe to the game's base data package (MelvorBase.json): the damaged and repaired items, cloned
/// from the Stoner's Pickaxe ones, the Smithing recipe that repairs it and its place in the Geode's drop table. The
/// game then registers them itself, before a save is read. Only JSON: the tests run without the game.
/// </summary>
public static class Package
{
    public const string Damaged = "ColliersPickaxeDamaged", Repaired = "ColliersPickaxe";
    public const string Namespace = "MelvorBase:";
    /// <summary>Coal given each time a rock breaks, by the damaged and the repaired pickaxe.</summary>
    public const int DamagedCoal = 1, RepairedCoal = 2;
    public const int SmithingLevel = 72;
    /// <summary>
    /// The Geode's weights are integers: Stoner's Pickaxe 20, Gold Nugget 10, Essence Imbued Pickaxe 8 (of 934).
    /// 9 is between the two pickaxes, a bit less than the Gold Nugget.
    /// </summary>
    public const int GeodeWeight = 9;
    /// <summary>The Smithing list's order: Stoner's Pickaxe is 14700000, Essence Imbued 14800000.</summary>
    public const int RecipePriority = 14750000;

    public static readonly (string Item, int Quantity)[] Ingredients =
    {
        (Damaged, 1), ("Coal", 500), ("RuniteBar", 100), ("SilverBar", 200),
    };

    /// <summary>The package with the pickaxe in it. Unchanged when it is there already.</summary>
    public static JsonNode AddColliersPickaxe(JsonNode package)
    {
        JsonArray items = Array(package["Objects"]!, "Item");
        if (items.Any(i => (string?)i?["Id"] == Damaged)) return package;
        JsonArray recipes = Array(package["Objects"]!, "ArtisanRecipe");

        items.Add(Item(Find(items, "StonersPickaxeDamaged"), Damaged, "Collier's Pickaxe (Damaged)",
            $"Gives {DamagedCoal} Coal each time a rock breaks. Maybe you should repair this in Smithing."));
        JsonObject repaired = Item(Find(items, "StonersPickaxe"), Repaired, "Collier's Pickaxe",
            $"Gives {RepairedCoal} Coal each time a rock breaks.");
        repaired["SellsFor"]!["Quantity"] = 75000;
        items.Add(repaired);

        recipes.Add(Recipe(Find(recipes, "StonersPickaxe")));
        Array(package["EntityConfig"]!["MelvorBase:Smithing"]!, "Recipes")
            .Add(new JsonObject { ["Priority"] = RecipePriority, ["Id"] = Namespace + Repaired });

        JsonArray geode = Find(items, "Geode")["Capabilities"]!["MelvorBase:Openable"]!["DropTable"]!.AsArray();
        geode.Add(new JsonObject { ["Item"] = Namespace + Damaged, ["MinQuantity"] = 1, ["MaxQuantity"] = 1, ["Weight"] = GeodeWeight });

        // The completion log lists every item in order: each one right after its Stoner's Pickaxe.
        if (package["EntityConfig"]?["MelvorBase:CompletionLog"]?["ItemCompletionOrder"] is JsonArray order)
        {
            InsertAfter(order, "StonersPickaxeDamaged", Damaged);
            InsertAfter(order, "StonersPickaxe", Repaired);
        }
        return package;
    }

    /// <summary>
    /// A copy of a Stoner's Pickaxe item with its own id, name and description and no stat bonus. It keeps the Stoner's
    /// picture: the mod puts its own on once the game is loaded.
    /// </summary>
    static JsonObject Item(JsonObject stoners, string id, string name, string description)
    {
        JsonObject item = stoners.DeepClone().AsObject();
        item["Id"] = id;
        item["DisplayName"] = new JsonObject { ["Singular"] = name, ["Plural"] = name };
        item["Description"] = description;
        if (item["Capabilities"]?["MelvorBase:Toolbelt"]?["Bonuses"] is JsonObject bonuses)
            bonuses["Component"] = new JsonArray();
        return item;
    }

    static JsonObject Recipe(JsonObject stoners)
    {
        JsonObject recipe = stoners.DeepClone().AsObject();
        recipe["Id"] = Repaired;
        recipe["DisplayName"] = "Collier's Pickaxe";
        recipe["BaseExperience"] = 5000;
        recipe["Steps"] = 15;
        recipe["Ingredients"]!["Items"] = new JsonArray(Ingredients
            .Select(i => (JsonNode)new JsonObject { ["Item"] = Namespace + i.Item, ["Quantity"] = i.Quantity }).ToArray());
        recipe["Requirements"]![0]!["Data"]!["Level"] = SmithingLevel;
        recipe["Products"] = new JsonArray(new JsonObject { ["Item"] = Namespace + Repaired, ["Quantity"] = 1, ["Chance"] = 1 });
        return recipe;
    }

    static void InsertAfter(JsonArray order, string after, string id)
    {
        int at = order.Select((n, i) => (Id: (string?)n?["Id"], i)).FirstOrDefault(x => x.Id == Namespace + after, (null, -1)).i;
        var entry = new JsonObject { ["Id"] = Namespace + id, ["Priority"] = 0 };
        if (at < 0) order.Add(entry);
        else order.Insert(at + 1, entry);
    }

    static JsonArray Array(JsonNode parent, string name) =>
        parent[name] as JsonArray ?? throw new FormatException($"The package has no {name} list.");

    static JsonObject Find(JsonArray list, string id) =>
        list.FirstOrDefault(n => (string?)n?["Id"] == id)?.AsObject() ?? throw new FormatException($"The package has no {id}.");
}
