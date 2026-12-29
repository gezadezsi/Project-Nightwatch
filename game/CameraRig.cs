using System;
using Godot;

namespace Nightwatch.Game;

/// <summary>Orbit camera: right-drag rotates and tilts, Q/E snap, WASD pans, wheel zooms.</summary>
public partial class CameraRig : Node3D
{
    private const float DragSpeed = 0.006f;
    private const float PanSpeed = 0.7f;

    // Seen from high up at a corner, without perspective, like a drawn map.
    private readonly Camera3D _camera = new() { Projection = Camera3D.ProjectionType.Orthogonal, Far = 300 };
    private const float Back = 80;
    private Vector2 _min, _max;
    private float _yaw = Mathf.Pi / 4, _targetYaw = Mathf.Pi / 4;
    private float _pitch = Mathf.DegToRad(42);
    /// <summary>Metres of ground from the top of the screen to the bottom.</summary>
    private float _size = 17;

    public Camera3D Camera => _camera;

    public void Setup(Vector3 focus, Vector2 min, Vector2 max)
    {
        Position = focus;
        _min = min;
        _max = max;
        AddChild(_camera);
        Apply();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseMotion motion when Input.IsMouseButtonPressed(MouseButton.Right):
                _yaw = _targetYaw = _yaw - motion.Relative.X * DragSpeed;
                _pitch = Math.Clamp(_pitch + motion.Relative.Y * DragSpeed, Mathf.DegToRad(28), Mathf.DegToRad(80));
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp }:
                _size = Math.Max(6, _size * 0.9f);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown }:
                _size = Math.Min(45, _size / 0.9f);
                break;
            case InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Q }:
                Snap(-1);
                break;
            case InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.E }:
                Snap(1);
                break;
        }
    }

    private void Snap(int direction)
    {
        var step = Mathf.Pi / 4;
        _targetYaw = (Mathf.Round(_targetYaw / step) + direction) * step;
    }

    public override void _Process(double delta)
    {
        var move = new Vector2(Axis(Key.A, Key.D), Axis(Key.W, Key.S));
        if (move != Vector2.Zero)
        {
            var step = move.Normalized().Rotated(-_yaw) * _size * PanSpeed * (float)delta;
            Position = new Vector3(
                Math.Clamp(Position.X + step.X, _min.X, _max.X),
                Position.Y,
                Math.Clamp(Position.Z + step.Y, _min.Y, _max.Y));
        }

        _yaw = Mathf.Lerp(_yaw, _targetYaw, 1 - Mathf.Exp(-12 * (float)delta));
        Apply();
    }

    private static float Axis(Key negative, Key positive) =>
        (Input.IsPhysicalKeyPressed(positive) ? 1 : 0) - (Input.IsPhysicalKeyPressed(negative) ? 1 : 0);

    private void Apply()
    {
        Rotation = new Vector3(0, _yaw, 0);
        _camera.Size = _size;
        _camera.Position = new Vector3(0, Mathf.Sin(_pitch), Mathf.Cos(_pitch)) * Back;
        _camera.Rotation = new Vector3(-_pitch, 0, 0);
    }
}
