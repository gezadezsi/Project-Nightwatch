using System.Collections.Generic;
using Godot;

namespace Nightwatch.Game;

/// <summary>Loads the models and surfaces made by tools/art/models.py.</summary>
public static class Models
{
    private static readonly Dictionary<string, PackedScene> Scenes = new();

    public static bool Has(string name) => ResourceLoader.Exists($"res://assets/military/{name}.glb");

    public static Node3D New(string name)
    {
        if (!Scenes.TryGetValue(name, out var scene))
            Scenes[name] = scene = GD.Load<PackedScene>($"res://assets/military/{name}.glb");
        return scene.Instantiate<Node3D>();
    }

    /// <summary>A surface painted from above and from the sides, so neighbouring tiles join without a seam.</summary>
    public static StandardMaterial3D Surface(string name, float metres, float roughness = 0.95f) => new()
    {
        AlbedoTexture = GD.Load<Texture2D>($"res://assets/military/surf_{name}.jpg"),
        Uv1Triplanar = true,
        Uv1WorldTriplanar = true,
        Uv1Scale = Vector3.One / metres,
        Roughness = roughness,
    };

    public static StandardMaterial3D Plain(string colour, float roughness = 0.9f) =>
        new() { AlbedoColor = new Color(colour), Roughness = roughness };
}
