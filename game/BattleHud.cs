using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>The battle interface: the soldier card, messages, squad and map, the action bar and the marks over heads.</summary>
public partial class BattleScene
{
    private readonly Dictionary<int, (Panel Back, Panel Fill)> _tags = new();
    private Control _overhead = null!;
    private GridContainer _carried = null!;

    private static StyleBoxFlat Flat(Color colour, int corner, Color? border = null, int width = 0, int margin = 0)
    {
        var style = new StyleBoxFlat { BgColor = colour, BorderColor = border ?? colour };
        style.SetCornerRadiusAll(corner);
        style.SetBorderWidthAll(width);
        style.SetContentMarginAll(margin);
        return style;
    }

    /// <summary>A dark rounded button that lets the battle show through.</summary>
    private static void Round(Button button, int corner = 12)
    {
        var rim = new Color("8d8460");
        button.AddThemeStyleboxOverride("normal", Flat(new Color(.07f, .08f, .06f, .82f), corner, rim, 2, 8));
        button.AddThemeStyleboxOverride("hover", Flat(new Color(.16f, .18f, .12f, .92f), corner, new Color("cdbd8a"), 2, 8));
        button.AddThemeStyleboxOverride("pressed", Flat(new Color(.45f, .36f, .13f, .95f), corner, new Color("e0bd5c"), 2, 8));
        button.AddThemeStyleboxOverride("disabled", Flat(new Color(.07f, .08f, .06f, .6f), corner, new Color(.3f, .29f, .22f), 2, 8));
        button.AddThemeFontSizeOverride("font_size", 14);
    }

    private PanelContainer _bar = null!, _message = null!, _contacts = null!, _keys = null!;
    private PanelContainer _menu = null!;
    private HBoxContainer _fire = null!;
    private GridContainer _actions = null!;
    private Button _kneelButton = null!;

    private static PanelContainer Plate(int margin = 8)
    {
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", Flat(new Color(.06f, .07f, .05f, .8f), 14, new Color(.55f, .51f, .37f, .7f), 2, margin));
        return panel;
    }

    private static Button MakeButton(string text, Action press, Vector2 size)
    {
        // No keyboard focus, so game keys never press the button.
        var button = new Button { Text = text, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = size };
        Round(button, 10);
        button.Pressed += press;
        return button;
    }

    private static T Across<T>(T box, int gap) where T : Container
    {
        box.AddThemeConstantOverride("separation", gap);
        box.AddThemeConstantOverride("h_separation", gap);
        box.AddThemeConstantOverride("v_separation", gap);
        return box;
    }

    /// <summary>
    /// Who is chosen top left, what is going on top centre, the squad and map top right, and everything the chosen
    /// soldier can do in one bar along the bottom.
    /// </summary>
    private void BuildHud(CanvasLayer layer)
    {
        AddShade(layer);
        _overhead = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        layer.AddChild(_overhead);
        BuildCard(layer);
        BuildMessage(layer);
        BuildSquadAndMap(layer);
        BuildBar(layer);
        BuildMenu(layer);
        Hint.Show(layer, _text, "battle", new Vector2(450, 96));
    }

    private static void AddShade(CanvasLayer layer)
    {
        var shade = new ColorRect
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Material = new ShaderMaterial
            {
                Shader = new Shader
                {
                    Code = "shader_type canvas_item; void fragment() { float d = length((UV - 0.5) * vec2(1.25, 1.0)); " +
                           "COLOR = vec4(0.03, 0.04, 0.05, smoothstep(0.42, 0.85, d) * 0.75); }",
                },
            },
        };
        layer.AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    private void BuildCard(CanvasLayer layer)
    {
        var left = Across(new VBoxContainer { Position = new Vector2(12, 12), MouseFilter = Control.MouseFilterEnum.Ignore }, 8);
        layer.AddChild(left);

        var card = Plate(10);
        card.CustomMinimumSize = new Vector2(330, 0);
        left.AddChild(card);
        var column = new VBoxContainer();
        card.AddChild(column);
        var who = new HBoxContainer();
        column.AddChild(who);
        _face = Style.Image("face_soldier", 76, 76);
        who.AddChild(_face);
        var measures = new VBoxContainer();
        who.AddChild(measures);
        _unitLabel = Style.Title("", 17);
        measures.AddChild(_unitLabel);
        _bars = Across(new VBoxContainer(), 2);
        measures.AddChild(_bars);
        _tuBar = Style.Bar(new Color("5f8a2f"), 228);
        _energyBar = Style.Bar(new Color("a87a22"), 228);
        _healthBar = Style.Bar(new Color("a03c30"), 228);
        _moraleBar = Style.Bar(new Color("3d6a8c"), 228);
        foreach (var bar in new[] { _tuBar, _energyBar, _healthBar, _moraleBar }) _bars.AddChild(bar);
        _statsLabel = new Label();
        _statsLabel.AddThemeFontSizeOverride("font_size", 14);
        column.AddChild(_statsLabel);

        // Aliens in sight: a click on a face looks at that alien.
        _contacts = Plate();
        _contacts.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
        _contacts.Visible = false;
        left.AddChild(_contacts);
        var found = new VBoxContainer();
        _contacts.AddChild(found);
        _sightLabel = new Label();
        _sightLabel.AddThemeFontSizeOverride("font_size", 14);
        _sightLabel.AddThemeColorOverride("font_color", Style.Alert);
        found.AddChild(_sightLabel);
        _sighted = new HBoxContainer();
        found.AddChild(_sighted);
    }

    private void BuildMessage(CanvasLayer layer)
    {
        _message = Plate();
        _message.MouseFilter = Control.MouseFilterEnum.Ignore;
        layer.AddChild(_message);
        _costLabel = new Label
        {
            CustomMinimumSize = new Vector2(440, 0),
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        _costLabel.AddThemeColorOverride("font_color", Style.Brass);
        _message.AddChild(_costLabel);
        _message.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        _message.GrowHorizontal = Control.GrowDirection.Both;
        _message.OffsetLeft = _message.OffsetRight = 0;
        _message.OffsetTop = _message.OffsetBottom = 12;
    }

    private void BuildSquadAndMap(CanvasLayer layer)
    {
        _squad = new SquadPanel(_text, NameOf, ChooseFromSquad);
        _squad.AddThemeStyleboxOverride("panel", Flat(new Color(.06f, .07f, .05f, .8f), 14, new Color(.55f, .51f, .37f, .7f), 2, 8));
        layer.AddChild(_squad);
        _squad.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        _squad.GrowHorizontal = Control.GrowDirection.Begin;
        _squad.OffsetLeft = _squad.OffsetRight = -12;
        _squad.OffsetTop = _squad.OffsetBottom = 54;

        // The map sits to the left of the squad list, whatever that list's width.
        _miniMap = new MiniMap(_text);
        _miniMap.AddThemeStyleboxOverride("panel", Flat(new Color(.06f, .07f, .05f, .8f), 14, new Color(.55f, .51f, .37f, .7f), 2, 8));
        _miniMap.Chosen += LookAtTile;
        layer.AddChild(_miniMap);
        _miniMap.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        _miniMap.GrowHorizontal = Control.GrowDirection.Begin;
        _miniMap.OffsetTop = _miniMap.OffsetBottom = 54;
        _squad.Resized += () => _miniMap.OffsetLeft = _miniMap.OffsetRight = -(12 + _squad.Size.X + 8);
    }

    private void BuildBar(CanvasLayer layer)
    {
        // A full-width strip holds the bar in the middle, however wide it grows or shrinks.
        var strip = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        layer.AddChild(strip);
        strip.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
        strip.GrowVertical = Control.GrowDirection.Begin;
        strip.OffsetLeft = strip.OffsetRight = 0;
        strip.OffsetTop = strip.OffsetBottom = -10;
        _bar = Plate();
        strip.AddChild(_bar);
        var row = Across(new HBoxContainer(), 8);
        _bar.AddChild(row);

        // What is carried, two rows deep, so a full pack does not push the rest off the screen.
        _carried = Across(new GridContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter }, 4);
        row.AddChild(_carried);

        _fire = Across(new HBoxContainer(), 6);
        row.AddChild(_fire);
        foreach (var kind in new[] { FireModeKind.Snap, FireModeKind.Aimed, FireModeKind.Auto })
        {
            var button = MakeButton("", () => ChooseFire(kind), new Vector2(108, 94));
            button.ToggleMode = true;
            button.VerticalIconAlignment = VerticalAlignment.Top;
            button.IconAlignment = HorizontalAlignment.Center;
            _fire.AddChild(button);
            _fireButtons[kind] = button;
        }

        _actions = Across(new GridContainer { Columns = 2 }, 6);
        row.AddChild(_actions);
        var size = new Vector2(132, 44);
        _reloadButton = MakeButton("", Reload, size);
        _kneelButton = MakeButton("", Kneel, size);
        _holdButton = MakeButton("", () => ToggleHold(false), size);
        var bag = MakeButton(_text.Text("battle.inventory"), ToggleInventory, size);
        foreach (var button in new[] { _reloadButton, _kneelButton, _holdButton, bag }) _actions.AddChild(button);

        row.AddChild(new VSeparator());
        var floors = Across(new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center }, 2);
        row.AddChild(floors);
        floors.AddChild(MakeButton("R  ▲", () => ShowLevel(_level + 1), new Vector2(58, 32)));
        _levelLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        _levelLabel.AddThemeFontSizeOverride("font_size", 14);
        floors.AddChild(_levelLabel);
        floors.AddChild(MakeButton("F  ▼", () => ShowLevel(_level - 1), new Vector2(58, 32)));

        var endTurn = MakeButton(_text.Text("battle.endTurn"), EndTurn, new Vector2(116, 94));
        endTurn.AddThemeFontSizeOverride("font_size", 17);
        row.AddChild(endTurn);
    }

    /// <summary>The things rarely needed, behind one button.</summary>
    private void BuildMenu(CanvasLayer layer)
    {
        var corner = Across(new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }, 4);
        var size = new Vector2(190, 36);
        var open = MakeButton(_text.Text("battle.menu"), () => _menu.Visible = !_menu.Visible, new Vector2(96, 34));
        open.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
        corner.AddChild(open);
        _menu = new PanelContainer { Visible = false };
        _menu.AddThemeStyleboxOverride("panel", Flat(new Color(.06f, .07f, .05f), 14, new Color(.55f, .51f, .37f), 2, 8));
        corner.AddChild(_menu);
        var rows = Across(new VBoxContainer(), 4);
        _menu.AddChild(rows);

        rows.AddChild(MakeButton(_text.Text("battle.save"), () =>
        {
            if (_busy) return;
            _menu.Visible = false;
            Saves.Write(_battle);
            _costLabel.Text = _text.Text("battle.saved", Saves.Folder);
        }, size));
        rows.AddChild(MakeButton(_text.Text("battle.keys"), () =>
        {
            _menu.Visible = false;
            _keys.Visible = !_keys.Visible;
        }, size));

        // Two presses, so one stray click does not end the mission.
        Button abort = null!;
        abort = MakeButton(_text.Text("battle.abort"), () =>
        {
            if (_busy) return;
            if (abort.Text == _text.Text("battle.abort"))
            {
                abort.Text = _text.Text("battle.abortConfirm");
                GetTree().CreateTimer(3).Timeout += () => abort.Text = _text.Text("battle.abort");
                return;
            }

            _menu.Visible = false;
            _battle.Abort();
            ShowResult(Faction.Alien);
        }, size);
        rows.AddChild(abort);

        _keys = Plate(16);
        _keys.Visible = false;
        layer.AddChild(_keys);
        var list = new Label { Text = string.Join("\n", _text.Text("battle.help").Split("   ")) };
        list.AddThemeFontSizeOverride("font_size", 15);
        _keys.AddChild(list);
        _keys.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center, Control.LayoutPresetMode.Minsize);
        _keys.GrowHorizontal = _keys.GrowVertical = Control.GrowDirection.Both;

        // Last, so the open menu lies over the squad list.
        layer.AddChild(corner);
        corner.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        corner.GrowHorizontal = Control.GrowDirection.Begin;
        corner.OffsetLeft = corner.OffsetRight = -12;
        corner.OffsetTop = corner.OffsetBottom = 12;
    }

    private void UpdateKneelButton()
    {
        _kneelButton.Visible = _selected is { Active: true, Machine: false };
        if (!_kneelButton.Visible) return;
        var cost = _selected!.Kneeling ? _battle.Rules.StandTu : _battle.Rules.KneelTu;
        _kneelButton.Text = _text.Text(_selected.Kneeling ? "kneel.stand" : "kneel.down", cost);
        _kneelButton.Disabled = _selected.Tu < cost;
    }

    private void UpdateHud()
    {
        _message.Visible = _costLabel.Text.Length > 0;
        _carried.Visible = _fire.Visible = _actions.Visible = _selected is not null;
        _bar.Modulate = new Color(1, 1, 1, _busy ? 0.55f : 1);
    }

    private void LookAt(Unit unit)
    {
        if (_busy) return;
        ShowLevel(unit.Position.Level);
        LookAtTile(new Vector2(unit.Position.X, unit.Position.Y));
    }

    /// <summary>
    /// Health over your own people. Others get only a mark of their side: how hurt an alien is stays unknown
    /// until a mind probe tells.
    /// </summary>
    private void UpdateMap()
    {
        const float tile = MapView.TileSize;
        var dots = _units
            .Where(v => v.Unit.Active && !_fallen.Contains(v.Unit.Number) && (v.Unit.Faction == Faction.Player
                || _seen.Contains(v.Unit.Number) || (v.Unit.Faction == Faction.Civilian && _inView.Contains(v.Unit.Position))))
            .Select(v => new MiniMap.Dot(new Vector2(v.Position.X, v.Position.Z) / tile, v.Unit.Faction, v.Unit == _selected))
            .ToList();
        _miniMap.Show(_battle, _level, _inView, dots, _scanned, _camera.Rotation.Y, new Vector2(_camera.Position.X, _camera.Position.Z) / tile);
    }

    private void LookAtTile(Vector2 at)
    {
        var map = _battle.Map;
        _camera.Position = new Vector3(
            Math.Clamp(at.X, 0, map.Width - 1) * MapView.TileSize, _camera.Position.Y,
            Math.Clamp(at.Y, 0, map.Depth - 1) * MapView.TileSize);
    }

    private void UpdateOverhead()
    {
        foreach (var view in _units)
        {
            var unit = view.Unit;
            var shown = view.Visible && unit.Active;
            if (!_tags.TryGetValue(unit.Number, out var tag))
            {
                if (!shown) continue;
                var own = unit.Faction == Faction.Player;
                var back = new Panel { MouseFilter = Control.MouseFilterEnum.Ignore, Size = new Vector2(own ? 46 : 16, 8) };
                back.AddThemeStyleboxOverride("panel", Flat(new Color("14130f"), 4));
                var fill = new Panel { MouseFilter = Control.MouseFilterEnum.Ignore, Position = new Vector2(2, 2) };
                fill.AddThemeStyleboxOverride("panel", Flat(new Color(unit.Faction switch
                {
                    Faction.Player => "8fd14f",
                    Faction.Alien => "e0503c",
                    _ => "d8d2c0",
                }), 2));
                back.AddChild(fill);
                _overhead.AddChild(back);
                _tags[unit.Number] = tag = (back, fill);
            }

            tag.Back.Visible = shown;
            if (!shown) continue;
            var at = _camera.Camera.UnprojectPosition(view.Position + new Vector3(0, 2.35f, 0));
            tag.Back.Position = at - new Vector2(tag.Back.Size.X / 2, 4);
            var share = unit.Faction == Faction.Player ? Mathf.Clamp((float)unit.Health / unit.Type.Health, 0, 1) : 1;
            tag.Fill.Size = new Vector2((tag.Back.Size.X - 4) * share, 4);
        }
    }
}
