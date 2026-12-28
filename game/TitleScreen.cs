using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

public partial class TitleScreen : Control
{
    public override void _Ready()
    {
        var background = new ColorRect { Color = new Color("101a33") };
        background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(background);

        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 32);
        center.AddChild(column);

        // Text moves to locale/ in M0 issue 4.
        var title = new Label { Text = "Project Nightwatch", HorizontalAlignment = HorizontalAlignment.Center };
        title.AddThemeFontSizeOverride("font_size", 64);
        column.AddChild(title);

        var quit = new Button
        {
            Text = "Quit",
            CustomMinimumSize = new Vector2(240, 56),
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
        };
        quit.Pressed += () => GetTree().Quit();
        column.AddChild(quit);
        quit.GrabFocus();

        var version = new Label { Text = GameInfo.Version };
        version.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight, LayoutPresetMode.Minsize, 16);
        AddChild(version);
    }
}
