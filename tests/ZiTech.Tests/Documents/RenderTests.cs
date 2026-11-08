using System.Text;
using ClosedXML.Excel;
using ZiTech.Core.Model;
using ZiTech.Documents;

namespace ZiTech.Tests.Documents;

public sealed class RenderTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "zitech-doc-" + Guid.NewGuid().ToString("N"));

    public RenderTests() => Directory.CreateDirectory(_dir);
    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public void Pdf_IsCreated_WithEmbeddedFont()
    {
        var (p, a) = DocTestData.Process(2, 3);
        var ctx = DocTestData.Context(a);
        var pages = new DocumentSetBuilder().Build(p, ctx);
        var path = Path.Combine(_dir, DocumentSetBuilder.DefaultFileName(p));
        PdfRenderer.Save(pages, path, ctx.FontFamily);
        var bytes = File.ReadAllBytes(path);
        var text = Encoding.Latin1.GetString(bytes);
        Assert.StartsWith("%PDF", text);
        Assert.Contains("/FontFile2", text);
        using (var pdf = PdfSharp.Pdf.IO.PdfReader.Open(path, PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import))
            Assert.Equal(pages.Count, pdf.PageCount);
        Assert.EndsWith("Комплект документов.pdf", path);
    }

    [Fact]
    public void Font_IsGostTypeA_ThenTypeB_WhenInstalled_ElseCondensedArial()
    {
        var (family, condense) = CardFonts.Choose(null);
        if (CardFonts.IsInstalled("GOST type A"))
            Assert.Equal(("GOST type A", 1.0), (family, condense));
        else if (CardFonts.IsInstalled("GOST type B"))
            Assert.Equal(("GOST type B", 1.0), (family, condense));
        else
            Assert.Equal(("Arial", CardFonts.ArialCondense), (family, condense));
        Assert.Equal(family, CardFonts.Choose("Нет такого шрифта 123").Family);
    }

    [Fact]
    public void Xlsx_IsCreated_OneWorksheetPerPage()
    {
        var (p, a) = DocTestData.Process(2, 3);
        var pages = new DocumentSetBuilder().Build(p, DocTestData.Context(a));
        var path = Path.Combine(_dir, "set.xlsx");
        XlsxRenderer.Save(pages, path);
        using var wb = new XLWorkbook(path);
        Assert.Equal(pages.Count, wb.Worksheets.Count);
        var mk = wb.Worksheets.First(w => w.Name.EndsWith("МК"));
        Assert.Contains(mk.CellsUsed(), c => c.GetString() == "Токарная");
    }
}
