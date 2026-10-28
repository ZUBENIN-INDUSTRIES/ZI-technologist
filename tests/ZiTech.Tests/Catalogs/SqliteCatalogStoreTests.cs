using Microsoft.Data.Sqlite;
using ZiTech.Catalogs;

namespace ZiTech.Tests.Catalogs;

public sealed class SqliteCatalogStoreTests : CatalogTestBase
{
    [Fact]
    public void New_database_is_empty_for_every_kind_and_file_is_created()
    {
        var s = Open();
        foreach (var k in CatalogSchema.Kinds)
        {
            Assert.Equal(0, s.Count(k));
            Assert.Empty(s.Search(k, ""));
            Assert.Empty(s.Groups(k));
        }
        Assert.True(File.Exists(DbPath));
    }

    [Fact]
    public void Save_assigns_id_and_record_survives_reopen_with_fields()
    {
        long id;
        using (var s = new SqliteCatalogStore(DbPath))
        {
            var saved = s.Save(Item(CatalogKind.Equipment, "16К20", "Станок токарный", null, ("MaxRpm", "1600"), ("Model", "16К20Ф3")));
            id = saved.Id;
            Assert.True(id > 0);
        }
        using var again = new SqliteCatalogStore(DbPath);
        var found = Assert.Single(again.Search(CatalogKind.Equipment, ""));
        Assert.Equal(id, found.Id);
        Assert.Equal("Станок токарный", found.Name);
        Assert.Equal("1600", found.Fields["MaxRpm"]);
        Assert.Equal("16К20Ф3", found.Fields["Model"]);
    }

    [Fact]
    public void Save_with_existing_id_updates_and_Delete_removes()
    {
        var s = Open();
        var a = s.Save(Item(CatalogKind.Material, "1", "Сталь 45"));
        s.Save(a with { Name = "Сталь 40Х" });
        Assert.Equal("Сталь 40Х", Assert.Single(s.Search(CatalogKind.Material, "")).Name);
        s.Delete(a.Id);
        Assert.Equal(0, s.Count(CatalogKind.Material));
    }

    [Fact]
    public void Search_is_case_insensitive_for_cyrillic_matches_code_name_and_fields_and_respects_kind_and_limit()
    {
        var s = Open();
        s.Save(Item(CatalogKind.Material, "М1", "Сталь 45", null, ("Standard", "ГОСТ 1050")));
        s.Save(Item(CatalogKind.Material, "М2", "Алюминий АМг6"));
        s.Save(Item(CatalogKind.Coolant, "С1", "Сталь-эмульсия"));
        Assert.Equal(["Сталь 45"], s.Search(CatalogKind.Material, "СТАЛЬ").Select(i => i.Name));
        Assert.Equal(["Сталь 45"], s.Search(CatalogKind.Material, "гост 10").Select(i => i.Name));
        Assert.Equal(["Алюминий АМг6"], s.Search(CatalogKind.Material, "м2").Select(i => i.Name));
        Assert.Single(s.Search(CatalogKind.Material, "", limit: 1));
    }

    [Fact]
    public void Search_treats_percent_and_underscore_literally()
    {
        var s = Open();
        s.Save(Item(CatalogKind.Operation, "1", "Фрезерная"));
        s.Save(Item(CatalogKind.Operation, "2", "Скидка 5%"));
        Assert.Equal(["Скидка 5%"], s.Search(CatalogKind.Operation, "5%").Select(i => i.Name));
        Assert.Empty(s.Search(CatalogKind.Operation, "_"));
    }

    [Fact]
    public void Group_filter_includes_nested_groups_and_DeleteGroup_moves_items_to_parent()
    {
        var s = Open();
        var parent = s.SaveGroup(new(0, CatalogKind.CuttingTool, null, "Резцы"));
        var child = s.SaveGroup(new(0, CatalogKind.CuttingTool, parent.Id, "Проходные"));
        s.Save(Item(CatalogKind.CuttingTool, "1", "Резец А", parent.Id));
        s.Save(Item(CatalogKind.CuttingTool, "2", "Резец Б", child.Id));
        s.Save(Item(CatalogKind.CuttingTool, "3", "Фреза", null));
        Assert.Equal(2, s.Search(CatalogKind.CuttingTool, "", groupId: parent.Id).Count);
        Assert.Single(s.Search(CatalogKind.CuttingTool, "", groupId: child.Id));

        s.DeleteGroup(child.Id);
        Assert.Single(s.Groups(CatalogKind.CuttingTool));
        var b = Assert.Single(s.Search(CatalogKind.CuttingTool, "Резец Б"));
        Assert.Equal(parent.Id, b.GroupId);
    }

    [Fact]
    public void EnsureGroupPath_creates_chain_once_and_empty_path_is_null()
    {
        var s = Open();
        var id1 = s.EnsureGroupPath(CatalogKind.Fixture, "Токарные/Патроны");
        var id2 = s.EnsureGroupPath(CatalogKind.Fixture, "Токарные/Патроны");
        Assert.Equal(id1, id2);
        Assert.Equal(2, s.Groups(CatalogKind.Fixture).Count);
        Assert.Null(s.EnsureGroupPath(CatalogKind.Fixture, "  "));
    }

    [Fact]
    public void Groups_and_items_sort_cyrillic_without_case()
    {
        var s = Open();
        foreach (var n in new[] { "жёлоб", "Арка", "Жало", "болт" })
        {
            s.SaveGroup(new CatalogGroup(0, CatalogKind.Fixture, null, n));
            s.Save(Item(CatalogKind.Fixture, "", n));
        }
        string[] expected = ["Арка", "болт", "Жало", "жёлоб"];
        Assert.Equal(expected, s.Groups(CatalogKind.Fixture).Select(g => g.Name));
        Assert.Equal(expected, s.Search(CatalogKind.Fixture, "").Select(i => i.Name));
    }

    [Fact]
    public void EnsureGroupPath_matches_cyrillic_group_names_without_case()
    {
        var s = Open();
        var id = s.EnsureGroupPath(CatalogKind.CuttingTool, "Резцы/Проходные");
        Assert.Equal(id, s.EnsureGroupPath(CatalogKind.CuttingTool, "резцы/ПРОХОДНЫЕ"));
        Assert.Equal(2, s.Groups(CatalogKind.CuttingTool).Count);
    }

    [Fact]
    public void Search_treats_yo_as_e_in_own_catalog()
    {
        var s = Open();
        s.Save(Item(CatalogKind.Material, "", "Сталь жёлтая"));
        Assert.Single(s.Search(CatalogKind.Material, "ЖЕЛТ"));
        Assert.Single(s.Search(CatalogKind.Material, "жёлт"));
    }

    [Fact]
    public void Standard_record_cannot_be_saved_into_own_catalog_as_is()
    {
        var s = Open();
        var standard = Item(CatalogKind.Profession, "19149", "Токарь") with { Id = -42, IsStandard = true };
        Assert.Throws<InvalidOperationException>(() => s.Save(standard));
        Assert.Equal(0, s.Count(CatalogKind.Profession));
        var copy = s.Save(standard with { Id = 0, IsStandard = false });
        Assert.True(copy.Id > 0);
    }

    [Fact]
    public void Old_database_with_unnormalized_search_is_migrated_on_open()
    {
        // База версии 0: search записан по-старому — ToLowerInvariant, «ё» не заменена.
        const string name = "Сталь жёлтая";
        using (var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = DbPath, Pooling = false }.ToString()))
        {
            c.Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = """
                CREATE TABLE groups(id INTEGER PRIMARY KEY AUTOINCREMENT, kind INTEGER NOT NULL, parent_id INTEGER NULL, name TEXT NOT NULL);
                CREATE TABLE items(id INTEGER PRIMARY KEY AUTOINCREMENT, kind INTEGER NOT NULL, group_id INTEGER NULL,
                    code TEXT NOT NULL, name TEXT NOT NULL, fields TEXT NOT NULL, search TEXT NOT NULL);
                INSERT INTO items(kind, group_id, code, name, fields, search) VALUES($k, NULL, '', $n, '{}', $s);
                PRAGMA user_version=0;
                """;
            cmd.Parameters.AddWithValue("$k", (int)CatalogKind.Material);
            cmd.Parameters.AddWithValue("$n", name);
            cmd.Parameters.AddWithValue("$s", name.ToLowerInvariant());
            cmd.ExecuteNonQuery();
        }

        using (var s = new SqliteCatalogStore(DbPath))
            Assert.Contains(s.Search(CatalogKind.Material, "желт"), i => i.Name == name);

        using var check = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = DbPath, Pooling = false }.ToString());
        check.Open();
        using var v = check.CreateCommand();
        v.CommandText = "PRAGMA user_version";
        Assert.Equal(1L, Convert.ToInt64(v.ExecuteScalar()));
    }
}
