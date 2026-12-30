using System.Collections.Generic;
using Godot;

namespace Nightwatch.Game;

public enum PointerKind { Normal, Aim, Attack, Throw, Blocked }

/// <summary>The mouse pointer in battle. The sights are drawn here, so they need no picture files.</summary>
public static class Pointer
{
    private const int Size = 48;
    private static readonly Dictionary<PointerKind, ImageTexture> Drawn = [];
    private static PointerKind _current;

    public static void Set(PointerKind kind)
    {
        if (kind == _current) return;
        _current = kind;
        if (kind == PointerKind.Normal)
        {
            Input.SetCustomMouseCursor(null);
            return;
        }

        if (!Drawn.TryGetValue(kind, out var picture)) Drawn[kind] = picture = Draw(kind);
        Input.SetCustomMouseCursor(picture, Input.CursorShape.Arrow, new Vector2(Size / 2f, Size / 2f));
    }

    private static ImageTexture Draw(PointerKind kind)
    {
        var colour = new Color(kind switch
        {
            PointerKind.Attack => "ff4a36",
            PointerKind.Throw => "ffc430",
            PointerKind.Blocked => "a8a8a0",
            _ => "f0f4dc",
        });
        var image = Image.CreateEmpty(Size, Size, false, Image.Format.Rgba8);
        // A dark rim first, so the sight shows on sand and at night alike.
        Paint(image, kind, new Color("14130f"), 1.8f);
        Paint(image, kind, colour, 0);
        return ImageTexture.CreateFromImage(image);
    }

    private static void Paint(Image image, PointerKind kind, Color colour, float grow)
    {
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float dx = x - (Size - 1) / 2f, dy = y - (Size - 1) / 2f;
                float r = Mathf.Sqrt(dx * dx + dy * dy), across = Mathf.Min(Mathf.Abs(dx), Mathf.Abs(dy));
                var ring = Mathf.Abs(r - 14) <= 1.6f + grow;
                var ticks = across <= 1.5f + grow && r >= 9 - grow && r <= 21 + grow;
                var dot = r <= (kind == PointerKind.Attack ? 3.5f : 2) + grow;
                var on = kind switch
                {
                    PointerKind.Blocked => ring || (Mathf.Abs(dx - dy) <= 2.2f + grow && r <= 14),
                    PointerKind.Throw => ring || Mathf.Abs(r - 7) <= 1.2f + grow || dot,
                    _ => ring || ticks || dot,
                };
                if (on) image.SetPixel(x, y, colour);
            }
    }
}
