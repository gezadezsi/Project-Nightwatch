using System.Collections.Generic;
using Godot;

namespace Nightwatch.Game;

/// <summary>The military look shared by every screen: olive metal panels, stencil-pale lettering, brass for what is chosen.</summary>
public static class Style
{
    public static readonly Color Text = new("e6dfc4");
    public static readonly Color Dim = new("a9a58a");
    public static readonly Color Brass = new("e0bd5c");
    public static readonly Color Alert = new("e8705a");
    private static bool _applied;
    private static readonly Dictionary<string, Texture2D?> Pictures = new();
    private static Font? _heading;

    /// <summary>A picture made by tools/art/pictures.py, or null when there is none of that name.</summary>
    public static Texture2D? Picture(string name)
    {
        if (Pictures.TryGetValue(name, out var known)) return known;
        var path = $"res://assets/ui/{name}.{(name == "title" ? "jpg" : "png")}";
        return Pictures[name] = ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
    }

    /// <summary>The default font made heavy and widely spaced, for headings.</summary>
    public static Font Heading => _heading ??= new FontVariation { BaseFont = ThemeDB.FallbackFont, VariationEmbolden = 0.9f, SpacingGlyph = 2 };

    private static StyleBoxTexture Plate(string name, int edge, float sides, float ends)
    {
        var box = new StyleBoxTexture
        {
            Texture = Picture(name),
            AxisStretchHorizontal = StyleBoxTexture.AxisStretchMode.TileFit,
            AxisStretchVertical = StyleBoxTexture.AxisStretchMode.TileFit,
            ContentMarginLeft = sides, ContentMarginRight = sides, ContentMarginTop = ends, ContentMarginBottom = ends,
        };
        box.SetTextureMarginAll(edge);
        return box;
    }

    /// <summary>Changes the engine's default look once, so that every control gets it, pop-ups included.</summary>
    public static void Apply()
    {
        if (_applied) return;
        _applied = true;
        var theme = new Theme();
        theme.SetStylebox("panel", "PanelContainer", Plate("panel", 20, 16, 14));
        theme.SetStylebox("panel", "TooltipPanel", Plate("button_pressed", 6, 8, 4));
        theme.SetColor("font_color", "TooltipLabel", new Color("1c1a10"));
        theme.SetColor("font_color", "Label", Text);
        theme.SetColor("font_shadow_color", "Label", new Color(0, 0, 0, 0.55f));

        foreach (var type in new[] { "Button", "CheckButton" })
        {
            theme.SetColor("font_color", type, Text);
            theme.SetColor("font_hover_color", type, Colors.White);
            theme.SetColor("font_focus_color", type, Colors.White);
            theme.SetColor("font_pressed_color", type, new Color("1c1a10"));
            theme.SetColor("font_hover_pressed_color", type, new Color("1c1a10"));
            theme.SetColor("font_disabled_color", type, new Color("77745f"));
        }

        theme.SetStylebox("normal", "Button", Plate("button", 6, 10, 5));
        theme.SetStylebox("hover", "Button", Plate("button_hover", 6, 10, 5));
        theme.SetStylebox("pressed", "Button", Plate("button_pressed", 6, 10, 5));
        theme.SetStylebox("hover_pressed", "Button", Plate("button_pressed", 6, 10, 5));
        theme.SetStylebox("disabled", "Button", Plate("button_disabled", 6, 10, 5));
        var focus = new StyleBoxFlat { DrawCenter = false, BorderColor = Brass };
        focus.SetBorderWidthAll(2);
        theme.SetStylebox("focus", "Button", focus);
        theme.SetStylebox("focus", "CheckButton", focus);
        // A switch stays a plain line; only the switch itself changes.
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
            theme.SetStylebox(state, "CheckButton", new StyleBoxEmpty { ContentMarginLeft = 6, ContentMarginRight = 6 });
        theme.SetColor("font_pressed_color", "CheckButton", Text);
        theme.SetColor("font_hover_pressed_color", "CheckButton", Colors.White);

        var line = new StyleBoxLine { Color = new Color("6a6f4c"), Thickness = 2 };
        theme.SetStylebox("separator", "HSeparator", line);
        ThemeDB.GetDefaultTheme().MergeWith(theme);
    }

    /// <summary>The night picture, darkened, behind a screen full of panels.</summary>
    public static void Backdrop(Node parent, float shade = 0.82f)
    {
        var picture = new TextureRect
        {
            Texture = Picture("title"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        parent.AddChild(picture);
        picture.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        if (shade <= 0) return;
        var dark = new ColorRect { Color = new Color(0.05f, 0.065f, 0.045f, shade), MouseFilter = Control.MouseFilterEnum.Ignore };
        parent.AddChild(dark);
        dark.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    public static Label Title(string text, int size, Color? colour = null)
    {
        var label = new Label { Text = text };
        label.AddThemeFontOverride("font", Heading);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", colour ?? Brass);
        return label;
    }

    /// <summary>A picture at a fixed size that keeps its shape; empty space when there is none.</summary>
    public static TextureRect Image(string name, float width, float height) => new()
    {
        Texture = Picture(name),
        CustomMinimumSize = new Vector2(width, height),
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        MouseFilter = Control.MouseFilterEnum.Ignore,
    };

    /// <summary>Puts a picture on a button, left of its text or above it.</summary>
    public static void Icon(Button button, string name, int width, bool above = false)
    {
        button.Icon = Picture(name);
        if (button.Icon is null) return;
        button.ExpandIcon = true;
        button.AddThemeConstantOverride("icon_max_width", width);
        if (!above) return;
        button.VerticalIconAlignment = VerticalAlignment.Top;
        button.IconAlignment = HorizontalAlignment.Center;
    }

    /// <summary>A measure out of a most, as a coloured bar with its figures on it.</summary>
    public static ProgressBar Bar(Color colour, float width)
    {
        var bar = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(width, 20), MouseFilter = Control.MouseFilterEnum.Ignore };
        bar.AddThemeStyleboxOverride("background", Plate("slot", 4, 0, 0));
        var fill = new StyleBoxFlat { BgColor = colour, ExpandMarginLeft = -2, ExpandMarginRight = -2, ExpandMarginTop = -3, ExpandMarginBottom = -3 };
        bar.AddThemeStyleboxOverride("fill", fill);
        var figures = new Label { Name = "figures", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        figures.AddThemeFontSizeOverride("font_size", 13);
        bar.AddChild(figures);
        figures.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        return bar;
    }

    public static void Set(ProgressBar bar, int value, int most, string text)
    {
        bar.MaxValue = System.Math.Max(most, 1);
        bar.Value = value;
        bar.GetNode<Label>("figures").Text = text;
    }

    /// <summary>The picture of a soldier, the same face every time for the same number.</summary>
    public static string Soldier(int number, Nightwatch.Core.Armour armour) => armour switch
    {
        { Flies: true } => "soldier_flight",
        { Sealed: true } => "soldier_power",
        { Front: > 12 } => "soldier_armoured",
        _ => (number % 4) switch { 1 => "soldier", 2 => "soldier_b", 3 => "soldier_c", _ => "soldier_d" },
    };

    /// <summary>The face of one of ours: a vehicle shows itself.</summary>
    public static string Portrait(Nightwatch.Core.Unit unit) =>
        unit.Machine ? $"item_{unit.Type.Id}" : $"face_{Soldier(unit.Number, unit.Type.Armour)}";
}
