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
    private TextureRect _face = null!;
    private VBoxContainer _bars = null!;
    private ProgressBar _tuBar = null!, _energyBar = null!, _healthBar = null!, _moraleBar = null!;
    private HBoxContainer _sighted = null!;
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
    private Button _reloadButton = null!;
    private SquadPanel _squad = null!;
    private bool _throwing;
    private Item? _throwItem;
    private readonly Dictionary<string, Button> _aidButtons = new();
    private MedikitUse? _aid;
    private bool _stunning;
    private bool _probing;
    private PsiAttackKind? _psi;
    private CanvasLayer _layer = null!;
    private Control? _inventory;
    private readonly Node3D _items = new();
    private readonly Node3D _hazards = new();
    private readonly Dictionary<(Position, bool), Node3D> _clouds = new();
    private MeshInstance3D _cursor = null!;

    public override void _Ready()
    {
        _battle = Settings.Battle ?? GameFiles.LoadMission(null, Settings.NewSeed());
        Settings.Battle = null;
        _map = _battle.Map;
        _view = new MapView();
        AddChild(_view);
        _view.Build(_map);

        AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-42, -25, 0),
            LightColor = new Color(_battle.Night ? "9db4e8" : "ffdcaa"),
            LightEnergy = _battle.Night ? 0.18f : 1.55f,
            ShadowEnabled = true,
            DirectionalShadowMaxDistance = 140,
            ShadowBlur = 2.2f,
            ShadowOpacity = 0.8f,
        });
        AddChild(new WorldEnvironment
        {
            Environment = new Environment
            {
                BackgroundMode = Environment.BGMode.Color,
                BackgroundColor = new Color(_battle.Night ? "04060a" : "0b0d08"),
                AmbientLightSource = Environment.AmbientSource.Color,
                AmbientLightColor = new Color(_battle.Night ? "7f90cc" : "93a6c8"),
                AmbientLightEnergy = _battle.Night ? 0.3f : 0.75f,
                AdjustmentEnabled = true,
                AdjustmentContrast = 1.08f,
                AdjustmentSaturation = 0.94f,
            },
        });

        var max = new Vector2((_map.Width - 1) * MapView.TileSize, (_map.Depth - 1) * MapView.TileSize);
        _camera = new CameraRig();
        AddChild(_camera);
        // Start over the squad.
        var squad = _battle.Units.Where(u => u.Faction == Faction.Player).Select(u => MapView.ToWorld(u.Position)).ToList();
        _camera.Setup(squad.Aggregate(Vector3.Zero, (a, b) => a + b) / squad.Count, Vector2.Zero, max);

        _text = GameFiles.LoadText();
        _text.Use(Settings.Language);
        var layer = _layer = new CanvasLayer();
        AddChild(layer);
        Style.Apply();
        var sheet = new PanelContainer { Position = new Vector2(12, 12), CustomMinimumSize = new Vector2(360, 0) };
        layer.AddChild(sheet);
        _hud = new VBoxContainer();
        sheet.AddChild(_hud);
        _levelLabel = AddLabel();
        var who = new HBoxContainer();
        _hud.AddChild(who);
        _face = Style.Image("face_soldier", 84, 84);
        who.AddChild(_face);
        var measures = new VBoxContainer();
        who.AddChild(measures);
        _unitLabel = Style.Title("", 17);
        measures.AddChild(_unitLabel);
        _bars = new VBoxContainer();
        _bars.AddThemeConstantOverride("separation", 2);
        measures.AddChild(_bars);
        _tuBar = Style.Bar(new Color("5f8a2f"), 250);
        _energyBar = Style.Bar(new Color("a87a22"), 250);
        _healthBar = Style.Bar(new Color("a03c30"), 250);
        _moraleBar = Style.Bar(new Color("3d6a8c"), 250);
        foreach (var bar in new[] { _tuBar, _energyBar, _healthBar, _moraleBar }) _bars.AddChild(bar);
        _statsLabel = AddLabel();
        _costLabel = AddLabel();
        _costLabel.AddThemeColorOverride("font_color", Style.Brass);
        _sightLabel = AddLabel();
        _sightLabel.AddThemeColorOverride("font_color", Style.Alert);
        _sighted = new HBoxContainer();
        _hud.AddChild(_sighted);
        var help = new Label { Text = _text.Text("battle.help") };
        help.AddThemeFontSizeOverride("font_size", 13);
        help.AddThemeConstantOverride("outline_size", 4);
        help.AddThemeColorOverride("font_outline_color", Colors.Black);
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
        _cursor = Cursor();
        AddChild(_cursor);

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
        foreach (var (name, action) in new (string, System.Action)[] { ("prime0", () => Prime(0)), ("prime1", () => Prime(1)), ("throw", () => ChooseThrow()) })
        {
            var button = new Button { FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(150, 48), Visible = false };
            button.Pressed += action;
            held.AddChild(button);
            _throwButtons[name] = button;
        }

        _reloadButton = new Button { FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(150, 48), Visible = false };
        _reloadButton.Pressed += Reload;
        held.AddChild(_reloadButton);

        foreach (var (name, action) in new (string, System.Action)[]
        {
            ("heal", () => ChooseAid(MedikitUse.Heal)),
            ("stimulant", () => ChooseAid(MedikitUse.Stimulant)),
            ("painkiller", () => ChooseAid(MedikitUse.Painkiller)),
            ("stun", ChooseStun),
            ("panic", () => ChoosePsi(PsiAttackKind.Panic)),
            ("control", () => ChoosePsi(PsiAttackKind.Control)),
            ("scan", Scan),
            ("probe", ChooseProbe),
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

        DressHud(layer, sheet, endTurn, [bag, save, abort], fire, held, help);

        foreach (var unit in _battle.Units)
        {
            var view = new UnitView(unit, InHand(unit));
            AddChild(view);
            _units.Add(view);
            // A loaded battle may have units already down.
            Settle(view, atOnce: true);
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
        _probing = false;
        _psi = null;
        if (unit is not null && _battle.HasMind(unit)) Hint.Show(_layer, _text, "psi", new Vector2(450, 180));
        ClearPath();
        foreach (var view in _units) view.Selected = view.Unit == unit;
        _unitLabel.Text = unit is null ? _text.Text("battle.none") : NameOf(unit);
        _costLabel.Text = unit is null ? "" : _text.Text("battle.hint");
        UpdateStats();
        UpdateFireButtons();
    }

    private void UpdateStats()
    {
        var unit = _selected;
        _face.Visible = _bars.Visible = _statsLabel.Visible = unit is not null;
        if (unit is null) return;

        _face.Texture = Style.Picture(Style.Portrait(unit));
        Style.Set(_tuBar, unit.Tu, unit.MaxTu, _text.Text("hud.tu", unit.Tu, unit.MaxTu));
        Style.Set(_energyBar, unit.Energy, unit.Type.Energy, _text.Text("hud.energy", unit.Energy, unit.Type.Energy));
        Style.Set(_healthBar, unit.Health, unit.Type.Health, _text.Text("hud.health", unit.Health, unit.Type.Health));
        Style.Set(_moraleBar, unit.Morale, 100, _text.Text("hud.morale", unit.Morale));
        _statsLabel.Text = _text.Text("hud.detail", _battle.AmmoOf(unit), unit.Stun, unit.Wounds.Count)
            + (_battle.ReadyWeapon(unit) is { } weapon && !_battle.Usable(unit, weapon) ? "\n" + _text.Text("battle.locked") : "");
    }

    /// <summary>A portrait for each alien the squad can see.</summary>
    private void ShowSighted(IReadOnlySet<int> seen)
    {
        foreach (var child in _sighted.GetChildren()) child.QueueFree();
        foreach (var alien in _battle.Units.Where(u => u.Active && seen.Contains(u.Number)).Take(6))
        {
            var id = Style.Picture($"face_{alien.Type.Id}") is null ? alien.Type.Id.Split('_')[0] : alien.Type.Id;
            _sighted.AddChild(Style.Image($"face_{id}", 52, 52));
        }
    }

    /// <summary>What a unit has ready, or else holds, for its figure to show.</summary>
    private string? InHand(Unit unit) =>
        _battle.ReadyWeapon(unit)?.Def.Id
        ?? unit.Inventory.Items.FirstOrDefault(p => p.Slot is Slot.RightHand or Slot.LeftHand)?.Item.Def.Id;

    /// <summary>Shown for any weapon that takes clips; says why when it cannot be reloaded.</summary>
    private void UpdateReloadButton()
    {
        var weapon = _selected is null || _selected.Machine ? null : _battle.ReadyWeapon(_selected);
        _reloadButton.Visible = weapon?.Def.Clip is not null;
        if (!_reloadButton.Visible) return;

        var spare = _selected!.Inventory.Items.Any(p => p.Item.Def.Id == weapon!.Def.Clip && p.Item.Rounds > 0);
        _reloadButton.Text = _text.Text(_battle.CanReload(_selected) || (spare && _selected.Tu < _battle.Rules.ReloadTu)
            ? "reload.do" : spare ? "reload.full" : "reload.none", _battle.Rules.ReloadTu);
        _reloadButton.Disabled = !_battle.CanReload(_selected);
    }

    private void UpdateThrowButtons()
    {
        var item = _selected is null ? null : _battle.ThrowableToUse(_selected);
        foreach (var button in _throwButtons.Values) button.Visible = item is not null;
        if (item is null) return;

        // The fuse can be set by hand once it is drawn; throwing primes it anyway.
        var unprimed = item.Def.Primed && item.Timer < 0 && _battle.HeldThrowable(_selected!) == item;
        foreach (var (name, key) in new[] { ("prime0", "throw.now"), ("prime1", "throw.later") })
        {
            _throwButtons[name].Visible = unprimed;
            _throwButtons[name].Text = _text.Text(key, _battle.PrimeCost(_selected!));
            _throwButtons[name].Disabled = _selected!.Tu < _battle.PrimeCost(_selected);
        }

        var free = _battle.HandFor(_selected!, item) is not null;
        var what = _text.Text($"item.{item.Def.Id}");
        _throwButtons["throw"].Text = free
            ? _text.Text("throw.throw", what, _battle.QuickThrowCost(_selected!, item))
            : _text.Text("throw.hands", what);
        _throwButtons["throw"].Disabled = !free || _selected!.Tu < _battle.QuickThrowCost(_selected, item);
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

        var mind = _selected is not null && _battle.HasMind(_selected);
        UpdateDeviceButtons();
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

    private void UpdateDeviceButtons()
    {
        var scanner = _selected is not null && _battle.Held(_selected, ItemKind.Scanner) is not null;
        _aidButtons["scan"].Visible = scanner;
        if (scanner)
        {
            _aidButtons["scan"].Text = _text.Text("aid.scan", _battle.ScanCost(_selected!));
            _aidButtons["scan"].Disabled = !_battle.CanScan(_selected!);
        }

        var probe = _selected is not null && _battle.Held(_selected, ItemKind.Probe) is { } held && _battle.Usable(_selected, held);
        _aidButtons["probe"].Visible = probe;
        if (!probe) return;
        _aidButtons["probe"].Text = _text.Text("aid.probe", _battle.ProbeCost(_selected!));
        _aidButtons["probe"].Disabled = _selected!.Tu < _battle.ProbeCost(_selected);
    }

    /// <summary>Marks whatever the motion scanner picks up, until the next choice is made.</summary>
    private void Scan()
    {
        if (_busy || _selected is null || _battle.Scan(_selected) is not { } found) return;
        Select(_selected);
        var material = new StandardMaterial3D
        {
            AlbedoColor = new Color("ff5a4a"), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, NoDepthTest = true,
        };
        foreach (var at in found)
            _path.AddChild(new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = 0.35f, OuterRadius = 0.55f, Material = material },
                Position = MapView.ToWorld(at) + new Vector3(0, 0.4f, 0),
            });
        _costLabel.Text = _text.Text("battle.scanned", found.Count);
    }

    private void ChooseProbe()
    {
        if (_busy || _selected is null || _battle.Held(_selected, ItemKind.Probe) is null) return;
        Select(_selected);
        _probing = true;
        _costLabel.Text = _text.Text("battle.probeWho");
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
        if (_busy || _selected is null || !_battle.HasMind(_selected)) return;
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
    private void Settle(UnitView view, bool atOnce = false)
    {
        if (!view.Unit.Active)
        {
            if (_fallen.Add(view.Unit.Number)) view.Die(atOnce);
        }
        else
        {
            if (_fallen.Remove(view.Unit.Number)) view.Rise();
            // What is in hand may have changed.
            view.Wear(InHand(view.Unit));
        }
    }

    private void Prime(int timer)
    {
        if (_busy || _selected is null || !_battle.Prime(_selected, timer)) return;
        Select(_selected);
    }

    private void ChooseThrow(Item? chosen = null)
    {
        if (_busy || _selected is null || (chosen ?? _battle.ThrowableToUse(_selected)) is not { } item
            || _battle.HandFor(_selected, item) is null) return;
        _throwItem = item;
        _aid = null;
        _stunning = false;
        _probing = false;
        _psi = null;
        ClearPath();
        _fireMode = null;
        _throwing = true;
        _costLabel.Text = _text.Text("battle.throwWhere");
        UpdateFireButtons();
    }

    private void ThrowAt(Position tile)
    {
        var unit = _selected!;
        var events = _battle.QuickThrow(unit, _throwItem!, tile);
        if (events.Count == 0)
        {
            _costLabel.Text = _text.Text("battle.noThrow");
            Sound.Play("denied");
            return;
        }

        Select(unit);
        Play(events);
    }

    private void UpdateFireButtons()
    {
        UpdateThrowButtons();
        UpdateReloadButton();
        UpdateAidButtons();
        UpdateCarried();
        var held = _selected is null ? null : InHand(_selected);
        foreach (var button in _fireButtons.Values) Style.Icon(button, $"item_{held}", 72, above: true);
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
        foreach (var view in _units) view.Visible = IsShown(view);
        ShowItems();
        ShowHazards();
        _sightLabel.Text = seen.Count == 0 ? "" : _text.Text("battle.seen", seen.Count);
        ShowSighted(seen);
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
        foreach (var pile in _battle.GroundItems.GroupBy(g => g.Position))
        {
            var position = pile.Key;
            if (position.Level > _level || !_battle.ExploredTiles.Contains(position)) continue;
            // Up to three of the things themselves, lying side by side in a corner of the tile.
            var place = 0;
            foreach (var (_, item) in pile.Take(3))
            {
                if (!Models.Has(item.Def.Id)) continue;
                // The models lie along the barrel; turned so that their top faces up.
                var holder = new Node3D
                {
                    Position = MapView.ToWorld(position) + new Vector3(-0.6f + place * 0.22f, 0.08f, 0.75f),
                    Scale = Vector3.One * 1.3f,
                };
                var model = Models.New(item.Def.Id);
                model.Rotation = new Vector3(-Mathf.Pi / 2, 0, 0);
                model.Position = new Vector3(0, 0, 0.3f);
                holder.AddChild(model);
                _items.AddChild(holder);
                place++;
            }
        }
    }

    /// <summary>Keeps one cloud on each smoking tile and one flame on each burning one.</summary>
    private void ShowHazards()
    {
        var now = _battle.Smoke.Select(p => (p, false)).Concat(_battle.Fires.Select(p => (p, true))).ToHashSet();
        foreach (var key in _clouds.Keys.Where(k => !now.Contains(k)).ToList())
        {
            _clouds[key].QueueFree();
            _clouds.Remove(key);
        }

        foreach (var (position, burning) in now)
        {
            if (!_clouds.TryGetValue((position, burning), out var cloud))
            {
                cloud = burning ? Fire() : Smoke();
                cloud.Position = MapView.ToWorld(position);
                _hazards.AddChild(cloud);
                _clouds[(position, burning)] = cloud;
            }

            cloud.Visible = position.Level <= _level && _battle.ExploredTiles.Contains(position);
        }
    }

    private static Node3D Smoke() => Particles(14, 3.2, 0.62f, new Color(0.62f, 0.63f, 0.62f, 0.34f), 0.12f, 0.35f, false);

    private static Node3D Fire()
    {
        var fire = Particles(26, 0.8, 0.24f, new Color(1, 0.55f, 0.1f, 0.85f), 0.9f, 1.8f, true);
        fire.AddChild(new OmniLight3D { LightColor = new Color("ff8a30"), LightEnergy = 1.6f, OmniRange = 4, Position = Vector3.Up });
        var smoke = Particles(10, 2.6, 0.4f, new Color(0.12f, 0.11f, 0.1f, 0.4f), 0.5f, 0.9f, false);
        smoke.Position = Vector3.Up;
        fire.AddChild(smoke);
        return fire;
    }

    private static CpuParticles3D Particles(int amount, double life, float radius, Color colour, float slow, float fast, bool glowing)
    {
        var material = new StandardMaterial3D
        {
            AlbedoColor = colour,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            VertexColorUseAsAlbedo = true,
        };
        if (glowing) material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
        var fade = new Gradient();
        fade.SetColor(0, Colors.White);
        fade.SetColor(1, glowing ? new Color(0.8f, 0.2f, 0.1f, 0) : new Color(1, 1, 1, 0));
        return new CpuParticles3D
        {
            Mesh = new SphereMesh { Radius = radius, Height = radius * 2, RadialSegments = 10, Rings = 5, Material = material },
            Amount = amount,
            Lifetime = life,
            Preprocess = life,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3(0.75f, 0.2f, 0.75f),
            Direction = Vector3.Up,
            Spread = 15,
            Gravity = Vector3.Zero,
            InitialVelocityMin = slow,
            InitialVelocityMax = fast,
            ScaleAmountMin = 0.7f,
            ScaleAmountMax = 1.3f,
            ColorRamp = fade,
        };
    }

    private void ToggleInventory()
    {
        if (_inventory is not null)
        {
            _inventory.QueueFree();
            _inventory = null;
            Select(_selected);
            foreach (var view in _units) Settle(view);
            Refresh();
            return;
        }

        if (_busy || _selected is null) return;

        var shade = new ColorRect { Color = new Color(0.04f, 0.055f, 0.035f, 0.9f) };
        _layer.AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var sheet = new PanelContainer { Position = new Vector2(16, 16) };
        shade.AddChild(sheet);
        var column = new VBoxContainer();
        sheet.AddChild(column);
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

    /// <summary>A soldier goes by number, a vehicle by what it is.</summary>
    /// <summary>Chosen from the squad list: show the soldier's floor, and bring them into view if need be.</summary>
    private void ChooseFromSquad(Unit unit)
    {
        if (_busy || _inventory is not null || !unit.Active) return;
        ShowLevel(unit.Position.Level);
        Select(unit);
        var at = MapView.ToWorld(unit.Position);
        var onScreen = _camera.Camera.UnprojectPosition(at);
        if (!GetViewport().GetVisibleRect().Grow(-220).HasPoint(onScreen))
            _camera.Position = new Vector3(at.X, _camera.Position.Y, at.Z);
    }

    private string NameOf(Unit unit) => unit.Faction != Faction.Player ? _text.Text("psi.alien")
        : unit.Machine ? _text.Text($"item.{unit.Type.Id}") : unit.Name.Length > 0 ? unit.Name : _text.Text("battle.unit", unit.Number);

    private UnitView ViewOf(Unit unit) => _units.First(v => v.Unit == unit);

    private void ClearPath()
    {
        _goal = null;
        foreach (var child in _path.GetChildren()) child.QueueFree();
    }

    private void EndTurn()
    {
        if (_busy) return;
        Sound.Play("end_turn");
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
        if (_selected is not null && _probing)
        {
            var user = _selected;
            var read = unit is not null && _battle.Probe(user, unit);
            Select(user);
            _costLabel.Text = read
                ? _text.Text("battle.probed", unit!.Health, unit.Type.Health, unit.Tu, unit.Type.Reactions, unit.Type.Firing,
                    unit.Armour.Front, unit.Armour.Sides, unit.Armour.Rear)
                : _text.Text("battle.probeNo");
            return;
        }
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
            else if (_selected is not null) _costLabel.Text = _text.Text("battle.chooseShot");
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
            _costLabel.Text = _text.Text(_battle.WeaponOf(shooter)?.Guided == true ? "battle.noShot" : "battle.noTu");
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
        for (int i = 0; i < events.Count; i++)
        {
            var e = events[i];
            switch (e)
            {
                case Moved moved:
                    var view = ViewOf(moved.Unit);
                    // Aliens out of sight move at once.
                    var hidden = moved.Unit.Faction switch
                    {
                        Faction.Alien => !moved.SeenAliens.Contains(moved.Unit.Number),
                        Faction.Civilian => !moved.VisibleTiles.Contains(moved.To),
                        _ => false,
                    };
                    // A run of steps is one movement: it starts once and stops once.
                    var first = i == 0 || events[i - 1] is not Moved before || before.Unit != moved.Unit;
                    var last = i == events.Count - 1 || events[i + 1] is not Moved after || after.Unit != moved.Unit;
                    var from = first ? view.Position : MapView.ToWorld(((Moved)events[i - 1]).To);
                    var to = MapView.ToWorld(moved.To);
                    tween.TweenCallback(Callable.From(() =>
                    {
                        view.Show(moved.Facing, false);
                        if (first && !hidden) view.BeginMove();
                        if (hidden) return;
                        Sound.Play(view.Unit.Flies ? "hover" : view.Unit.Machine ? "engine" : "step");
                        if (_view.IsDoor(to)) Sound.Play("door");
                    }));
                    tween.TweenProperty(view, "position", to, hidden ? 0.01 : from.DistanceTo(to) / view.Speed);
                    tween.TweenCallback(Callable.From(() =>
                    {
                        if (last) view.EndMove();
                        ShowSight(moved.VisibleTiles, moved.SeenAliens);
                    }));
                    break;
                case Turned turned:
                    var turning = ViewOf(turned.Unit);
                    tween.TweenCallback(Callable.From(() =>
                    {
                        turning.Show(turned.Facing, turned.Unit.Kneeling);
                        ShowSight(turned.VisibleTiles, turned.SeenAliens);
                    }));
                    tween.TweenInterval(0.2);
                    break;
                case Thrown thrown:
                    var thrower = ViewOf(thrown.Unit);
                    tween.TweenCallback(Callable.From(() =>
                    {
                        thrower.LookTo(MapView.ToWorld(thrown.To));
                        thrower.Throw();
                        Sound.Play("throw");
                    }));
                    // The hand lets go at the top of the swing.
                    tween.TweenInterval(0.5);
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
                    Lunge(tween, stunned.Unit, stunned.Target);
                    tween.TweenCallback(Callable.From(() =>
                        ShowDamage(stunned.Target, ViewOf(stunned.Target).Position, stunned.Stun, false)));
                    tween.TweenInterval(0.4);
                    break;
                case Struck struck:
                    Lunge(tween, struck.Unit, struck.Target);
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
                        ShowSight(broken.VisibleTiles, broken.SeenAliens);
                    }));
                    break;
                case Fired fired:
                    // The weapon comes up once, before the first bullet of a burst.
                    if (i == 0 || events[i - 1] is not Fired previous || previous.Unit != fired.Unit)
                    {
                        tween.TweenCallback(Callable.From(() => ViewOf(fired.Unit).Aim(ToWorld(fired.To))));
                        tween.TweenInterval(0.35);
                    }

                    tween.TweenCallback(Callable.From(() => ShowShot(fired)));
                    var more = i < events.Count - 1 && events[i + 1] is Fired next && next.Unit == fired.Unit;
                    tween.TweenInterval(more ? 0.18 : 0.5);
                    break;
            }
        }

        _busy = true;
        var follow = events[^1] is Moved end && end.Unit == _selected ? _selected : null;
        tween.Finished += () =>
        {
            _busy = false;
            // Follow a soldier who changed floor.
            ShowLevel(follow?.Position.Level ?? _level);
            foreach (var view in _units) Settle(view);
            if (_selected is { Active: false }) Select(null);
            else Select(_selected);
            Refresh();
            if (_battle.Winner is { } winner) ShowResult(winner);
        };
    }

    private void Lunge(Tween tween, Unit attacker, Unit target)
    {
        var view = ViewOf(attacker);
        tween.TweenCallback(Callable.From(() =>
        {
            view.LookTo(ViewOf(target).Position);
            view.Strike();
        }));
        tween.TweenInterval(0.3);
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
        var sheet = new PanelContainer { CustomMinimumSize = new Vector2(620, 0) };
        center.AddChild(sheet);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 18);
        sheet.AddChild(column);

        var title = Style.Title(_text.Text(winner == Faction.Player ? "result.won" : "result.lost").ToUpperInvariant(), 52,
            winner == Faction.Player ? Style.Brass : Style.Alert);
        title.HorizontalAlignment = HorizontalAlignment.Center;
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
        // The squad as it came out of it: the fallen are dimmed.
        var faces = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
        column.AddChild(faces);
        foreach (var soldier in soldiers)
        {
            var face = Style.Image(Style.Portrait(soldier), 68, 68);
            if (!soldier.Alive) face.Modulate = new Color(0.45f, 0.2f, 0.2f, 0.75f);
            faces.AddChild(face);
        }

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
        var shooter = ViewOf(shot.Unit);
        shooter.LookTo(ToWorld(shot.To));
        shooter.Shoot();
        // A shooter nobody can see has no drawn barrel to start from.
        var from = shooter.Visible ? shooter.Muzzle : ToWorld(shot.From);
        var to = ToWorld(shot.To);
        var material = new StandardMaterial3D
        {
            AlbedoColor = new Color(shot.Unit.Faction == Faction.Player ? "fff3a0" : "7dff6a"),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
        var tracer = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.035f, 0.035f, Mathf.Max(0.1f, from.DistanceTo(to))), Material = material },
        };
        AddChild(tracer);
        tracer.LookAtFromPosition((from + to) / 2, to, Vector3.Up);
        GetTree().CreateTimer(0.09).Timeout += tracer.QueueFree;
        Sound.Play(Sound.Shot(InHand(shot.Unit)));
        Flash(from, material.AlbedoColor, 0.08f);
        // Sparks where the shot ends, whether it met flesh or a wall.
        Flash(to, new Color("ffb347"), 0.1f);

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
        else if (damage > 0 && !_fallen.Contains(hit.Number)) ViewOf(hit).Flinch();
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
        var ball = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.18f, Height = 0.36f, Material = new StandardMaterial3D { AlbedoColor = new Color("e8b23a") } },
        };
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
        if (_busy || _selected is null) return;
        if (!_battle.Reload(_selected))
        {
            Sound.Play("denied");
            return;
        }
        Sound.Play("reload");
        Select(_selected);
    }

    private void Kneel()
    {
        if (_busy || _selected is null) return;
        var events = _battle.Kneel(_selected);
        Sound.Play("kneel");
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

    public override void _Process(double delta)
    {
        _view.Face(_camera.Camera.GlobalBasis.Z);
        UpdateOverhead();
        _squad.Show(_battle.Units, _selected);
        Engine.TimeScale = _busy && Input.IsPhysicalKeyPressed(Key.Space) ? 3 : 1;
        var tile = _busy || _inventory is not null ? null : TileAt(GetViewport().GetMousePosition());
        _cursor.Visible = tile is { } p && _battle.ExploredTiles.Contains(p);
        if (tile is { } at) _cursor.Position = MapView.ToWorld(at) + new Vector3(0, 0.07f, 0);
        UpdatePointer(tile);
    }

    /// <summary>A sight over an enemy or while aiming; crossed out where a shot or throw cannot be made.</summary>
    private void UpdatePointer(Position? tile)
    {
        var mouse = GetViewport().GetMousePosition();
        var overButton = GetViewport().GuiGetHoveredControl() is BaseButton;
        if (_busy || _inventory is not null || overButton || _selected is not { Active: true, Faction: Faction.Player } unit)
            Pointer.Set(PointerKind.Normal);
        else if (_throwing)
            Pointer.Set(tile is { } to && _battle.CanQuickThrow(unit, _throwItem!, to) ? PointerKind.Throw : PointerKind.Blocked);
        else if (UnitAt(mouse) is { Faction: Faction.Alien })
            Pointer.Set(PointerKind.Attack);
        else
            Pointer.Set(_fireMode is null ? PointerKind.Normal : PointerKind.Aim);
    }

    public override void _ExitTree()
    {
        Engine.TimeScale = 1;
        Pointer.Set(PointerKind.Normal);
    }

    /// <summary>The corners of the tile under the mouse.</summary>
    private static MeshInstance3D Cursor()
    {
        var material = new StandardMaterial3D { AlbedoColor = new Color("e8f0c8"), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        var cursor = new MeshInstance3D();
        const float Half = MapView.TileSize / 2 - 0.08f;
        foreach (var x in new[] { -1f, 1f })
            foreach (var z in new[] { -1f, 1f })
            {
                cursor.AddChild(new MeshInstance3D
                {
                    Mesh = new BoxMesh { Size = new Vector3(0.45f, 0.02f, 0.05f), Material = material },
                    Position = new Vector3(x * (Half - 0.22f), 0, z * Half),
                });
                cursor.AddChild(new MeshInstance3D
                {
                    Mesh = new BoxMesh { Size = new Vector3(0.05f, 0.02f, 0.45f), Material = material },
                    Position = new Vector3(x * Half, 0, z * (Half - 0.22f)),
                });
            }

        return cursor;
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
            // Anywhere on the figure counts, from boots to helmet, at any zoom.
            .Select(v => (v.Unit, Distance: Geometry2D.GetClosestPointToSegment(mouse,
                camera.UnprojectPosition(v.Position + new Vector3(0, 0.2f, 0)),
                camera.UnprojectPosition(v.Position + new Vector3(0, 1.7f, 0))).DistanceTo(mouse)))
            .Where(c => c.Distance < 26)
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
            // Esc first puts down whatever is being aimed.
            if (_throwing || _fireMode is not null || _aid is not null || _stunning || _probing || _psi is not null)
            {
                Select(_selected);
                return;
            }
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
