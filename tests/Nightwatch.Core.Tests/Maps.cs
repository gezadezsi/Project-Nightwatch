using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Nightwatch.Core;

internal static class Maps
{
    public static string Data(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", name));

    /// <summary>Builds a small map from rows of terrain symbols, one array per level.</summary>
    public static BattleMap From(params string[][] levels) => BattleMap.Load(
        Data("terrain.json"), JsonSerializer.Serialize(new { version = 1, levels }), "test map");
}
