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

    private readonly Dictionary<Position, (Node3D Tile, Node3D? Hidden)> _tiles = new();
    private StandardMaterial3D? _shade;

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
                    if (map[p].Id == "air") continue;

                    var tile = new Node3D();
                    node.AddChild(tile);
                    AddTile(tile, map[p].Id, ToWorld(p));

                    // Unexplored ground stays black.
                    Node3D? hidden = null;
                    if (level == 0)
                    {
                        hidden = new Node3D();
                        node.AddChild(hidden);
                        Box(hidden, "05070f", new Vector3(TileSize - 0.05f, 0.2f, TileSize - 0.05f), ToWorld(p) + new Vector3(0, -0.1f, 0));
                    }

                    _tiles[p] = (tile, hidden);
                }
        }
    }

    /// <summary>Hides every level above the given one.</summary>
    public void ShowUpTo(int level)
    {
        for (int i = 0; i < _levels.Count; i++)
            _levels[i].Visible = i <= level;
    }

    /// <summary>Redraws a tile that has changed.</summary>
    public void Replace(Position p, string id)
    {
        if (!_tiles.TryGetValue(p, out var entry)) return;
        foreach (var child in entry.Tile.GetChildren())
        {
            entry.Tile.RemoveChild(child);
            child.QueueFree();
        }

        AddTile(entry.Tile, id, ToWorld(p));
    }

    /// <summary>Unexplored tiles are black, explored ones out of sight are shaded.</summary>
    public void ShowFog(IReadOnlySet<Position> visible, IReadOnlySet<Position> explored)
    {
        _shade ??= new StandardMaterial3D
        {
            AlbedoColor = new Color(0, 0, 0.05f, 0.55f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };

        foreach (var (position, (tile, hidden)) in _tiles)
        {
            var known = explored.Contains(position);
            tile.Visible = known;
            if (hidden is not null) hidden.Visible = !known;
            foreach (var child in tile.GetChildren())
                if (child is MeshInstance3D mesh)
                    mesh.MaterialOverlay = visible.Contains(position) ? null : _shade;
        }
    }

    private void AddTile(Node3D parent, string id, Vector3 at)
    {
        var (ground, height) = id switch
        {
            "rough" => ("7d8a45", 0.2f),
            "brush" => ("3f7d3a", 0.2f),
            "floor" or "door" or "landing" or "stairs" or "rubble" => ("a98f6b", 0.2f),
            "lift" => ("5a6e8c", 0.2f),
            "deck" => ("566480", 0.2f),
            "water" => ("2c5f8a", 0.2f),
            "tree" => ("7d8a45", 0.2f),
            "pavement" => ("77797f", 0.2f),
            _ => ("8d8f99", 0.2f),
        };

        // A small gap between tiles shows the grid.
        Box(parent, ground, new Vector3(TileSize - 0.05f, height, TileSize - 0.05f), at + new Vector3(0, -height / 2, 0));

        switch (id)
        {
            case "wall":
                Box(parent, "c9c3b4", new Vector3(TileSize, LevelHeight - 0.2f, TileSize), at + new Vector3(0, (LevelHeight - 0.2f) / 2, 0));
                break;
            case "hull":
                Box(parent, "6f86a8", new Vector3(TileSize, LevelHeight - 0.5f, TileSize), at + new Vector3(0, (LevelHeight - 0.5f) / 2, 0));
                break;
            case "tree":
                Box(parent, "6a4a2c", new Vector3(0.4f, 1.0f, 0.4f), at + new Vector3(0, 0.5f, 0));
                Box(parent, "2e5e2b", new Vector3(1.5f, 1.1f, 1.5f), at + new Vector3(0, 1.45f, 0));
                break;
            case "door":
                Box(parent, "8a5a2b", new Vector3(TileSize - 0.3f, 0.12f, TileSize - 0.3f), at + new Vector3(0, 0.02f, 0));
                break;
            case "rubble":
                Box(parent, "8f897c", new Vector3(0.6f, 0.35f, 0.5f), at + new Vector3(-0.4f, 0.17f, 0.3f));
                Box(parent, "a39d8f", new Vector3(0.45f, 0.25f, 0.45f), at + new Vector3(0.45f, 0.12f, -0.35f));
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
