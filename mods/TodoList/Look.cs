using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Range = Godot.Range;

namespace TodoList;

/// <summary>
/// The game's own look, borrowed from its Mastery Guild window: the scenes are built once off-screen (never added to the
/// tree, so none of their code runs) and the pieces copied: the textured window, its title tab and red close button,
/// the dark task column with its header tab, the task cards and their progress bar. The theme's button styles are used
/// by name. Anything not found (a game update) falls back to plain flat styles.
/// </summary>
internal static class Look
{
    public const string ButtonStyle = "TexturedButton8x";
    public const string GreenButton = "TexturedActionButtonGreen8x";   // the Create button's green wood
    public const string OptionStyle = "TexturedOptionButtonLight";

    public static readonly Color Gold = new(0.96f, 0.73f, 0.2f), Text = new(0.92f, 0.92f, 0.9f), Dim = new(0.62f, 0.62f, 0.6f),
        Good = new(0.35f, 0.85f, 0.35f), Bad = new(0.95f, 0.42f, 0.38f);

    static bool s_read;
    static StyleBox? s_window, s_column, s_card;
    static PanelContainer? s_windowTab, s_columnTab;
    static Button? s_close;
    static Range? s_progress;
    static StyleBox? s_progressTrack;
    static ProgressBar? s_stopBar;
    static LabelSettings? s_percent;

    public static Action<string> Log { get; set; } = _ => { };

    static void Read()
    {
        if (s_read) return;
        s_read = true;
        try
        {
            if (Scene("res://Components/MasteryGuild/mastery_guild_view.tscn") is { } view)
            {
                // The view's window panel and title tab, and the red X.
                s_window = All(view).OfType<PanelContainer>().Select(Panel).FirstOrDefault(s => s is StyleBoxTexture);
                s_close = All(view).OfType<Button>().FirstOrDefault(b => b.ThemeTypeVariation == "TexturedButtonCancel2x")?.Duplicate() as Button;
                // The task column (a PanelContainer scene of its own inside the view) and its header tab.
                Node? tasks = All(view).FirstOrDefault(n => n.Name == "TasksContainer");
                // The parchment tabs: the guild's title ("Woodcutting Mastery Guild") and the column's ("Tasks - Beginner").
                s_windowTab = TabOf(view, t => t.EndsWith("Mastery Guild"));
                s_columnTab = TabOf(view, t => t.StartsWith("Tasks"));
                view.Free();
            }
            // The task list's own scene: its slab (the view may restyle the copy it holds).
            if (Scene("res://Components/MasteryGuild/mastery_guild_tasks_container.tscn") is Control list)
            {
                // (its root is empty: the slab, TEX_Combat_22, is on a panel inside)
                StyleBox? slab = All(list).OfType<Control>().Select(Panel)
                    .FirstOrDefault(b => b is StyleBoxTexture t && (t.Texture?.ResourcePath.Contains("TEX_Combat_22") ?? false));
                if (slab != null) s_column = slab;
                list.Free();
            }
            if (Scene("res://Components/MasteryGuild/mastery_guild_task_view.tscn") is { } task)
            {
                // The card's stone background is the view's own panel.
                if (task is Control card && Panel(card) is StyleBoxTexture stone) s_card = stone;
                s_progress = All(task).OfType<TextureProgressBar>().FirstOrDefault()?.Duplicate() as Range;
                task.Free();
            }
            // The bar the skill pages show while a stop condition is on ("Creating Until: Gain 0 / 1 ...").
            if (Scene("res://Components/ActionUntilX/action_until_x_stop_view.tscn") is { } stop)
            {
                s_stopBar = (stop.FindChild("StopProgress", true, false) as ProgressBar)?.Duplicate() as ProgressBar;
                stop.Free();
            }
            s_progressTrack = Load<StyleBox>("res://Assets/UI/StyleBoxes/panel_flat_progress_bar_bg.tres");
            s_card ??= Load<StyleBox>("res://Assets/UI/StyleBoxes/panel_textured_combat_area_panel_8x.tres");
            s_percent = Load<LabelSettings>("res://Assets/UI/fs12_progress_percent.tres");
            Log($"Game look: window {s_window != null}, tab {Kind(s_windowTab)}, column tab {Kind(s_columnTab)}, close {s_close != null}, column {Name(s_column)}, card {Name(s_card)}, bar {s_progress != null}, track {s_progressTrack != null}, stop bar {s_stopBar != null}.");
        }
        catch (Exception e) { Log("The game's look could not be read, plain style instead: " + e.Message); }
    }

    static Node? Scene(string path)
    {
        try { return ResourceLoader.Exists(path) ? ResourceLoader.Load<PackedScene>(path)?.Instantiate() : null; }
        catch (Exception e) { Log($"{path}: {e.Message}"); return null; }
    }

    static T? Load<T>(string path) where T : class
    {
        try { return ResourceLoader.Exists(path) ? ResourceLoader.Load(path) as T : null; }
        catch (Exception) { return null; }
    }

    static IEnumerable<Node> All(Node root)
    {
        yield return root;
        foreach (Node child in root.GetChildren(includeInternal: true))
            foreach (Node below in All(child)) yield return below;
    }

    static StyleBox? Panel(Control c) => c.HasThemeStyleboxOverride("panel") ? c.Get("theme_override_styles/panel").As<StyleBox>() : null;

    /// <summary>A title tab: the PanelContainer around the Label whose text matches (the scene's own words).</summary>
    static PanelContainer? TabOf(Node root, Func<string, bool> text)
    {
        Label? label = All(root).OfType<Label>().FirstOrDefault(l => text(l.Text));
        for (Node? n = label?.GetParent(); n != null && n != root; n = n.GetParent())
            if (n is PanelContainer panel) return panel.Duplicate() as PanelContainer;
        return null;
    }

    static string Name(StyleBox? box) => box is StyleBoxTexture t ? t.Texture?.ResourcePath.GetFile() ?? "texture" : box?.GetClass() ?? "none";

    static string Kind(PanelContainer? tab) => tab == null ? "none" : Panel(tab)?.GetClass() ?? "no style";

    static StyleBoxFlat Flat(Color background, Color? border, int margin)
    {
        var box = new StyleBoxFlat { BgColor = background, BorderColor = border ?? background };
        box.SetBorderWidthAll(border == null ? 0 : 1);
        box.SetCornerRadiusAll(6);
        box.SetContentMarginAll(margin);
        return box;
    }

    // ---------------------------------------------------------------- the pieces

    /// <summary>
    /// A window like the Mastery Guild's: the textured panel holding <paramref name="content"/>, with <paramref name="title"/>
    /// in a tab over its top edge and the red X in its top-right corner.
    /// </summary>
    public static Control Window(string title, Control content, Action close, out Label titleLabel)
    {
        Read();
        var panel = new PanelContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        StyleBox body = s_window?.Duplicate() as StyleBox ?? Flat(new Color(0.16f, 0.15f, 0.14f, 0.98f), Gold, 16);
        // Room for the tab at the top and the X.
        body.ContentMarginTop = Math.Max(body.ContentMarginTop, 34);
        body.ContentMarginLeft = Math.Max(body.ContentMarginLeft, 18);
        body.ContentMarginRight = Math.Max(body.ContentMarginRight, 18);
        body.ContentMarginBottom = Math.Max(body.ContentMarginBottom, 16);
        panel.AddThemeStyleboxOverride("panel", body);
        panel.AddChild(content);

        // The textured panel lets the page through: a solid backing, a little inside its edges, stops that.
        var backing = new Panel { MouseFilter = Control.MouseFilterEnum.Stop };
        var solid = new StyleBoxFlat { BgColor = new Color(0.17f, 0.16f, 0.15f, 1f) };
        solid.SetCornerRadiusAll(8);
        solid.SetExpandMarginAll(-6);
        backing.AddThemeStyleboxOverride("panel", solid);

        // The tab and the X sit on an overlay over the panel's top edge.
        var overlay = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        PanelContainer tab = TabWith(s_windowTab, title, 20, out titleLabel);
        tab.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        tab.GrowHorizontal = Control.GrowDirection.Both;
        tab.OffsetTop = -18;
        overlay.AddChild(tab);

        Button x = s_close?.Duplicate() as Button ?? new Button { Text = "X" };
        if (x.Text == "") x.Text = "X";
        x.FocusMode = Control.FocusModeEnum.None;
        x.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        x.GrowHorizontal = Control.GrowDirection.Begin;
        x.OffsetTop = -6;
        x.OffsetRight = 6;
        x.Pressed += close;
        overlay.AddChild(x);

        var root = new MarginContainer();
        root.AddThemeConstantOverride("margin_top", 20);   // the tab sticks out above the panel
        root.AddChild(backing);
        root.AddChild(panel);
        root.AddChild(overlay);
        return root;
    }

    /// <summary>The dark column of the Mastery Guild's tasks, with its header tab.</summary>
    public static Control Column(string title, Control content)
    {
        Read();
        var panel = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        StyleBox body = s_column?.Duplicate() as StyleBox ?? Flat(new Color(0.11f, 0.11f, 0.1f, 1f), null, 12);
        body.ContentMarginTop = Math.Max(body.ContentMarginTop, 30);
        panel.AddThemeStyleboxOverride("panel", body);
        panel.AddChild(content);

        var overlay = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        PanelContainer tab = TabWith(s_columnTab, title, 0, out _);
        tab.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        tab.GrowHorizontal = Control.GrowDirection.Both;
        tab.OffsetTop = -14;
        overlay.AddChild(tab);

        var root = new MarginContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("margin_top", 14);
        root.AddChild(panel);
        root.AddChild(overlay);
        return root;
    }

    static PanelContainer TabWith(PanelContainer? model, string text, int size, out Label label)
    {
        PanelContainer tab = model?.Duplicate() as PanelContainer ?? new PanelContainer();
        if (model == null) tab.AddThemeStyleboxOverride("panel", Flat(new Color(0.85f, 0.8f, 0.65f), null, 6));
        label = All(tab).OfType<Label>().FirstOrDefault() ?? new Label();
        if (label.GetParent() == null) tab.AddChild(label);
        label.AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled;
        label.Text = text;
        if (size > 0)
        {
            if (label.LabelSettings is { } settings)
            {
                var bigger = (LabelSettings)settings.Duplicate();
                bigger.FontSize = size;
                label.LabelSettings = bigger;
            }
            else label.AddThemeFontSizeOverride("font_size", size);
        }
        tab.MouseFilter = Control.MouseFilterEnum.Ignore;
        return tab;
    }

    /// <summary>A task card's stone panel; a done card is faded, as the game does (<see cref="DoneFade"/>).</summary>
    public static StyleBox Card()
    {
        Read();
        return s_card ?? Flat(new Color(0.2f, 0.19f, 0.18f, 1f), null, 10);
    }

    public static readonly Color DoneFade = new(1, 1, 1, 0.625f);

    /// <summary>The task cards' gold progress bar and its percent, 0 to 1.</summary>
    public static Control Progress(double value)
    {
        Read();
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        Range bar;
        if (s_progress?.Duplicate() is Range copy) bar = copy;
        else
        {
            var flat = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(0, 12) };
            flat.AddThemeStyleboxOverride("background", Flat(new Color(0.05f, 0.05f, 0.06f), null, 0));
            flat.AddThemeStyleboxOverride("fill", Flat(Gold, null, 0));
            bar = flat;
        }
        bar.MinValue = 0;
        bar.MaxValue = 100;
        bar.Value = Math.Floor(Math.Clamp(value, 0, 1) * 100);
        bar.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        bar.SizeFlagsVertical = Control.SizeFlags.Fill;
        // the dark track the bar fills, as on the game's task cards
        var track = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        track.AddThemeStyleboxOverride("panel", s_progressTrack ?? Flat(new Color(0.06f, 0.06f, 0.06f, 1f), new Color(0, 0, 0, 1f), 2));
        track.AddChild(bar);
        row.AddChild(track);
        var percent = new Label { Text = $"{Math.Floor(Math.Clamp(value, 0, 1) * 100)}%", VerticalAlignment = VerticalAlignment.Center };
        if (s_percent != null) percent.LabelSettings = s_percent;
        else percent.AddThemeColorOverride("font_color", Gold);
        row.AddChild(percent);
        return row;
    }

    /// <summary>The stop condition's bar, its percent inside, 0 to 1.</summary>
    public static Control StopProgress(double value)
    {
        Read();
        ProgressBar bar;
        if (s_stopBar?.Duplicate() is ProgressBar copy) bar = copy;
        else
        {
            bar = new ProgressBar { CustomMinimumSize = new Vector2(0, 20) };
            bar.AddThemeStyleboxOverride("background", Flat(new Color(0.08f, 0.08f, 0.08f, 1f), null, 4));
            bar.AddThemeStyleboxOverride("fill", Flat(new Color(0.25f, 0.25f, 0.25f, 1f), null, 4));
        }
        bar.MinValue = 0;
        bar.MaxValue = 1;
        bar.Step = 0;
        bar.ShowPercentage = true;
        bar.Value = Math.Clamp(value, 0, 1);
        bar.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        bar.Visible = true;
        return bar;
    }

    /// <summary>A card's sentence, in the task cards' light grey (markup for gold numbers and pictures).</summary>
    public static RichTextLabel Sentence()
    {
        var t = new RichTextLabel
        {
            BbcodeEnabled = true, FitContent = true, ScrollActive = false, AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Pass,
        };
        t.AddThemeColorOverride("default_color", Text);
        t.AddThemeFontSizeOverride("normal_font_size", 16);
        t.AddThemeFontSizeOverride("bold_font_size", 16);
        return t;
    }

    public static Button Button(string text, string style = ButtonStyle)
    {
        Read();
        return new Button { Text = text, ThemeTypeVariation = style, FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand };
    }

    public static OptionButton Option()
    {
        Read();
        var option = new OptionButton { ThemeTypeVariation = OptionStyle, FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand, FitToLongestItem = false };
        option.AddThemeConstantOverride("icon_max_width", 24);
        // the list that opens keeps its icons small too (it ignores the button's own limit)
        PopupMenu popup = option.GetPopup();
        popup.AddThemeConstantOverride("icon_max_width", 24);
        popup.MaxSize = new Vector2I(0, 480);
        return option;
    }
}
