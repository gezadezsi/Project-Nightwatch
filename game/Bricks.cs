using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Nightwatch.Game;

/// <summary>Toy bricks from Kenney's Brick Kit, recoloured and scaled to the tile grid.</summary>
public static class Bricks
{
    /// <summary>Makes a 4 by 4 plate exactly one tile wide: studs half a unit apart, a brick 0.6 high.</summary>
    public const float Scale = 6.25f;
    public const float Brick = 0.6f;
    public const float Plate = 0.2f;

    private static readonly Dictionary<string, Mesh> Parts = new();
    private static readonly Dictionary<string, StandardMaterial3D> Materials = new();

    public readonly record struct Part(string Kind, string Color, Vector3 At, float Yaw = 0);

    public static StandardMaterial3D Plastic(string color)
    {
        if (!Materials.TryGetValue(color, out var material))
            Materials[color] = material = new StandardMaterial3D { AlbedoColor = new Color(color), Roughness = 0.3f };
        return material;
    }

    private static Mesh MeshOf(string kind)
    {
        if (Parts.TryGetValue(kind, out var mesh)) return mesh;
        var scene = GD.Load<PackedScene>($"res://assets/kenney/bricks/{kind}.glb").Instantiate();
        mesh = scene.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>().First().Mesh;
        scene.Free();
        return Parts[kind] = mesh;
    }

    /// <summary>Joins bricks into one mesh with a surface per colour, which keeps draw calls low.</summary>
    public static ArrayMesh Join(IEnumerable<Part> parts)
    {
        var joined = new ArrayMesh();
        foreach (var colour in parts.GroupBy(p => p.Color))
        {
            var tool = new SurfaceTool();
            foreach (var part in colour)
            {
                var basis = new Basis(Vector3.Up, Mathf.DegToRad(part.Yaw)).Scaled(Vector3.One * Scale);
                tool.AppendFrom(MeshOf(part.Kind), 0, new Transform3D(basis, part.At));
            }

            tool.SetMaterial(Plastic(colour.Key));
            tool.Commit(joined);
        }

        return joined;
    }

    public static MeshInstance3D One(string kind, string color, Vector3 at) =>
        new() { Mesh = MeshOf(kind), MaterialOverride = Plastic(color), Position = at, Scale = Vector3.One * Scale };
}

/// <summary>Loose bricks thrown up from a spot; they fall and stay where they land.</summary>
public partial class Debris : Node3D
{
    private const float Gravity = 9.8f;
    private static readonly string[] Kinds = { "brick-1x1", "brick-1x2", "plate-2x2", "plate-1x1-round" };

    private readonly List<(Node3D Node, Vector3 Start, Vector3 Speed, Vector3 Spin, float Land)> _pieces = new();
    private float _age;

    /// <param name="settled">Start with everything already on the ground.</param>
    public Debris(int count, IReadOnlyList<string> colours, float force, bool settled = false)
    {
        var random = new Random(count * 31 + (int)(force * 10));
        float Spread(float from, float to) => from + (float)random.NextDouble() * (to - from);
        for (int i = 0; i < count; i++)
        {
            var start = new Vector3(Spread(-0.3f, 0.3f), Spread(0.2f, 1.6f), Spread(-0.3f, 0.3f));
            var speed = new Vector3(Spread(-1, 1), Spread(0.6f, 2), Spread(-1, 1)) * force;
            var land = (speed.Y + Mathf.Sqrt(speed.Y * speed.Y + 2 * Gravity * start.Y)) / Gravity;
            var node = Bricks.One(Kinds[i % Kinds.Length], colours[i % colours.Count], start);
            node.Scale *= 0.6f;
            AddChild(node);
            _pieces.Add((node, start, speed, new Vector3(Spread(-9, 9), Spread(0, 6), Spread(-9, 9)), land));
        }

        _age = settled ? 10 : 0;
        Place();
    }

    public override void _Process(double delta)
    {
        _age += (float)delta;
        Place();
    }

    private void Place()
    {
        var moving = false;
        foreach (var (node, start, speed, spin, land) in _pieces)
        {
            var t = Math.Min(_age, land);
            var at = start + speed * t + new Vector3(0, -Gravity / 2 * t * t, 0);
            node.Position = at with { Y = Math.Max(0, at.Y) };
            var flying = _age < land;
            node.Rotation = flying ? spin * t : new Vector3(0, spin.Y, 0);
            moving |= flying;
        }

        SetProcess(moving);
    }
}
