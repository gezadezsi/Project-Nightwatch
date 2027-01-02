using Godot;

namespace Nightwatch.Game;

/// <summary>The medal, drawn: a ribbon with a heart hanging from it.</summary>
public partial class PurpleHeart : Control
{
    public PurpleHeart() => CustomMinimumSize = new Vector2(16, 20);

    public override void _Draw()
    {
        var purple = new Color("8a4fbf");
        var gold = new Color("e0b64a");
        DrawRect(new Rect2(3, 0, 10, 6), purple);
        DrawRect(new Rect2(3, 0, 2, 6), Colors.White);
        DrawRect(new Rect2(11, 0, 2, 6), Colors.White);
        Vector2[] heart = [new(8, 10), new(11, 7.5f), new(14.5f, 10), new(13.5f, 14), new(8, 19), new(2.5f, 14), new(1.5f, 10), new(5, 7.5f)];
        DrawColoredPolygon(heart, purple);
        DrawPolyline([.. heart, heart[0]], gold, 1.2f, true);
    }
}
