using System;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.Components.ArtisanAction;
using GamesByMalcs.Melvor2.Components.Inventories;
using GamesByMalcs.Melvor2.Data.Items;
using GamesByMalcs.Melvor2.Entities;
using GamesByMalcs.Melvor2.Entities.Bank;
using GamesByMalcs.Melvor2.Entities.Mining;
using GamesByMalcs.Melvor2.Settings;
using Godot;
using MelvorModLoader;
using FileAccess = Godot.FileAccess;

namespace ColliersPickaxe;

/// <summary>
/// The Collier's Pickaxe: a Mining tool that gives Coal each time a rock breaks, found damaged in Geodes and repaired
/// in Smithing. The mod loader cannot add items, but the game loads its base data from
/// user://local_data/MelvorBase.json instead of its own when the debug setting LoadLocalDataPackages is on: at each
/// start the mod writes there the game's own package with the pickaxe added (Package.cs), and deletes it when the game
/// closes, so a removed mod leaves the game on its own data. The coal and the pictures are done here, once a
/// character is open.
/// </summary>
public class ColliersPickaxeMod : IMod
{
    const string BasePackage = "res://Data/Packages/MelvorBase.json", LocalPackage = "user://local_data/MelvorBase.json";

    ModContext _ctx = null!;
    bool _packageWritten;
    Game? _game;
    int _frame;

    public void OnLoad(ModContext ctx)
    {
        _ctx = ctx;
        try
        {
            JsonNode package = JsonNode.Parse(FileAccess.GetFileAsString(BasePackage))
                ?? throw new FormatException("the game's data package is empty");
            string file = ProjectSettings.GlobalizePath(LocalPackage);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, Package.AddColliersPickaxe(package).ToJsonString(new JsonSerializerOptions { WriteIndented = false }));
            _packageWritten = true;
        }
        catch (Exception e)
        {
            DeletePackage();
            ctx.Log("Could not add the pickaxe, the game keeps its own data: " + e.Message);
            return;
        }
        AppDomain.CurrentDomain.ProcessExit += (_, _) => DeletePackage();
        ctx.Tree.Root.TreeExiting += DeletePackage;
        ctx.Frame += OnFrame;
        ctx.Log("Ready.");
    }

    void OnFrame()
    {
        // The setting must be on before a character opens; the game may load its settings after the mods.
        if (_game == null && LocalSettingsManager.SettingsLoaded && !LocalSettingsManager.Settings.Debug.LoadLocalDataPackages)
            LocalSettingsManager.Settings.Debug.LoadLocalDataPackages = true;
        if (++_frame % 30 == 0) CharacterFrame();
    }

    void DeletePackage()
    {
        try { File.Delete(ProjectSettings.GlobalizePath(LocalPackage)); }
        catch (Exception) { }
    }

    // ---------------------------------------------------------------- the open character

    void CharacterFrame()
    {
        Game? now = GameAccess.CurrentGame;
        if (now is not { IsSaveLoaded: true }) now = null;
        if (ReferenceEquals(now, _game)) return;
        _game = now;
        if (now == null) return;
        try { Attach(now); }
        catch (Exception e) { _ctx.Log("Could not start: " + e.Message); }
    }

    void Attach(Game game)
    {
        if (!game.Data.TryGetObject(Package.Namespace + Package.Damaged, out Item? damaged)
            || !game.Data.TryGetObject(Package.Namespace + Package.Repaired, out Item? repaired))
        {
            _ctx.Log(_packageWritten
                ? "The pickaxe is not in the game's data: is the game's local data turned off?"
                : "The pickaxe is not in the game's data.");
            return;
        }
        if (Picture(Package.Damaged) is { } damagedPicture) SetIcon(damaged, damagedPicture);
        if (Picture(Package.Repaired) is { } repairedPicture)
        {
            SetIcon(repaired, repairedPicture);
            if (game.Data.TryGetObject(Package.Namespace + Package.Repaired, out ArtisanRecipe? recipe)) SetIcon(recipe, repairedPicture);
        }

        if (!game.Entities.TryGetObjectById("MelvorBase:Mining", out GameEntity? m) || m is not MiningEntity mining
            || !game.Entities.TryGetObjectById("MelvorBase:Bank", out GameEntity? b) || b is not BankEntity bank
            || !game.Data.TryGetObject("MelvorBase:Coal", out Item? coal))
        {
            _ctx.Log("Mining, the bank or Coal was not found: the pickaxe gives no coal.");
            return;
        }
        mining.Action.RockMined += (_, e) =>
        {
            // Never let a problem here reach the game's own code.
            try
            {
                if (!ReferenceEquals(game, _game) || !(e.WasBroken || e.WasShattered)) return;
                int quantity = mining.Toolbelt.IsItemEquipped(repaired) ? Package.RepairedCoal
                    : mining.Toolbelt.IsItemEquipped(damaged) ? Package.DamagedCoal : 0;
                if (quantity > 0) bank.Inventory.AddQuantity(coal, quantity, AddItemFlags.Found);
            }
            catch (Exception) { }
        };
    }

    /// <summary>The mod's own picture (ColliersPickaxe.png...) next to the DLL, to show in place of the Stoner's one.</summary>
    Texture2D? Picture(string name)
    {
        string file = Path.Combine(_ctx.Directory, name + ".png");
        return File.Exists(file) && Image.LoadFromFile(file) is { } image ? ImageTexture.CreateFromImage(image) : null;
    }

    /// <summary>Items and recipes take their picture from the data only: their Icon setter is not public.</summary>
    static void SetIcon(object target, Texture2D picture) =>
        target.GetType().GetProperty("Icon", BindingFlags.Public | BindingFlags.Instance)?.SetValue(target, picture);
}
