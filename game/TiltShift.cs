using Godot;

namespace Nightwatch.Game;

/// <summary>A light blur at the top and bottom edges, which makes the battlefield look like a toy set.</summary>
public static class TiltShift
{
    private const string Code = """
        shader_type canvas_item;
        uniform sampler2D screen : hint_screen_texture, filter_linear;
        void fragment() {
            float radius = smoothstep(0.3, 0.52, abs(SCREEN_UV.y - 0.52)) * 2.0;
            vec3 sum = vec3(0.0);
            for (int x = -2; x <= 2; x++)
                for (int y = -2; y <= 2; y++)
                    sum += texture(screen, SCREEN_UV + vec2(float(x), float(y)) * SCREEN_PIXEL_SIZE * radius).rgb;
            COLOR = vec4(sum / 25.0, 1.0);
        }
        """;

    public static CanvasLayer Layer()
    {
        var rect = new ColorRect
        {
            Material = new ShaderMaterial { Shader = new Shader { Code = Code } },
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        // Below the HUD's layer, so text and buttons stay sharp.
        var layer = new CanvasLayer { Layer = -1 };
        layer.AddChild(rect);
        return layer;
    }
}
