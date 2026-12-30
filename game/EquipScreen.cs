using System.Collections.Generic;
using System.Linq;
using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>Kits out the squad before a battle.</summary>
public partial class EquipScreen : Control
{
    private Campaign? _campaign;

    public override void _Ready()
    {
        // A campaign mission is already set up; a quick battle is made here.
        var campaign = Settings.Campaign;
        var battle = campaign is null ? GameFiles.LoadMission(Settings.Mission, Settings.NewSeed()) : Settings.Battle!;
        if (campaign is null)
        {
            battle.Eased = Settings.Eased;
            battle.Night = Settings.Night;
        }

        _campaign = campaign;
        var text = GameFiles.LoadText();
        text.Use(Settings.Language);

        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        Style.Apply();
        Style.Backdrop(this);

        var column = new VBoxContainer { Position = new Vector2(16, 8) };
        AddChild(column);
        // What the squad is flying into.
        column.AddChild(Style.Title(
            text.Text("equip.briefing", text.Text($"mission.{battle.Mission}"), text.Text(battle.Night ? "time.night" : "time.day")), 20));
        var tabs = new HBoxContainer();
        column.AddChild(tabs);
        var stats = new Label();
        column.AddChild(stats);

        // Vehicles carry nothing that could be swapped.
        var soldiers = battle.Units.Where(u => u.Faction == Faction.Player && !u.Machine).ToList();
        var panel = new InventoryPanel(battle, soldiers[0], text, equipping: true);
        var frame = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        frame.AddChild(panel);
        column.AddChild(frame);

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
            var button = new Button { Text = soldier.Name.Length > 0 ? soldier.Name : text.Text("battle.unit", soldier.Number), ToggleMode = true, CustomMinimumSize = new Vector2(150, 96) };
            Style.Icon(button, Style.Portrait(soldier), 68, above: true);
            button.Pressed += () => Pick(soldier);
            tabs.AddChild(button);
            buttons.Add(button);
        }

        Pick(soldiers[0]);

        var start = new Button { Text = text.Text("equip.start"), CustomMinimumSize = new Vector2(156, 56) };
        start.Pressed += () =>
        {
            Settings.Battle = battle;
            if (campaign is not null)
            {
                campaign.BeginMission(battle);
                Saves.Write(battle);
            }

            GetTree().ChangeSceneToFile("res://BattleScene.tscn");
        };
        AddChild(start);
        start.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight, LayoutPresetMode.Minsize, 12);
        Hint.Show(this, text, "equip", new Vector2(820, 180));
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Keycode: Key.Escape }) return;

        if (_campaign is null)
        {
            GetTree().ChangeSceneToFile("res://TitleScreen.tscn");
            return;
        }

        _campaign.CancelDeployment();
        Settings.Battle = null;
        GetTree().ChangeSceneToFile("res://GlobeScene.tscn");
    }
}
