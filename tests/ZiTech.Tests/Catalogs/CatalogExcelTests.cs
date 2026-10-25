using System.Diagnostics;
using ClosedXML.Excel;
using ZiTech.Catalogs;

namespace ZiTech.Tests.Catalogs;

public sealed class CatalogExcelTests : CatalogTestBase
{
    private string Xlsx(string name = "c.xlsx") => Path.Combine(Dir, name);

    [Fact]
    public void Export_then_import_into_empty_store_restores_items_groups_and_fields()
    {
        var src = Open();
        var g = src.EnsureGroupPath(CatalogKind.Equipment, "Токарные/С ЧПУ");
        src.Save(Item(CatalogKind.Equipment, "T1", "Станок", g, ("MaxRpm", "3000"), ("CncDevice", "Fanuc")));
        CatalogExcel.Export(src, CatalogKind.Equipment, Xlsx());

        using var dst = new SqliteCatalogStore(Path.Combine(Dir, "second.db"));
        var report = CatalogExcel.Import(dst, CatalogKind.Equipment, Xlsx());
        Assert.Equal(1, report.Imported);
        Assert.Empty(report.Errors);
        var item = Assert.Single(dst.Search(CatalogKind.Equipment, ""));
        Assert.Equal("T1", item.Code);
        Assert.Equal("3000", item.Fields["MaxRpm"]);
        Assert.Equal("Fanuc", item.Fields["CncDevice"]);
        Assert.Equal(2, dst.Groups(CatalogKind.Equipment).Count);
        Assert.Equal(dst.EnsureGroupPath(CatalogKind.Equipment, "Токарные/С ЧПУ"), item.GroupId);
    }

    [Fact]
    public void Template_has_header_row_with_group_code_name_and_kind_fields_and_no_data()
    {
        CatalogExcel.ExportTemplate(CatalogKind.Material, Xlsx());
        using var wb = new XLWorkbook(Xlsx());
        var ws = wb.Worksheet(1);
        var header = ws.Row(1).CellsUsed().Select(c => c.GetString()).ToList();
        Assert.Equal(["Группа", "Код", "Наименование", "Марка", "ГОСТ", "Плотность, г/см³", "Твёрдость", "Группа материала"], header);
        Assert.Equal(1, ws.LastRowUsed()!.RowNumber());
    }

    [Fact]
    public void Bad_rows_are_reported_with_row_numbers_and_good_rows_still_imported()
    {
        using (var wb = new XLWorkbook())
        {
            var ws = wb.AddWorksheet("Справочник");
            ws.Cell(1, 1).Value = "Группа"; ws.Cell(1, 2).Value = "Код"; ws.Cell(1, 3).Value = "Наименование";
            ws.Cell(2, 3).Value = "Хорошая";
            ws.Cell(3, 2).Value = "X9";                       // нет наименования
            ws.Cell(4, 3).Value = "Тоже хорошая";
            wb.SaveAs(Xlsx());
        }
        var s = Open();
        var report = CatalogExcel.Import(s, CatalogKind.Operation, Xlsx());
        Assert.Equal(2, report.Imported);
        var err = Assert.Single(report.Errors);
        Assert.Contains("Строка 3", err);
    }

    [Fact]
    public void Broken_or_missing_file_is_reported_not_thrown()
    {
        File.WriteAllText(Xlsx("bad.xlsx"), "это не Excel");
        var s = Open();
        var r1 = CatalogExcel.Import(s, CatalogKind.Operation, Xlsx("bad.xlsx"));
        Assert.Equal(0, r1.Imported);
        Assert.NotEmpty(r1.Errors);
        var r2 = CatalogExcel.Import(s, CatalogKind.Operation, Path.Combine(Dir, "нет.xlsx"));
        Assert.NotEmpty(r2.Errors);
    }

    [Fact]
    public void Import_of_1000_rows_takes_under_5_seconds()
    {
        using (var wb = new XLWorkbook())
        {
            var ws = wb.AddWorksheet("Справочник");
            ws.Cell(1, 1).Value = "Группа"; ws.Cell(1, 2).Value = "Код"; ws.Cell(1, 3).Value = "Наименование"; ws.Cell(1, 4).Value = "Марка";
            for (var i = 0; i < 1000; i++)
            {
                ws.Cell(i + 2, 1).Value = "Группа " + i % 7;
                ws.Cell(i + 2, 2).Value = "M" + i;
                ws.Cell(i + 2, 3).Value = "Материал " + i;
                ws.Cell(i + 2, 4).Value = "Ст" + i;
            }
            wb.SaveAs(Xlsx());
        }
        var s = Open();
        var sw = Stopwatch.StartNew();
        var report = CatalogExcel.Import(s, CatalogKind.Material, Xlsx());
        sw.Stop();
        Assert.Equal(1000, report.Imported);
        Assert.Equal(1000, s.Count(CatalogKind.Material));
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(5), $"{sw.Elapsed}");
    }
}
