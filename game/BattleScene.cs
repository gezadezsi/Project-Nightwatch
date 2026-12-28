using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>The tactical view of the M1 test building.</summary>
public partial class BattleScene : Node3D
{
    private BattleMap _map = null!;
    private MapView _view = null!;
    private CameraRig _camera = null!;
    private Localizer _text = null!;
    private Label _levelLabel = null!;
    private VBoxContainer _hud = null!;
    private int _level;

    public override void _Ready()
    {
        _map = GameFiles.LoadMap("test-building");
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
        var help = AddLabel();
        help.Text = _text.Text("battle.help");
        ShowLevel(0);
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
        _levelLabel.Text = _text.Text("battle.level", _level + 1, _map.Levels);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;

        if (key.Keycode == Key.Escape) GetTree().ChangeSceneToFile("res://TitleScreen.tscn");
        else if (key.PhysicalKeycode == Key.R) ShowLevel(_level + 1);
        else if (key.PhysicalKeycode == Key.F) ShowLevel(_level - 1);
    }
}
