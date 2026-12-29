using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Nightwatch.Core;

public sealed record FireMode(int Accuracy, int TuPercent);

public sealed record Weapon(string Id, int Power, int Ammo, FireMode? Snap = null, FireMode? Aimed = null, FireMode? Auto = null, bool TwoHanded = false, bool Unlimited = false,
    bool Explosive = false, bool Stun = false, bool Guided = false, int Falloff = 0);

public static class WeaponCatalog
{
    private sealed record WeaponFile(int Version, List<Weapon?> Weapons);

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };

    public static IReadOnlyDictionary<string, Weapon> Load(string json, string source)
    {
        WeaponFile? file;
        try
        {
            file = JsonSerializer.Deserialize<WeaponFile>(json, Options);
        }
        catch (JsonException e)
        {
            throw new DataException($"{source}: {e.Message}", e);
        }

        if (file is null || file.Version != 1) throw new DataException($"{source}: version must be 1.");

        var result = new Dictionary<string, Weapon>();
        foreach (var weapon in file.Weapons)
        {
            if (weapon is null || string.IsNullOrWhiteSpace(weapon.Id))
                throw new DataException($"{source}: every weapon needs an id.");

            var where = $"{source}: weapon '{weapon.Id}'";
            if (weapon.Power <= 0) throw new DataException($"{where} needs power above 0.");
            if (weapon.Ammo <= 0) throw new DataException($"{where} needs ammo above 0.");
            if (weapon.Snap is null && weapon.Aimed is null && weapon.Auto is null)
                throw new DataException($"{where} has no fire mode.");

            foreach (var mode in new[] { weapon.Snap, weapon.Aimed, weapon.Auto })
                if (mode is not null && (mode.Accuracy <= 0 || mode.TuPercent is <= 0 or > 100))
                    throw new DataException($"{where} has a fire mode with a value out of range.");

            if (!result.TryAdd(weapon.Id, weapon)) throw new DataException($"{where} appears twice.");
        }

        return result;
    }
}
