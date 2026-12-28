using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>A short note shown the first time a screen is opened, until it is dismissed.</summary>
public static class Hint
{
    public static readonly string[] All = ["globe", "base", "equip", "battle", "psi"];

    public static void Show(Node parent, Localizer text, string id, Vector2 at)
    {
        if (!Settings.Hints || Settings.HintSeen(id)) return;
        var panel = new PanelContainer { Position = at };
        panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color("24345c"), ContentMarginLeft = 12, ContentMarginRight = 12, ContentMarginTop = 8, ContentMarginBottom = 8,
        });
        var column = new VBoxContainer();
        panel.AddChild(column);
        column.AddChild(new Label { Text = text.Text($"hint.{id}"), CustomMinimumSize = new Vector2(360, 0), AutowrapMode = TextServer.AutowrapMode.WordSmart });
        var ok = new Button { Text = text.Text("hint.ok"), FocusMode = Control.FocusModeEnum.None, SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd };
        ok.Pressed += () =>
        {
            Settings.SeeHint(id);
            panel.QueueFree();
        };
        column.AddChild(ok);
        parent.AddChild(panel);
    }
}
