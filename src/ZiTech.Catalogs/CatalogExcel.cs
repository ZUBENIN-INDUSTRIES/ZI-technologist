using ClosedXML.Excel;

namespace ZiTech.Catalogs;

/// <summary>
/// Импорт и экспорт справочника в XLSX. Первая строка — заголовки: «Группа» (путь через «/»), «Код», «Наименование»
/// и подписи дополнительных полей вида (<see cref="CatalogSchema.Fields"/>). Порядок колонок при импорте любой.
/// </summary>
public static class CatalogExcel
{
    private const string GroupHeader = "Группа";

    private static List<string> Headers(CatalogKind k) =>
        [GroupHeader, CatalogSchema.CodeLabel(k), CatalogSchema.NameLabel(k), .. CatalogSchema.Fields(k).Select(f => f.Label)];

    /// <summary>Пустой шаблон с колонками вида.</summary>
    public static void ExportTemplate(CatalogKind k, string xlsx)
    {
        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet(CatalogSchema.Title(k));
        WriteHeader(ws, Headers(k));
        wb.SaveAs(xlsx);
    }

    /// <summary>Выгрузить все записи вида.</summary>
    public static void Export(ICatalogStore s, CatalogKind k, string xlsx)
    {
        var groups = s.Groups(k).ToDictionary(g => g.Id);
        string PathOf(long? id)
        {
            var parts = new List<string>();
            for (var guard = 0; id is { } i && groups.TryGetValue(i, out var g) && guard < 64; guard++) { parts.Insert(0, g.Name); id = g.ParentId; }
            return string.Join('/', parts);
        }

        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet(CatalogSchema.Title(k));
        var headers = Headers(k);
        WriteHeader(ws, headers);
        var fields = CatalogSchema.Fields(k);
        var row = 2;
        foreach (var item in s.Search(k, "", int.MaxValue))
        {
            ws.Cell(row, 1).Value = PathOf(item.GroupId);
            ws.Cell(row, 2).Value = item.Code;
            ws.Cell(row, 3).Value = item.Name;
            for (var f = 0; f < fields.Count; f++)
                ws.Cell(row, 4 + f).Value = item.Fields.TryGetValue(fields[f].Key, out var v) ? v : "";
            row++;
        }
        ws.Columns().AdjustToContents(1, Math.Min(row, 200), 8, 60);
        wb.SaveAs(xlsx);
    }

    private static void WriteHeader(IXLWorksheet ws, List<string> headers)
    {
        for (var c = 0; c < headers.Count; c++)
        {
            var cell = ws.Cell(1, c + 1);
            cell.Value = headers[c];
            cell.Style.Font.Bold = true;
            ws.Column(c + 1).Width = c == 2 ? 40 : 18;
        }
        ws.SheetView.FreezeRows(1);
    }

    /// <summary>
    /// Загрузить записи из первого листа. Строка без наименования — в отчёт, остальные импортируются;
    /// нечитаемый файл — тоже в отчёт, исключение не выходит.
    /// </summary>
    public static CatalogImportReport Import(ICatalogStore s, CatalogKind k, string xlsx)
    {
        var errors = new List<string>();
        try
        {
            using var wb = new XLWorkbook(xlsx);
            var ws = wb.Worksheets.FirstOrDefault();
            if (ws is null || ws.LastRowUsed() is not { } last) return new(0, ["В файле нет данных."]);

            var cols = new Dictionary<string, int>(StringComparer.CurrentCultureIgnoreCase);
            foreach (var c in ws.Row(1).CellsUsed()) cols.TryAdd(c.GetString().Trim(), c.Address.ColumnNumber);
            int? Col(params string[] names) => names.Select(n => cols.TryGetValue(n, out var c) ? (int?)c : null).FirstOrDefault(c => c is not null);

            var nameCol = Col(CatalogSchema.NameLabel(k), "Наименование");
            if (nameCol is null) return new(0, [$"Нет колонки «{CatalogSchema.NameLabel(k)}» в первой строке."]);
            var groupCol = Col(GroupHeader);
            var codeCol = Col(CatalogSchema.CodeLabel(k), "Код");
            var fieldCols = CatalogSchema.Fields(k).Select(f => (f.Key, Col: Col(f.Label))).Where(f => f.Col is not null).ToList();

            var batch = new List<CatalogItem>();
            var groupIds = new Dictionary<string, long?>(StringComparer.CurrentCultureIgnoreCase);
            for (var r = 2; r <= last.RowNumber(); r++)
            {
                var row = ws.Row(r);
                if (row.IsEmpty()) continue;
                string Text(int? c) => c is null ? "" : row.Cell(c.Value).GetString().Trim();
                var name = Text(nameCol);
                if (name.Length == 0) { errors.Add($"Строка {r}: нет наименования."); continue; }
                var path = Text(groupCol);
                if (!groupIds.TryGetValue(path, out var gid)) groupIds[path] = gid = s.EnsureGroupPath(k, path);
                var fields = new Dictionary<string, string>();
                foreach (var (key, col) in fieldCols)
                {
                    var v = Text(col);
                    if (v.Length > 0) fields[key] = v;
                }
                batch.Add(new CatalogItem(0, k, gid, Text(codeCol), name, fields));
            }
            s.SaveMany(batch);
            return new(batch.Count, errors);
        }
        catch (Exception e)
        {
            return new(0, [$"Не удалось прочитать файл: {e.Message}"]);
        }
    }
}
