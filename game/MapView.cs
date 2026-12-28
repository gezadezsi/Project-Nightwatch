using System.Collections.Generic;
using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>Draws the tile map with placeholder shapes, one node per level.</summary>
public partial class MapView : Node3D
{
    public const float TileSize = 2f;
    public const float LevelHeight = 2.4f;

    private readonly List<Node3D> _levels = new();
    private readonly Dictionary<string, StandardMaterial3D> _materials = new();

    public static Vector3 ToWorld(Position p) =>
        new(p.X * TileSize, p.Level * LevelHeight, p.Y * TileSize);

    public void Build(BattleMap map)
    {
        for (int level = 0; level < map.Levels; level++)
        {
            var node = new Node3D { Name = $"Level{level}" };
            AddChild(node);
            _levels.Add(node);

            for (int y = 0; y < map.Depth; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    var p = new Position(x, y, level);
                    AddTile(node, map[p].Id, ToWorld(p));
                }
        }
    }

    /// <summary>Hides every level above the given one.</summary>
    public void ShowUpTo(int level)
    {
        for (int i = 0; i < _levels.Count; i++)
            _levels[i].Visible = i <= level;
    }

    private void AddTile(Node3D parent, string id, Vector3 at)
    {
        if (id == "air") return;

        var (ground, height) = id switch
        {
            "rough" => ("7d8a45", 0.2f),
            "brush" => ("3f7d3a", 0.2f),
            "floor" or "door" or "landing" or "stairs" => ("a98f6b", 0.2f),
            "lift" => ("5a6e8c", 0.2f),
            _ => ("8d8f99", 0.2f),
        };

        // A small gap between tiles shows the grid.
        Box(parent, ground, new Vector3(TileSize - 0.05f, height, TileSize - 0.05f), at + new Vector3(0, -height / 2, 0));

        switch (id)
        {
            case "wall":
                Box(parent, "c9c3b4", new Vector3(TileSize, LevelHeight - 0.2f, TileSize), at + new Vector3(0, (LevelHeight - 0.2f) / 2, 0));
                break;
            case "door":
                Box(parent, "8a5a2b", new Vector3(TileSize - 0.3f, 0.12f, TileSize - 0.3f), at + new Vector3(0, 0.02f, 0));
                break;
            case "brush":
                Box(parent, "2f6b30", new Vector3(0.7f, 0.5f, 0.7f), at + new Vector3(0.3f, 0.25f, -0.3f));
                break;
            case "stairs":
                for (int step = 0; step < 4; step++)
                {
                    float rise = (step + 1) * LevelHeight / 5;
                    Box(parent, "6f5a3e", new Vector3(TileSize * 0.6f, rise, TileSize / 4), at + new Vector3(0, rise / 2, TileSize * (0.375f - step * 0.25f)));
                }
                break;
        }
    }

    private void Box(Node3D parent, string color, Vector3 size, Vector3 at)
    {
        if (!_materials.TryGetValue(color, out var material))
            _materials[color] = material = new StandardMaterial3D { AlbedoColor = new Color(color), Roughness = 0.9f };

        parent.AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = size, Material = material },
            Position = at,
        });
    }
}
