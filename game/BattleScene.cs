using System.Collections.Generic;
using System.Linq;
using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>The tactical view of a battle.</summary>
public partial class BattleScene : Node3D
{
    private Battle _battle = null!;
    private BattleMap _map = null!;
    private readonly List<UnitView> _units = new();
    private Label _unitLabel = null!;
    private Label _statsLabel = null!;
    private Unit? _selected;
    private Label _costLabel = null!;
    private readonly Node3D _path = new();
    private Position? _goal;
    private bool _busy;
    private MapView _view = null!;
    private CameraRig _camera = null!;
    private Localizer _text = null!;
    private Label _levelLabel = null!;
    private VBoxContainer _hud = null!;
    private int _level;
    private Label _sightLabel = null!;
    /// <summary>What is on screen now; it follows the events being played.</summary>
    private IReadOnlySet<int> _seen = new HashSet<int>();
    private IReadOnlySet<Position> _inView = new HashSet<Position>();
    private readonly Dictionary<FireModeKind, Button> _fireButtons = new();
    private FireModeKind? _fireMode;
    private readonly HashSet<int> _fallen = new();
    private readonly Dictionary<string, Button> _throwButtons = new();
    private bool _throwing;
    private readonly Dictionary<string, Button> _aidButtons = new();
    private MedikitUse? _aid;
    private bool _stunning;
    private PsiAttackKind? _psi;
    private CanvasLayer _layer = null!;
    private Control? _inventory;
    private readonly Node3D _items = new();
    private readonly Node3D _hazards = new();

    public override void _Ready()
    {
        _battle = Settings.Battle ?? GameFiles.LoadMission(null, Settings.NewSeed());
        Settings.Battle = null;
        _map = _battle.Map;
        _view = new MapView();
        AddChild(_view);
        _view.Build(_map);

        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-55, -35, 0), ShadowEnabled = true, LightEnergy = _battle.Night ? 0.12f : 0.55f });
        AddChild(new WorldEnvironment
        {
            Environment = new Environment
            {
                BackgroundMode = Environment.BGMode.Color,
                BackgroundColor = new Color(_battle.Night ? "03060f" : "9fcbf2"),
                AmbientLightSource = Environment.AmbientSource.Color,
                AmbientLightColor = _battle.Night ? new Color("8090d0") : Colors.White,
                AmbientLightEnergy = _battle.Night ? 0.22f : 0.32f,
            },
        });

        // Added before the HUD, so only the battlefield is softened.
        AddChild(TiltShift.Layer());

        var max = new Vector2((_map.Width - 1) * MapView.TileSize, (_map.Depth - 1) * MapView.TileSize);
        _camera = new CameraRig();
        AddChild(_camera);
        // Start over the squad.
        var squad = _battle.Units.Where(u => u.Faction == Faction.Player).Select(u => MapView.ToWorld(u.Position)).ToList();
        _camera.Setup(squad.Aggregate(Vector3.Zero, (a, b) => a + b) / squad.Count - new Vector3(0, 0, 6), Vector2.Zero, max);

        _text = GameFiles.LoadText();
        _text.Use(Settings.Language);
        var layer = _layer = new CanvasLayer();
        AddChild(layer);
        _hud = new VBoxContainer { Position = new Vector2(16, 16) };
        layer.AddChild(_hud);
        _levelLabel = AddLabel();
        _unitLabel = AddLabel();
        _statsLabel = AddLabel();
        _costLabel = AddLabel();
        _sightLabel = AddLabel();
        var help = new Label { Text = _text.Text("battle.help") };
        layer.AddChild(help);
        help.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft, Control.LayoutPresetMode.Minsize, 12);

        // No keyboard focus, so game keys never press the button.
        var endTurn = new Button { Text = _text.Text("battle.endTurn"), FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(160, 48) };
        endTurn.Pressed += EndTurn;
        layer.AddChild(endTurn);
        endTurn.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight, Control.LayoutPresetMode.Minsize, 24);
        AddChild(_path);
        AddChild(_items);
        AddChild(_hazards);

        var bag = new Button { Text = _text.Text("battle.inventory"), FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(160, 40) };
        bag.Pressed += ToggleInventory;
        layer.AddChild(bag);
        Hint.Show(layer, _text, "battle", new Vector2(450, 16));
        bag.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight, Control.LayoutPresetMode.Minsize, 16);
        bag.Position += new Vector2(0, 48);

        // Two presses, so one stray click does not end the mission.
        var abort = new Button { Text = _text.Text("battle.abort"), FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(160, 40) };
        abort.Pressed += () =>
        {
            if (_busy) return;
            if (abort.Text == _text.Text("battle.abort"))
            {
                abort.Text = _text.Text("battle.abortConfirm");
                GetTree().CreateTimer(3).Timeout += () => abort.Text = _text.Text("battle.abort");
                return;
            }

            _battle.Abort();
            ShowResult(Faction.Alien);
        };
        layer.AddChild(abort);
        abort.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight, Control.LayoutPresetMode.Minsize, 16);

        var save = new Button { Text = _text.Text("battle.save"), FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(160, 40) };
        save.Pressed += () =>
        {
            if (_busy) return;
            Saves.Write(_battle);
            _costLabel.Text = _text.Text("battle.saved", Saves.Folder);
        };
        layer.AddChild(save);
        save.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight, Control.LayoutPresetMode.Minsize, 16);
        save.Position += new Vector2(0, 96);

        var fire = new HBoxContainer();
        layer.AddChild(fire);
        foreach (var kind in new[] { FireModeKind.Snap, FireModeKind.Aimed, FireModeKind.Auto })
        {
            var button = new Button { ToggleMode = true, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(210, 48) };
            button.Pressed += () => ChooseFire(kind);
            fire.AddChild(button);
            _fireButtons[kind] = button;
        }

        // Actions with what is in hand sit above the fire modes, clear of the End turn button.
        var held = new HBoxContainer();
        layer.AddChild(held);
        foreach (var (name, action) in new (string, System.Action)[] { ("prime0", () => Prime(0)), ("prime1", () => Prime(1)), ("throw", ChooseThrow) })
        {
            var button = new Button { FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(150, 48), Visible = false };
            button.Pressed += action;
            held.AddChild(button);
            _throwButtons[name] = button;
        }

        foreach (var (name, action) in new (string, System.Action)[]
        {
            ("heal", () => ChooseAid(MedikitUse.Heal)),
            ("stimulant", () => ChooseAid(MedikitUse.Stimulant)),
            ("painkiller", () => ChooseAid(MedikitUse.Painkiller)),
            ("stun", ChooseStun),
            ("panic", () => ChoosePsi(PsiAttackKind.Panic)),
            ("control", () => ChoosePsi(PsiAttackKind.Control)),
        })
        {
            var button = new Button { FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(190, 48), Visible = false };
            button.Pressed += action;
            held.AddChild(button);
            _aidButtons[name] = button;
        }

        fire.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft, Control.LayoutPresetMode.Minsize, 12);
        fire.Position += new Vector2(0, -36);
        held.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft, Control.LayoutPresetMode.Minsize, 12);
        held.Position += new Vector2(0, -140);

        foreach (var unit in _battle.Units)
        {
            var view = new UnitView(unit);
            AddChild(view);
            _units.Add(view);
            view.Hold(_battle.ReadyWeapon(unit)?.Def.Id ?? "");
            // A loaded battle may have units already down.
            Settle(view, settled: true);
        }

        ShowLevel(0);
        Select(null);
        Refresh();
    }

    private void Select(Unit? unit)
    {
        _selected = unit;
        _fireMode = null;
        _throwing = false;
        _aid = null;
        _stunning = false;
        _psi = null;
        if (unit is { Type.PsiSkill: > 0 }) Hint.Show(_layer, _text, "psi", new Vector2(450, 180));
        ClearPath();
        foreach (var view in _units) view.Selected = view.Unit == unit;
        _unitLabel.Text = unit is null ? _text.Text("battle.none") : _text.Text("battle.unit", unit.Number);
        _costLabel.Text = unit is null ? "" : _text.Text("battle.hint");
        UpdateStats();
        UpdateFireButtons();
    }

    private void UpdateStats() =>
        _statsLabel.Text = _selected is { } unit
            ? _text.Text("battle.stats", unit.Tu, unit.MaxTu, unit.Energy, unit.Type.Energy, unit.Health, unit.Type.Health, _battle.AmmoOf(unit))
              + "\n" + _text.Text("battle.condition", unit.Morale, unit.Stun, unit.Wounds.Count)
              + (_battle.ReadyWeapon(unit) is { } weapon && !_battle.Usable(unit, weapon) ? "\n" + _text.Text("battle.locked") : "")
            : "";

    private void UpdateThrowButtons()
    {
        var item = _selected is null ? null : _battle.HeldThrowable(_selected);
        foreach (var button in _throwButtons.Values) button.Visible = item is not null;
        if (item is null) return;

        var unprimed = item.Def.Primed && item.Timer < 0;
        foreach (var (name, key) in new[] { ("prime0", "throw.now"), ("prime1", "throw.later") })
        {
            _throwButtons[name].Visible = unprimed;
            _throwButtons[name].Text = _text.Text(key, _battle.PrimeCost(_selected!));
            _throwButtons[name].Disabled = _selected!.Tu < _battle.PrimeCost(_selected);
        }

        _throwButtons["throw"].Text = _text.Text("throw.throw", _text.Text($"item.{item.Def.Id}"), _battle.ThrowCost(_selected!));
        _throwButtons["throw"].Disabled = _selected!.Tu < _battle.ThrowCost(_selected);
    }

    private void UpdateAidButtons()
    {
        var kit = _selected is null ? null : _battle.Held(_selected, ItemKind.Medikit);
        foreach (var (name, key, left) in new[]
        {
            ("heal", "aid.heal", kit?.Heals), ("stimulant", "aid.stimulant", kit?.Stimulants), ("painkiller", "aid.painkiller", kit?.Painkillers),
        })
        {
            _aidButtons[name].Visible = kit is not null;
            if (kit is null) continue;
            _aidButtons[name].Text = _text.Text(key, left!.Value, _battle.Rules.MedikitTu);
            _aidButtons[name].Disabled = left == 0 || _selected!.Tu < _battle.Rules.MedikitTu;
        }

        var mind = _selected is { Type.PsiSkill: > 0 };
        foreach (var (name, key) in new[] { ("panic", "psi.panic"), ("control", "psi.control") })
        {
            _aidButtons[name].Visible = mind;
            if (!mind) continue;
            _aidButtons[name].Text = _text.Text(key, _battle.PsiCost(_selected!));
            _aidButtons[name].Disabled = _selected!.Tu < _battle.PsiCost(_selected);
        }

        var rod = _selected is not null && _battle.Held(_selected, ItemKind.Melee) is not null;
        _aidButtons["stun"].Visible = rod;
        if (!rod) return;
        _aidButtons["stun"].Text = _text.Text("aid.stun", _battle.StunRodCost(_selected!));
        _aidButtons["stun"].Disabled = _selected!.Tu < _battle.StunRodCost(_selected);
    }

    private void ChooseAid(MedikitUse use)
    {
        if (_busy || _selected is null || _battle.Held(_selected, ItemKind.Medikit) is null) return;
        Select(_selected);
        _aid = use;
        _costLabel.Text = _text.Text("battle.aidWho");
    }

    private void ChooseStun()
    {
        if (_busy || _selected is null || _battle.Held(_selected, ItemKind.Melee) is null) return;
        Select(_selected);
        _stunning = true;
        _costLabel.Text = _text.Text("battle.stunWho");
    }

    private void ChoosePsi(PsiAttackKind kind)
    {
        if (_busy || _selected is not { Type.PsiSkill: > 0 }) return;
        Select(_selected);
        _psi = kind;
        _costLabel.Text = _text.Text("battle.psiWho");
    }

    /// <summary>The next click after choosing a medikit use or the stun rod.</summary>
    private void ApplyTo(Unit? target)
    {
        var user = _selected!;
        if (_stunning)
        {
            var events = target is null ? new List<BattleEvent>() : _battle.Stun(user, target);
            Select(user);
            if (events.Count == 0) _costLabel.Text = _text.Text("battle.outOfReach");
            else Play(events);
            return;
        }

        var done = target is not null && _battle.UseMedikit(user, target, _aid!.Value);
        Select(user);
        _costLabel.Text = _text.Text(done ? "battle.treated" : "battle.noTreat");
        foreach (var view in _units) Settle(view);
        Refresh();
    }

    /// <summary>Lays down whoever is out and lifts whoever has come round.</summary>
    private void Settle(UnitView view, bool settled = false)
    {
        if (!view.Unit.Active)
        {
            if (_fallen.Add(view.Unit.Number)) view.Die(settled);
        }
        else if (_fallen.Remove(view.Unit.Number)) view.Rise();
    }

    private void Prime(int timer)
    {
        if (_busy || _selected is null || !_battle.Prime(_selected, timer)) return;
        Select(_selected);
    }

    private void ChooseThrow()
    {
        if (_busy || _selected is null || _battle.HeldThrowable(_selected) is null) return;
        ClearPath();
        _fireMode = null;
        _throwing = true;
        _costLabel.Text = _text.Text("battle.throwWhere");
        UpdateFireButtons();
    }

    private void ThrowAt(Position tile)
    {
        var unit = _selected!;
        var events = _battle.Throw(unit, tile);
        if (events.Count == 0)
        {
            _costLabel.Text = _text.Text("battle.noThrow");
            return;
        }

        Select(unit);
        Play(events);
    }

    private void UpdateFireButtons()
    {
        UpdateThrowButtons();
        UpdateAidButtons();
        foreach (var (kind, button) in _fireButtons)
        {
            var mode = _selected is not null && _battle.WeaponOf(_selected) is { } weapon ? Shooting.ModeOf(weapon, kind) : null;
            button.Visible = mode is not null;
            if (mode is null) continue;

            var accuracy = Mathf.RoundToInt((float)_battle.AccuracyOf(_selected!, kind)!.Value * 100);
            var cost = Shooting.Cost(_selected!, mode);
            button.Text = _text.Text($"fire.{kind.ToString().ToLowerInvariant()}", accuracy, cost);
            button.Disabled = _selected!.Tu < cost || _battle.AmmoOf(_selected) == 0
                || !_battle.Usable(_selected, _battle.ReadyWeapon(_selected)!);
            button.SetPressedNoSignal(_fireMode == kind);
        }
    }

    /// <summary>Picks a fire mode; the next click on an alien shoots. Picking it again cancels.</summary>
    private void ChooseFire(FireModeKind kind)
    {
        if (_busy || _selected is null || _fireButtons[kind] is { Visible: false } or { Disabled: true })
        {
            UpdateFireButtons();
            return;
        }

        var mode = _fireMode == kind ? (FireModeKind?)null : kind;
        ClearPath();
        _fireMode = mode;
        _costLabel.Text = _text.Text(mode is null ? "battle.hint" : "battle.target");
        UpdateFireButtons();
    }

    /// <summary>Shows the battle as it stands.</summary>
    private void Refresh() => ShowSight(_battle.VisibleTiles, _battle.SeenAliens);

    private void ShowSight(IReadOnlySet<Position> visible, IReadOnlySet<int> seen)
    {
        _seen = seen;
        _inView = visible;
        _view.ShowFog(visible, _battle.ExploredTiles);
        foreach (var view in _units)
        {
            view.Visible = IsShown(view);
            view.Hold(_battle.ReadyWeapon(view.Unit)?.Def.Id ?? "");
        }

        ShowItems();
        ShowHazards();
        _sightLabel.Text = seen.Count == 0 ? "" : _text.Text("battle.seen", seen.Count);
    }

    /// <summary>Marks the tiles where something lies.</summary>
    private void ShowItems()
    {
        foreach (var child in _items.GetChildren()) child.QueueFree();
        // A burning flare lights its surroundings.
        foreach (var (position, item) in _battle.GroundItems)
            if (item.Def.Kind == ItemKind.Flare && position.Level <= _level)
                _items.AddChild(new OmniLight3D
                {
                    LightColor = new Color("ffb060"),
                    LightEnergy = _battle.Night ? 2.5f : 0.6f,
                    OmniRange = _battle.Rules.FlareRadius * MapView.TileSize,
                    Position = MapView.ToWorld(position) + new Vector3(0, 1.2f, 0),
                });
        foreach (var position in _battle.GroundItems.Select(g => g.Position).Distinct())
            if (position.Level <= _level && _battle.ExploredTiles.Contains(position))
                _items.AddChild(Bricks.One("plate-2x2", "e8b23a", MapView.ToWorld(position) + new Vector3(-0.5f, 0, 0.5f)));
    }

    private void ShowHazards()
    {
        foreach (var child in _hazards.GetChildren()) child.QueueFree();
        var smoke = Flat(new Color(0.75f, 0.77f, 0.8f, 0.45f));
        var fire = Flat(new Color(1, 0.45f, 0.05f, 0.85f));
        foreach (var p in _battle.Smoke.Where(Shown))
            _hazards.AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 1.15f, Height = 1.7f, Material = smoke },
                Position = MapView.ToWorld(p) + new Vector3(0, 0.85f, 0),
            });
        foreach (var p in _battle.Fires.Where(Shown))
            foreach (var (x, z, h) in new[] { (-0.4f, 0.3f, 0.9f), (0.35f, -0.2f, 1.3f), (0.2f, 0.45f, 0.6f) })
                _hazards.AddChild(new MeshInstance3D
                {
                    Mesh = new CylinderMesh { TopRadius = 0, BottomRadius = 0.35f, Height = h, Material = fire },
                    Position = MapView.ToWorld(p) + new Vector3(x, h / 2, z),
                });

        bool Shown(Position p) => p.Level <= _level && _battle.ExploredTiles.Contains(p);
    }

    private static StandardMaterial3D Flat(Color color) => new()
    {
        AlbedoColor = color,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
    };

    private void ToggleInventory()
    {
        if (_inventory is not null)
        {
            _inventory.QueueFree();
            _inventory = null;
            Select(_selected);
            Refresh();
            return;
        }

        if (_busy || _selected is null) return;

        var shade = new ColorRect { Color = new Color(0.02f, 0.03f, 0.1f, 0.96f) };
        _layer.AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var column = new VBoxContainer { Position = new Vector2(24, 24) };
        shade.AddChild(column);
        column.AddChild(new InventoryPanel(_battle, _selected, _text, equipping: false));
        var close = new Button { Text = _text.Text("inv.close"), FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(200, 48), SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin };
        close.Pressed += ToggleInventory;
        column.AddChild(close);
        _inventory = shade;
    }

    // The dead stay where they fell.
    private bool IsShown(UnitView view) =>
        view.Position.Y <= _level * MapView.LevelHeight + 0.1f
        && (view.Unit.Faction == Faction.Player || _seen.Contains(view.Unit.Number) || _fallen.Contains(view.Unit.Number)
            || (view.Unit.Faction == Faction.Civilian && _inView.Contains(view.Unit.Position)));

    private string NameOf(Unit unit) =>
        unit.Faction == Faction.Player ? _text.Text("battle.unit", unit.Number) : _text.Text("psi.alien");

    private UnitView ViewOf(Unit unit) => _units.First(v => v.Unit == unit);

    private void ClearPath()
    {
        _goal = null;
        foreach (var child in _path.GetChildren()) child.QueueFree();
    }

    private void EndTurn()
    {
        if (_busy) return;
        var events = _battle.EndTurn();
        // Saved by itself at the start of each of the player's turns.
        if (_battle.Winner is null) Saves.Write(_battle);
        Select(_selected);
        _costLabel.Text = _text.Text("battle.alienTurn");
        if (events.Count == 0) Select(_selected);
        Play(events);
    }

    private void Click(Vector2 mouse)
    {
        if (_busy) return;

        if (_throwing && _selected is not null && TileAt(mouse) is { } spot)
        {
            ThrowAt(spot);
            return;
        }

        var unit = UnitAt(mouse);
        if (_selected is not null && _psi is { } attack)
        {
            var user = _selected;
            var events = unit is null ? new List<BattleEvent>() : _battle.PsiAttack(user, unit, attack);
            Select(user);
            if (events.Count == 0) _costLabel.Text = _text.Text("battle.psiNo");
            else Play(events);
            return;
        }
        if (_selected is not null && (_aid is not null || _stunning))
        {
            ApplyTo(unit);
            return;
        }
        if (unit is { Faction: Faction.Alien })
        {
            if (_selected is not null && _fireMode is { } kind) Shoot(_selected, unit, kind);
            return;
        }
        if (unit is not null || _selected is null || TileAt(mouse) is not { } tile)
        {
            // The unconscious can be treated but not ordered about.
            Select(unit is { Active: true, Faction: Faction.Player } ? unit : null);
            return;
        }

        if (tile == _goal)
        {
            Walk(_selected, tile);
            return;
        }

        var path = _battle.PlanMove(_selected, tile);
        if (path is null)
        {
            Select(_selected);
            return;
        }

        ShowPath(_selected, path);
        _goal = tile;
    }

    /// <summary>Yellow dots can be reached this turn, red ones cannot.</summary>
    private void ShowPath(Unit unit, IReadOnlyList<Step> path)
    {
        ClearPath();
        var reach = Battle.Affordable(unit, path);
        for (int i = 0; i < path.Count; i++)
        {
            var material = new StandardMaterial3D
            {
                AlbedoColor = new Color(i < reach ? "ffd23f" : "e0483c"),
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                NoDepthTest = true,
            };
            _path.AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 0.2f, Height = 0.4f, Material = material },
                Position = MapView.ToWorld(path[i].To) + new Vector3(0, 0.3f, 0),
            });
        }

        var key = reach < path.Count ? "battle.partial" : "battle.cost";
        _costLabel.Text = _text.Text(key, path.Sum(s => s.Tu), path.Sum(s => s.Energy));
    }

    private void Walk(Unit unit, Position goal)
    {
        var events = _battle.Move(unit, goal);
        Select(unit);
        Play(events);
    }

    private void Shoot(Unit shooter, Unit target, FireModeKind kind)
    {
        var events = _battle.Fire(shooter, target, kind);
        if (events.Count == 0)
        {
            _costLabel.Text = _text.Text("battle.noTu");
            return;
        }

        Select(shooter);
        Play(events);
    }

    /// <summary>Shows what happened, one event after another. Input waits until it is done.</summary>
    private void Play(IReadOnlyList<BattleEvent> events)
    {
        if (events.Count == 0)
        {
            if (_battle.Winner is { } over) ShowResult(over);
            return;
        }

        var tween = CreateTween();
        foreach (var e in events)
            switch (e)
            {
                case Moved moved:
                    var view = ViewOf(moved.Unit);
                    tween.TweenCallback(Callable.From(() =>
                    {
                        view.Show(moved.Facing, false);
                        view.Walk();
                    }));
                    // Aliens out of sight move at once.
                    var hidden = moved.Unit.Faction switch
                    {
                        Faction.Alien => !moved.SeenAliens.Contains(moved.Unit.Number),
                        Faction.Civilian => !moved.VisibleTiles.Contains(moved.To),
                        _ => false,
                    };
                    if (!hidden) tween.TweenCallback(Callable.From(() => Sound.Play("step")));
                    tween.TweenProperty(view, "position", MapView.ToWorld(moved.To), hidden ? 0.01 : 0.18);
                    tween.TweenCallback(Callable.From(() => ShowSight(moved.VisibleTiles, moved.SeenAliens)));
                    break;
                case Turned turned:
                    var turning = ViewOf(turned.Unit);
                    tween.TweenCallback(Callable.From(() =>
                    {
                        turning.Show(turned.Facing, turned.Unit.Kneeling);
                        ShowSight(turned.VisibleTiles, turned.SeenAliens);
                    }));
                    tween.TweenInterval(0.15);
                    break;
                case Thrown thrown:
                    tween.TweenCallback(Callable.From(() => ShowThrow(thrown)));
                    tween.TweenInterval(0.5);
                    break;
                case Burned burned:
                    tween.TweenCallback(Callable.From(() =>
                        ShowDamage(burned.Unit, ViewOf(burned.Unit).Position, burned.Damage, burned.Killed)));
                    tween.TweenInterval(0.3);
                    break;
                case Bled bled:
                    tween.TweenCallback(Callable.From(() =>
                        ShowDamage(bled.Unit, ViewOf(bled.Unit).Position, bled.Damage, bled.Killed)));
                    tween.TweenInterval(0.3);
                    break;
                case Panicked panic:
                    tween.TweenCallback(Callable.From(() => ShowPanic(panic)));
                    tween.TweenInterval(1.0);
                    break;
                case MindAttacked mind:
                    tween.TweenCallback(Callable.From(() =>
                    {
                        Sound.Play("mind");
                        _costLabel.Text = _text.Text(mind.Success ? "psi.success" : "psi.failed", NameOf(mind.Target));
                    }));
                    tween.TweenInterval(1.4);
                    break;
                case Stunned stunned:
                    tween.TweenCallback(Callable.From(() =>
                        ShowDamage(stunned.Target, ViewOf(stunned.Target).Position, stunned.Stun, false)));
                    tween.TweenInterval(0.4);
                    break;
                case Struck struck:
                    tween.TweenCallback(Callable.From(() =>
                        ShowDamage(struck.Target, ViewOf(struck.Target).Position, struck.Damage, struck.Killed)));
                    tween.TweenInterval(0.4);
                    break;
                case Exploded blast:
                    tween.TweenCallback(Callable.From(() => ShowBlast(blast)));
                    tween.TweenInterval(0.7);
                    break;
                case Destroyed broken:
                    tween.TweenCallback(Callable.From(() =>
                    {
                        _view.Replace(broken.At, broken.Terrain);
                        if (_battle.ExploredTiles.Contains(broken.At))
                            Burst(MapView.ToWorld(broken.At), 16, new[] { "c8412f", "e8e2d2", "9b968a" });
                        ShowSight(broken.VisibleTiles, broken.SeenAliens);
                    }));
                    break;
                case Fired fired:
                    tween.TweenCallback(Callable.From(() => ShowShot(fired)));
                    tween.TweenInterval(0.4);
                    break;
            }

        _busy = true;
        var follow = events[^1] is Moved last && last.Unit == _selected ? _selected : null;
        tween.Finished += () =>
        {
            _busy = false;
            // Follow a soldier who changed floor.
            ShowLevel(follow?.Position.Level ?? _level);
            foreach (var view in _units)
            {
                if (view.Unit.Active) view.Rest();
                Settle(view);
            }

            if (_selected is { Active: false }) Select(null);
            else Select(_selected);
            Refresh();
            if (_battle.Winner is { } winner) ShowResult(winner);
        };
    }

    /// <summary>Covers the battle with the result and the way on.</summary>
    private void ShowResult(Faction winner)
    {
        _busy = true;
        Sound.Play(winner == Faction.Player ? "won" : "lost");
        var shade = new ColorRect { Color = new Color(0, 0, 0.05f, 0.7f) };
        _layer.AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        var center = new CenterContainer();
        shade.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 24);
        center.AddChild(column);

        var title = new Label
        {
            Text = _text.Text(winner == Faction.Player ? "result.won" : "result.lost"),
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        title.AddThemeFontSizeOverride("font_size", 56);
        column.AddChild(title);

        var civilians = _battle.Units.Where(u => u.Faction == Faction.Civilian).ToList();
        if (civilians.Count > 0)
            column.AddChild(new Label
            {
                Text = _text.Text("result.civilians", civilians.Count(u => u.Alive), civilians.Count),
                HorizontalAlignment = HorizontalAlignment.Center,
            });

        var soldiers = _battle.Units.Where(u => u.Faction == Faction.Player).ToList();
        column.AddChild(new Label
        {
            Text = _text.Text("result.summary", _battle.Turn, soldiers.Count(u => u.Alive), soldiers.Count),
            HorizontalAlignment = HorizontalAlignment.Center,
        });

        // In a campaign the result is booked at once and the way out is back to the base.
        if (Settings.Campaign is { State.Out: not null } campaign)
        {
            Settings.Outcome = campaign.Finish(_battle);
            Saves.Write();
            var home = new Button { Text = _text.Text("result.base"), CustomMinimumSize = new Vector2(240, 56), SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
            home.Pressed += () => GetTree().ChangeSceneToFile("res://GlobeScene.tscn");
            column.AddChild(home);
            home.GrabFocus();
            return;
        }

        var again = new Button { Text = _text.Text("result.again"), CustomMinimumSize = new Vector2(240, 56), SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
        again.Pressed += () => GetTree().ChangeSceneToFile("res://EquipScreen.tscn");
        column.AddChild(again);
        var menu = new Button { Text = _text.Text("result.menu"), CustomMinimumSize = new Vector2(240, 56), SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
        menu.Pressed += () => GetTree().ChangeSceneToFile("res://TitleScreen.tscn");
        column.AddChild(menu);
        again.GrabFocus();
    }

    /// <summary>A tracer, the damage done, and the fall of anyone killed.</summary>
    private void ShowShot(Fired shot)
    {
        var from = ToWorld(shot.From);
        var to = ToWorld(shot.To);
        var material = new StandardMaterial3D
        {
            AlbedoColor = new Color(shot.Unit.Faction == Faction.Player ? "fff3a0" : "7dff6a"),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
        var tracer = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.08f, 0.08f, Mathf.Max(0.1f, from.DistanceTo(to))), Material = material },
        };
        AddChild(tracer);
        tracer.LookAtFromPosition((from + to) / 2, to, Vector3.Up);
        GetTree().CreateTimer(0.3).Timeout += tracer.QueueFree;
        ViewOf(shot.Unit).Shoot();
        Sound.Play(shot.Unit.Faction == Faction.Alien ? "alien_shot" : "shot");
        Flash(from, material.AlbedoColor, 0.12f);
        // Sparks where the shot ends, whether it met flesh or a wall.
        Flash(to, new Color("ffb347"), 0.2f);

        if (shot.Hit is { } hit) ShowDamage(hit, to, shot.Damage, shot.Killed);

        ShowSight(shot.VisibleTiles, shot.SeenAliens);
    }

    private void ShowDamage(Unit hit, Vector3 at, int damage, bool killed)
    {
        var number = new Label3D
        {
            Text = damage.ToString(),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            FontSize = 96,
            OutlineSize = 24,
            Modulate = new Color("ff6b5b"),
            Position = at + new Vector3(0, 1.2f, 0),
        };
        AddChild(number);
        GetTree().CreateTimer(1.0).Timeout += number.QueueFree;
        var falls = (killed || !hit.Active) && _fallen.Add(hit.Number);
        Sound.Play(falls ? "die" : "hit");
        if (falls) ViewOf(hit).Die();
    }

    private void ShowPanic(Panicked panic)
    {
        // Aliens nobody can see panic unnoticed.
        var view = ViewOf(panic.Unit);
        if (!IsShown(view)) return;
        var sign = new Label3D
        {
            Text = _text.Text($"panic.{panic.Kind.ToString().ToLowerInvariant()}"),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            FontSize = 72,
            OutlineSize = 20,
            Modulate = new Color("ffd23f"),
            Position = view.Position + new Vector3(0, 2.4f, 0),
        };
        AddChild(sign);
        GetTree().CreateTimer(1.2).Timeout += sign.QueueFree;
    }

    private void ShowThrow(Thrown thrown)
    {
        var ball = Bricks.One("plate-1x1-round", "e8b23a", Vector3.Zero);
        AddChild(ball);
        var from = MapView.ToWorld(thrown.From) + new Vector3(0, 1.4f, 0);
        var to = MapView.ToWorld(thrown.To) + new Vector3(0, 0.2f, 0);
        var tween = CreateTween();
        tween.TweenMethod(Callable.From((float t) => ball.Position = from.Lerp(to, t) + new Vector3(0, 8 * t * (1 - t), 0)), 0f, 1f, 0.45);
        tween.TweenCallback(Callable.From(ball.QueueFree));
        ShowSight(thrown.VisibleTiles, thrown.SeenAliens);
    }

    /// <summary>A fireball as wide as the blast.</summary>
    private void ShowBlast(Exploded blast)
    {
        // A smoke grenade has no blast: the cloud just appears.
        if (blast.Radius == 0)
        {
            ShowSight(blast.VisibleTiles, blast.SeenAliens);
            return;
        }

        Sound.Play("blast");
        Flash(MapView.ToWorld(blast.At) + Vector3.Up, new Color("ffb347"), 0.6f);
        Puffs(MapView.ToWorld(blast.At), blast.Radius);
        Burst(MapView.ToWorld(blast.At), 8 * blast.Radius, new[] { "4a4d57", "ff8c1a", "ffd21f" });

        var material = new StandardMaterial3D
        {
            AlbedoColor = new Color(1, 0.55f, 0.1f, 0.6f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
        var ball = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 1, Height = 2, Material = material },
            Position = MapView.ToWorld(blast.At),
            Scale = Vector3.One * 0.2f,
        };
        AddChild(ball);
        var tween = CreateTween();
        tween.TweenProperty(ball, "scale", new Vector3(1, 0.6f, 1) * (blast.Radius * MapView.TileSize), 0.35);
        tween.TweenProperty(material, "albedo_color:a", 0.0, 0.3);
        tween.TweenCallback(Callable.From(ball.QueueFree));

        foreach (var hit in blast.Hits)
            ShowDamage(hit.Unit, ViewOf(hit.Unit).Position, hit.Damage, hit.Killed);
        ShowSight(blast.VisibleTiles, blast.SeenAliens);
    }

    /// <summary>Bricks knocked loose; they are cleared away after a moment.</summary>
    private void Burst(Vector3 at, int count, string[] colours)
    {
        var debris = new Debris(count, colours, 3f) { Position = at };
        AddChild(debris);
        GetTree().CreateTimer(1.8).Timeout += debris.QueueFree;
    }

    /// <summary>A brief glow that also lights what is around it.</summary>
    private void Flash(Vector3 at, Color colour, float size)
    {
        var material = new StandardMaterial3D { AlbedoColor = colour, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        var glow = new MeshInstance3D { Mesh = new SphereMesh { Radius = size, Height = size * 2, Material = material }, Position = at };
        glow.AddChild(new OmniLight3D { LightColor = colour, LightEnergy = 2, OmniRange = 2 + size * 8 });
        AddChild(glow);
        GetTree().CreateTimer(0.12).Timeout += glow.QueueFree;
    }

    /// <summary>Smoke thrown up by a blast, rising and thinning.</summary>
    private void Puffs(Vector3 centre, int radius)
    {
        var material = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.35f, 0.33f, 0.3f, 0.7f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        };
        var mesh = new SphereMesh { Radius = 0.4f, Height = 0.8f, Material = material };
        var tween = CreateTween().SetParallel();
        for (int i = 0; i < 6; i++)
        {
            var angle = i * Mathf.Tau / 6;
            var out_ = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius * MapView.TileSize * 0.6f;
            var puff = new MeshInstance3D { Mesh = mesh, Position = centre + out_ * 0.3f };
            AddChild(puff);
            tween.TweenProperty(puff, "position", centre + out_ + Vector3.Up * 1.5f, 1.1);
            tween.TweenProperty(puff, "scale", Vector3.One * 2, 1.1);
            GetTree().CreateTimer(1.1).Timeout += puff.QueueFree;
        }

        tween.TweenProperty(material, "albedo_color:a", 0.0, 1.1);
    }

    private static Vector3 ToWorld(Point p) =>
        new((float)p.X * MapView.TileSize, (float)p.Z * MapView.LevelHeight, (float)p.Y * MapView.TileSize);

    private void Reload()
    {
        if (_busy || _selected is null || !_battle.Reload(_selected)) return;
        Select(_selected);
    }

    private void Kneel()
    {
        if (_busy || _selected is null) return;
        var events = _battle.Kneel(_selected);
        ViewOf(_selected).Show(_selected.Facing, _selected.Kneeling);
        Select(_selected);
        Refresh();
        Play(events);
    }

    private void TurnToMouse()
    {
        if (_busy || _selected is null || TileAt(GetViewport().GetMousePosition()) is not { } tile) return;
        var events = _battle.Face(_selected, tile);
        Select(_selected);
        Play(events);
    }

    /// <summary>The tile under the mouse on the visible level.</summary>
    private Position? TileAt(Vector2 mouse)
    {
        var camera = _camera.Camera;
        var plane = new Plane(Vector3.Up, _level * MapView.LevelHeight);
        if (plane.IntersectsRay(camera.ProjectRayOrigin(mouse), camera.ProjectRayNormal(mouse)) is not { } hit)
            return null;

        var p = new Position(Mathf.RoundToInt(hit.X / MapView.TileSize), Mathf.RoundToInt(hit.Z / MapView.TileSize), _level);
        return _map.Contains(p) ? p : null;
    }

    /// <summary>The soldier under the mouse, among those on visible levels.</summary>
    private Unit? UnitAt(Vector2 mouse)
    {
        var camera = _camera.Camera;
        return _units
            .Where(v => v.Visible && v.Unit.Alive)
            .Select(v => (v.Unit, Distance: camera.UnprojectPosition(v.Position + new Vector3(0, 0.8f, 0)).DistanceTo(mouse)))
            .Where(c => c.Distance < 30)
            .OrderBy(c => c.Distance)
            .Select(c => c.Unit)
            .FirstOrDefault();
    }

    private Label AddLabel()
    {
        var label = new Label();
        _hud.AddChild(label);
        return label;
    }

    private void ShowLevel(int level)
    {
        _level = Mathf.Clamp(level, 0, _map.Levels - 1);
        _view.ShowUpTo(_level);
        ClearPath();
        foreach (var view in _units) view.Visible = IsShown(view);
        _levelLabel.Text = _text.Text("battle.level", _level + 1, _map.Levels);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        // While the inventory is open only I and Esc reach the battle.
        if (_inventory is not null)
        {
            if (@event is InputEventKey { Pressed: true, Echo: false } k && (k.PhysicalKeycode == Key.I || k.Keycode == Key.Escape)) ToggleInventory();
            return;
        }

        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click)
        {
            Click(click.Position);
            return;
        }

        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;

        if (key.Keycode == Key.Escape)
        {
            if (_busy) return;
            if (_battle.Winner is null) Saves.Write(_battle);
            GetTree().ChangeSceneToFile("res://TitleScreen.tscn");
        }
        else if (key.PhysicalKeycode == Key.R) ShowLevel(_level + 1);
        else if (key.PhysicalKeycode == Key.F) ShowLevel(_level - 1);
        else if (key.PhysicalKeycode == Key.K) Kneel();
        else if (key.PhysicalKeycode == Key.L) Reload();
        else if (key.PhysicalKeycode == Key.I) ToggleInventory();
        else if (key.PhysicalKeycode == Key.T) TurnToMouse();
        else if (key.PhysicalKeycode == Key.Key1) ChooseFire(FireModeKind.Snap);
        else if (key.PhysicalKeycode == Key.Key2) ChooseFire(FireModeKind.Aimed);
        else if (key.PhysicalKeycode == Key.Key3) ChooseFire(FireModeKind.Auto);
        else if (key.PhysicalKeycode == Key.Key4) Prime(0);
        else if (key.PhysicalKeycode == Key.Key5) ChooseThrow();
        else if (key.PhysicalKeycode == Key.Key6) ChooseAid(MedikitUse.Heal);
        else if (key.PhysicalKeycode == Key.Key7) ChooseAid(MedikitUse.Stimulant);
        else if (key.PhysicalKeycode == Key.Key8) ChooseAid(MedikitUse.Painkiller);
        else if (key.PhysicalKeycode == Key.Key9) ChooseStun();
    }
}
