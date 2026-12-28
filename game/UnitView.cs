using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>Placeholder soldier with a ring when selected.</summary>
public partial class UnitView : Node3D
{
    private readonly MeshInstance3D _ring;
    private readonly Node3D _body = new();

    public UnitView(Unit unit)
    {
        Unit = unit;
        Position = MapView.ToWorld(unit.Position);
        var alien = unit.Faction == Faction.Alien;
        AddChild(_body);
        Add(new CapsuleMesh { Radius = 0.4f, Height = 1.3f }, alien ? "8a3fa8" : "2f6fd6", new Vector3(0, 0.65f, 0));
        Add(new SphereMesh { Radius = alien ? 0.42f : 0.3f, Height = alien ? 0.84f : 0.6f }, alien ? "9fe0a0" : "f0c7a0", new Vector3(0, 1.55f, 0));
        // The barrel shows where the unit is looking.
        Add(new BoxMesh { Size = new Vector3(0.14f, 0.14f, 0.9f) }, "20242c", new Vector3(0.3f, 0.95f, -0.45f));
        _ring = Add(new TorusMesh { InnerRadius = 0.65f, OuterRadius = 0.8f }, "ffd23f", new Vector3(0, 0.08f, 0));
        _body.RemoveChild(_ring);
        AddChild(_ring);
        _ring.Visible = false;
        Show(unit.Facing, unit.Kneeling);
    }

    public Unit Unit { get; }

    public bool Selected { set => _ring.Visible = value; }

    /// <summary>Lays the body down.</summary>
    public void Die()
    {
        _ring.Visible = false;
        var tween = CreateTween();
        tween.TweenProperty(_body, "rotation:x", -Mathf.Pi / 2, 0.3);
        tween.Parallel().TweenProperty(_body, "position:y", 0.4f, 0.3);
    }

    /// <summary>Gets a unit that came round back on its feet.</summary>
    public void Rise()
    {
        _body.Position = Vector3.Zero;
        Show(Unit.Facing, Unit.Kneeling);
    }

    public void Show(Facing facing, bool kneeling)
    {
        _body.Rotation = new Vector3(0, -(int)facing * Mathf.Pi / 4, 0);
        _body.Scale = new Vector3(1, kneeling ? 0.65f : 1, 1);
    }

    private MeshInstance3D Add(PrimitiveMesh mesh, string color, Vector3 at)
    {
        mesh.Material = new StandardMaterial3D { AlbedoColor = new Color(color) };
        var part = new MeshInstance3D { Mesh = mesh, Position = at };
        _body.AddChild(part);
        return part;
    }
}
