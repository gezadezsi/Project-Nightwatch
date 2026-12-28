using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>Placeholder soldier with a ring when selected.</summary>
public partial class UnitView : Node3D
{
    private readonly MeshInstance3D _ring;

    public UnitView(Unit unit)
    {
        Unit = unit;
        Position = MapView.ToWorld(unit.Position);
        Add(new CapsuleMesh { Radius = 0.4f, Height = 1.3f }, "2f6fd6", new Vector3(0, 0.65f, 0));
        Add(new SphereMesh { Radius = 0.3f, Height = 0.6f }, "f0c7a0", new Vector3(0, 1.55f, 0));
        _ring = Add(new TorusMesh { InnerRadius = 0.65f, OuterRadius = 0.8f }, "ffd23f", new Vector3(0, 0.08f, 0));
        _ring.Visible = false;
    }

    public Unit Unit { get; }

    public bool Selected { set => _ring.Visible = value; }

    private MeshInstance3D Add(PrimitiveMesh mesh, string color, Vector3 at)
    {
        mesh.Material = new StandardMaterial3D { AlbedoColor = new Color(color) };
        var part = new MeshInstance3D { Mesh = mesh, Position = at };
        AddChild(part);
        return part;
    }
}
