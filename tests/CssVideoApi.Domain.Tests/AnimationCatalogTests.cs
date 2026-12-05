namespace CssVideoApi.Domain.Tests;

public class AnimationCatalogTests
{
    [Fact]
    public void All_HasExpectedAnimations()
    {
        var names = AnimationCatalog.All.Select(a => a.Name).ToList();

        Assert.Contains("fadeIn", names);
        Assert.Contains("fadeOut", names);
        Assert.Contains("slideIn", names);
        Assert.Contains("zoomIn", names);
        Assert.Equal(11, names.Count);
    }

    [Fact]
    public void All_NamesAreUnique()
    {
        var duplicated = AnimationCatalog.All
            .GroupBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .ToList();

        Assert.Empty(duplicated);
    }

    [Fact]
    public void All_DurationsArePositive()
    {
        Assert.All(AnimationCatalog.All, a => Assert.InRange(a.DurationMs, 100, 5000));
    }

    [Fact]
    public void TryGet_IsCaseInsensitive()
    {
        var found = AnimationCatalog.TryGet("FADEIN", out var definition);

        Assert.True(found);
        Assert.Equal("fadeIn", definition.Name);
    }

    [Fact]
    public void TryGet_UnknownName_ReturnsFalse()
    {
        Assert.False(AnimationCatalog.TryGet("нетТакой", out _));
    }

    [Fact]
    public void GetRequired_UnknownName_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => AnimationCatalog.GetRequired("нетТакой"));
    }
}
