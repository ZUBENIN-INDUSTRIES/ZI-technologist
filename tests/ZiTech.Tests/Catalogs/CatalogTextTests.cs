using ZiTech.Catalogs;

namespace ZiTech.Tests.Catalogs;

public sealed class CatalogTextTests
{
    [Fact]
    public void Normalize_lowers_cyrillic_replaces_yo_and_collapses_spaces()
    {
        Assert.Equal("еж", CatalogText.Normalize("ЁЖ"));
        Assert.Equal(CatalogText.Normalize("ёж"), CatalogText.Normalize("ЕЖ"));
        Assert.Equal("сталь 45 гост 1050", CatalogText.Normalize("  Сталь   45\tГОСТ 1050 "));
    }

    [Theory]
    [InlineData("ток", null, "Токарная", 0)]
    [InlineData("винт", null, "Токарно-винторезная", 1)]
    [InlineData("отрез", null, "Резец отрезной", 1)]
    [InlineData("411", "4110", "Токарная", 2)]
    [InlineData("карн", null, "Токарная", 3)]
    [InlineData("фрез", "4110", "Токарная", -1)]
    [InlineData("ЁЖ", null, "ежевика", 0)]
    public void Rank_follows_contract(string query, string? code, string name, int expected) =>
        Assert.Equal(expected, CatalogText.Rank(query, code, name));

    [Fact]
    public void Comparer_ignores_cyrillic_case_and_sorts_alphabetically()
    {
        var sorted = new[] { "ж-2", "Б", "Ж-1", "а", "Ё" }.OrderBy(x => x, CatalogText.Comparer).ToArray();
        Assert.Equal(["а", "Б", "Ё", "Ж-1", "ж-2"], sorted);
        Assert.True(CatalogText.Comparer.Equals("Резцы", "резцы"));
        Assert.Equal(CatalogText.Comparer.GetHashCode("Резцы"), CatalogText.Comparer.GetHashCode("РЕЗЦЫ"));
    }
}
