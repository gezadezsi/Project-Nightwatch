using System;
using System.IO;
using Nightwatch.Core;
using Xunit;

public class WeaponCatalogTests
{
    [Fact]
    public void ShippedWeaponFileIsValid()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "data", "weapons.json");
        var weapons = WeaponCatalog.Load(File.ReadAllText(path), path);
        Assert.Equal(30, weapons["rifle"].Power);
        Assert.Null(weapons["pistol"].Auto);
    }

    [Theory]
    [InlineData("""{"version":1,"weapons":[{"id":"x","power":0,"ammo":1,"snap":{"accuracy":1,"tuPercent":1}}]}""", "power")]
    [InlineData("""{"version":1,"weapons":[{"id":"x","power":1,"ammo":1}]}""", "no fire mode")]
    [InlineData("""{"version":1,"weapons":[{"id":"x","ammo":1}]}""", "power")]
    [InlineData("""{"version":1,"weapons":[null]}""", "id")]
    [InlineData("not json", "bad.json")]
    public void InvalidFileIsRejectedWithAClearMessage(string json, string expected)
    {
        var error = Assert.Throws<DataException>(() => WeaponCatalog.Load(json, "bad.json"));
        Assert.Contains(expected, error.Message);
    }
}
