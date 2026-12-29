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

    private static readonly string[] Grounds = ["grass", "soil", "road", "concrete", "planks", "deck", "water"];
    private const int Fine = 4;

    private readonly List<Node3D> _levels = new();
    private readonly Dictionary<string, StandardMaterial3D> _materials = new();

    private readonly Dictionary<Position, Node3D> _tiles = new();
    private readonly Dictionary<Position, List<MeshInstance3D>> _meshes = new();
    private readonly List<Ground> _grounds = new();

    /// <summary>One level's floor: what lies where, and what has been seen of it.</summary>
    private sealed record Ground(ShaderMaterial Material, Image Splat, ImageTexture SplatTexture, Image Fog, ImageTexture FogTexture);
    private BattleMap _map = null!;
    // What stands on each square now, which may differ from the map once something is broken.
    private readonly Dictionary<Position, string> _ids = new();
    private StandardMaterial3D? _shade;
    // Walls that can be cut down to show what is behind them, by tile.
    private readonly Dictionary<Position, List<Cut>> _cuts = new();
    private (int X, int Z) _view = (1, 1);

    /// <summary>One stretch of wall in two heights; it is low while the floor behind it would be hidden.</summary>
    private sealed record Cut(Node3D Full, Node3D Low, bool AlongX, int Toward);

    public static Vector3 ToWorld(Position p) =>
        new(p.X * TileSize, p.Level * LevelHeight, p.Y * TileSize);

    public void Build(BattleMap map)
    {
        _map = map;
        for (int level = 0; level < map.Levels; level++)
        {
            var node = new Node3D { Name = $"Level{level}" };
            AddChild(node);
            _levels.Add(node);

            for (int y = 0; y < map.Depth; y++)
                for (int x = 0; x < map.Width; x++)
                    if (map[new Position(x, y, level)].Id is var id && id != "air")
                        _ids[new Position(x, y, level)] = id;

            var ground = NewGround(map, level);
            _grounds.Add(ground);
            var floor = new BoxMesh { Size = new Vector3(TileSize, 0.2f, TileSize), Material = ground.Material };
            for (int y = 0; y < map.Depth; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    var p = new Position(x, y, level);
                    if (!_ids.TryGetValue(p, out var id)) continue;

                    PaintGround(p);
                    var sunk = id == "water" ? 0.14f : 0;
                    node.AddChild(new MeshInstance3D { Mesh = floor, Position = ToWorld(p) + new Vector3(0, -0.1f - sunk, 0) });
                    var tile = new Node3D();
                    node.AddChild(tile);
                    _tiles[p] = tile;
                    AddTile(p, id);
                }

            ground.SplatTexture.Update(ground.Splat);
        }
    }

    /// <summary>Hides every level above the given one.</summary>
    public void ShowUpTo(int level)
    {
        for (int i = 0; i < _levels.Count; i++)
            _levels[i].Visible = i <= level;
    }

    /// <summary>Whether a doorway stands where a figure is heading.</summary>
    public bool IsDoor(Vector3 at) =>
        _ids.GetValueOrDefault(new Position(Mathf.RoundToInt(at.X / TileSize), Mathf.RoundToInt(at.Z / TileSize), Mathf.RoundToInt(at.Y / LevelHeight))) == "door";

    /// <summary>Redraws a tile that has changed.</summary>
    public void Replace(Position p, string id)
    {
        if (!_tiles.ContainsKey(p)) return;
        _ids[p] = id;
        // Neighbouring walls take their floor from what is beside them.
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                if (_ids.ContainsKey(new Position(p.X + dx, p.Y + dy, p.Level)))
                    PaintGround(new Position(p.X + dx, p.Y + dy, p.Level));
        var ground = _grounds[p.Level];
        ground.SplatTexture.Update(ground.Splat);

        Redraw(p);
        // Walls and doorways join up with what stands next to them.
        foreach (var (dx, dy) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
        {
            var beside = new Position(p.X + dx, p.Y + dy, p.Level);
            if (_ids.GetValueOrDefault(beside) is "wall" or "door") Redraw(beside);
        }
    }

    private void Redraw(Position p)
    {
        var tile = _tiles[p];
        var overlay = _meshes[p].FirstOrDefault()?.MaterialOverlay;
        foreach (var child in tile.GetChildren())
        {
            tile.RemoveChild(child);
            child.QueueFree();
        }

        _cuts.Remove(p);
        AddTile(p, _ids[p]);
        foreach (var mesh in _meshes[p]) mesh.MaterialOverlay = overlay;
    }

    /// <summary>Given the direction towards the camera, lowers the walls that stand between it and a room.</summary>
    public void Face(Vector3 back)
    {
        var view = (Mathf.Abs(back.X) < 0.2f ? 0 : Mathf.Sign(back.X), Mathf.Abs(back.Z) < 0.2f ? 0 : Mathf.Sign(back.Z));
        if (view == _view) return;
        _view = view;
        foreach (var (p, cuts) in _cuts)
            foreach (var cut in cuts)
                Apply(p, cut);
    }

    private bool IsRoom(Position p) => _ids.TryGetValue(p, out var id) && GroundOf(id) is 4 or 5;

    private void Apply(Position p, Cut cut)
    {
        // The square on the far side of this stretch, seen from the camera.
        var far = cut.AlongX
            ? new Position(p.X + cut.Toward, p.Y - _view.Z, p.Level)
            : new Position(p.X - _view.X, p.Y + cut.Toward, p.Level);
        var low = (cut.AlongX ? _view.Z : _view.X) != 0 && IsRoom(far);
        cut.Low.Visible = low;
        cut.Full.Visible = !low;
    }

    private bool Joins(Position p, int dx, int dy) => _ids.GetValueOrDefault(new Position(p.X + dx, p.Y + dy, p.Level)) is "wall" or "door";

    /// <summary>A thin wall that follows its neighbours. It still fills the whole square in the rules.</summary>
    private void Wall(Node3D parent, Position p, Vector3 at, RandomNumberGenerator random)
    {
        var alongX = Joins(p, -1, 0) || Joins(p, 1, 0);
        var alongY = Joins(p, 0, -1) || Joins(p, 0, 1);
        var cuts = _cuts[p] = new List<Cut>();

        void Stretch(Vector3 offset, bool x, int toward, float length, string full)
        {
            var tall = Put(parent, full, at + offset, x ? 0 : Mathf.Pi / 2);
            var low = Put(parent, "wall_low", at + offset, x ? 0 : Mathf.Pi / 2);
            tall.Scale = low.Scale = new Vector3(length, 1, 1);
            var cut = new Cut(tall, low, x, toward);
            cuts.Add(cut);
            Apply(p, cut);
        }

        if (!alongX && !alongY)
        {
            // Standing alone: two stubs crossed, so that it still reads as filling the square.
            Put(parent, "wall", at, 0).Scale = new Vector3(0.9f, 1, 1);
            Put(parent, "wall", at, Mathf.Pi / 2).Scale = new Vector3(0.9f, 1, 1);
            Put(parent, "post", at, 0);
            Put(parent, "debris", at + new Vector3(0.45f, 0, 0.45f), random.RandfRange(0, Mathf.Tau)).Scale = Vector3.One * 0.55f;
        }
        else if (alongX && alongY)
        {
            var tallest = false;
            foreach (var (dx, dy) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
                if (Joins(p, dx, dy))
                {
                    Stretch(new Vector3(dx, 0, dy) * TileSize / 4, dy == 0, dy == 0 ? dx : dy, 0.5f, "wall");
                    tallest |= cuts[^1].Full.Visible;
                }

            Put(parent, "post", at, 0).Scale = new Vector3(1, tallest ? 0.93f : 0.42f, 1);
        }
        else
        {
            Stretch(Vector3.Zero, alongX, 0, 1, random.Randf() < 0.18f ? "wall_window" : "wall");
            Furnish(parent, p, at, alongX, random);
        }
    }

    /// <summary>
    /// Furniture stands inside the wall's own square, between the thin wall and the room, where nobody can walk.
    /// </summary>
    private void Furnish(Node3D parent, Position p, Vector3 at, bool alongX, RandomNumberGenerator random)
    {
        var side = new[] { -1, 1 }.FirstOrDefault(s => IsRoom(alongX ? new Position(p.X, p.Y + s, p.Level) : new Position(p.X + s, p.Y, p.Level)));
        if (side == 0)
        {
            if (random.Randf() < 0.12f)
                Put(parent, "debris", at + (alongX ? new Vector3(0, 0, 0.5f) : new Vector3(0.5f, 0, 0)), random.RandfRange(0, Mathf.Tau)).Scale = Vector3.One * 0.5f;
            return;
        }

        var inward = alongX ? new Vector3(0, 0, side) : new Vector3(side, 0, 0);
        // The back of each piece is its far side, so turn that to the wall.
        var yaw = alongX ? (side > 0 ? Mathf.Pi : 0) : (side > 0 ? -Mathf.Pi / 2 : Mathf.Pi / 2);
        switch (random.RandiRange(0, 11))
        {
            case 0:
                Put(parent, "shelf", at + inward * 0.46f, yaw);
                break;
            case 1:
                Put(parent, "table", at + inward * 0.62f, yaw).Scale = Vector3.One * 0.85f;
                break;
            case 2:
                Put(parent, "barrel", at + inward * 0.6f, 0).Scale = Vector3.One * 0.9f;
                break;
            case 3:
                Put(parent, "crates", at + inward * 0.55f - (alongX ? new Vector3(0.25f, 0, 0) : new Vector3(0, 0, -0.25f)), yaw).Scale = Vector3.One * 0.6f;
                break;
            case 4:
                Put(parent, "chair", at + inward * 0.55f, yaw);
                break;
        }
    }

    private static Node3D Put(Node3D parent, string name, Vector3 at, float yaw)
    {
        var node = Models.New(name);
        node.Position = at;
        node.Rotation = new Vector3(0, yaw, 0);
        parent.AddChild(node);
        return node;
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

        foreach (var (position, tile) in _tiles)
        {
            var known = explored.Contains(position);
            tile.Visible = known;
            var seen = visible.Contains(position);
            _grounds[position.Level].Fog.SetPixel(position.X, position.Y, new Color(known ? 1 : 0, seen ? 1 : 0, 0));
            foreach (var mesh in _meshes[position]) mesh.MaterialOverlay = seen ? null : _shade;
        }

        foreach (var ground in _grounds) ground.FogTexture.Update(ground.Fog);
    }

    private Ground NewGround(BattleMap map, int level)
    {
        var splat = Image.CreateEmpty(map.Width * Fine, map.Depth * Fine, false, Image.Format.R8);
        var fog = Image.CreateEmpty(map.Width, map.Depth, false, Image.Format.Rgb8);
        var splatTexture = ImageTexture.CreateFromImage(splat);
        var fogTexture = ImageTexture.CreateFromImage(fog);
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://ground.gdshader") };
        material.SetShaderParameter("splat", splatTexture);
        material.SetShaderParameter("fog", fogTexture);
        material.SetShaderParameter("tiles", new Vector2(map.Width, map.Depth));
        material.SetShaderParameter("tile_size", TileSize);
        material.SetShaderParameter("upper", level > 0);
        foreach (var name in Grounds)
            material.SetShaderParameter(name, GD.Load<Texture2D>(name is "deck" or "water"
                ? $"res://assets/military/surf_{name}.jpg"
                : $"res://assets/military/ground_{name}.jpg"));
        return new Ground(material, splat, splatTexture, fog, fogTexture);
    }

    private static int GroundOf(string id) => id switch
    {
        "rough" or "brush" or "tree" => 0,
        "rubble" => 1,
        "pavement" => 2,
        "floor" or "door" or "landing" or "stairs" => 4,
        "deck" or "lift" or "hull" => 5,
        "water" => 6,
        _ => 3,
    };

    // Aliens start on plain floor inside their craft, which should still read as deck.
    private int KindAt(Position p, string id) => id == "floor" && InCraft(p) ? 5 : GroundOf(id);

    private void PaintGround(Position p)
    {
        var splat = _grounds[p.Level].Splat;
        var id = _ids[p];
        for (int sy = 0; sy < Fine; sy++)
            for (int sx = 0; sx < Fine; sx++)
            {
                var kind = KindAt(p, id);
                // Under a wall or a doorway, each corner shows the ground of whatever lies on that side of it.
                if (id is "wall" or "door")
                {
                    int dx = sx < Fine / 2 ? -1 : 1, dy = sy < Fine / 2 ? -1 : 1;
                    var beside = new[] { (dx, 0), (0, dy), (dx, dy) }
                        .Select(d => _ids.GetValueOrDefault(new Position(p.X + d.Item1, p.Y + d.Item2, p.Level)))
                        .FirstOrDefault(n => n is not null and not "wall" and not "door");
                    var (ox, oy) = new[] { (dx, 0), (0, dy), (dx, dy) }
                        .FirstOrDefault(d => _ids.GetValueOrDefault(new Position(p.X + d.Item1, p.Y + d.Item2, p.Level)) is not null and not "wall" and not "door");
                    kind = beside is null ? 3 : KindAt(new Position(p.X + ox, p.Y + oy, p.Level), beside);
                }

                splat.SetPixel(p.X * Fine + sx, p.Y * Fine + sy, new Color(kind / 255f, 0, 0));
            }
    }

    private static readonly StandardMaterial3D AlienMetal = new() { AlbedoColor = new Color("7d8794"), Metallic = 0.7f, Roughness = 0.4f };

    private bool InCraft(Position p)
    {
        for (int dy = -2; dy <= 2; dy++)
            for (int dx = -2; dx <= 2; dx++)
                if (_ids.GetValueOrDefault(new Position(p.X + dx, p.Y + dy, p.Level)) is "deck" or "lift" or "hull")
                    return true;
        return false;
    }

    private void AddTile(Position p, string id)
    {
        var parent = _tiles[p];
        var at = ToWorld(p);
        // The same tile always gets the same scatter, whatever changes around it.
        var random = new RandomNumberGenerator { Seed = (ulong)(p.X * 7919 + p.Y * 104729 + p.Level * 31 + 1) };

        switch (id)
        {
            case "rough":
                for (int i = random.RandiRange(0, 3); i > 0; i--)
                {
                    var roll = random.Randf();
                    Prop(parent, roll < 0.6f ? "grass_a" : roll < 0.93f ? "grass_b" : "flowers", at + Spot(random, 0.9f), random, random.RandfRange(0.65f, 1.05f));
                }

                if (random.Randf() < 0.07f) Prop(parent, "stone", at, random);
                break;
            case "brush":
                Prop(parent, "bush", at, random, random.RandfRange(0.95f, 1.2f));
                Prop(parent, "grass_b", at + Spot(random, 0.8f), random);
                break;
            case "tree":
                var kind = random.Randf();
                Prop(parent, kind < 0.4f ? "tree" : kind < 0.55f ? "tree_autumn" : kind < 0.8f ? "pine" : "pine_small", at + Spot(random, 0.2f), random);
                for (int i = 0; i < 3; i++) Prop(parent, "grass_b", at + Spot(random, 0.9f), random);
                break;
            case "rubble":
                Prop(parent, "debris", at, random);
                Prop(parent, "rubble", at, random);
                break;
            case "wall":
                Wall(parent, p, at, random);
                break;
            case "hull":
                Box(parent, "hull", new Vector3(TileSize, 1.7f, TileSize), at + new Vector3(0, 0.85f, 0));
                Box(parent, "deck", new Vector3(TileSize * 0.8f, 0.2f, TileSize * 0.8f), at + new Vector3(0, 1.8f, 0));
                break;
            case "door":
                var across = !(Joins(p, -1, 0) || Joins(p, 1, 0));
                Put(parent, "door", at, across ? Mathf.Pi / 2 : 0);
                if (InCraft(p))
                    foreach (var mesh in parent.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>())
                        mesh.MaterialOverride = AlienMetal;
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

    private static void Prop(Node3D parent, string name, Vector3 at, RandomNumberGenerator random, float scale = 1)
    {
        var prop = Models.New(name);
        prop.Scale = Vector3.One * scale;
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
                "concrete" => Models.Surface(surface, 7),
                "brick" => Models.Surface(surface, 2.4f),
                "hull" => Models.Surface(surface, 4, 0.45f),
                _ => Models.Surface(surface, 2),
            };

        parent.AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = size, Material = material },
            Position = at,
        });
    }
}
