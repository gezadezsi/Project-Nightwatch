using System.Collections.Generic;
using System.Linq;
using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>The tactical view of the M1 test building.</summary>
public partial class BattleScene : Node3D
{
    private Battle _battle = null!;
    private BattleMap _map = null!;
    private readonly List<UnitView> _units = new();
    private Label _unitLabel = null!;
    private Label _statsLabel = null!;
    private Unit? _selected;
    private Label _costLabel = null!;
    private readonly Node3D _path = new();
    private Position? _goal;
    private bool _moving;
    private MapView _view = null!;
    private CameraRig _camera = null!;
    private Localizer _text = null!;
    private Label _levelLabel = null!;
    private VBoxContainer _hud = null!;
    private int _level;

    public override void _Ready()
    {
        _battle = GameFiles.LoadBattle("test-building");
        _map = _battle.Map;
        _view = new MapView();
        AddChild(_view);
        _view.Build(_map);

        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-55, -35, 0), ShadowEnabled = true, LightEnergy = 0.65f });
        AddChild(new WorldEnvironment
        {
            Environment = new Environment
            {
                BackgroundMode = Environment.BGMode.Color,
                BackgroundColor = new Color("101a33"),
                AmbientLightSource = Environment.AmbientSource.Color,
                AmbientLightColor = Colors.White,
                AmbientLightEnergy = 0.35f,
            },
        });

        var max = new Vector2((_map.Width - 1) * MapView.TileSize, (_map.Depth - 1) * MapView.TileSize);
        _camera = new CameraRig();
        AddChild(_camera);
        _camera.Setup(new Vector3(max.X / 2, 0, max.Y / 2), Vector2.Zero, max);

        _text = GameFiles.LoadText();
        _text.Use(Settings.Language);
        var layer = new CanvasLayer();
        AddChild(layer);
        _hud = new VBoxContainer { Position = new Vector2(16, 16) };
        layer.AddChild(_hud);
        _levelLabel = AddLabel();
        _unitLabel = AddLabel();
        _statsLabel = AddLabel();
        _costLabel = AddLabel();
        var help = AddLabel();
        help.Text = _text.Text("battle.help");

        // No keyboard focus, so game keys never press the button.
        var endTurn = new Button { Text = _text.Text("battle.endTurn"), FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(160, 48) };
        endTurn.Pressed += EndTurn;
        layer.AddChild(endTurn);
        endTurn.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight, Control.LayoutPresetMode.Minsize, 24);
        AddChild(_path);

        foreach (var unit in _battle.Units)
        {
            var view = new UnitView(unit);
            AddChild(view);
            _units.Add(view);
        }

        ShowLevel(0);
        Select(null);
    }

    private void Select(Unit? unit)
    {
        _selected = unit;
        ClearPath();
        foreach (var view in _units) view.Selected = view.Unit == unit;
        _unitLabel.Text = unit is null ? _text.Text("battle.none") : _text.Text("battle.unit", unit.Number);
        _costLabel.Text = unit is null ? "" : _text.Text("battle.hint");
        UpdateStats();
    }

    private void UpdateStats() =>
        _statsLabel.Text = _selected is { } unit
            ? _text.Text("battle.stats", unit.Tu, unit.Type.Tu, unit.Energy, unit.Type.Energy)
            : "";

    private void ClearPath()
    {
        _goal = null;
        foreach (var child in _path.GetChildren()) child.QueueFree();
    }

    private void EndTurn()
    {
        if (_moving) return;
        _battle.EndTurn();
        Select(_selected);
    }

    private void Click(Vector2 mouse)
    {
        if (_moving) return;

        var unit = UnitAt(mouse);
        if (unit is not null || _selected is null || TileAt(mouse) is not { } tile)
        {
            Select(unit);
            return;
        }

        if (tile == _goal)
        {
            Walk(_selected, tile);
            return;
        }

        var path = _battle.PlanMove(_selected, tile);
        if (path is null)
        {
            Select(_selected);
            return;
        }

        ShowPath(_selected, path);
        _goal = tile;
    }

    /// <summary>Yellow dots can be reached this turn, red ones cannot.</summary>
    private void ShowPath(Unit unit, IReadOnlyList<Step> path)
    {
        ClearPath();
        var reach = Battle.Affordable(unit, path);
        for (int i = 0; i < path.Count; i++)
        {
            var material = new StandardMaterial3D
            {
                AlbedoColor = new Color(i < reach ? "ffd23f" : "e0483c"),
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                NoDepthTest = true,
            };
            _path.AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 0.2f, Height = 0.4f, Material = material },
                Position = MapView.ToWorld(path[i].To) + new Vector3(0, 0.3f, 0),
            });
        }

        var key = reach < path.Count ? "battle.partial" : "battle.cost";
        _costLabel.Text = _text.Text(key, path.Sum(s => s.Tu), path.Sum(s => s.Energy));
    }

    private void Walk(Unit unit, Position goal)
    {
        var steps = _battle.Move(unit, goal);
        Select(unit);
        if (steps.Count == 0) return;

        var view = _units.First(v => v.Unit == unit);
        var tween = CreateTween();
        foreach (var step in steps)
        {
            tween.TweenProperty(view, "position", MapView.ToWorld(step.To), 0.18);
            tween.TweenCallback(Callable.From(() => view.Visible = step.To.Level <= _level));
        }

        _moving = true;
        tween.Finished += () =>
        {
            _moving = false;
            // Follow a soldier who changed floor.
            ShowLevel(unit.Position.Level);
        };
    }

    /// <summary>The tile under the mouse on the visible level.</summary>
    private Position? TileAt(Vector2 mouse)
    {
        var camera = _camera.Camera;
        var plane = new Plane(Vector3.Up, _level * MapView.LevelHeight);
        if (plane.IntersectsRay(camera.ProjectRayOrigin(mouse), camera.ProjectRayNormal(mouse)) is not { } hit)
            return null;

        var p = new Position(Mathf.RoundToInt(hit.X / MapView.TileSize), Mathf.RoundToInt(hit.Z / MapView.TileSize), _level);
        return _map.Contains(p) ? p : null;
    }

    /// <summary>The soldier under the mouse, among those on visible levels.</summary>
    private Unit? UnitAt(Vector2 mouse)
    {
        var camera = _camera.Camera;
        return _units
            .Where(v => v.Visible)
            .Select(v => (v.Unit, Distance: camera.UnprojectPosition(v.Position + new Vector3(0, 0.8f, 0)).DistanceTo(mouse)))
            .Where(c => c.Distance < 30)
            .OrderBy(c => c.Distance)
            .Select(c => c.Unit)
            .FirstOrDefault();
    }

    private Label AddLabel()
    {
        var label = new Label();
        _hud.AddChild(label);
        return label;
    }

    private void ShowLevel(int level)
    {
        _level = Mathf.Clamp(level, 0, _map.Levels - 1);
        _view.ShowUpTo(_level);
        ClearPath();
        foreach (var view in _units) view.Visible = view.Unit.Position.Level <= _level;
        _levelLabel.Text = _text.Text("battle.level", _level + 1, _map.Levels);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click)
        {
            Click(click.Position);
            return;
        }

        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;

        if (key.Keycode == Key.Escape) GetTree().ChangeSceneToFile("res://TitleScreen.tscn");
        else if (key.PhysicalKeycode == Key.R) ShowLevel(_level + 1);
        else if (key.PhysicalKeycode == Key.F) ShowLevel(_level - 1);
    }
}
