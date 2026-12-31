using System.Linq;
using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>One figure on the battlefield: its model, what it holds and how it moves.</summary>
public partial class UnitView : Node3D
{
    private const float Blend = 0.18f;

    private readonly MeshInstance3D _ring;
    private readonly Node3D _body;
    private readonly AnimationPlayer? _animation;
    private readonly BoneAttachment3D? _hand;
    private string _kind;
    private Node3D? _weapon;
    private string? _weaponId;
    private float _muzzle;
    private string _hold = "none";
    private bool _kneeling, _moving, _down;
    private float _yaw, _settle, _time;
    private bool _scared;

    public UnitView(Unit unit, string? weapon)
    {
        Unit = unit;
        Position = MapView.ToWorld(unit.Position);
        _kind = unit.Faction switch
        {
            Faction.Player => unit.Machine ? unit.Type.Id : Style.Soldier(unit.Number, unit.Type.Armour),
            Faction.Civilian => unit.Number % 2 == 0 ? "civilian_a" : "civilian_b",
            _ => unit.Type.Id,
        };
        // A rank or kind without a model of its own wears its species'.
        if (!Models.Has(_kind) && !unit.Machine) _kind = _kind.Split('_')[0];
        _body = Models.New(_kind);
        AddChild(_body);
        // Vehicles are one solid piece: no skeleton and nothing to play.
        _animation = _body.FindChildren("*", "AnimationPlayer", true, false).FirstOrDefault() as AnimationPlayer;
        if (_animation is not null)
        {
            _animation.PlaybackDefaultBlendTime = Blend;
            foreach (var name in _animation.GetAnimationList())
                if (name.EndsWith("idle") || name.EndsWith("walk") || name.EndsWith("run") || name.EndsWith("cower") || name.EndsWith("flee"))
                    _animation.GetAnimation(name).LoopMode = Animation.LoopModeEnum.Linear;
        }

        if (_body.FindChildren("*", "Skeleton3D", true, false).FirstOrDefault() is Skeleton3D skeleton && skeleton.FindBone("gun") >= 0)
        {
            _hand = new BoneAttachment3D { BoneName = "gun" };
            skeleton.AddChild(_hand);
        }

        Stylise();

        // Ranks wear a marker over their heads: leaders a silver one, commanders a golden one.
        if (unit.Type.Id.EndsWith("_leader") || unit.Type.Id.EndsWith("_commander"))
            AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh
                {
                    TopRadius = 0.13f, BottomRadius = 0, Height = 0.2f,
                    Material = Models.Plain(unit.Type.Id.EndsWith("_commander") ? "ffd23f" : "d8dde6", 0.3f),
                },
                Position = new Vector3(0, 2.25f, 0),
            });

        _ring = new MeshInstance3D
        {
            Mesh = new TorusMesh
            {
                InnerRadius = 0.6f, OuterRadius = 0.68f,
                Material = new StandardMaterial3D { AlbedoColor = new Color("b6ff5c"), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
            },
            Position = new Vector3(0, 0.05f, 0),
            Scale = new Vector3(1, 0.3f, 1),
            Visible = false,
        };
        AddChild(_ring);

        Wear(weapon);
        _kneeling = unit.Kneeling;
        _yaw = YawOf(unit.Facing);
        _body.Rotation = new Vector3(0, _yaw, 0);
        Rest(0);
        // Not everyone breathes in step.
        _animation?.Seek(unit.Number * 0.37 % _animation.CurrentAnimationLength, true);
    }

    private static readonly System.Collections.Generic.Dictionary<BaseMaterial3D, BaseMaterial3D> Lit = [];

    // One copy per source material, shared by every figure that wears it.
    private static BaseMaterial3D Brighter(BaseMaterial3D source)
    {
        if (Lit.TryGetValue(source, out var copy)) return copy;
        copy = (BaseMaterial3D)source.Duplicate();
        copy.AlbedoColor = new Color(source.AlbedoColor.R * 1.25f, source.AlbedoColor.G * 1.25f, source.AlbedoColor.B * 1.25f, source.AlbedoColor.A);
        return Lit[source] = copy;
    }

    /// <summary>Chunkier, with a dark outline, so a figure reads at a glance against a busy ground.</summary>
    private void Stylise()
    {
        var outline = new StandardMaterial3D
        {
            AlbedoColor = new Color("14130f"),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Front,
            Grow = true,
            GrowAmount = 0.022f,
        };
        foreach (var mesh in _body.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>())
        {
            mesh.MaterialOverlay = outline;
            for (int i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
                // Aliens are pale or loud already; only people need lifting out of the ground.
                if (Unit.Faction != Faction.Alien && mesh.Mesh.SurfaceGetMaterial(i) is BaseMaterial3D material) mesh.SetSurfaceOverrideMaterial(i, Brighter(material));
        }

        // Vehicles keep their size, or they would stick out of their square.
        if (Unit.Machine) return;
        _body.Scale = Vector3.One * 1.12f;
        if (_body.FindChildren("*", "Skeleton3D", true, false).FirstOrDefault() is not Skeleton3D skeleton) return;
        var head = skeleton.FindBone("head");
        if (head < 0 || _kind == "skitter") return;
        // The clips would set the head back to its own size every frame.
        if (_animation is not null)
            foreach (var name in _animation.GetAnimationList())
            {
                var clip = _animation.GetAnimation(name);
                for (int track = clip.GetTrackCount() - 1; track >= 0; track--)
                    if (clip.TrackGetType(track) == Animation.TrackType.Scale3D && clip.TrackGetPath(track).ToString().EndsWith(":head"))
                        clip.RemoveTrack(track);
            }

        skeleton.SetBonePoseScale(head, Vector3.One * 1.18f);
    }

    public Unit Unit { get; }

    public bool Selected { set => _ring.Visible = value; }

    /// <summary>Metres a second when crossing the ground.</summary>
    public float Speed => _scared ? 3.4f : _kind switch { _ when _kind.StartsWith("soldier") => 3.8f, "skitter" => 4.6f, "civilian_a" or "civilian_b" => 1.8f, _ => 2.4f };

    private bool Runs => _kind.StartsWith("soldier") || _kind == "skitter";

    /// <summary>How much faster the walk or run plays than it was drawn, so feet do not slide.</summary>
    private float Stride => _scared ? 1.0f : _kind switch { _ when _kind.StartsWith("soldier") => 1.0f, "skitter" => 1.5f, "civilian_a" or "civilian_b" => 1.6f, _ => 2.1f };

    private bool Civilian => Unit.Faction == Faction.Civilian;

    public bool Moving => _moving;

    /// <summary>A civilian with an alien near cowers, and runs instead of walking. Only looks: the rules decide where.</summary>
    public bool Scared
    {
        get => _scared;
        set
        {
            if (!Civilian || value == _scared) return;
            _scared = value;
            if (!_down) Rest(0.3f);
        }
    }

    /// <summary>Where the barrel ends, or the chest of a figure without a gun.</summary>
    public Vector3 Muzzle => _weapon is null
        ? GlobalPosition + new Vector3(0, 1.2f, 0)
        : _weapon.GlobalTransform * new Vector3(0, _muzzle, 0.02f);

    /// <summary>Puts the given weapon in the figure's hands, or takes it away.</summary>
    public void Wear(string? weapon)
    {
        if (_hand is null || weapon == _weaponId) return;
        _weaponId = weapon;
        _weapon?.QueueFree();
        _weapon = null;
        if (weapon is not null)
        {
            _weapon = Models.New(weapon);
            _hand.AddChild(_weapon);
            _muzzle = _weapon.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>()
                .Select(m => m.GetAabb().End.Y).DefaultIfEmpty(0.5f).Max();
        }

        if (_animation is null) return;
        var wanted = weapon switch
        {
            null => "none",
            "heavy_laser" or "heavy_plasma" or "stun_launcher" or "guided_launcher" => "rifle",
            _ when weapon.EndsWith("rifle") => "rifle",
            _ => "pistol",
        };
        // Only soldiers have both rifle and pistol movements; aliens carry either as a pistol.
        if (wanted == "rifle" && !_animation.HasAnimation("rifle_idle")) wanted = "pistol";
        if (!_animation.HasAnimation($"{wanted}_idle")) wanted = "none";
        if (wanted == _hold) return;
        _hold = wanted;
        if (!_down && _animation.CurrentAnimation.ToString().Length > 0) Rest();
    }

    /// <summary>Turns the figure and, if it changed, kneels it down or stands it up.</summary>
    public void Show(Facing facing, bool kneeling)
    {
        _yaw = YawOf(facing);
        if (_animation is null || kneeling == _kneeling || _down) return;
        _kneeling = kneeling;
        if (kneeling) Act("kneel");
        else if (_animation.HasAnimation($"{_hold}_kneel"))
        {
            _animation.PlayBackwards($"{_hold}_kneel", Blend);
            _settle = (float)_animation.GetAnimation($"{_hold}_kneel").Length;
        }
    }

    public void LookTo(Vector3 target)
    {
        var to = target - Position;
        if (new Vector2(to.X, to.Z).LengthSquared() > 0.01f) _yaw = Mathf.Atan2(to.X, to.Z);
    }

    public void BeginMove()
    {
        if (_down) return;
        _moving = true;
        _kneeling = false;
        Rest();
    }

    public void EndMove()
    {
        _moving = false;
        if (!_down) Rest(0.25f);
    }

    /// <summary>Brings the weapon up towards a target.</summary>
    public void Aim(Vector3 target)
    {
        if (_down) return;
        LookTo(target);
        if (!_kneeling) Act("raise", 1.2f);
    }

    public void Shoot() => Act(_kneeling ? "firekneel" : "fire", 0.7f, restart: true);

    public void Flinch() => Act(_kneeling ? "hitkneel" : "hit", restart: true);

    public void Throw() => Act("throw");

    public void Strike() => Act("strike");

    /// <summary>Falls, forwards or backwards. At once when the figure was already down.</summary>
    public void Die(bool atOnce = false)
    {
        _ring.Visible = false;
        _down = true;
        _moving = false;
        _settle = 0;
        if (_animation is null)
        {
            // A wreck slumps to one side and is left burnt black.
            _body.Position = new Vector3(0, -0.15f, 0);
            _body.Rotation = new Vector3(0.12f, _body.Rotation.Y, 0.16f);
            foreach (var mesh in _body.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>())
                mesh.MaterialOverlay = new StandardMaterial3D { AlbedoColor = new Color(0.02f, 0.02f, 0.02f, 0.7f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
            return;
        }

        var clip = $"{_hold}_{(Unit.Number % 2 == 0 ? "die" : "diefront")}";
        if (_kind == "skitter")
        {
            BellyUp(atOnce);
            return;
        }

        _animation.Play(clip, atOnce ? 0 : 0.12);
        if (atOnce) _animation.Seek(_animation.GetAnimation(clip).Length, true);
    }

    /// <summary>A dead bug lies on its back, legs in the air: one crouching would pass for alive.</summary>
    private void BellyUp(bool atOnce)
    {
        _animation!.Play("none_idle", 0);
        _animation.Seek(0, true);
        _animation.Pause();
        var over = new Vector3(0, _body.Rotation.Y, Mathf.Pi);
        var lift = new Vector3(0, 0.8f, 0);
        if (atOnce)
        {
            (_body.Rotation, _body.Position) = (over, lift);
            return;
        }

        var tween = CreateTween().SetParallel();
        tween.TweenProperty(_body, "rotation", over, 0.3);
        tween.TweenProperty(_body, "position", lift, 0.3);
    }

    /// <summary>Gets a unit that came round back on its feet.</summary>
    public void Rise()
    {
        _down = false;
        _body.Position = Vector3.Zero;
        _kneeling = Unit.Kneeling;
        _yaw = YawOf(Unit.Facing);
        Rest(0.6f);
    }

    public override void _Process(double delta)
    {
        if (_down) return;
        _time += (float)delta;
        // A calm civilian keeps looking around.
        var glance = Civilian && !_moving && !_scared ? 0.7f * Mathf.Sin(_time * 0.9f + Unit.Number * 2.1f) : 0;
        var turned = Mathf.LerpAngle(_body.Rotation.Y, _yaw + glance, 1 - Mathf.Exp(-14 * (float)delta));
        _body.Rotation = new Vector3(0, turned, 0);
        if (_settle <= 0) return;
        _settle -= (float)delta;
        if (_settle <= 0 && !_down) Rest(0.3f);
    }

    // The models face +Z; north is -Z and the facings go clockwise.
    private static float YawOf(Facing facing) => Mathf.Pi - (int)facing * Mathf.Pi / 4;

    private void Rest(float blend = Blend)
    {
        _settle = 0;
        if (_animation is null) return;
        var clip = _scared && _animation.HasAnimation($"{_hold}_flee") ? (_moving ? "flee" : "cower")
            : _moving ? (Runs ? "run" : "walk") : _kneeling && _animation.HasAnimation($"{_hold}_kneelidle") ? "kneelidle" : "idle";
        _animation.Play($"{_hold}_{clip}", blend, _moving ? Stride : 1);
    }

    /// <summary>Plays one movement and then goes back to waiting.</summary>
    private void Act(string clip, float? hold = null, bool restart = false)
    {
        var name = $"{_hold}_{clip}";
        if (_down || _animation is null || !_animation.HasAnimation(name)) return;
        if (restart) _animation.Stop(true);
        _animation.Play(name, restart ? 0.05 : Blend);
        _settle = hold ?? (float)_animation.GetAnimation(name).Length;
    }
}
