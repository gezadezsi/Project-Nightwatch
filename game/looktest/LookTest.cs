using System.Collections.Generic;
using System.Linq;
using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>
/// The look test: one street shown the way the game draws it now and in a richer style. Tab switches.
/// A picture to judge by, with no rules behind it.
/// </summary>
public partial class LookTest : Node3D
{
    private const float T = MapView.TileSize;
    private Node3D? _scene;
    private CanvasLayer? _overlay;
    private Camera3D _camera = null!;
    private bool _rich = true;
    private string[] _rows = [];

    public override void _Ready()
    {
        var json = Json.ParseString(FileAccess.GetFileAsString("res://looktest/layout.json"));
        _rows = json.AsGodotDictionary()["rows"].AsStringArray();
        Show(true);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Tab }) Show(!_rich);
    }

    public void Show(bool rich)
    {
        _rich = rich;
        _scene?.Free();
        _overlay?.Free();
        _scene = new Node3D();
        _overlay = new CanvasLayer();
        AddChild(_scene);
        AddChild(_overlay);

        var focus = new Vector3(11.5f * T, 0, 11.5f * T);
        _camera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = 14.5f, Far = 300 };
        var yaw = Mathf.Pi / 4;
        var pitch = Mathf.DegToRad(42);
        _camera.Position = focus + new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch)) * 80;
        _camera.Rotation = new Vector3(-pitch, yaw, 0);
        _scene.AddChild(_camera);
        _camera.Current = true;

        Light(rich);
        if (rich) Street(); else Plain();

        var people = new List<(Node3D Body, Color Bar, float Health)>
        {
            (Person("soldier", "rifle", "rifle_idle", new Vector3(11.3f, 0, 14.3f), 2.8f, rich), new Color("8fd14f"), 1f),
            (Person("soldier_b", "rifle", "rifle_raise", new Vector3(13.4f, 0, 13.9f), 2.6f, rich), new Color("8fd14f"), .65f),
            (Person("wisp", "plasma_pistol", "pistol_idle", new Vector3(12.2f, 0, 9.4f), .4f, rich), new Color("e0503c"), .8f),
        };
        if (rich) Interface(people);
        else _overlay.AddChild(Caption("Now"));
    }

    private void Light(bool rich)
    {
        _scene!.AddChild(new DirectionalLight3D
        {
            RotationDegrees = rich ? new Vector3(-40, -20, 0) : new Vector3(-48, -55, 0),
            LightColor = new Color(rich ? "ffdcaa" : "ffe4b8"),
            LightEnergy = rich ? 1.55f : 1.25f,
            ShadowEnabled = true,
            DirectionalShadowMaxDistance = 140,
            ShadowBlur = rich ? 2.2f : 1.5f,
            ShadowOpacity = rich ? .8f : 1,
        });
        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color("0b0d08"),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(rich ? "93a6c8" : "a3adc2"),
            AmbientLightEnergy = rich ? .75f : .7f,
        };
        if (rich)
        {
            environment.AdjustmentEnabled = true;
            environment.AdjustmentContrast = 1.08f;
            environment.AdjustmentSaturation = .94f;
        }

        _scene.AddChild(new WorldEnvironment { Environment = environment });
    }

    /// <summary>The same layout drawn by the game's own map view.</summary>
    private void Plain()
    {
        var rows = string.Join(",", _rows.Select(r => Json.Stringify(r)));
        var map = BattleMap.Load(GameFiles.TerrainJson,
            $"{{\"version\":1,\"levels\":[[{rows}]]}}", "look test");
        var view = new MapView();
        _scene!.AddChild(view);
        view.Build(map);
        var all = new HashSet<Position>();
        for (int y = 0; y < map.Depth; y++)
            for (int x = 0; x < map.Width; x++)
                all.Add(new Position(x, y, 0));
        view.ShowFog(all, all);
    }

    private char At(int x, int y) => y >= 0 && y < _rows.Length && x >= 0 && x < _rows[y].Length ? _rows[y][x] : ',';

    private void Street()
    {
        var random = new RandomNumberGenerator { Seed = 4 };
        var size = _rows.Length * T;
        _scene!.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh
            {
                Size = new Vector2(size, size),
                Material = new StandardMaterial3D { AlbedoTexture = GD.Load<Texture2D>("res://assets/looktest/ground.jpg"), Roughness = 1 },
            },
            Position = new Vector3(size / 2 - T / 2, 0, size / 2 - T / 2),
        });

        for (int y = 0; y < _rows.Length; y++)
            for (int x = 0; x < _rows[y].Length; x++)
            {
                var at = new Vector3(x * T, 0, y * T);
                Vector3 Spot(float reach) => at + new Vector3(random.RandfRange(-reach, reach), 0, random.RandfRange(-reach, reach));
                var turn = random.RandfRange(0, Mathf.Tau);
                switch (At(x, y))
                {
                    case '#': Wall(x, y, at); break;
                    case 'D': Put("door", at, 0); break;
                    case ':': Put("debris", at, turn); Put("debris", Spot(.8f), turn + 2, .7f); break;
                    case '*':
                        Put(random.Randf() < .3f ? "tree_autumn" : random.Randf() < .4f ? "pine" : "tree", Spot(.3f), turn, random.RandfRange(.85f, 1.15f));
                        Blob(at, 2.6f);
                        for (int i = 0; i < 3; i++) Put("grass_b", Spot(1.1f), random.RandfRange(0, Mathf.Tau));
                        break;
                    case '"':
                        Put("bush", Spot(.3f), turn, random.RandfRange(.8f, 1.2f));
                        Blob(at, 1.7f);
                        Put("flowers", Spot(.9f), turn);
                        break;
                    case ',':
                        var yard = x > 7 && x < 16 && y > 6 && y < 14;
                        for (int i = yard ? 0 : random.RandiRange(0, 4); i > 0; i--)
                        {
                            var spot = Spot(1f);
                            // The trodden path stays bare.
                            if (y is > 13 and < 16 && Mathf.Abs(spot.X - 11 * T) < 1.3f) continue;
                            Put(random.Randf() < .55f ? "grass_a" : random.Randf() < .8f ? "grass_b" : "flowers", spot, random.RandfRange(0, Mathf.Tau), random.RandfRange(.7f, 1.15f));
                        }

                        break;
                }
            }

        foreach (var (tx, ty, kind) in new[] { (6.2f, 7.4f, "tree"), (5.6f, 12.2f, "pine"), (17.6f, 6.4f, "tree_autumn"), (18.4f, 12.6f, "tree"), (10.4f, 5.0f, "pine"), (5.0f, 14.2f, "tree_autumn") })
        {
            Put(kind, new Vector3(tx * T, 0, ty * T), tx, 1);
            Blob(new Vector3(tx * T, 0, ty * T), 3);
        }

        // What the house held, and what the street left behind.
        Thing("bed", 9.0f, 8.4f, 0, 1.3f);
        Thing("shelf", 11.2f, 7.55f, 0, 1.0f);
        Thing("table", 13.2f, 10.6f, .2f, 1.4f);
        Thing("chair", 13.3f, 11.25f, .5f, .7f);
        Thing("chair", 12.3f, 10.5f, -1.4f, .7f);
        Thing("crates", 9.0f, 11.8f, .2f, 1.5f);
        Thing("barrel", 14.4f, 8.0f, 0, .9f);
        Thing("barrel", 15.8f, 11.9f, 0, .9f);
        Thing("barrel", 16.2f, 12.4f, 1, .9f);
        Thing("crates", 7.0f, 13.6f, 1.2f, 1.5f);
        Thing("car", 8.6f, 16.2f, .28f, 4.2f);
        Thing("lamp", 14.6f, 15.4f, 0, .6f);
        Thing("debris", 14.6f, 13.6f, 1, 0);
        Thing("debris", 7.6f, 10.0f, 3, 0);
        for (int i = 0; i < 4; i++) Thing("fence", 13.0f + i, 15.0f, 0, 0);
        for (int i = 0; i < 3; i++) Thing("fence", 7.0f + i, 15.0f, 0, 0);
        for (int i = 0; i < 4; i++) Thing("fence", 17.5f, 8.0f + i, Mathf.Pi / 2, 0);
    }

    /// <summary>Walls on the far sides stand full height; those facing the camera are broken down to show the rooms.</summary>
    private void Wall(int x, int y, Vector3 at)
    {
        bool Joins(int dx, int dy) => At(x + dx, y + dy) is '#' or 'D' or ':';
        var front = y == 13 || x == 15;
        var alongX = Joins(-1, 0) || Joins(1, 0);
        var alongY = Joins(0, -1) || Joins(0, 1);
        if (alongX && alongY)
        {
            foreach (var (dx, dy) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
                if (Joins(dx, dy))
                {
                    var half = Put(front && !(x == 8 || y == 7) ? "wall_low" : "wall", at + new Vector3(dx, 0, dy) * T / 4, dy == 0 ? 0 : Mathf.Pi / 2);
                    half.Scale = new Vector3(.5f, x == 15 && y == 13 ? .45f : 1, 1);
                }

            var corner = Put("post", at, 0);
            if (x == 15 && y == 13) corner.Scale = new Vector3(1, .45f, 1);
            return;
        }

        var name = front ? "wall_low" : (x, y) is (10, 7) or (13, 7) or (8, 9) or (8, 11) ? "wall_window" : (x, y) is (14, 7) ? "wall_broken" : "wall";
        Put(name, at, alongX ? 0 : Mathf.Pi / 2);
    }

    private void Thing(string name, float x, float y, float yaw, float shadow)
    {
        var at = new Vector3(x * T, 0, y * T);
        Put(name, at, yaw);
        if (shadow > 0) Blob(at, shadow * 1.25f);
    }

    private Node3D Put(string name, Vector3 at, float yaw, float scale = 1)
    {
        var path = $"res://assets/looktest/{name}.glb";
        var node = ResourceLoader.Exists(path) ? GD.Load<PackedScene>(path).Instantiate<Node3D>() : Models.New(name);
        node.Position = at;
        node.Rotation = new Vector3(0, yaw, 0);
        node.Scale = Vector3.One * scale;
        _scene!.AddChild(node);
        return node;
    }

    private ImageTexture? _blob;

    /// <summary>A soft patch of shade where something meets the ground.</summary>
    private void Blob(Vector3 at, float width)
    {
        if (_blob is null)
        {
            var image = Image.CreateEmpty(64, 64, false, Image.Format.Rgba8);
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    var d = new Vector2(x - 31.5f, y - 31.5f).Length() / 31.5f;
                    image.SetPixel(x, y, new Color(0, 0, 0, Mathf.Clamp(1 - d, 0, 1) * .7f));
                }

            _blob = ImageTexture.CreateFromImage(image);
        }

        _scene!.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh
            {
                Size = new Vector2(width, width),
                Material = new StandardMaterial3D
                {
                    AlbedoTexture = _blob,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                },
            },
            Position = at + new Vector3(0, .02f, 0),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    private Node3D Person(string model, string weapon, string clip, Vector3 tile, float yaw, bool rich)
    {
        var body = Models.New(model);
        body.Position = new Vector3(tile.X * T, 0, tile.Z * T);
        body.Rotation = new Vector3(0, yaw, 0);
        _scene!.AddChild(body);
        var animation = (AnimationPlayer)body.FindChildren("*", "AnimationPlayer", true, false)[0];
        animation.Play(animation.GetAnimationList().First(n => n.EndsWith(clip)));
        animation.Seek(animation.CurrentAnimationLength * .9, true);
        animation.Pause();
        var skeleton = (Skeleton3D)body.FindChildren("*", "Skeleton3D", true, false)[0];
        var hand = new BoneAttachment3D { BoneName = "gun" };
        skeleton.AddChild(hand);
        hand.AddChild(Models.New(weapon));
        if (!rich) return body;

        // Chunkier, with a dark outline, so a figure reads at a glance against a busy ground.
        body.Scale = Vector3.One * 1.14f;
        skeleton.SetBonePoseScale(skeleton.FindBone("head"), Vector3.One * 1.2f);
        var outline = new StandardMaterial3D
        {
            AlbedoColor = new Color("14130f"),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Front,
            Grow = true,
            GrowAmount = .022f,
        };
        foreach (var mesh in body.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>()) mesh.MaterialOverlay = outline;
        Blob(body.Position, 1.5f);
        // A soft lamp of their own lifts figures off the background.
        _scene.AddChild(new OmniLight3D
        {
            Position = body.Position + new Vector3(1.2f, 2.4f, 1.2f), OmniRange = 3.4f, LightEnergy = .9f, LightColor = new Color("fff0d0"),
        });
        return body;
    }

    private static Label Caption(string text)
    {
        var label = new Label { Text = text, Position = new Vector2(20, 14) };
        label.AddThemeFontSizeOverride("font_size", 30);
        return label;
    }

    private void Interface(List<(Node3D Body, Color Bar, float Health)> people)
    {
        var vignette = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore };
        vignette.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        vignette.Material = new ShaderMaterial
        {
            Shader = new Shader
            {
                Code = "shader_type canvas_item; void fragment() { float d = length((UV - 0.5) * vec2(1.25, 1.0)); " +
                       "COLOR = vec4(0.03, 0.04, 0.05, smoothstep(0.38, 0.82, d) * 0.85); }",
            },
        };
        _overlay!.AddChild(vignette);

        foreach (var (body, colour, health) in people)
        {
            var at = _camera.UnprojectPosition(body.Position + new Vector3(0, 2.45f, 0));
            Box(new Rect2(at.X - 34, at.Y, 68, 9), new Color("14130f"), 4);
            Box(new Rect2(at.X - 32, at.Y + 2, 64 * health, 5), colour, 2);
        }

        // The soldier in hand: face, health and time, top left.
        Round(new Vector2(66, 66), 46, "res://assets/ui/face_soldier.png");
        foreach (var (y, value, colour) in new[] { (44f, 1f, "c8503c"), (66f, .7f, "8fd14f"), (88f, .85f, "d8b13a") })
        {
            Box(new Rect2(120, y - 7, 190, 15), new Color(.05f, .05f, .04f, .75f), 7);
            Box(new Rect2(123, y - 4, 184 * value, 9), new Color(colour), 4);
        }

        // Actions under the right thumb, carried things along the bottom.
        var screen = GetViewport().GetVisibleRect().Size;
        Round(new Vector2(screen.X - 100, screen.Y - 100), 62, "res://assets/ui/item_rifle.png");
        Round(new Vector2(screen.X - 222, screen.Y - 74), 42, "res://assets/ui/item_grenade.png");
        Round(new Vector2(screen.X - 200, screen.Y - 180), 42, "res://assets/ui/item_medikit.png");
        Round(new Vector2(screen.X - 86, screen.Y - 230), 42, "res://assets/ui/item_rifle_clip.png");
        var items = new[] { "rifle_clip", "rifle_clip", "grenade", "smoke_grenade", "flare" };
        for (int i = 0; i < items.Length; i++)
        {
            var slot = new Rect2(screen.X / 2 - 205 + i * 84, screen.Y - 92, 76, 76);
            Box(slot, new Color(.07f, .08f, .06f, .8f), 10);
            Picture(slot.Grow(-6), $"res://assets/ui/item_{items[i]}.png");
        }
    }

    private void Box(Rect2 rect, Color colour, int corner)
    {
        var style = new StyleBoxFlat { BgColor = colour };
        style.SetCornerRadiusAll(corner);
        var panel = new Panel { Position = rect.Position, Size = rect.Size };
        panel.AddThemeStyleboxOverride("panel", style);
        _overlay!.AddChild(panel);
    }

    private void Round(Vector2 centre, float radius, string picture)
    {
        var style = new StyleBoxFlat { BgColor = new Color(.08f, .09f, .07f, .82f), BorderColor = new Color("cdbd8a") };
        style.SetCornerRadiusAll((int)radius);
        style.SetBorderWidthAll(3);
        var panel = new Panel { Position = centre - Vector2.One * radius, Size = Vector2.One * radius * 2 };
        panel.AddThemeStyleboxOverride("panel", style);
        _overlay!.AddChild(panel);
        Picture(new Rect2(centre - Vector2.One * radius * .72f, Vector2.One * radius * 1.44f), picture);
    }

    private void Picture(Rect2 rect, string path) => _overlay!.AddChild(new TextureRect
    {
        Texture = GD.Load<Texture2D>(path),
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        Position = rect.Position,
        Size = rect.Size,
    });
}
