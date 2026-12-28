using System;
using System.IO;
using System.Linq;
using Nightwatch.Core;
using Xunit;

public class LocalizerTests
{
    private static Localizer Load()
    {
        var localizer = new Localizer();
        foreach (var file in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "locale"), "*.json"))
            localizer.Add(Path.GetFileNameWithoutExtension(file), File.ReadAllText(file));
        return localizer;
    }

    [Fact]
    public void EveryLanguageHasTheSameKeys()
    {
        var text = Load();
        var english = text.Keys("en").Order().ToArray();
        foreach (var language in text.Languages)
            Assert.Equal(english, text.Keys(language).Order().ToArray());
    }

    [Fact]
    public void SwitchingChangesTheTextAndKeepsAccents()
    {
        var text = Load();
        Assert.Equal("Quit", text.Text("title.quit"));
        text.Next();
        Assert.Equal("Kilépés", text.Text("title.quit"));
    }

    [Fact]
    public void MissingTextShowsItsKey()
    {
        Assert.Equal("no.such.key", Load().Text("no.such.key"));
    }
}
