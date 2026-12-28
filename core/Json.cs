using System.Text.Json;
using System.Text.Json.Serialization;

namespace Nightwatch.Core;

/// <summary>Strict reading of data files, with the file name in every error.</summary>
internal static class Json
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    public static T Read<T>(string json, string source) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, Options)
                ?? throw new DataException($"{source}: the file is empty.");
        }
        catch (JsonException e)
        {
            throw new DataException($"{source}: {e.Message}", e);
        }
    }
}
