using System.Collections.Generic;
using System.Linq;
using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>The battle interface: darkened screen edges, bars over heads, compact actions and what is carried.</summary>
public partial class BattleScene
{
    private readonly Dictionary<int, (Panel Back, Panel Fill)> _tags = new();
    private Control _overhead = null!;
    private HBoxContainer _carried = null!;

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

    private void DressHud(CanvasLayer layer, PanelContainer sheet, Button endTurn, Button[] corner, HBoxContainer fire, HBoxContainer held, Label help)
    {
        var vignette = new ColorRect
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
        layer.AddChild(vignette);
        vignette.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        layer.MoveChild(vignette, 0);
        _overhead = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        layer.AddChild(_overhead);
        layer.MoveChild(_overhead, 1);

        sheet.AddThemeStyleboxOverride("panel", Flat(new Color(.06f, .07f, .05f, .76f), 16, new Color(.55f, .51f, .37f, .7f), 2, 12));

        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 6);
        layer.AddChild(top);
        foreach (var button in corner)
        {
            button.GetParent().RemoveChild(button);
            button.CustomMinimumSize = new Vector2(0, 34);
            Round(button, 17);
            top.AddChild(button);
        }

        top.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight, Control.LayoutPresetMode.Minsize, 12);
        top.GrowHorizontal = Control.GrowDirection.Begin;

        _squad = new SquadPanel(_text, NameOf, ChooseFromSquad);
        _squad.AddThemeStyleboxOverride("panel", Flat(new Color(.06f, .07f, .05f, .76f), 14, new Color(.55f, .51f, .37f, .7f), 2, 8));
        layer.AddChild(_squad);
        _squad.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        _squad.GrowHorizontal = Control.GrowDirection.Begin;
        _squad.OffsetLeft = _squad.OffsetRight = -12;
        _squad.OffsetTop = _squad.OffsetBottom = 54;

        // The map sits to the left of the squad list, whatever that list's width.
        _miniMap = new MiniMap(_text);
        _miniMap.AddThemeStyleboxOverride("panel", Flat(new Color(.06f, .07f, .05f, .76f), 14, new Color(.55f, .51f, .37f, .7f), 2, 8));
        _miniMap.Chosen += LookAtTile;
        layer.AddChild(_miniMap);
        _miniMap.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        _miniMap.GrowHorizontal = Control.GrowDirection.Begin;
        _miniMap.OffsetTop = _miniMap.OffsetBottom = 54;
        _squad.Resized += () => _miniMap.OffsetLeft = _miniMap.OffsetRight = -(12 + _squad.Size.X + 8);

        help.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft, Control.LayoutPresetMode.Minsize, 8);

        // Actions gather bottom right, growing leftwards as there are more of them.
        foreach (var button in _fireButtons.Values)
        {
            Round(button);
            button.CustomMinimumSize = new Vector2(112, 92);
            button.VerticalIconAlignment = VerticalAlignment.Top;
            button.IconAlignment = HorizontalAlignment.Center;
        }

        endTurn.GetParent().RemoveChild(endTurn);
        endTurn.CustomMinimumSize = new Vector2(120, 92);
        Round(endTurn, 30);
        endTurn.AddThemeFontSizeOverride("font_size", 17);
        fire.AddChild(endTurn);
        fire.AddThemeConstantOverride("separation", 8);
        Pin(fire, 32);

        foreach (var button in new[] { _holdButton, _reloadButton })
        {
            Round(button, 18);
            button.CustomMinimumSize = new Vector2(0, 38);
        }

        Pin(held, 132);

        _carried = new HBoxContainer();
        _carried.AddThemeConstantOverride("separation", 6);
        layer.AddChild(_carried);
        _carried.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
        _carried.GrowVertical = Control.GrowDirection.Begin;
        _carried.OffsetLeft = _carried.OffsetRight = 12;
        _carried.OffsetTop = _carried.OffsetBottom = -32;
    }

    private static void Pin(Control row, float above)
    {
        row.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
        row.GrowHorizontal = Control.GrowDirection.Begin;
        row.GrowVertical = Control.GrowDirection.Begin;
        row.OffsetLeft = row.OffsetRight = -12;
        row.OffsetTop = row.OffsetBottom = -above;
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
            System.Math.Clamp(at.X, 0, map.Width - 1) * MapView.TileSize, _camera.Position.Y,
            System.Math.Clamp(at.Y, 0, map.Depth - 1) * MapView.TileSize);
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
