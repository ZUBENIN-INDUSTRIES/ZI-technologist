using System.IO.Compression;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using ZiTech.Core.Model;

namespace ZiTech.Storage;

/// <summary>
/// Формат проекта .zit — ZIP-архив:
/// <c>process.json</c> (<c>{ "format": "zit", "version": 1, "process": {...} }</c>, System.Text.Json,
/// полиморфизм узлов и объектов текста — через <c>"$type"</c>) + ресурсы <see cref="ZitAssets"/>
/// (<c>sketches/*</c>, <c>attachments/*</c>).
/// </summary>
public static class ZitFile
{
    public const string Extension = ".zit";
    /// <summary>Фильтр для диалогов открытия/сохранения.</summary>
    public const string DialogFilter = "Технологический процесс ZI-technologist (*.zit)|*.zit";
    public const string FormatName = "zit";
    /// <summary>Текущая версия схемы process.json.</summary>
    public const int Version = 1;
    private const string ProcessEntry = "process.json";

    /// <summary>Настройки JSON формата: camelCase, перечисления строками, читаемая кириллица, отступы.</summary>
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DictionaryKeyPolicy = null,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Прочитать документ. Не .zit или повреждён — <see cref="InvalidDataException"/> с понятным текстом.</summary>
    public static TechProcess Load(string path, out ZitAssets assets)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        ZipArchive zip;
        try { zip = new ZipArchive(stream, ZipArchiveMode.Read); }
        catch (InvalidDataException) { throw NotZit(path); }

        using (zip)
        {
            var entry = zip.GetEntry(ProcessEntry) ?? throw NotZit(path);
            TechProcess process;
            try
            {
                JsonNode root;
                using (var s = entry.Open())
                    root = JsonNode.Parse(s) ?? throw NotZit(path);
                if ((string?)root["format"] != FormatName) throw NotZit(path);
                var version = (int?)root["version"] ?? 0;
                if (version > Version)
                    throw new InvalidDataException($"Файл «{Path.GetFileName(path)}» создан более новой версией ZI-technologist (формат {version}). Обновите программу.");
                process = root["process"].Deserialize<TechProcess>(JsonOptions) ?? throw NotZit(path);
            }
            catch (JsonException ex)
            {
                throw new InvalidDataException($"Файл «{Path.GetFileName(path)}» повреждён: документ ZI-technologist не читается ({ex.Message}).", ex);
            }

            assets = new ZitAssets();
            foreach (var e in zip.Entries)
            {
                if (e.FullName == ProcessEntry || e.FullName.EndsWith('/')) continue;
                using var s = e.Open();
                using var ms = new MemoryStream();
                s.CopyTo(ms);
                assets.Set(e.FullName, ms.ToArray());
            }
            return process;
        }
    }

    /// <summary>
    /// Сохранить атомарно: архив пишется во временный файл рядом и затем заменяет исходный.
    /// При ошибке исходный файл остаётся прежним, временный удаляется, исключение пробрасывается.
    /// </summary>
    public static void Save(string path, TechProcess p, ZitAssets assets)
    {
        path = Path.GetFullPath(path);
        var dir = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(dir);
        var temp = Path.Combine(dir, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        try
        {
            using (var fs = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                Write(fs, p, assets);
                fs.Flush(true);
            }
            if (File.Exists(path)) File.Replace(temp, path, null, true);
            else File.Move(temp, path);
        }
        catch
        {
            try { if (File.Exists(temp)) File.Delete(temp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            throw;
        }
    }

    /// <summary>Записать документ в поток (автосохранение, тесты).</summary>
    public static void Write(Stream target, TechProcess p, ZitAssets assets)
    {
        using var zip = new ZipArchive(target, ZipArchiveMode.Create, leaveOpen: true);
        var entry = zip.CreateEntry(ProcessEntry, CompressionLevel.Optimal);
        using (var s = entry.Open())
        {
            var root = new JsonObject
            {
                ["format"] = FormatName,
                ["version"] = Version,
                ["process"] = JsonSerializer.SerializeToNode(p, JsonOptions),
            };
            using var w = new Utf8JsonWriter(s, new JsonWriterOptions { Indented = true, Encoder = JsonOptions.Encoder });
            root.WriteTo(w, JsonOptions);
        }
        foreach (var name in assets.Names.Order(StringComparer.Ordinal))
        {
            var e = zip.CreateEntry(name, CompressionLevel.Fastest);
            using var s = e.Open();
            s.Write(assets.Get(name));
        }
    }

    private static InvalidDataException NotZit(string path) =>
        new($"Файл «{Path.GetFileName(path)}» не является документом ZI-technologist (.zit) или повреждён.");
}
