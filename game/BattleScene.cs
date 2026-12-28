using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>The tactical view of the M1 test building.</summary>
public partial class BattleScene : Node3D
{
    private BattleMap _map = null!;
    private MapView _view = null!;
    private CameraRig _camera = null!;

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
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Keycode: Key.Escape })
            GetTree().ChangeSceneToFile("res://TitleScreen.tscn");
    }
}
