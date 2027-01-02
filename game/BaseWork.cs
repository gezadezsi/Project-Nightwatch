using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>
/// Research and the workshop: what there is on the left, each with how far it has got, and everything about the
/// one picked on the right.
/// </summary>
public partial class BaseScreen
{
    private static string _topic = "";
    private static string _product = "";
    private static bool _showDone;
    private static string _read = "";
    private int _listAt;

    private void DrawResearch()
    {
        var top = Row();
        top.AddThemeConstantOverride("separation", 24);
        Capacity(top, "research.busy", _campaign.ScientistsAtWork, State.Scientists);
        Capacity(top, "research.space", _campaign.ScientistsAtWork, _campaign.LabSpace);

        var views = Row();
        foreach (var done in new[] { false, true })
        {
            var button = Press(views, _text.Text(done ? "research.tab.done" : "research.tab.open",
                done ? State.Researched.Count : _campaign.OpenTopics.Count()), () =>
            {
                _showDone = done;
                Redraw();
            }, 200);
            button.ToggleMode = true;
            button.SetPressedNoSignal(done == _showDone);
        }

        if (_showDone)
        {
            // Newest first.
            var finished = State.Researched.Reverse().ToList();
            if (finished.Count == 0)
            {
                Line(_text.Text("research.noneDone"));
                return;
            }

            if (!finished.Contains(_read)) _read = finished[0];
            var (names, article) = Split();
            foreach (var id in finished)
                Entry(names, id == _read, null, _text.Text($"research.{id}"), "", 0, () => _read = id);
            article.AddChild(_text.Article(_campaign, _read, 620));
            return;
        }

        var topics = _campaign.OpenTopics.ToList();
        if (topics.Count == 0)
        {
            Line(_text.Text("base.nothingToResearch"));
            return;
        }

        if (topics.All(t => t.Id != _topic)) _topic = topics[0].Id;
        var (list, detail) = Split();
        foreach (var topic in topics)
        {
            var project = State.Projects.FirstOrDefault(p => p.Id == topic.Id);
            Entry(list, topic.Id == _topic, null, _text.Text($"research.{topic.Id}"),
                project is { Scientists: > 0 } ? _text.Text("research.working", project.Scientists) : "",
                project is null ? 0 : project.Progress * 100 / project.Cost, () => _topic = topic.Id);
        }

        var chosen = State.Projects.FirstOrDefault(p => p.Id == _topic);
        var staff = chosen?.Scientists ?? 0;
        var percent = chosen is null ? 0 : chosen.Progress * 100 / chosen.Cost;
        detail.AddChild(Style.Title(_text.Text($"research.{_topic}"), 24));
        Stepper(detail, _text.Text("research.assigned"), staff, [-5, -1, 1, 5], step => _campaign.Assign(_topic, step),
            step => step < 0 ? staff >= -step
                : step <= _campaign.IdleScientists && _campaign.ScientistsAtWork + step <= _campaign.LabSpace);
        var bar = Style.Bar(new Color("5f7f45"), 560);
        Style.Set(bar, percent, 100, $"{percent}%");
        detail.AddChild(bar);
        detail.AddChild(Note(staff == 0 ? _text.Text("work.nobody")
            : _text.Text("work.daysLeft", Days(chosen!.Cost - chosen.Progress, staff))));
    }

    private void DrawWorkshop()
    {
        var top = Row();
        top.AddThemeConstantOverride("separation", 24);
        Capacity(top, "workshop.busy", _campaign.EngineersAtWork, State.Engineers);
        Capacity(top, "workshop.space", _campaign.WorkshopUsed, _campaign.WorkshopSpace);

        var products = _campaign.OpenProducts.ToList();
        if (products.Count == 0)
        {
            Line(_text.Text("base.nothingToMake"));
            return;
        }

        if (products.All(p => p.Id != _product)) _product = products[0].Id;
        var (list, detail) = Split();
        foreach (var product in products)
        {
            var job = State.Jobs.FirstOrDefault(j => j.Id == product.Id);
            Entry(list, product.Id == _product, Picture(product), Made(product),
                job is null ? "" : _text.Text("workshop.queued", job.Remaining, job.Engineers),
                job is null ? 0 : job.Hours * 100 / product.Hours, () => _product = product.Id);
        }

        var chosen = products.First(p => p.Id == _product);
        var order = State.Jobs.FirstOrDefault(j => j.Id == _product);
        var ordered = order?.Remaining ?? 0;
        var staff = order?.Engineers ?? 0;

        var head = new HBoxContainer();
        detail.AddChild(head);
        head.AddChild(Style.Image(Picture(chosen), 120, 70));
        var names = new VBoxContainer();
        head.AddChild(names);
        names.AddChild(Style.Title(Made(chosen), 24));
        names.AddChild(Note(_text.Text("workshop.price", Money(chosen.Cost), chosen.Space)));
        foreach (var (material, count) in chosen.Materials ?? new())
        {
            var need = Note(_text.Text("workshop.material", Item(material), count, _campaign.Stock(material)));
            if (_campaign.Stock(material) < count) need.AddThemeColorOverride("font_color", Style.Alert);
            names.AddChild(need);
        }

        Stepper(detail, _text.Text("workshop.units"), ordered, [-1, 1], step => _campaign.Produce(_product, step),
            step => step < 0 ? order is not null
                : (order is not null || _campaign.WorkshopUsed + chosen.Space <= _campaign.WorkshopSpace)
                    && (!chosen.Craft || State.Craft.Count + _campaign.CraftOnOrder < _campaign.HangarSpace));
        Stepper(detail, _text.Text("workshop.assigned"), staff, [-5, -1, 1, 5], step => _campaign.Staff(_product, step),
            step => order is not null && (step < 0 ? staff >= -step
                : step <= _campaign.IdleEngineers && _campaign.WorkshopUsed + step <= _campaign.WorkshopSpace));

        var percent = order is null ? 0 : order.Hours * 100 / chosen.Hours;
        var bar = Style.Bar(new Color("5f7f45"), 560);
        Style.Set(bar, percent, 100, $"{percent}%");
        detail.AddChild(bar);
        detail.AddChild(Note(order is null ? _text.Text("workshop.notOrdered")
            : staff == 0 ? _text.Text("work.nobody")
            : _text.Text("workshop.days", Days(chosen.Hours - order.Hours, staff * 24),
                Days(chosen.Hours * ordered - order.Hours, staff * 24))));
    }

    private static string Picture(Product product) => product.Craft ? $"craft_{product.Id}" : $"item_{product.Id}";

    private static int Days(int left, int aDay) => Math.Max(1, (left + aDay - 1) / aDay);

    private static Label Note(string text)
    {
        var label = new Label { Text = text };
        label.AddThemeColorOverride("font_color", Style.Dim);
        return label;
    }

    /// <summary>How much of something is taken, as a named bar.</summary>
    private void Capacity(Container parent, string name, int used, int most)
    {
        var box = new HBoxContainer();
        parent.AddChild(box);
        box.AddChild(new Label { Text = _text.Text(name) });
        var bar = Style.Bar(new Color("8a7a3c"), 220);
        Style.Set(bar, used, most, _text.Text("work.of", used, most));
        box.AddChild(bar);
    }

    /// <summary>The list on the left and the sheet on the right.</summary>
    private (VBoxContainer List, VBoxContainer Detail) Split()
    {
        var columns = Row();
        columns.AddThemeConstantOverride("separation", 20);
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(520, 420), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        columns.AddChild(scroll);
        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(list);
        // The list stays where it was scrolled to when the screen is drawn again.
        var at = _listAt;
        scroll.GetVScrollBar().ValueChanged += value => _listAt = (int)value;
        Callable.From(() => { if (IsInstanceValid(scroll)) scroll.ScrollVertical = at; }).CallDeferred();

        var sheet = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkBegin };
        columns.AddChild(sheet);
        var detail = new VBoxContainer();
        detail.AddThemeConstantOverride("separation", 14);
        sheet.AddChild(detail);
        return (list, detail);
    }

    /// <summary>One line of the list: a name, who is on it, and a thin bar for how far it is.</summary>
    private void Entry(Container list, bool chosen, string? picture, string name, string status, int percent, Action pick)
    {
        var button = Press(list, "", () =>
        {
            pick();
            Redraw();
        }, 500);
        button.CustomMinimumSize = new Vector2(500, 48);
        button.ToggleMode = true;
        button.SetPressedNoSignal(chosen);

        var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        button.AddChild(line);
        line.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, 8);
        if (picture is not null) line.AddChild(Style.Image(picture, 56, 30));
        var title = new Label { Text = name, SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true, VerticalAlignment = VerticalAlignment.Center };
        line.AddChild(title);
        var note = new Label { Text = status, VerticalAlignment = VerticalAlignment.Center };
        line.AddChild(note);
        if (chosen)
            foreach (var label in new[] { title, note }) label.AddThemeColorOverride("font_color", new Color("1c1a10"));

        if (percent <= 0) return;
        var far = new ColorRect { Color = new Color("8fb866"), MouseFilter = MouseFilterEnum.Ignore };
        button.AddChild(far);
        far.Position = new Vector2(8, 42);
        far.Size = new Vector2(484 * percent / 100f, 3);
    }

    /// <summary>A named number with buttons either side of it.</summary>
    private void Stepper(Container parent, string name, int value, int[] steps, Func<int, bool> change, Func<int, bool> can)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        parent.AddChild(row);
        Cell(row, name, 240);
        foreach (var step in steps.Where(s => s < 0)) Do(row, step.ToString("+0;-0"), () => change(step), 60, can(step));
        var number = Style.Title(value.ToString(), 26);
        number.CustomMinimumSize = new Vector2(70, 0);
        number.HorizontalAlignment = HorizontalAlignment.Center;
        row.AddChild(number);
        foreach (var step in steps.Where(s => s > 0)) Do(row, step.ToString("+0;-0"), () => change(step), 60, can(step));
    }
}
