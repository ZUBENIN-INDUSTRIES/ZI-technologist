using ZiTech.Catalogs;

namespace ZiTech.Tests.Catalogs;

public sealed class EmbeddedStandardCatalogTests
{
    [Fact]
    public void Loads_groups_items_and_source_marked_standard()
    {
        var c = TestStandardData.Catalog();
        Assert.Equal(6, c.Count(CatalogKind.Operation));
        Assert.Equal("ОК 016-94 (тест)", c.SourceOf(CatalogKind.Profession));
        Assert.Null(c.SourceOf(CatalogKind.Signer));
        Assert.Equal(0, c.Count(CatalogKind.Signer));
        var groups = c.Groups(CatalogKind.Operation);
        Assert.Equal(["Обработка резанием", "Сверлильные", "Слесарные"], groups.Select(g => g.Name));
        var drilling = groups.Single(g => g.Name == "Сверлильные");
        Assert.Equal(groups[0].Id, drilling.ParentId);
        var all = c.Search(CatalogKind.Operation, "");
        Assert.All(all, i => Assert.True(i.IsStandard && i.Id < 0));
        var turning = all.Single(i => i.Code == "4110");
        Assert.Equal("turning", turning.Fields["StepKind"]);
        Assert.Equal(groups[0].Id, turning.GroupId);
    }

    [Fact]
    public void Ids_are_stable_between_loads()
    {
        var a = TestStandardData.Catalog().Search(CatalogKind.Profession, "").Select(i => (i.Id, i.Name)).ToList();
        var b = TestStandardData.Catalog().Search(CatalogKind.Profession, "").Select(i => (i.Id, i.Name)).ToList();
        Assert.Equal(a, b);
        Assert.Equal(a.Count, a.Select(x => x.Id).Distinct().Count());
        Assert.Equal(TestStandardData.Catalog().Groups(CatalogKind.Operation).Select(g => g.Id),
                     TestStandardData.Catalog().Groups(CatalogKind.Operation).Select(g => g.Id));
    }

    [Fact]
    public void Search_ranks_name_start_first_then_word_start_then_code_and_ignores_yo_and_case()
    {
        var c = TestStandardData.Catalog();
        Assert.Equal("Токарь", c.Search(CatalogKind.Profession, "ТОК")[0].Name);
        Assert.Equal(["Токарная", "Токарно-винторезная"], c.Search(CatalogKind.Operation, "ток").Select(i => i.Name));
        Assert.Equal("Токарно-винторезная", Assert.Single(c.Search(CatalogKind.Operation, "винт")).Name);
        Assert.Equal("Токарная", Assert.Single(c.Search(CatalogKind.Operation, "4110")).Name);
        Assert.Equal(2, c.Search(CatalogKind.Equipment, "16к20").Count);  // по полю «Модель»
        Assert.Single(c.Search(CatalogKind.Operation, "", limit: 1));
    }

    [Fact]
    public void Search_by_group_includes_nested_groups()
    {
        var c = TestStandardData.Catalog();
        var root = c.Groups(CatalogKind.Operation)[0];
        Assert.Equal(["4110", "4114", "4260", "4120"], c.Search(CatalogKind.Operation, "", groupId: root.Id).Select(i => i.Code));
    }

    [Fact]
    public void Broken_json_gives_clear_exception_naming_the_file()
    {
        var bad = new EmbeddedStandardCatalog([new("Profession.json", """{ "kind": "Profession", "groups": [ { "name": "А", "items": [ { "code": "1" """)]);
        var ex = Assert.Throws<InvalidDataException>(() => bad.Count(CatalogKind.Profession));
        Assert.Contains("Profession.json", ex.Message);
    }

    [Theory]
    [InlineData("""{ "kind": "Nonsense", "source": "x", "groups": [] }""", "Nonsense")]
    [InlineData("""{ "kind": "Profession", "source": "x", "groups": [ { "name": "А", "items": [ { "code": "1" } ] } ] }""", "name")]
    [InlineData("""{ "kind": "Profession", "groups": [] }""", "source")]
    public void Structural_errors_are_reported_not_ignored(string json, string mention)
    {
        var bad = new EmbeddedStandardCatalog([new("x.json", json)]);
        var ex = Assert.Throws<InvalidDataException>(() => bad.Count(CatalogKind.Profession));
        Assert.Contains("x.json", ex.Message);
        Assert.Contains(mention, ex.Message);
    }

    [Fact]
    public void Duplicates_and_unknown_fields_become_warnings_and_first_record_wins()
    {
        var c = new EmbeddedStandardCatalog([new("p.json", """
            { "kind": "Profession", "source": "x", "groups": [ { "name": "А", "items": [
              { "code": "1", "name": "Токарь", "fields": { "Grade": "2" } },
              { "code": "1", "name": "токарь", "fields": { "Colour": "red" } } ] } ] }
            """)]);
        Assert.Equal("2", Assert.Single(c.Search(CatalogKind.Profession, "")).Fields["Grade"]);
        Assert.Contains(c.Warnings, w => w.Contains("p.json") && w.Contains("Colour"));
        Assert.Contains(c.Warnings, w => w.Contains("p.json") && w.Contains("Токарь", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Тест формата всех встроенных наборов (данные пишет таск 02; проверяются те, что есть).</summary>
    [Fact]
    public void Every_embedded_standard_file_is_valid()
    {
        foreach (var file in EmbeddedStandardCatalog.EmbeddedFiles())
        {
            var one = new EmbeddedStandardCatalog([new(file, EmbeddedStandardCatalog.ReadEmbedded(file))]);
            var kinds = Enum.GetValues<CatalogKind>().Where(k => one.Count(k) > 0).ToList();
            Assert.True(kinds.Count > 0, $"{file}: нет записей");
            Assert.All(kinds, k => Assert.False(string.IsNullOrWhiteSpace(one.SourceOf(k)), $"{file}: нет source"));
            Assert.True(one.Warnings.Count == 0, string.Join(Environment.NewLine, one.Warnings));
        }
        var all = new EmbeddedStandardCatalog();
        Assert.True(all.Warnings.Count == 0, string.Join(Environment.NewLine, all.Warnings));
    }
}
