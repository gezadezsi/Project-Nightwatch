using System.Collections.Generic;
using System.Linq;
using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>Draws the tile map, one node per level.</summary>
public partial class MapView : Node3D
{
    public const float TileSize = 2f;
    public const float LevelHeight = 2.4f;

    private readonly List<Node3D> _levels = new();
    private readonly Dictionary<string, StandardMaterial3D> _materials = new();

    private readonly Dictionary<Position, (Node3D Tile, Node3D? Hidden)> _tiles = new();
    private readonly Dictionary<Position, List<MeshInstance3D>> _meshes = new();
    private StandardMaterial3D? _shade;

    public static Vector3 ToWorld(Position p) =>
        new(p.X * TileSize, p.Level * LevelHeight, p.Y * TileSize);

    public void Build(BattleMap map)
    {
        var dark = Models.Plain("0b0d08", 1);
        dark.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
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

                    // Unexplored ground stays dark.
                    Node3D? hidden = null;
                    if (level == 0)
                    {
                        hidden = new MeshInstance3D
                        {
                            Mesh = new BoxMesh { Size = new Vector3(TileSize, 0.2f, TileSize), Material = dark },
                            Position = ToWorld(p) + new Vector3(0, -0.1f, 0),
                        };
                        node.AddChild(hidden);
                    }

                    _tiles[p] = (tile, hidden);
                    AddTile(p, map[p].Id);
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

        AddTile(p, id);
    }

    /// <summary>Unexplored tiles are dark, explored ones out of sight are shaded.</summary>
    public void ShowFog(IReadOnlySet<Position> visible, IReadOnlySet<Position> explored)
    {
        _shade ??= new StandardMaterial3D
        {
            AlbedoColor = new Color(0.01f, 0.02f, 0.05f, 0.55f),
            Grow = true,
            GrowAmount = 0.004f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };

        foreach (var (position, (tile, hidden)) in _tiles)
        {
            var known = explored.Contains(position);
            tile.Visible = known;
            if (hidden is not null) hidden.Visible = !known;
            var overlay = visible.Contains(position) ? null : _shade;
            foreach (var mesh in _meshes[position]) mesh.MaterialOverlay = overlay;
        }
    }

    private void AddTile(Position p, string id)
    {
        var parent = _tiles[p].Tile;
        var at = ToWorld(p);
        // The same tile always gets the same scatter, whatever changes around it.
        var random = new RandomNumberGenerator { Seed = (ulong)(p.X * 7919 + p.Y * 104729 + p.Level * 31 + 1) };

        var ground = id switch
        {
            "rough" or "brush" or "tree" => "grass",
            "rubble" => "soil",
            "floor" or "door" or "landing" or "stairs" => "planks",
            "deck" or "lift" or "hull" => "deck",
            "water" => "water",
            "pavement" => "pavement",
            _ => "concrete",
        };
        var sunk = id == "water" ? 0.14f : 0;
        Box(parent, ground, new Vector3(TileSize, 0.2f, TileSize), at + new Vector3(0, -0.1f - sunk, 0));

        switch (id)
        {
            case "rough":
                for (int i = random.RandiRange(1, 5); i > 0; i--) Prop(parent, "tuft", at + Spot(random, 0.9f), random);
                if (random.Randf() < 0.07f) Prop(parent, "stone", at, random);
                break;
            case "brush":
                Prop(parent, "brush", at, random);
                break;
            case "tree":
                Prop(parent, random.Randf() < 0.5f ? "pine" : "pine_small", at + Spot(random, 0.2f), random);
                for (int i = 0; i < 3; i++) Prop(parent, "tuft", at + Spot(random, 0.9f), random);
                break;
            case "rubble":
                Prop(parent, "rubble", at, random);
                break;
            case "wall":
                Box(parent, "brick", new Vector3(TileSize, 2.05f, TileSize), at + new Vector3(0, 1.025f, 0));
                Box(parent, "concrete", new Vector3(TileSize, 0.14f, TileSize), at + new Vector3(0, 2.12f, 0));
                break;
            case "hull":
                Box(parent, "hull", new Vector3(TileSize, 1.7f, TileSize), at + new Vector3(0, 0.85f, 0));
                Box(parent, "deck", new Vector3(TileSize * 0.8f, 0.2f, TileSize * 0.8f), at + new Vector3(0, 1.8f, 0));
                break;
            case "door":
                // Two posts and a sill, so the doorway reads from any side.
                Box(parent, "#4a3220", new Vector3(TileSize - 0.2f, 0.06f, TileSize - 0.2f), at + new Vector3(0, 0.03f, 0));
                foreach (var side in new[] { -1f, 1f })
                    Box(parent, "#6e4a2a", new Vector3(0.14f, 1.9f, 0.14f), at + new Vector3(side * 0.9f, 0.95f, side * 0.9f));
                break;
            case "lift":
                Box(parent, "#c7a53a", new Vector3(TileSize - 0.3f, 0.04f, TileSize - 0.3f), at + new Vector3(0, 0.02f, 0));
                Box(parent, "deck", new Vector3(TileSize - 0.55f, 0.06f, TileSize - 0.55f), at + new Vector3(0, 0.03f, 0));
                break;
            case "stairs":
                for (int step = 0; step < 6; step++)
                {
                    float rise = (step + 1) * LevelHeight / 7;
                    Box(parent, "planks", new Vector3(TileSize * 0.6f, rise, TileSize / 6), at + new Vector3(0, rise / 2, TileSize * (5f / 12 - step / 6f)));
                }

                break;
        }

        _meshes[p] = parent.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>().ToList();
    }

    private static Vector3 Spot(RandomNumberGenerator random, float reach) =>
        new(random.RandfRange(-reach, reach), 0, random.RandfRange(-reach, reach));

    private static void Prop(Node3D parent, string name, Vector3 at, RandomNumberGenerator random)
    {
        var prop = Models.New(name);
        prop.Position = at;
        prop.Rotation = new Vector3(0, random.RandfRange(0, Mathf.Tau), 0);
        parent.AddChild(prop);
    }

    /// <summary>A box in a named surface, or in one colour when the name starts with #.</summary>
    private void Box(Node3D parent, string surface, Vector3 size, Vector3 at)
    {
        if (!_materials.TryGetValue(surface, out var material))
            _materials[surface] = material = surface switch
            {
                _ when surface.StartsWith('#') => Models.Plain(surface),
                "grass" => Models.Surface(surface, 11),
                "soil" or "concrete" => Models.Surface(surface, 7),
                "brick" => Models.Surface(surface, 2.4f),
                "pavement" => Models.Surface(surface, 4),
                "hull" => Models.Surface(surface, 4, 0.45f),
                "water" => Models.Surface(surface, 6, 0.15f),
                _ => Models.Surface(surface, 2),
            };

        parent.AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = size, Material = material },
            Position = at,
        });
    }
}
