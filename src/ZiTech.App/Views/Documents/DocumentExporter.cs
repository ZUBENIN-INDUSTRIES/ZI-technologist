using System.IO;
using System.Text.Json;
using ZiTech.Core.Model;
using ZiTech.Documents;
using ZiTech.Storage;

namespace ZiTech.App.Views.Documents;

/// <summary>Форматы вывода комплекта.</summary>
[Flags]
public enum ExportFormats { None = 0, Pdf = 1, Xlsx = 2 }

/// <summary>Результат «Сформировать»: записанные файлы и число листов.</summary>
public sealed record ExportResult(IReadOnlyList<string> Files, int PageCount);

/// <summary>Ход формирования: сообщение и его важность (в окне хода — «i» и «⚠»).</summary>
public sealed record ExportMessage(string Text, bool IsWarning);

/// <summary>
/// Формирование комплекта без окон (история 24.2): снимок ТП → <see cref="DocumentSetBuilder"/> → PDF/XLSX в папку.
/// Снимок делается в потоке UI, всё остальное можно вызывать из любого потока — модель документа не затрагивается.
/// </summary>
public static class DocumentExporter
{
    /// <summary>Независимая копия ТП (через формат .zit): строится без блокировок, пока пользователь продолжает править.</summary>
    public static TechProcess Snapshot(TechProcess p) =>
        JsonSerializer.Deserialize<TechProcess>(JsonSerializer.Serialize(p, ZitFile.JsonOptions), ZitFile.JsonOptions)!;

    /// <summary>Копия ресурсов (байты общие, словарь свой).</summary>
    public static ZitAssets Snapshot(ZitAssets a)
    {
        var copy = new ZitAssets();
        foreach (var name in a.Names.ToList())
            copy.Set(name, a.Get(name));
        return copy;
    }

    /// <summary>Листы комплекта по настройкам программы.</summary>
    public static IReadOnlyList<Page> BuildPages(TechProcess snapshot, ZitAssets assets, AppSettings settings, IProgress<string>? log = null) =>
        new DocumentSetBuilder().Build(snapshot, assets, settings, log);

    /// <summary>Сообщение хода — предупреждение? (по тексту сообщений движка карт)</summary>
    public static bool IsWarning(string text) =>
        text.Contains("не обнаруж", StringComparison.OrdinalIgnoreCase)
        || text.Contains("не будет", StringComparison.OrdinalIgnoreCase)
        || text.Contains("пропущен", StringComparison.OrdinalIgnoreCase)
        || text.Contains("нет файла", StringComparison.OrdinalIgnoreCase)
        || text.Contains("не сформирована", StringComparison.OrdinalIgnoreCase)
        || text.Contains("не найден", StringComparison.OrdinalIgnoreCase)
        || text.StartsWith("Предупреждение", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Сформировать и записать. <paramref name="log"/> получает сообщения; отмена — через <paramref name="ct"/>
    /// (проверяется при каждом сообщении движка и между шагами): бросает <see cref="OperationCanceledException"/>,
    /// недописанных файлов не остаётся.
    /// </summary>
    public static ExportResult Export(TechProcess snapshot, ZitAssets assets, AppSettings settings, string folder,
        ExportFormats formats, IProgress<ExportMessage> log, CancellationToken ct)
    {
        void Say(string text, bool? warning = null)
        {
            ct.ThrowIfCancellationRequested();
            log.Report(new ExportMessage(text, warning ?? IsWarning(text)));
        }

        if (formats == ExportFormats.None) throw new InvalidOperationException("Не выбран ни один формат вывода.");
        Directory.CreateDirectory(folder);

        var pages = BuildPages(snapshot, assets, settings, new CallbackProgress(t => Say(t)));
        ct.ThrowIfCancellationRequested();

        var files = new List<string>();
        Say("Запись документов", false);
        if (formats.HasFlag(ExportFormats.Pdf))
        {
            var path = Path.Combine(folder, DocumentSetBuilder.DefaultFileName(snapshot, ".pdf"));
            Write(path, tmp => PdfRenderer.Save(pages, tmp, CardFonts.Choose(settings.CardFont).Family, MonochromeImage.Convert));
            files.Add(path);
            Say($"Записан файл: {Path.GetFileName(path)}", false);
        }
        ct.ThrowIfCancellationRequested();
        if (formats.HasFlag(ExportFormats.Xlsx))
        {
            var path = Path.Combine(folder, DocumentSetBuilder.DefaultFileName(snapshot, ".xlsx"));
            Write(path, tmp => XlsxRenderer.Save(pages, tmp));
            files.Add(path);
            Say($"Записан файл: {Path.GetFileName(path)}", false);
        }
        return new ExportResult(files, pages.Count);
    }

    /// <summary>Записать во временный файл и подменить целевой: прерванная запись не портит прежний файл.</summary>
    private static void Write(string path, Action<string> save)
    {
        var tmp = path + ".tmp" + Path.GetExtension(path);
        try
        {
            save(tmp);
            File.Move(tmp, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(tmp)) File.Delete(tmp);
        }
    }

    /// <summary>Синхронный <see cref="IProgress{T}"/> (в отличие от <see cref="Progress{T}"/> не уходит в другой поток).</summary>
    private sealed class CallbackProgress(Action<string> report) : IProgress<string>
    {
        public void Report(string value) => report(value);
    }
}
