using Godot;

namespace Nightwatch.Game;

/// <summary>A small drawn pictogram for one of a soldier's stats.</summary>
public partial class StatIcon : Control
{
    private string _stat = "";

    public StatIcon() { }

    public StatIcon(string stat)
    {
        _stat = stat;
        CustomMinimumSize = new Vector2(20, 20);
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw()
    {
        var colour = new Color(_stat switch
        {
            "tu" => "8fc7e8", "energy" => "f2d35a", "health" => "e06a5f", "bravery" => "e0b64a",
            "reactions" => "f29a4a", "firing" => "9fce72", "throwing" => "b9c58a", "strength" => "c9b39a",
            _ => "b48ae0",
        });
        void Line(float x1, float y1, float x2, float y2, float width = 2) => DrawLine(new(x1, y1), new(x2, y2), colour, width, true);
        void Ring(float x, float y, float r) => DrawArc(new(x, y), r, 0, Mathf.Tau, 24, colour, 2, true);
        void Shape(params Vector2[] points) => DrawColoredPolygon(points, colour);

        switch (_stat)
        {
            case "tu": // a clock
                Ring(10, 10, 8);
                Line(10, 10, 10, 4.5f);
                Line(10, 10, 14, 12);
                break;
            case "energy": // a lightning bolt
                Shape(new(12, 1), new(4, 11.5f), new(9.5f, 11.5f), new(7.5f, 19), new(16, 8), new(10.5f, 8));
                break;
            case "health": // a cross
                DrawRect(new Rect2(7.5f, 2, 5, 16), colour);
                DrawRect(new Rect2(2, 7.5f, 16, 5), colour);
                break;
            case "bravery": // a shield
                Shape(new(3, 3), new(10, 1), new(17, 3), new(16, 12), new(10, 19), new(4, 12));
                break;
            case "reactions": // an eye
                DrawPolyline([new(1, 10), new(5, 5.5f), new(10, 4), new(15, 5.5f), new(19, 10), new(15, 14.5f), new(10, 16), new(5, 14.5f), new(1, 10)], colour, 2, true);
                DrawCircle(new Vector2(10, 10), 3.2f, colour);
                break;
            case "firing": // crosshairs
                Ring(10, 10, 6.5f);
                Line(10, 0, 10, 6);
                Line(10, 14, 10, 20);
                Line(0, 10, 6, 10);
                Line(14, 10, 20, 10);
                break;
            case "throwing": // a grenade
                DrawCircle(new Vector2(9.5f, 12.5f), 6, colour);
                DrawRect(new Rect2(7, 3.5f, 5, 4), colour);
                Line(11, 4, 16, 4);
                Line(16, 4, 16.5f, 11);
                break;
            case "strength": // a barbell
                Line(2, 10, 18, 10);
                DrawRect(new Rect2(3, 4, 3.5f, 12), colour);
                DrawRect(new Rect2(13.5f, 4, 3.5f, 12), colour);
                break;
            case "psiStrength": // a mind: rings
                Ring(10, 10, 8);
                Ring(10, 10, 4);
                DrawCircle(new Vector2(10, 10), 1.5f, colour);
                break;
            default: // psi skill: a star
                Shape(new(10, 1), new(12.3f, 7.7f), new(19, 10), new(12.3f, 12.3f), new(10, 19), new(7.7f, 12.3f), new(1, 10), new(7.7f, 7.7f));
                break;
        }
    }
}
