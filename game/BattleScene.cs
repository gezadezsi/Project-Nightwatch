using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>The tactical view of the M1 test building.</summary>
public partial class BattleScene : Node3D
{
    private BattleMap _map = null!;
    private MapView _view = null!;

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

        var centre = new Vector3((_map.Width - 1) * MapView.TileSize / 2, 0, (_map.Depth - 1) * MapView.TileSize / 2);
        var camera = new Camera3D { Position = centre + new Vector3(0, 24, 22), Fov = 50 };
        AddChild(camera);
        camera.LookAt(centre);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Keycode: Key.Escape })
            GetTree().ChangeSceneToFile("res://TitleScreen.tscn");
    }
}
