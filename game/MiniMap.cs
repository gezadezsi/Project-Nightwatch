using System;
using System.Collections.Generic;
using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>The battlefield from above, as far as it has been explored, turned the way the camera looks.</summary>
public partial class MiniMap : PanelContainer
{
    /// <summary>A figure to mark, where it stands in tiles.</summary>
    public readonly record struct Dot(Vector2 At, Faction Faction, bool Selected);

    private readonly Button _title = new() { Flat = true, FocusMode = FocusModeEnum.None, Alignment = HorizontalAlignment.Left };
    private readonly Control _sheet = new() { CustomMinimumSize = new Vector2(240, 184), ClipContents = true };
    private readonly Localizer _text;

    private Battle? _battle;
    private IReadOnlySet<Position> _inView = new HashSet<Position>();
    private IReadOnlyList<Dot> _dots = [];
    private IReadOnlyList<Position> _marks = [];
    private int _level;
    private float _yaw;
    private Vector2 _focus;

    /// <summary>A click on the map asks to look at that place, given in tiles.</summary>
    public event Action<Vector2>? Chosen;

    public MiniMap(Localizer text)
    {
        _text = text;
        _title.AddThemeFontSizeOverride("font_size", 15);
        _title.AddThemeColorOverride("font_color", new Color("e8c45a"));
        _title.Pressed += Fold;
        _sheet.Draw += Paint;
        _sheet.GuiInput += Point;
        var column = new VBoxContainer();
        column.AddChild(_title);
        column.AddChild(_sheet);
        AddChild(column);
        _sheet.Visible = Settings.MapOpen;
        Caption();
    }

    public void Fold()
    {
        _sheet.Visible = Settings.MapOpen = !_sheet.Visible;
        Caption();
        // A container keeps its old size until told to shrink.
        ResetSize();
    }

    public void Show(Battle battle, int level, IReadOnlySet<Position> inView, IReadOnlyList<Dot> dots, IReadOnlyList<Position> marks,
        float yaw, Vector2 focus)
    {
        if (!_sheet.Visible) return;
        (_battle, _level, _inView, _dots, _marks, _yaw, _focus) = (battle, level, inView, dots, marks, yaw, focus);
        _sheet.QueueRedraw();
    }

    private void Caption() => _title.Text = (Settings.MapOpen ? "▾  " : "▸  ") + _text.Text("map.title");

    // Tiles to pixels: centred, turned like the camera and small enough that the corners still fit.
    private Transform2D View()
    {
        var map = _battle!.Map;
        float cos = Math.Abs(MathF.Cos(_yaw)), sin = Math.Abs(MathF.Sin(_yaw));
        var scale = Math.Min(_sheet.Size.X / (map.Width * cos + map.Depth * sin), _sheet.Size.Y / (map.Width * sin + map.Depth * cos));
        var middle = new Vector2(map.Width - 1, map.Depth - 1) / 2;
        return Transform2D.Identity.Translated(-middle).Scaled(Vector2.One * scale).Rotated(_yaw).Translated(_sheet.Size / 2);
    }

    private void Paint()
    {
        if (_battle is null) return;
        _sheet.DrawRect(new Rect2(Vector2.Zero, _sheet.Size), new Color(0.03f, 0.035f, 0.025f));
        var view = View();
        var scale = view.Scale.X;
        _sheet.DrawSetTransformMatrix(view);

        var map = _battle.Map;
        for (int y = 0; y < map.Depth; y++)
        for (int x = 0; x < map.Width; x++)
            // The highest explored thing on or below the floor being looked at.
            for (int level = Math.Min(_level, map.Levels - 1); level >= 0; level--)
            {
                var p = new Position(x, y, level);
                if (!_battle.ExploredTiles.Contains(p) || map[p].Id == "air") continue;
                var colour = ColourOf(map[p].Id);
                _sheet.DrawRect(new Rect2(x - 0.5f, y - 0.5f, 1.05f, 1.05f), _inView.Contains(p) ? colour : colour.Darkened(0.35f));
                break;
            }

        var dot = Math.Max(3f, scale * 0.55f) / scale;
        foreach (var (at, faction, selected) in _dots)
        {
            _sheet.DrawCircle(at, dot * 1.35f, selected ? Colors.White : Colors.Black);
            _sheet.DrawCircle(at, dot, faction switch
            {
                Faction.Player => new Color("7dff3a"),
                Faction.Alien => new Color("ff3b2f"),
                _ => new Color("6fd0ff"),
            });
        }

        // What the motion scanner heard: rings, since nobody has seen what it is.
        foreach (var mark in _marks)
            _sheet.DrawArc(new Vector2(mark.X, mark.Y), dot * 1.6f, 0, Mathf.Tau, 16, new Color("ff3b2f"), 1.5f / scale);

        _sheet.DrawArc(_focus, 5 / scale, 0, Mathf.Tau, 20, new Color(1, 1, 1, 0.6f), 1 / scale);
    }

    private static Color ColourOf(string terrain) => new(terrain switch
    {
        "wall" => "c9c6b4",
        "hull" => "aab8c8",
        "tree" => "2f5a22",
        "brush" => "4d7a2c",
        "water" => "2f6f9e",
        "door" => "b07a3a",
        "deck" or "lift" => "4a5872",
        "rubble" => "7a6e5c",
        "pavement" => "6e6e6a",
        "floor" or "stairs" or "landing" => "8d8266",
        _ => "68853c",
    });

    private void Point(InputEvent @event)
    {
        if (_battle is not null && @event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click)
            Chosen?.Invoke(View().AffineInverse() * click.Position);
    }
}
