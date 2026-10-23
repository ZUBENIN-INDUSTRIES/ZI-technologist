// Проба API КОМПАС-3D (v23 Study) из .NET 8.
// Использование: KompasProbe <part.m3d> <drawing.cdw> <outDir> [attach]
//   attach — только подключиться к уже запущенному КОМПАС (не запускать новый).
// Файлы открываются только для чтения, ничего не сохраняется, кроме PNG в outDir.
using System.Diagnostics;
using System.Runtime.InteropServices;
using Kompas6API5;
using KompasAPI7;
using Kompas6Constants;

internal static class Program
{
    [STAThread] // КОМПАС — STA COM-сервер; вызывать из STA-потока (в WPF — UI-поток или отдельный STA-поток)
    private static int Main(string[] args)
    {
        if (args.Length < 3) { Console.WriteLine("usage: KompasProbe <m3d> <cdw> <outDir> [attach]"); return 2; }
        string m3d = Path.GetFullPath(args[0]), cdw = Path.GetFullPath(args[1]), outDir = Path.GetFullPath(args[2]);
        bool attachOnly = args.Length > 3 && args[3] == "attach";
        Directory.CreateDirectory(outDir);

        var sw = Stopwatch.StartNew();
        var session = KompasSession.Connect(startIfMissing: !attachOnly);
        if (session == null) { Console.WriteLine("КОМПАС не запущен (attach)"); return 1; }
        Console.WriteLine($"Подключение: {(session.StartedByUs ? "новый экземпляр" : "существующий")} за {sw.ElapsedMilliseconds} мс");
        IApplication app = session.App7;
        try
        {
            Console.WriteLine($"Приложение: {app.ApplicationName[true]}");
            ReadPart(app, m3d);
            ReadDrawing(app, cdw, outDir);
        }
        catch (Exception ex) { Console.WriteLine("ОШИБКА: " + ex); }
        finally { session.Dispose(); }
        Console.WriteLine($"Итого {sw.ElapsedMilliseconds} мс");
        return 0;
    }

    static void ReadPart(IApplication app, string path)
    {
        var sw = Stopwatch.StartNew();
        // Open(имя, видимый, только чтение)
        IKompasDocument doc = app.Documents.Open(path, false, true);
        Console.WriteLine($"\n[3D] {Path.GetFileName(path)} открыт за {sw.ElapsedMilliseconds} мс, тип={doc.DocumentType}");
        try
        {
            var doc3d = (IKompasDocument3D)doc;
            IPart7 part = doc3d.TopPart;
            Console.WriteLine($"  Обозначение : {part.Marking}");
            Console.WriteLine($"  Наименование: {part.Name}");
            Console.WriteLine($"  Материал    : {part.Material}");
            Console.WriteLine($"  Масса (IPart7.Mass): {part.Mass}");
            Console.WriteLine($"  Плотность   : {part.Density}");
            if (part is IMassInertiaParam7 mip)
            {
                mip.Calculate();
                Console.WriteLine($"  МЦХ: масса={mip.Mass} объём={mip.Volume} площадь={mip.Area} (ед.: LengthUnits={mip.LengthUnits}, MassUnits={mip.MassUnits})");
            }
            if (part.GetGabarit(true, true, out double x1, out double y1, out double z1, out double x2, out double y2, out double z2))
                Console.WriteLine($"  Габарит, мм: {x2 - x1:0.###} x {y2 - y1:0.###} x {z2 - z1:0.###}");

            // Свойства документа через менеджер свойств (IPropertyMng / IPropertyKeeper)
            var pm = (IPropertyMng)app;
            var keeper = (IPropertyKeeper)part;
            var props = pm.GetProperties(doc);
            if (props is object[] arr)
            {
                foreach (IProperty p in arr.OfType<IProperty>())
                {
                    try
                    {
                        keeper.GetPropertyValue((_Property)p, out object val, true, out bool fromSource);
                        Console.WriteLine($"    prop[{p.Name}] = {val}");
                    }
                    catch (Exception e) { Console.WriteLine($"    prop[{p.Name}] -> {e.GetType().Name}"); }
                }
            }
        }
        finally { doc.Close(DocumentCloseOptions.kdDoNotSaveChanges); }
    }

    static void ReadDrawing(IApplication app, string path, string outDir)
    {
        var sw = Stopwatch.StartNew();
        IKompasDocument doc = app.Documents.Open(path, false, true);
        Console.WriteLine($"\n[2D] {Path.GetFileName(path)} открыт за {sw.ElapsedMilliseconds} мс, тип={doc.DocumentType}");
        try
        {
            ILayoutSheets sheets = doc.LayoutSheets;
            Console.WriteLine($"  Листов: {sheets.Count}");
            ILayoutSheet sheet = sheets[0]; // индекс с 0 (ItemByNumber[1] вернул null)
            Console.WriteLine($"  Формат: {sheet.Format.Format}, оформление: {sheet.LayoutStyleNumber}");
            IStamp stamp = sheet.Stamp;
            // Номера граф основной надписи по ГОСТ 2.104: 1 наименование, 2 обозначение, 3 материал,
            // 5 масса, 6 масштаб, 9 организация, 110 разраб., 111 пров., 114 н.контр., 115 утв.
            foreach (int cell in new[] { 1, 2, 3, 5, 6, 9, 110, 111, 114, 115 })
            {
                IText t = stamp.Text[cell];
                Console.WriteLine($"  Штамп[{cell}] = {t.Str?.Replace("\n", " | ")}");
            }

            // Экспорт листа в PNG
            var doc1 = (IKompasDocument1)doc;
            var rp = (RasterConvertParameters)doc1.GetInterface(KompasAPIObjectTypeEnum.ksObjectRasterConvertParameters);
            rp.RasterFormat = ksRasterFormatEnum.ksRasterFormatPNG;
            rp.ColorBPP = ksColorBPPEnum.ksColorBPP_24;
            rp.ColorType = ksObjectColorTypeEnum.ksColorObject; // ksColorBw — чёрно-белый
            rp.Resolution = 150;      // dpi
            rp.Scale = 1;
            rp.GreyScale = false;
            rp.OnlyThinLine = false;
            rp.MultiPageOutput = ksMultiPageOutputEnum.ksMultiPageOff;
            string png = Path.Combine(outDir, Path.GetFileNameWithoutExtension(path) + ".png");
            sw.Restart();
            bool ok = doc1.SaveAsToRasterFormat(png, rp);
            Console.WriteLine($"  PNG: {ok} -> {png} ({(File.Exists(png) ? new FileInfo(png).Length : 0)} байт, {sw.ElapsedMilliseconds} мс)");
        }
        finally { doc.Close(DocumentCloseOptions.kdDoNotSaveChanges); }
    }
}

/// <summary>Подключение к КОМПАС: сначала к запущенному (ROT), иначе — новый невидимый экземпляр.</summary>
internal sealed class KompasSession : IDisposable
{
    public IApplication App7 { get; }
    public KompasObject? Api5 { get; }
    public bool StartedByUs { get; }

    private KompasSession(IApplication app7, KompasObject? api5, bool startedByUs)
    { App7 = app7; Api5 = api5; StartedByUs = startedByUs; }

    public static KompasSession? Connect(bool startIfMissing)
    {
        // 1) Уже запущенный КОМПАС — через Running Object Table
        object? running = ComHelper.GetActiveObject("KOMPAS.Application.7");
        if (running is IApplication a7)
            return new KompasSession(a7, null, false);
        if (!startIfMissing) return null;

        // 2) Новый экземпляр. Через API5 удобнее: KompasObject.ksGetApplication7() даёт API7.
        Type t = Type.GetTypeFromProgID("Kompas.Application.5", throwOnError: true)!;
        var k5 = (KompasObject)Activator.CreateInstance(t)!;
        k5.Visible = false;
        var app7 = (IApplication)k5.ksGetApplication7();
        app7.HideMessage = ksHideMessageEnum.ksHideMessageNo; // подавить модальные диалоги
        return new KompasSession(app7, k5, true);
    }

    public void Dispose()
    {
        if (StartedByUs)
        {
            try { App7.Quit(); } catch { /* уже закрыт */ }
        }
        if (Api5 != null) Marshal.FinalReleaseComObject(Api5);
        Marshal.FinalReleaseComObject(App7);
    }
}

internal static class ComHelper
{
    [DllImport("ole32.dll", CharSet = CharSet.Unicode)]
    private static extern int CLSIDFromProgID(string progId, out Guid clsid);

    [DllImport("oleaut32.dll")]
    private static extern int GetActiveObject(ref Guid rclsid, IntPtr reserved,
        [MarshalAs(UnmanagedType.IUnknown)] out object? ppunk);

    /// <summary>Замена Marshal.GetActiveObject, которого нет в .NET Core/.NET 5+.</summary>
    public static object? GetActiveObject(string progId)
    {
        if (CLSIDFromProgID(progId, out Guid clsid) < 0) return null;
        return GetActiveObject(ref clsid, IntPtr.Zero, out object? o) >= 0 ? o : null;
    }
}
