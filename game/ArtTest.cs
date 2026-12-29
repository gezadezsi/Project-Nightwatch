using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Nightwatch.Game;

/// <summary>A trial of the military look: one animated soldier on a small map. Not part of the game.</summary>
public partial class ArtTest : Node3D
{
    private const float WalkSpeed = 1.1f;
    private const float Elevation = 39;

    private readonly Camera3D _camera = new() { Projection = Camera3D.ProjectionType.Orthogonal, Size = 8.5f };
    private Vector3 _focus = new(-0.3f, 0.4f, -0.6f);
    private float _yaw = Mathf.DegToRad(42);

    private Node3D _soldier = null!;
    private Node3D _alien = null!;
    private AnimationPlayer _animation = null!;
    private Skeleton3D _skeleton = null!;
    private MeshInstance3D _cone = null!;

    /// <summary>What the soldier is doing and about to do; each step returns true when it is over.</summary>
    private readonly Queue<Func<float, bool>> _steps = new();
    private bool _kneeling, _alienDown;
    private bool _demo = true;

    public override void _Ready()
    {
        var map = Load("map");
        AddChild(map);
        foreach (var mesh in map.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>())
            if (mesh.Name.ToString().StartsWith("ground")) mesh.CreateTrimeshCollision();

        _soldier = Load("soldier");
        AddChild(_soldier);
        _animation = (AnimationPlayer)_soldier.FindChildren("*", "AnimationPlayer", true, false)[0];
        _skeleton = (Skeleton3D)_soldier.FindChildren("*", "Skeleton3D", true, false)[0];
        foreach (var clip in new[] { "idle", "walk" })
            _animation.GetAnimation(clip).LoopMode = Animation.LoopModeEnum.Linear;

        _alien = Load("alien");
        AddChild(_alien);

        var sun = new DirectionalLight3D
        {
            LightColor = new Color("ffe0b0"), LightEnergy = 1.5f,
            ShadowEnabled = true, DirectionalShadowMaxDistance = 60, ShadowBlur = 1.5f,
        };
        AddChild(sun);
        sun.LookAtFromPosition(Vector3.Zero, new Vector3(0.706f, -0.6f, -0.375f), Vector3.Up);
        AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = new Color("1d2114"),
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color("9aa6ba"),
                AmbientLightEnergy = 0.75f,
            },
        });

        _cone = Cone(3.6f, Mathf.DegToRad(62));
        AddChild(_cone);
        AddChild(_camera);
        PlaceCamera();

        var text = GameFiles.LoadText();
        text.Use(Settings.Language);
        var layer = new CanvasLayer();
        AddChild(layer);
        var help = new Label { Text = text.Text("artTest.help") };
        help.AddThemeColorOverride("font_outline_color", Colors.Black);
        help.AddThemeConstantOverride("outline_size", 4);
        layer.AddChild(help);
        help.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft, Control.LayoutPresetMode.Minsize, 12);

        Restart();
    }

    private static Node3D Load(string name) =>
        GD.Load<PackedScene>($"res://assets/military/{name}.glb").Instantiate<Node3D>();

    /// <summary>Puts everyone back and plays the little scene: advance, kneel, fire.</summary>
    private void Restart()
    {
        _demo = true;
        _steps.Clear();
        _kneeling = _alienDown = false;
        _soldier.Position = new Vector3(2.4f, 0, 7.0f);
        _soldier.Rotation = new Vector3(0, Mathf.Pi, 0);
        _alien.Position = new Vector3(0.9f, 0, -1.5f);
        _alien.Rotation = Vector3.Zero;
        _animation.Play("idle");
        Wait(0.8f);
        WalkTo(new Vector3(0, 0, 3.6f));
        Fire(true);
        Wait(3);
    }

    private void Wait(float seconds) => _steps.Enqueue(delta => (seconds -= delta) <= 0);

    private void Do(Action action) => _steps.Enqueue(_ => { action(); return true; });

    private void WalkTo(Vector3 goal)
    {
        Do(() => { _kneeling = false; _animation.Play("walk", 0.25); });
        _steps.Enqueue(delta =>
        {
            var to = (goal - _soldier.Position) with { Y = 0 };
            var step = WalkSpeed * delta;
            Turn(to, delta);
            if (to.Length() <= step) return true;
            _soldier.Position += to.Normalized() * step;
            return false;
        });
        Do(() => _animation.Play("idle", 0.25));
    }

    private bool Turn(Vector3 direction, float delta)
    {
        if (direction.LengthSquared() < 0.0001f) return true;
        var wanted = Mathf.Atan2(direction.X, direction.Z);
        var yaw = Mathf.LerpAngle(_soldier.Rotation.Y, wanted, 1 - Mathf.Exp(-9 * delta));
        _soldier.Rotation = new Vector3(0, yaw, 0);
        return Mathf.Abs(Mathf.AngleDifference(yaw, wanted)) < 0.05f;
    }

    private void Fire(bool kneel)
    {
        _steps.Enqueue(delta => Turn(_alien.Position - _soldier.Position, delta));
        Do(() =>
        {
            if (kneel && !_kneeling) _animation.Play("kneel", 0.15);
            else if (!kneel) _animation.Play("raise", 0.15);
            _kneeling = kneel;
        });
        Wait(0.9f);
        for (int burst = 0; burst < 2; burst++)
        {
            Do(() => { _animation.Stop(true); _animation.Play(_kneeling ? "fire_kneel" : "fire"); });
            for (int shot = 0; shot < 3; shot++)
            {
                Do(Shot);
                Wait(0.11f);
            }

            Wait(0.5f);
        }

        Do(Drop);
    }

    private void Shot()
    {
        var bone = _skeleton.GlobalTransform * _skeleton.GetBoneGlobalPose(_skeleton.FindBone("gun"));
        var muzzle = bone * new Vector3(0, 1.12f, 0);
        var target = _alien.Position + new Vector3(0, _alienDown ? 0.3f : 1.25f, 0);
        var glow = new StandardMaterial3D { AlbedoColor = new Color("ffd98a"), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        var flash = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.07f, Height = 0.14f, Material = glow }, Position = muzzle };
        flash.AddChild(new OmniLight3D { LightColor = new Color("ffb45a"), LightEnergy = 2, OmniRange = 3 });
        AddChild(flash);
        var tracer = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.02f, 0.02f, muzzle.DistanceTo(target)), Material = glow } };
        AddChild(tracer);
        tracer.LookAtFromPosition((muzzle + target) / 2, target, Vector3.Up);
        GetTree().CreateTimer(0.06).Timeout += () => { flash.QueueFree(); tracer.QueueFree(); };
        Sound.Play("shot");
    }

    private void Drop()
    {
        if (_alienDown) return;
        _alienDown = true;
        Sound.Play("die");
        var tween = CreateTween();
        tween.TweenProperty(_alien, "rotation:x", -1.45f, 0.55).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tween.Parallel().TweenProperty(_alien, "position:y", 0.22f, 0.55);
    }

    public override void _Process(double delta)
    {
        var step = (float)delta;
        if (_steps.Count > 0)
        {
            if (_steps.Peek()(step)) _steps.Dequeue();
        }
        else if (_demo) Restart();

        _cone.Visible = !_alienDown;
        _cone.Position = _alien.Position with { Y = 0.12f };

        var move = new Vector2(Axis(Key.A, Key.D), Axis(Key.W, Key.S));
        if (move != Vector2.Zero)
        {
            var pan = move.Normalized().Rotated(-_yaw) * _camera.Size * 0.6f * step;
            _focus += new Vector3(pan.X, 0, pan.Y);
        }

        PlaceCamera();
    }

    public override void _PhysicsProcess(double delta)
    {
        // Feet follow the uneven ground.
        _soldier.Position = _soldier.Position with { Y = HeightAt(_soldier.Position) };
    }

    private float HeightAt(Vector3 at)
    {
        var query = PhysicsRayQueryParameters3D.Create(at with { Y = 5 }, at with { Y = -5 });
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
        return hit.Count > 0 ? hit["position"].AsVector3().Y : 0;
    }

    private static float Axis(Key negative, Key positive) =>
        (Input.IsPhysicalKeyPressed(positive) ? 1 : 0) - (Input.IsPhysicalKeyPressed(negative) ? 1 : 0);

    private void PlaceCamera()
    {
        var elevation = Mathf.DegToRad(Elevation);
        var away = new Vector3(Mathf.Sin(_yaw) * Mathf.Cos(elevation), Mathf.Sin(elevation), Mathf.Cos(_yaw) * Mathf.Cos(elevation));
        _camera.LookAtFromPosition(_focus + away * 30, _focus, Vector3.Up);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseMotion motion when Input.IsMouseButtonPressed(MouseButton.Right):
                _yaw -= motion.Relative.X * 0.006f;
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp }:
                _camera.Size = Math.Max(3, _camera.Size * 0.9f);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown }:
                _camera.Size = Math.Min(14, _camera.Size / 0.9f);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click:
                var from = _camera.ProjectRayOrigin(click.Position);
                if (new Plane(Vector3.Up, 0).IntersectsRay(from, _camera.ProjectRayNormal(click.Position)) is { } goal)
                {
                    _demo = false;
                    _steps.Clear();
                    WalkTo(goal);
                }

                break;
            case InputEventKey { Pressed: true, Echo: false } key:
                if (key.Keycode == Key.Escape) GetTree().ChangeSceneToFile("res://TitleScreen.tscn");
                else if (key.PhysicalKeycode == Key.Q) _yaw -= Mathf.Pi / 4;
                else if (key.PhysicalKeycode == Key.E) _yaw += Mathf.Pi / 4;
                else if (key.PhysicalKeycode == Key.R) Restart();
                else if (key.PhysicalKeycode is Key.F or Key.K)
                {
                    _demo = false;
                    _steps.Clear();
                    Fire(key.PhysicalKeycode == Key.K);
                }

                break;
        }
    }

    /// <summary>The see-through fan showing where the alien is looking (down +Z).</summary>
    private static MeshInstance3D Cone(float length, float spread)
    {
        const int Segments = 24;
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 At(int i, float distance)
        {
            var angle = -spread / 2 + spread * i / Segments;
            return new Vector3(Mathf.Sin(angle) * distance, 0, Mathf.Cos(angle) * distance);
        }

        for (int i = 0; i < Segments; i++)
            foreach (var corner in new[] { At(i, 0.5f), At(i + 1, length), At(i, length), At(i, 0.5f), At(i + 1, 0.5f), At(i + 1, length) })
                tool.AddVertex(corner);
        tool.SetMaterial(new StandardMaterial3D
        {
            AlbedoColor = new Color(0.45f, 1, 0.3f, 0.22f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        });
        return new MeshInstance3D { Mesh = tool.Commit() };
    }
}
