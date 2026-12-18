using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.MainMenu;
using GamesByMalcs.Melvor2.Saves;
using Godot;
using MelvorModLoader;

namespace Preview;

/// <summary>
/// Drives the preview copy of the game: cuts its link to Steam Cloud, opens a character, runs the steps file
/// (presses, clicks, screenshots) and quits. Does nothing unless MI2_PREVIEW=1, so it is inert anywhere else.
/// </summary>
public class PreviewMod : IMod
{
    static readonly BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    ModContext _ctx = null!;
    string _out = "";
    IEnumerator<int>? _flow;
    int _wait;

    public void OnLoad(ModContext ctx)
    {
        if (System.Environment.GetEnvironmentVariable("MI2_PREVIEW") != "1") return;
        _ctx = ctx;
        _out = System.Environment.GetEnvironmentVariable("MI2_PREVIEW_OUT") ?? Path.Combine(ctx.Directory, "out");
        Directory.CreateDirectory(_out);
        File.WriteAllText(Path.Combine(_out, "preview.txt"), "");
        if (!CutCloud()) { Out("STOP: Steam Cloud is still linked, quitting before anything is saved."); Quit(); return; }
        ctx.Frame += Tick;
    }

    void Out(string line)
    {
        try { File.AppendAllText(Path.Combine(_out, "preview.txt"), $"[{DateTime.Now:HH:mm:ss}] {line}\n"); } catch { }
    }

    static void Quit() => OS.Kill(OS.GetProcessId());

    /// <summary>
    /// The game writes every save to Steam Cloud as well (LocalCloudSaveStore.WriteFile). Swap that store, wherever
    /// it is held, for the local store inside it, so this copy can never change the player's cloud saves.
    /// (The startup sync before mods load only copies cloud to local.)
    /// </summary>
    bool CutCloud()
    {
        Type cloudType = typeof(LocalCloudSaveStore);
        PropertyInfo localProp = cloudType.GetProperty("LocalStore", Any)!;
        int swapped = 0, left = 0;
        void Fix(object? owner, Type type)
        {
            foreach (FieldInfo f in type.GetFields(Any))
            {
                if (f.IsStatic != (owner == null)) continue;
                if (f.GetValue(owner) is LocalCloudSaveStore cloud)
                {
                    f.SetValue(owner, localProp.GetValue(cloud));
                    swapped++;
                    if (f.GetValue(owner) is LocalCloudSaveStore) left++;
                }
            }
        }
        Fix(null, typeof(SaveManager));
        Fix(null, typeof(GamesByMalcs.Melvor2.Settings.LocalSettingsManager));
        foreach (FieldInfo f in typeof(SaveManager).GetFields(Any).Where(f => f.IsStatic))
            if (f.GetValue(null) is LocalSaveSource source) Fix(source, source.GetType());
        // anything still holding it?
        bool clean = left == 0;
        foreach (FieldInfo f in typeof(SaveManager).GetFields(Any).Where(f => f.IsStatic))
        {
            object? v = f.GetValue(null);
            if (v is LocalCloudSaveStore) clean = false;
            if (v is LocalSaveSource s && s.GetType().GetFields(Any).Any(x => !x.IsStatic && x.GetValue(s) is LocalCloudSaveStore)) clean = false;
        }
        if (typeof(GamesByMalcs.Melvor2.Settings.LocalSettingsManager).GetFields(Any).Any(x => x.IsStatic && x.GetValue(null) is LocalCloudSaveStore)) clean = false;
        Out($"Steam Cloud cut: {swapped} store(s) swapped, clean {clean}.");
        return clean && swapped > 0;
    }

    void Tick()
    {
        if (_wait > 0) { _wait--; return; }
        try
        {
            _flow ??= Flow();
            if (_flow.MoveNext()) _wait = _flow.Current;
            else _ctx.Frame -= Tick;
        }
        catch (Exception e) { Out("ERROR: " + e); Quit(); }
    }

    SceneTree Tree => (SceneTree)Engine.GetMainLoop();

    IEnumerator<int> Flow()
    {
        // 1. the main menu, then a character
        MainMenuView? menu = null;
        bool skipped = false;
        for (int i = 0; i < 1200 && (menu = GameAccess.FindNode<MainMenuView>()) == null; i++)
        {
            // not signed in to Melvor Cloud here: skip its page, as its Skip button does
            if (!skipped && GameAccess.FindNode<GamesByMalcs.Melvor2.CloudMenus.MelvorCloudMenuView>() is { } cloud)
            {
                skipped = true;
                Out("Skipping the Melvor Cloud page.");
                ModeTo(cloud, ApplicationMode.MainMenu);
            }
            yield return 5;
        }
        if (menu == null) { Out("No main menu."); Quit(); yield break; }
        yield return 30;
        string want = System.Environment.GetEnvironmentVariable("MI2_PREVIEW_CHARACTER") ?? "";
        var saves = SaveManager.StoredSaves.Values.Where(s => s.HasSave).Select(s => (s.Id, Recent: s.GetMostRecentSave())).ToList();
        Out("Characters: " + string.Join(", ", saves.Select(s => s.Recent.Save.Header.CharacterName)));
        var pick = saves.Where(s => want == "" || s.Recent.Save.Header.CharacterName == want)
            .OrderByDescending(s => s.Recent.Save.Header.Timestamp).FirstOrDefault();
        if (pick.Recent.Save == null) { Out($"No character {want}."); Quit(); yield break; }
        Out($"Opening {pick.Recent.Save.Header.CharacterName}.");
        SaveManager.SetActiveSaveId(pick.Id, pick.Recent.Source);
        ModeTo(menu, ApplicationMode.Game);

        // 2. the game, offline progress done
        for (int i = 0; i < 2400 && (GameAccess.CurrentGame == null || GameAccess.IsComputingOffline); i++) yield return 5;
        Out("Game loaded.");
        yield return 90;
        // the offline progress ("Welcome Back!") waits for its Confirm
        if (PressText("Confirm")) yield return 30;

        // 3. the steps
        string file = System.Environment.GetEnvironmentVariable("MI2_PREVIEW_STEPS") ?? "";
        string[] steps = File.Exists(file) ? File.ReadAllLines(file) : new[] { "shot game" };
        foreach (string raw in steps)
        {
            string line = raw.Trim();
            if (line == "" || line.StartsWith('#')) continue;
            string[] p = line.Split(' ', 2, StringSplitOptions.TrimEntries);
            string arg = p.Length > 1 ? p[1] : "";
            int after = 20;
            switch (p[0])
            {
                case "wait": after = int.Parse(arg); break;
                case "shot": Shot(arg); break;
                case "press": Press(arg); break;
                case "button": if (!PressText(arg)) Out("No button " + arg); break;
                case "option": Option(arg); break;
                case "click": { var xy = arg.Split(' ').Select(float.Parse).ToArray(); Click(new Vector2(xy[0], xy[1])); break; }
                case "rclick": { var xy = arg.Split(' ').Select(float.Parse).ToArray(); Click(new Vector2(xy[0], xy[1]), MouseButton.Right); break; }
                case "key": Key(arg); break;
                case "scroll": { var v = arg.Split(' ').Select(float.Parse).ToArray(); Scroll(new Vector2(v[0], v[1]), (int)v[2]); break; }
                case "type": Type(arg); break;
                case "tree": DumpTree(arg); break;
                case "place":
                {
                    string[] w = arg.Split(' ');
                    if (Find(w[0]) is Control c) { c.GlobalPosition = new Vector2(float.Parse(w[1]), float.Parse(w[2])); Out($"Placed {w[0]}"); }
                    else Out("No node " + w[0]);
                    break;
                }
                case "quit": Out("Done."); Quit(); yield break;
                default: Out("Unknown step: " + line); break;
            }
            yield return after;
        }
        Out("Done.");
        Quit();
    }

    static void ModeTo(ApplicationView view, ApplicationMode mode) =>
        typeof(ApplicationView).GetMethod("OnModeChangeRequested", Any)!.Invoke(view, new object[] { new ApplicationModeEventArgs(mode) });

    void Shot(string name)
    {
        Image image = Tree.Root.GetTexture().GetImage();
        string path = Path.Combine(_out, (name == "" ? "shot" : name) + ".png");
        image.SavePng(path);
        Out("Shot " + path);
    }

    Node? Find(string name) => Tree.Root.FindChild(name, true, false);

    /// <summary>Presses a node by name: a Godot button's signal, or the game's own Pressed event.</summary>
    void Press(string name)
    {
        Node? node = Find(name);
        if (node == null) { Out("Not found: " + name); return; }
        if (node is BaseButton b) { b.EmitSignal(BaseButton.SignalName.Pressed); Out("Pressed " + name); return; }
        for (Type? t = node.GetType(); t != null; t = t.BaseType)
            if (t.GetField("Pressed", Any)?.GetValue(node) is Delegate d) { d.DynamicInvoke(d.Method.GetParameters().Length == 0 ? null : new object?[d.Method.GetParameters().Length]); Out("Pressed " + name); return; }
        Out("Cannot press " + name + " (" + node.GetType().Name + ")");
    }

    /// <summary>Presses the first visible button showing this text.</summary>
    bool PressText(string text)
    {
        var stack = new Stack<Node>(new[] { (Node)Tree.Root });
        while (stack.Count > 0)
        {
            Node n = stack.Pop();
            if (n is CanvasItem ci && !ci.IsVisibleInTree()) continue;
            if (n is Button b && b.Text.Trim() == text && !b.Disabled) { b.EmitSignal(BaseButton.SignalName.Pressed); Out("Pressed button " + text); return true; }
            foreach (Node c in n.GetChildren()) stack.Push(c);
        }
        return false;
    }

    /// <summary>"option Woodcutting > Herblore": in the visible dropdown showing the first text (* for any that has the entry), picks the second.</summary>
    void Option(string arg)
    {
        string[] p = arg.Split('>', 2, StringSplitOptions.TrimEntries);
        var stack = new Stack<Node>(new[] { (Node)Tree.Root });
        while (stack.Count > 0)
        {
            Node n = stack.Pop();
            if (n is CanvasItem ci && !ci.IsVisibleInTree()) continue;
            if (n is OptionButton o && (o.Text.Trim() == p[0] || p[0] == "*" && Enumerable.Range(0, o.ItemCount).Any(i => o.GetItemText(i).Trim() == p[1])))
            {
                for (int i = 0; i < o.ItemCount; i++)
                    if (o.GetItemText(i).Trim() == p[1]) { o.Select(i); o.EmitSignal(OptionButton.SignalName.ItemSelected, i); Out($"Picked {p[1]}"); return; }
                Out($"No {p[1]} in {p[0]}"); return;
            }
            foreach (Node c in n.GetChildren()) stack.Push(c);
        }
        Out("No dropdown " + p[0]);
    }

    void Click(Vector2 at, MouseButton button = MouseButton.Left)
    {
        var move = new InputEventMouseMotion { Position = at, GlobalPosition = at };
        Input.ParseInputEvent(move);
        foreach (bool down in new[] { true, false })
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = button, Pressed = down, Position = at, GlobalPosition = at });
        Out($"Clicked {at}{(button == MouseButton.Left ? "" : " (" + button + ")")}");
    }

    /// <summary>Mouse wheel at a point: positive ticks scroll down.</summary>
    void Scroll(Vector2 at, int ticks)
    {
        Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at });
        MouseButton wheel = ticks > 0 ? MouseButton.WheelDown : MouseButton.WheelUp;
        for (int i = 0; i < Math.Abs(ticks); i++)
            foreach (bool down in new[] { true, false })
                Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = wheel, Pressed = down, Position = at, GlobalPosition = at, Factor = 1 });
        Out($"Scrolled {ticks} at {at}");
    }

    void Key(string name)
    {
        Godot.Key key = Enum.Parse<Godot.Key>(name, true);
        foreach (bool down in new[] { true, false })
            Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down });
        Out("Key " + name);
    }

    void Type(string text)
    {
        foreach (char c in text)
            foreach (bool down in new[] { true, false })
                Input.ParseInputEvent(new InputEventKey { Unicode = c, Keycode = (Godot.Key)char.ToUpperInvariant(c), Pressed = down });
        Out("Typed " + text);
    }

    /// <summary>Writes the visible controls under a node (or the whole window) with their rectangles, to find what to click.</summary>
    void DumpTree(string name)
    {
        Node root = name == "" ? Tree.Root : Find(name) ?? Tree.Root;
        var lines = new List<string>();
        void Walk(Node n, int depth)
        {
            if (n is CanvasItem ci && !ci.IsVisibleInTree()) return;
            string extra = n switch
            {
                Control c => $" [{c.GetGlobalRect().Position.X:0},{c.GetGlobalRect().Position.Y:0} {c.Size.X:0}x{c.Size.Y:0}]" + (n is Label l ? $" \"{l.Text}\"" : n is Button bt ? $" \"{bt.Text}\"" : ""),
                _ => "",
            };
            lines.Add(new string(' ', depth * 2) + n.Name + " : " + n.GetType().Name + extra);
            if (depth < 40) foreach (Node c in n.GetChildren()) Walk(c, depth + 1);
        }
        Walk(root, 0);
        File.WriteAllLines(Path.Combine(_out, "tree" + (name == "" ? "" : "-" + name) + ".txt"), lines);
        Out($"Tree of {root.Name}: {lines.Count} nodes");
    }
}
