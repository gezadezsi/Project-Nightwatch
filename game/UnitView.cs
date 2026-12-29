using System.Linq;
using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>A blocky toy figure, with a ring when selected.</summary>
public partial class UnitView : Node3D
{
    private const float FigureScale = 0.75f;

    private readonly MeshInstance3D _ring;
    private readonly Node3D _body = new();
    private readonly Node3D _figure;
    private readonly AnimationPlayer _animation;
    private readonly Node3D _hand;
    private Node3D? _weapon;
    private string _held = "";
    private Debris? _pieces;

    public UnitView(Unit unit)
    {
        Unit = unit;
        Position = MapView.ToWorld(unit.Position);
        AddChild(_body);

        var species = unit.Type.Id.Split('_')[0];
        var (model, size) = unit.Faction switch
        {
            Faction.Player => (new[] { "m", "r", "j", "k" }[unit.Number % 4], 1f),
            Faction.Civilian => (new[] { "b", "c", "e", "f" }[unit.Number % 4], 0.95f),
            // Each species has its own figure and size, so it can be told apart at a glance.
            _ => species switch
            {
                "carapace" => ("g", 1.2f),
                "skitter" => ("o", 0.8f),
                _ => ("h", 1f),
            },
        };
        _figure = GD.Load<PackedScene>($"res://assets/kenney/characters/character-{model}.glb").Instantiate<Node3D>();
        // The models look down +Z; a unit facing north looks down -Z.
        _figure.RotationDegrees = new Vector3(0, 180, 0);
        _figure.Scale = Vector3.One * FigureScale * size;
        _body.AddChild(_figure);
        _animation = (AnimationPlayer)_figure.FindChildren("*", "AnimationPlayer", true, false)[0];
        foreach (var clip in new[] { "idle", "walk", "holding-both" })
            _animation.GetAnimation(clip).LoopMode = Animation.LoopModeEnum.Linear;
        _hand = (Node3D)_figure.FindChild("arm-right", true, false);

        // Ranks wear a marker over their heads: leaders a silver one, commanders a golden one.
        if (unit.Type.Id.EndsWith("_leader") || unit.Type.Id.EndsWith("_commander"))
        {
            var marker = Bricks.One("plate-1x1-round", unit.Type.Id.EndsWith("_commander") ? "ffd23f" : "d8dde6", new Vector3(0, 2.3f * size, 0));
            _body.AddChild(marker);
        }

        _ring = new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 0.65f, OuterRadius = 0.8f, Material = Bricks.Plastic("ffd23f") },
            Position = new Vector3(0, 0.08f, 0),
            Visible = false,
        };
        AddChild(_ring);
        Show(unit.Facing, unit.Kneeling);
        Rest();
    }

    public Unit Unit { get; }

    public bool Selected { set => _ring.Visible = value; }

    /// <summary>Puts the weapon with this item id in the figure's hand; empty takes it away.</summary>
    public void Hold(string item)
    {
        if (item == _held) return;
        _held = item;
        _weapon?.QueueFree();
        _weapon = null;
        if (item.Length > 0)
        {
            var model = item switch { "pistol" => "b", "laser_pistol" or "plasma_pistol" => "f", "rifle" => "d", _ => "a" };
            _weapon = GD.Load<PackedScene>($"res://assets/kenney/blasters/blaster-{model}.glb").Instantiate<Node3D>();
            _weapon.Position = new Vector3(-0.1f, -1.0f, 0.1f);
            _weapon.RotationDegrees = new Vector3(90, 0, 0);
            _weapon.Scale = Vector3.One * 2.2f;
            foreach (var part in _weapon.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>())
                part.MaterialOverride = Bricks.Plastic("2b2f3a");
            _hand.AddChild(_weapon);
        }

        if (Unit.Active) Rest();
    }

    public void Walk() => Play("walk");

    public void Rest() => Play(_held.Length > 0 ? "holding-both" : "idle");

    public void Shoot()
    {
        _animation.Stop();
        _animation.Play("holding-both-shoot");
        if (_held.Length > 0) _animation.Queue("holding-both");
    }

    /// <summary>Lays the figure down. A killed alien falls apart into loose bricks.</summary>
    /// <param name="settled">It happened earlier, so there is nothing to watch.</param>
    public void Die(bool settled = false)
    {
        _ring.Visible = false;
        if (Unit.Faction == Faction.Alien && !Unit.Alive)
        {
            _figure.Visible = false;
            string[] colours = Unit.Type.Id.Split('_')[0] switch
            {
                "carapace" => new[] { "8a8fa8", "d33b52", "4d5268" },
                "skitter" => new[] { "1f9e78", "7a4326", "a8a0c0" },
                _ => new[] { "8a8fa8", "8b4fd0", "4d5268" },
            };
            _pieces = new Debris(30, colours, 2.2f, settled);
            _body.AddChild(_pieces);
            return;
        }

        _animation.Play("die");
        if (settled) _animation.Seek(_animation.CurrentAnimationLength, true);
    }

    /// <summary>Gets a unit that came round back on its feet.</summary>
    public void Rise()
    {
        _pieces?.QueueFree();
        _pieces = null;
        _figure.Visible = true;
        Rest();
    }

    public void Show(Facing facing, bool kneeling)
    {
        _body.Rotation = new Vector3(0, -(int)facing * Mathf.Pi / 4, 0);
        _body.Scale = new Vector3(1, kneeling ? 0.7f : 1, 1);
    }

    private void Play(string clip)
    {
        if (_animation.CurrentAnimation != clip) _animation.Play(clip, 0.15);
    }
}
