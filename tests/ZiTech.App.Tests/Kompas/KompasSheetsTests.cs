using System.IO;
using Xunit.Abstractions;
using ZiTech.App.Views.Kompas;
using ZiTech.Core.Drawings;
using ZiTech.Kompas;

namespace ZiTech.App.Tests.Kompas;

/// <summary>
/// «Без рамки» на живом КОМПАС для листов другой ориентации и многолистового чертежа: копии вала во временной папке,
/// программно повёрнутые в вертикальный A4 или со вторым листом. Фикстура не меняется.
/// </summary>
[Collection(KompasCollection.Name)]
public class KompasSheetsTests(KompasFixture kompas, ITestOutputHelper output)
{
    /// <summary>Копия вала, изменённая <paramref name="change"/> (документ API7) и сохранённая.</summary>
    private string Copy(string dir, string name, Action<object> change)
    {
        var copy = Path.Combine(dir, name);
        File.Copy(KompasFixture.ShaftPath, copy, true);
        var app = typeof(KompasBridge).GetField("_app7", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .GetValue(kompas.Bridge)!;
        var docs = ComLate.Get(app, "Documents")!;
        var doc = ComLate.Call(docs, "Open", copy, false, false)!;
        try
        {
            change(doc);
            ComLate.Call(doc, "Save");
        }
        finally { ComLate.Call(doc, "Close", 0); ComLate.Release(doc); ComLate.Release(docs); }
        return copy;
    }

    private static void Format(object sheet, int format, bool vertical)
    {
        var f = ComLate.Get(sheet, "Format")!;
        ComLate.Set(f, "Format", format);
        ComLate.Set(f, "VerticalOrientation", vertical);
        ComLate.Call(sheet, "Update");
        ComLate.Release(f);
    }

    [KompasFact]
    public async Task Vertical_a4_and_second_sheet_are_read_per_sheet_and_their_title_blocks_dropped()
    {
        if (!kompas.Ready) return;
        var dir = Directory.CreateTempSubdirectory("zitech-sheets-").FullName;
        try
        {
            var a4 = Copy(dir, "shaft-a4v.cdw", doc =>
            {
                var sheets = ComLate.Get(doc, "LayoutSheets")!;
                Format(ComLate.Get(sheets, "Item", 0)!, 4, true);                 // ksFormatA4, вертикальный
            });
            var two = Copy(dir, "shaft-2sheets.cdw", doc =>
            {
                var sheets = ComLate.Get(doc, "LayoutSheets")!;
                ComLate.Call(ComLate.Call(sheets, "Add")!, "Update");             // второй лист: A4, форма 2а
            });

            var capA4 = await SketchCaptures.CaptureAsync(kompas.Bridge, a4, DrawingLinks.Dpi, noFrame: true);
            Assert.True(capA4?.Source is not null, kompas.Bridge.LastError);
            var fA4 = Assert.IsType<SheetFrame>(capA4!.Source!.Frame);
            output.WriteLine($"A4: габарит {capA4.Source.DocumentGabarit}, лист {fA4.Sheet}, вырезка {capA4.Source.Crop}");
            Assert.Equal(new RectMm(0, 0, 210, 297), fA4.Sheet);                  // вал вылез за лист — габарит шире листа
            Assert.Equal(Graph26Place.TopLeft, fA4.Graph26);
            Assert.Equal(SketchDrawingSource.CurrentVersion, capA4.Source.Version);

            var cap2 = await SketchCaptures.CaptureAsync(kompas.Bridge, two, DrawingLinks.Dpi, noFrame: true);
            Assert.True(cap2?.Source is not null, kompas.Bridge.LastError);
            var f2 = Assert.IsType<SheetFrame>(cap2!.Source!.Frame);
            output.WriteLine($"2 листа: габарит {cap2.Source.DocumentGabarit}, листы {string.Join("; ", f2.Pages.Select(p => $"{p.Sheet} {p.StampHeightMm}"))}");
            Assert.Equal(new RectMm(0, 0, 630, 297), cap2.Source.DocumentGabarit);
            Assert.Equal(2, f2.Pages.Count);
            Assert.Equal(new RectMm(420, 0, 630, 297), f2.Pages[1].Sheet);
            Assert.Equal(15, f2.Pages[1].StampHeightMm);
            var full = EmfSheetReader.Read(cap2.Vector!, cap2.Source.DocumentGabarit, cap2.Source.VectorDpi);
            var cut = cap2.Source.ReadVector(cap2.Vector!);
            foreach (var page in f2.Pages)
            {
                Assert.Contains(full.Items.OfType<VectorText>(), t => SheetFrame.Contains(page.Stamp, t.X, t.Y));
                Assert.DoesNotContain(cut.Items.OfType<VectorText>(), t => SheetFrame.Contains(page.Stamp, t.X, t.Y));
            }
            Assert.Equal(18, cap2.Source.Dimensions.Count);
            Assert.True(cap2.Source.Crop!.Value.X2 < 420, $"вырезка {cap2.Source.Crop}: второй лист пуст — в эскиз не идёт");
            // Рамка по вектору находит те же листы
            var found = SheetFrameDetector.Detect(full)!;
            output.WriteLine($"по вектору: {string.Join("; ", found.Pages.Select(p => $"{p.Sheet} {p.StampHeightMm}"))}");
            Assert.Equal(f2.Pages.Select(p => p.Sheet), found.Pages.Select(p => p.Sheet));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }
}
