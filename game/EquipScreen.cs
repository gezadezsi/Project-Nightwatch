using System.Collections.Generic;
using System.Linq;
using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>Kits out the squad before a battle.</summary>
public partial class EquipScreen : Control
{
    public override void _Ready()
    {
        var battle = GameFiles.LoadMission(Settings.Mission, Settings.NewSeed());
        battle.Eased = Settings.Eased;
        battle.Night = Settings.Night;
        var text = GameFiles.LoadText();
        text.Use(Settings.Language);

        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var background = new ColorRect { Color = new Color("101a33") };
        background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(background);

        var column = new VBoxContainer { Position = new Vector2(24, 16) };
        AddChild(column);
        // What the squad is flying into.
        column.AddChild(new Label
        {
            Text = text.Text("equip.briefing", text.Text($"mission.{battle.Mission}"), text.Text(battle.Night ? "time.night" : "time.day")),
        });
        var tabs = new HBoxContainer();
        column.AddChild(tabs);
        var stats = new Label();
        column.AddChild(stats);

        var soldiers = battle.Units.Where(u => u.Faction == Faction.Player).ToList();
        var panel = new InventoryPanel(battle, soldiers[0], text, equipping: true);
        column.AddChild(panel);

        var buttons = new List<Button>();
        void Pick(Unit unit)
        {
            panel.ShowUnit(unit);
            var type = unit.Type;
            stats.Text = text.Text("equip.stats", type.Tu, type.Health, type.Strength, type.Reactions, type.Firing, type.Throwing, type.Bravery);
            for (int i = 0; i < buttons.Count; i++) buttons[i].SetPressedNoSignal(soldiers[i] == unit);
        }

        foreach (var soldier in soldiers)
        {
            var button = new Button { Text = text.Text("battle.unit", soldier.Number), ToggleMode = true, CustomMinimumSize = new Vector2(150, 40) };
            button.Pressed += () => Pick(soldier);
            tabs.AddChild(button);
            buttons.Add(button);
        }

        Pick(soldiers[0]);

        var start = new Button { Text = text.Text("equip.start"), CustomMinimumSize = new Vector2(220, 56) };
        start.Pressed += () =>
        {
            Settings.Battle = battle;
            GetTree().ChangeSceneToFile("res://BattleScene.tscn");
        };
        AddChild(start);
        start.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight, LayoutPresetMode.Minsize, 24);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Keycode: Key.Escape }) GetTree().ChangeSceneToFile("res://TitleScreen.tscn");
    }
}
