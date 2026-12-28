using System.Linq;
using Nightwatch.Core;
using Xunit;

public class GameRandomTests
{
    [Fact]
    public void SameSeedGivesSameResults()
    {
        var a = new GameRandom(1234);
        var b = new GameRandom(1234);
        var first = Enumerable.Range(0, 100).Select(_ => a.Range(0, 200)).ToArray();
        var second = Enumerable.Range(0, 100).Select(_ => b.Range(0, 200)).ToArray();
        Assert.Equal(first, second);
    }

    [Fact]
    public void SequenceMatchesSplitMix64()
    {
        Assert.Equal(0xE220A8397B1DCDAFUL, new GameRandom(0).NextUInt64());
    }

    [Fact]
    public void RangeStaysInsideBoundsAndReachesBothEnds()
    {
        var random = new GameRandom(7);
        var values = Enumerable.Range(0, 1000).Select(_ => random.Range(1, 3)).ToArray();
        Assert.Equal(new[] { 1, 2, 3 }, values.Distinct().Order().ToArray());
    }
}
