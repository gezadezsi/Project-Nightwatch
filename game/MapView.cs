using System.Collections.Generic;
using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>Draws the tile map as a toy brick model, one node per level.</summary>
public partial class MapView : Node3D
{
    public const float TileSize = 2f;
    public const float LevelHeight = 2.4f;

    private readonly List<Node3D> _levels = new();
    private readonly Dictionary<(string, int), ArrayMesh> _meshes = new();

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
                        hidden.AddChild(Bricks.One("plate-4x4", "05070f", ToWorld(p) + new Vector3(0, -Bricks.Plate, 0)));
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
        // Neighbouring tiles differ a little, which shows the grid.
        var variant = (Mathf.RoundToInt(at.X / TileSize) + Mathf.RoundToInt(at.Z / TileSize)) & 1;
        if (!_meshes.TryGetValue((id, variant), out var mesh))
            _meshes[(id, variant)] = mesh = Bricks.Join(Tile(id, variant));
        parent.AddChild(new MeshInstance3D { Mesh = mesh, Position = at });
    }

    /// <summary>The bricks of one tile, around its middle with the walking surface at height 0.</summary>
    private static IEnumerable<Bricks.Part> Tile(string id, int variant)
    {
        var ground = id switch
        {
            "rough" or "tree" => variant == 0 ? "4f8a34" : "487f2f",
            "brush" => variant == 0 ? "2e7a38" : "296f32",
            "floor" or "door" or "landing" or "stairs" or "rubble" => variant == 0 ? "c99a62" : "bd8e57",
            "lift" => "4f77b5",
            "deck" => variant == 0 ? "59688c" : "505f82",
            "water" => variant == 0 ? "1f6fc4" : "1b66b8",
            "pavement" => variant == 0 ? "8d9099" : "83868f",
            _ => variant == 0 ? "878a94" : "7e818b",
        };
        yield return new Bricks.Part("plate-4x4", ground, new Vector3(0, -Bricks.Plate, 0));

        switch (id)
        {
            case "wall":
                foreach (var part in Block(3, "b33a2a", "8f2c20", "d8d2c2")) yield return part;
                break;
            case "hull":
                foreach (var part in Block(2, "7d93bd", "677ba6", "59688c")) yield return part;
                break;
            case "tree":
                for (int i = 0; i < 2; i++)
                    yield return new Bricks.Part("brick-2x2", "7a4a26", new Vector3(0, i * Bricks.Brick, 0));
                // Two layers of leaves, the upper one smaller.
                foreach (var x in new[] { -0.5f, 0.5f })
                    foreach (var z in new[] { -0.5f, 0.5f })
                        yield return new Bricks.Part("brick-2x2", "1f7a3d", new Vector3(x * 0.9f, 1.2f, z * 0.9f));
                yield return new Bricks.Part("brick-2x2", "2c9a4c", new Vector3(0, 1.8f, 0));
                break;
            case "door":
                yield return new Bricks.Part("plate-2x2", "8a4b22", new Vector3(-0.4f, 0, 0));
                yield return new Bricks.Part("plate-2x2", "8a4b22", new Vector3(0.4f, 0, 0));
                break;
            case "rubble":
                yield return new Bricks.Part("brick-1x2", "9b968a", new Vector3(-0.4f, 0, 0.3f), 25);
                yield return new Bricks.Part("brick-1x1", "c8412f", new Vector3(0.45f, 0, -0.35f), 50);
                yield return new Bricks.Part("plate-2x2", "d8d2c2", new Vector3(0.3f, 0, 0.45f), 70);
                yield return new Bricks.Part("plate-1x1-round", "9b968a", new Vector3(-0.35f, 0, -0.5f));
                break;
            case "brush":
                yield return new Bricks.Part("brick-1x1", "1f7a3d", new Vector3(0.25f, 0, -0.25f));
                yield return new Bricks.Part("brick-1x1", "1f7a3d", new Vector3(0.75f, 0, -0.25f));
                yield return new Bricks.Part("brick-1x1", "2c9a4c", new Vector3(0.5f, Bricks.Brick, -0.25f));
                yield return new Bricks.Part("plate-1x1-round", variant == 0 ? "ffd21f" : "e8405a", new Vector3(-0.5f, 0, 0.5f));
                break;
            case "stairs":
                for (int step = 0; step < 4; step++)
                    for (int brick = 0; brick <= step; brick++)
                        yield return new Bricks.Part("brick-2x2", "8a6a43", new Vector3(0, brick * Bricks.Brick, TileSize * (0.375f - step * 0.25f)));
                break;
        }
    }

    /// <summary>A solid tile: rows of long bricks, turned every other row, capped with two plates.</summary>
    /// <remarks>Every other row is a shade darker, so the courses can be told apart.</remarks>
    private static IEnumerable<Bricks.Part> Block(int rows, string colour, string darker, string cap)
    {
        for (int row = 0; row < rows; row++)
            foreach (var side in new[] { -0.5f, 0.5f })
                yield return row % 2 == 0
                    ? new Bricks.Part("brick-2x4", darker, new Vector3(0, row * Bricks.Brick, side))
                    : new Bricks.Part("brick-2x4", colour, new Vector3(side, row * Bricks.Brick, 0), 90);
        for (int plate = 0; plate < 2; plate++)
            yield return new Bricks.Part("plate-4x4", cap, new Vector3(0, rows * Bricks.Brick + plate * Bricks.Plate, 0));
    }
}
