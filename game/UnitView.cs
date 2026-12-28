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
        // Each species has its own shape, so it can be told apart at a glance.
        switch (unit.Faction == Faction.Player ? "" : unit.Type.Id.Split('_')[0])
        {
            case "carapace":
                Add(new BoxMesh { Size = new Vector3(1.0f, 1.25f, 0.8f) }, "8c2f2f", new Vector3(0, 0.65f, 0));
                Add(new SphereMesh { Radius = 0.34f, Height = 0.68f }, "c9a36b", new Vector3(0, 1.5f, -0.1f));
                break;
            case "skitter":
                Add(new SphereMesh { Radius = 0.55f, Height = 0.7f }, "d9772b", new Vector3(0, 0.45f, 0));
                Add(new SphereMesh { Radius = 0.25f, Height = 0.5f }, "3a1f12", new Vector3(0, 0.6f, -0.55f));
                for (int leg = 0; leg < 4; leg++)
                    Add(new BoxMesh { Size = new Vector3(0.12f, 0.55f, 0.12f) }, "3a1f12",
                        new Vector3(leg < 2 ? -0.55f : 0.55f, 0.28f, leg % 2 == 0 ? -0.4f : 0.4f));
                break;
            case "civilian":
                Add(new CapsuleMesh { Radius = 0.34f, Height = 1.2f }, "d9d5c4", new Vector3(0, 0.6f, 0));
                Add(new SphereMesh { Radius = 0.28f, Height = 0.56f }, "f0c7a0", new Vector3(0, 1.4f, 0));
                break;
            default:
                Add(new CapsuleMesh { Radius = 0.4f, Height = 1.3f }, alien ? "8a3fa8" : "2f6fd6", new Vector3(0, 0.65f, 0));
                Add(new SphereMesh { Radius = alien ? 0.42f : 0.3f, Height = alien ? 0.84f : 0.6f }, alien ? "9fe0a0" : "f0c7a0", new Vector3(0, 1.55f, 0));
                break;
        }

        // Ranks wear a marker over their heads: leaders a silver one, commanders a golden one.
        if (unit.Type.Id.EndsWith("_leader") || unit.Type.Id.EndsWith("_commander"))
            Add(new CylinderMesh { TopRadius = 0, BottomRadius = 0.2f, Height = 0.35f },
                unit.Type.Id.EndsWith("_commander") ? "ffd23f" : "d8dde6", new Vector3(0, 2.2f, 0));

        // The barrel shows where the unit is looking.
        if (unit.Type.Weapon.Length > 0)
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
