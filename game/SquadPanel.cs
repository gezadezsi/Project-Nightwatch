using System.Collections.Generic;
using System.Linq;
using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>Everyone's remaining time units at a glance. A click on a row chooses that soldier.</summary>
public partial class SquadPanel : PanelContainer
{
    private readonly VBoxContainer _rows = new();
    private readonly Button _total = new() { Flat = true, FocusMode = FocusModeEnum.None, Alignment = HorizontalAlignment.Left };
    private bool _folded = Settings.SquadFolded;
    private readonly Dictionary<Unit, (Button Button, ProgressBar Bar, Label Name)> _lines = [];
    private readonly Localizer _text;
    private readonly System.Func<Unit, string> _name;
    private readonly System.Action<Unit> _chosen;

    public SquadPanel(Localizer text, System.Func<Unit, string> name, System.Action<Unit> chosen)
    {
        _text = text;
        _name = name;
        _chosen = chosen;
        _rows.AddThemeConstantOverride("separation", 2);
        _total.AddThemeFontSizeOverride("font_size", 15);
        _total.AddThemeColorOverride("font_color", new Color("e8c45a"));
        _total.Pressed += Fold;
        _rows.AddChild(_total);
        AddChild(_rows);
    }

    public void Show(IEnumerable<Unit> units, Unit? selected)
    {
        var squad = units.Where(u => u.Faction == Faction.Player).ToList();
        foreach (var gone in _lines.Keys.Except(squad).ToList())
        {
            _lines[gone].Button.QueueFree();
            _lines.Remove(gone);
        }

        foreach (var unit in squad)
        {
            if (!_lines.TryGetValue(unit, out var line)) _lines[unit] = line = Add(unit);
            var tu = unit.Active ? unit.Tu : 0;
            Style.Set(line.Bar, tu, unit.MaxTu, unit.Active ? _text.Text("hud.tu", tu, unit.MaxTu) : _text.Text("squad.down"));
            line.Name.Text = unit.HoldFire ? _text.Text("squad.holding", _name(unit)) : _name(unit);
            line.Button.Visible = !_folded;
            line.Button.Disabled = !unit.Active;
            line.Button.SetPressedNoSignal(unit == selected);
        }

        var able = squad.Where(u => u.Active).ToList();
        _total.Text = (_folded ? "▸  " : "▾  ") + _text.Text("squad.total", able.Sum(u => u.Tu), able.Sum(u => u.MaxTu));
    }

    private void Fold()
    {
        _folded = !_folded;
        Settings.SquadFolded = _folded;
        // A container keeps its old height until told to shrink.
        foreach (var line in _lines.Values) line.Button.Visible = !_folded;
        ResetSize();
    }

    private (Button, ProgressBar, Label) Add(Unit unit)
    {
        var button = new Button { ToggleMode = true, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(236, 28) };
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, 4);
        var name = new Label { Text = _name(unit), SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true };
        name.AddThemeFontSizeOverride("font_size", 13);
        var bar = Style.Bar(new Color("5d8a2f"), 120);
        bar.MouseFilter = MouseFilterEnum.Ignore;
        row.AddChild(name);
        row.AddChild(bar);
        button.AddChild(row);
        button.Pressed += () => _chosen(unit);
        _rows.AddChild(button);
        return (button, bar, name);
    }
}
