using ZiTech.Catalogs;

namespace ZiTech.Tests.Catalogs;

public sealed class CatalogSuggestionsTests : CatalogTestBase
{
    [Fact]
    public void Merges_catalog_and_process_values_prefix_first_without_duplicates()
    {
        var s = Open();
        s.Save(Item(CatalogKind.CuttingTool, "1", "Резец проходной"));
        s.Save(Item(CatalogKind.CuttingTool, "2", "Проходной упорный"));
        var res = CatalogSuggestions.Suggest(s, CatalogKind.CuttingTool, "прох", ["Проходной упорный", "ПРОХОДНОЙ ЛЕВЫЙ", "Сверло"]);
        Assert.Equal(["Проходной упорный", "ПРОХОДНОЙ ЛЕВЫЙ", "Резец проходной"], res);
    }

    [Fact]
    public void Empty_text_gives_nothing_and_limit_is_respected()
    {
        var s = Open();
        for (var i = 0; i < 5; i++) s.Save(Item(CatalogKind.Coolant, "" + i, "Эмульсия " + i));
        Assert.Empty(CatalogSuggestions.Suggest(s, CatalogKind.Coolant, "  "));
        Assert.Equal(3, CatalogSuggestions.Suggest(s, CatalogKind.Coolant, "эмул", limit: 3).Count);
    }
}
