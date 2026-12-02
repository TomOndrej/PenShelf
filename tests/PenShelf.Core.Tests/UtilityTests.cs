using PenShelf.Core;

namespace PenShelf.Core.Tests;

public class UtilityTests
{
    [Fact]
    public void LruCache_EvictsLeastRecentlyUsed()
    {
        var cache = new LruCache<string, int>(2);
        cache.Set("a", 1);
        cache.Set("b", 2);
        Assert.True(cache.TryGet("a", out _)); // "a" becomes most recent
        cache.Set("c", 3);                     // evicts "b"

        Assert.False(cache.TryGet("b", out _));
        Assert.True(cache.TryGet("a", out var a));
        Assert.Equal(1, a);
        Assert.True(cache.TryGet("c", out _));
        Assert.Equal(2, cache.Count);
    }

    [Fact]
    public void LruCache_ReplacesExistingKeyWithoutEvicting()
    {
        var cache = new LruCache<string, int>(2);
        cache.Set("a", 1);
        cache.Set("b", 2);
        cache.Set("a", 10);

        Assert.Equal(2, cache.Count);
        Assert.True(cache.TryGet("a", out var a));
        Assert.Equal(10, a);
        Assert.True(cache.TryGet("b", out _));
    }

    [Fact]
    public void LruCache_RejectsZeroCapacity() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new LruCache<string, int>(0));

    [Theory]
    [InlineData("https://www.kouzelnecteni.cz/velka-kniha-her", true)]
    [InlineData("http://www.kouzelnecteni.cz/velka-kniha-her", false)]
    [InlineData("file:///C:/Windows/System32/calc.exe", false)]
    [InlineData("ms-settings:", false)]
    [InlineData("velka-kniha-her", false)]
    [InlineData(null, false)]
    public void UrlPolicy_AllowsOnlyHttps(string? url, bool allowed) => Assert.Equal(allowed, UrlPolicy.IsAllowed(url));
}
