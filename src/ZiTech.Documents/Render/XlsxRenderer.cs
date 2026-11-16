using ClosedXML.Excel;

namespace ZiTech.Documents;

/// <summary>
/// Вывод комплекта в XLSX (ClosedXML): каждый лист комплекта — лист книги; сетка формы — ячейками.
/// Границы колонок и строк — все X и Y линий и рамок текста листа; линии — границы ячеек, тексты — объединённые ячейки.
/// </summary>
public static class XlsxRenderer
{
    private const double Tol = 0.3;

    public static void Save(IReadOnlyList<Page> pages, string path)
    {
        using var wb = new XLWorkbook();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < pages.Count; i++)
        {
            var page = pages[i];
            var name = SheetName(page, i, names);
            var ws = wb.Worksheets.Add(name);
            RenderPage(ws, page);
        }
        if (pages.Count == 0) wb.Worksheets.Add("Пусто");
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var temp = path + ".tmp.xlsx";
        wb.SaveAs(temp);
        File.Move(temp, path, true);
    }

    private static string SheetName(Page page, int index, HashSet<string> used)
    {
        var baseName = $"{page.SeqNo ?? index + 1} {page.DocCode}".Trim();
        var name = baseName;
        for (var k = 2; !used.Add(name); k++) name = $"{baseName} ({k})";
        return name.Length > 31 ? name[..31] : name;
    }

    private static void RenderPage(IXLWorksheet ws, Page page)
    {
        var xs = new List<double> { 0, page.WidthMm };
        var ys = new List<double> { 0, page.HeightMm };
        foreach (var item in page.Items)
        {
            switch (item)
            {
                case PLine l:
                    xs.Add(l.X1); xs.Add(l.X2); ys.Add(l.Y1); ys.Add(l.Y2);
                    break;
                case PText t:
                    xs.Add(t.X); ys.Add(t.Y); ys.Add(t.Y + t.H);
                    break;
                case PImage im:
                    xs.Add(im.X); ys.Add(im.Y);
                    break;
            }
        }
        var cx = Bounds(xs, page.WidthMm);
        var cy = Bounds(ys, page.HeightMm);

        ws.ShowGridLines = false;
        ws.Style.Font.FontName = "Arial";
        ws.Style.Font.FontSize = 8;
        for (var c = 0; c < cx.Count - 1; c++)
            ws.Column(c + 1).Width = Math.Max(0.1, MmToColumnWidth(cx[c + 1] - cx[c]));
        for (var r = 0; r < cy.Count - 1; r++)
            ws.Row(r + 1).Height = Math.Max(0.5, (cy[r + 1] - cy[r]) * 72.0 / 25.4);

        foreach (var l in page.Items.OfType<PLine>()) Border(ws, l, cx, cy);
        var merged = new List<IXLRange>();
        foreach (var t in page.Items.OfType<PText>()) PutText(ws, t, cx, cy, merged);
        foreach (var im in page.Items.OfType<PImage>()) PutImage(ws, im, cx, cy);

        var ps = ws.PageSetup;
        ps.PageOrientation = page.WidthMm > page.HeightMm ? XLPageOrientation.Landscape : XLPageOrientation.Portrait;
        ps.PaperSize = page.WidthMm > 400 || page.HeightMm > 400 ? XLPaperSize.A3Paper : XLPaperSize.A4Paper;
        ps.Margins.Left = ps.Margins.Right = ps.Margins.Top = ps.Margins.Bottom = 0;
        ps.Margins.Header = ps.Margins.Footer = 0;
        ps.FitToPages(1, 1);
    }

    /// <summary>Отсортированные границы без дублей (ближе <see cref="Tol"/> — одна граница).</summary>
    private static List<double> Bounds(List<double> values, double max)
    {
        var sorted = values.Select(v => Math.Clamp(v, 0, max)).OrderBy(v => v).ToList();
        var result = new List<double>();
        foreach (var v in sorted)
            if (result.Count == 0 || v - result[^1] > Tol) result.Add(v);
        if (max - result[^1] > Tol) result.Add(max);
        else result[^1] = max;
        return result;
    }

    private static int Index(List<double> bounds, double v)
    {
        var best = 0;
        var bestD = double.MaxValue;
        for (var i = 0; i < bounds.Count; i++)
        {
            var d = Math.Abs(bounds[i] - v);
            if (d < bestD) { bestD = d; best = i; }
        }
        return best;
    }

    /// <summary>Ширина колонки Excel (в символах Calibri 11) по ширине в мм.</summary>
    private static double MmToColumnWidth(double mm)
    {
        var px = mm * 96.0 / 25.4;
        return Math.Max(0, (px - 5) / 7.0);
    }

    private static void Border(IXLWorksheet ws, PLine l, List<double> cx, List<double> cy)
    {
        var style = l.WidthMm >= 0.3 ? XLBorderStyleValues.Medium : XLBorderStyleValues.Thin;
        if (Math.Abs(l.Y1 - l.Y2) < 0.01)
        {
            int r = Index(cy, l.Y1), c1 = Index(cx, Math.Min(l.X1, l.X2)), c2 = Index(cx, Math.Max(l.X1, l.X2));
            for (var c = c1; c < c2; c++)
            {
                if (r < cy.Count - 1) ws.Cell(r + 1, c + 1).Style.Border.TopBorder = style;
                else ws.Cell(r, c + 1).Style.Border.BottomBorder = style;
            }
        }
        else if (Math.Abs(l.X1 - l.X2) < 0.01)
        {
            int c = Index(cx, l.X1), r1 = Index(cy, Math.Min(l.Y1, l.Y2)), r2 = Index(cy, Math.Max(l.Y1, l.Y2));
            for (var r = r1; r < r2; r++)
            {
                if (c < cx.Count - 1) ws.Cell(r + 1, c + 1).Style.Border.LeftBorder = style;
                else ws.Cell(r + 1, c).Style.Border.RightBorder = style;
            }
        }
    }

    private static void PutText(IXLWorksheet ws, PText t, List<double> cx, List<double> cy, List<IXLRange> merged)
    {
        int c1 = Index(cx, t.X), c2 = Math.Max(c1 + 1, Index(cx, t.X + t.W));
        int r1 = Index(cy, t.Y), r2 = Math.Max(r1 + 1, Index(cy, t.Y + t.H));
        c2 = Math.Min(c2, cx.Count - 1);
        r2 = Math.Min(r2, cy.Count - 1);
        var range = ws.Range(r1 + 1, c1 + 1, r2, c2);
        var cell = range.FirstCell();
        if (!cell.IsEmpty()) return;
        var st = range.Style;
        st.Font.FontSize = t.SizePt * 0.8;
        st.Font.Italic = t.Italic;
        if (ZiTech.Core.Text.StackedText.HasStack(t.Text))
        {
            // Отклонения: верхнее — верхним индексом, нижнее — нижним (столбик в ячейке Excel не собрать).
            var rich = cell.CreateRichText();
            void Add(string s, XLFontVerticalTextAlignmentValues v)
            {
                if (s.Length == 0) return;
                var r = rich.AddText(s);
                r.FontSize = t.SizePt * 0.8;
                r.Italic = t.Italic;
                r.VerticalAlignment = v;
            }
            foreach (var p in ZiTech.Core.Text.StackedText.Split(t.Text))
            {
                Add(p.Text, XLFontVerticalTextAlignmentValues.Baseline);
                Add(p.Upper ?? "", XLFontVerticalTextAlignmentValues.Superscript);
                Add(p.Lower ?? "", XLFontVerticalTextAlignmentValues.Subscript);
            }
        }
        else
            cell.Value = t.Text;
        st.Alignment.Horizontal = t.Align switch
        {
            HAlign.Center => XLAlignmentHorizontalValues.Center,
            HAlign.Right => XLAlignmentHorizontalValues.Right,
            _ => XLAlignmentHorizontalValues.Left,
        };
        st.Alignment.Vertical = XLAlignmentVerticalValues.Bottom;
        st.Alignment.ShrinkToFit = true;
        if (range.RangeAddress.ColumnSpan > 1 || range.RangeAddress.RowSpan > 1)
        {
            if (!merged.Any(m => m.Intersects(range)))
            {
                range.Merge(false);
                merged.Add(range);
            }
        }
    }

    private static void PutImage(IXLWorksheet ws, PImage im, List<double> cx, List<double> cy)
    {
        try
        {
            int c = Index(cx, im.X), r = Index(cy, im.Y);
            using var ms = new MemoryStream(im.Png);
            var pic = ws.AddPicture(ms);
            var dxPx = (int)Math.Round((im.X - cx[c]) * 96 / 25.4);
            var dyPx = (int)Math.Round((im.Y - cy[r]) * 96 / 25.4);
            pic.MoveTo(ws.Cell(r + 1, c + 1), Math.Max(0, dxPx), Math.Max(0, dyPx));
            pic.WithSize((int)Math.Round(im.W * 96 / 25.4), (int)Math.Round(im.H * 96 / 25.4));
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or NotSupportedException)
        {
            // Нераспознанный формат картинки — лист без эскиза, но книга создаётся.
        }
    }
}
