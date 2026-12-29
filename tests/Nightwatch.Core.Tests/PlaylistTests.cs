using Nightwatch.Core;
using Xunit;

namespace Nightwatch.Core.Tests;

public class PlaylistTests
{
    private static readonly string[] Tracks = ["a.mp3", "b.mp3", "c.mp3"];

    [Fact]
    public void RepeatOneStaysAndInOrderGoesRound()
    {
        Assert.Equal("b.mp3", Playlist.After(Tracks, "b.mp3", MusicMode.RepeatOne));
        Assert.Equal("c.mp3", Playlist.After(Tracks, "b.mp3", MusicMode.InOrder));
        Assert.Equal("a.mp3", Playlist.After(Tracks, "c.mp3", MusicMode.InOrder));
        Assert.Equal("c.mp3", Playlist.Step(Tracks, "a.mp3", -1));
    }

    [Fact]
    public void AMissingTrackFallsBackToTheFirst()
    {
        Assert.Equal("a.mp3", Playlist.Choose(Tracks, "gone.mp3"));
        Assert.Equal("a.mp3", Playlist.After(Tracks, "gone.mp3", MusicMode.InOrder));
        Assert.Null(Playlist.Choose([], "a.mp3"));
        Assert.Null(Playlist.After([], null, MusicMode.RepeatOne));
    }
}
