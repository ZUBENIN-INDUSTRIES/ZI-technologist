using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ZiTech.Catalogs;

/// <summary>
/// Стандартный слой из встроенных ресурсов <c>StandardData/*.json</c> (формат — <c>interfaces.md</c>, ADR 0011).
/// Читается лениво при первом обращении, целиком в память. Структурная ошибка файла (не JSON, неизвестный вид, нет
/// <c>source</c>, запись без названия) — <see cref="InvalidDataException"/> с именем файла; дубли и неизвестные поля
/// не роняют загрузку, а попадают в <see cref="Warnings"/> (их ловит тест формата).
/// Id групп и записей — отрицательные, детерминированные от вида + кода + названия (+ модели или обозначения, если они есть:
/// у станков одной группы ЭНИМС код и название совпадают); для группы — от вида + пути.
/// </summary>
public sealed class EmbeddedStandardCatalog : IStandardCatalog
{
    /// <summary>Префикс имён ресурсов сборки (<c>LogicalName</c> в csproj).</summary>
    public const string ResourcePrefix = "ZiTech.Catalogs.StandardData.";

    private readonly Lazy<Data> _data;

    /// <summary>Наборы, встроенные в сборку.</summary>
    public EmbeddedStandardCatalog() : this(() => EmbeddedFiles().Select(f => new KeyValuePair<string, string>(f, ReadEmbedded(f)))) { }

    /// <summary>Свои наборы: имя файла (для сообщений) → JSON.</summary>
    public EmbeddedStandardCatalog(IEnumerable<KeyValuePair<string, string>> files) : this(() => files) { }

    private EmbeddedStandardCatalog(Func<IEnumerable<KeyValuePair<string, string>>> files) =>
        _data = new Lazy<Data>(() => Data.Load(files()), LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>Имена встроенных файлов («Operation.json», …) в порядке имени.</summary>
    public static IReadOnlyList<string> EmbeddedFiles() =>
        typeof(EmbeddedStandardCatalog).Assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(ResourcePrefix, StringComparison.Ordinal) && n.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            .Select(n => n[ResourcePrefix.Length..])
            .Order(StringComparer.Ordinal)
            .ToList();

    /// <summary>Текст встроенного файла по имени из <see cref="EmbeddedFiles"/>.</summary>
    public static string ReadEmbedded(string fileName)
    {
        using var s = typeof(EmbeddedStandardCatalog).Assembly.GetManifestResourceStream(ResourcePrefix + fileName)
                      ?? throw new FileNotFoundException($"Нет встроенного стандартного справочника «{fileName}».", fileName);
        using var r = new StreamReader(s, Encoding.UTF8);
        return r.ReadToEnd();
    }

    /// <summary>Нестрогие замечания к данным (дубли, неизвестные поля, неполные правила). Загружает данные.</summary>
    public IReadOnlyList<string> Warnings => _data.Value.Warnings;

    public IReadOnlyList<CatalogGroup> Groups(CatalogKind kind) =>
        _data.Value.Kinds.TryGetValue(kind, out var k) ? k.Groups : [];

    public IReadOnlyList<CatalogItem> Search(CatalogKind kind, string text, int limit = 200, long? groupId = null)
    {
        if (!_data.Value.Kinds.TryGetValue(kind, out var k)) return [];
        IEnumerable<CatalogItem> items = k.Items;
        if (groupId is { } g)
        {
            var ids = new HashSet<long> { g };
            foreach (var grp in k.Groups) // группы в порядке обхода: родитель раньше детей
                if (grp.ParentId is { } p && ids.Contains(p)) ids.Add(grp.Id);
            items = items.Where(i => i.GroupId is { } gi && ids.Contains(gi));
        }
        limit = Math.Max(1, limit);
        var q = CatalogText.Normalize(text ?? "");
        if (q.Length == 0) return items.Take(limit).ToList();
        return items
            .Select(i => (Item: i, Rank: RankWithFields(q, i)))
            .Where(x => x.Rank >= 0)
            .OrderBy(x => x.Rank)
            .ThenBy(x => x.Item.Name, CatalogText.Comparer)
            .Take(limit)
            .Select(x => x.Item)
            .ToList();
    }

    /// <summary><see cref="CatalogText.Rank"/> по коду и названию; совпадение только в полях — 4.</summary>
    private static int RankWithFields(string q, CatalogItem i)
    {
        var r = CatalogText.Rank(q, i.Code, i.Name);
        if (r >= 0) return r;
        return i.Fields.Values.Any(v => CatalogText.Normalize(v).Contains(q, StringComparison.Ordinal)) ? 4 : -1;
    }

    public int Count(CatalogKind kind) => _data.Value.Kinds.TryGetValue(kind, out var k) ? k.Items.Count : 0;

    public string? SourceOf(CatalogKind kind) =>
        _data.Value.Kinds.TryGetValue(kind, out var k) && k.Sources.Count > 0 ? string.Join("; ", k.Sources) : null;

    /// <summary>
    /// Детерминированный отрицательный Id: первые 8 байт SHA-256 от «вид|код|название[|уточнение]» (нормализованных).
    /// <paramref name="qualifier"/> — модель станка или обозначение оснастки, пусто — без уточнения.
    /// </summary>
    public static long StableId(CatalogKind kind, string code, string name, string? qualifier = null)
    {
        var key = $"{kind}|{CatalogText.Normalize(code)}|{CatalogText.Normalize(name)}";
        if (!string.IsNullOrWhiteSpace(qualifier)) key += "|" + CatalogText.Normalize(qualifier);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        var v = BitConverter.ToInt64(hash, 0) & long.MaxValue;
        return v == 0 ? -1 : -v;
    }

    private sealed class KindData
    {
        public List<CatalogGroup> Groups { get; } = [];
        public List<CatalogItem> Items { get; } = [];
        public List<string> Sources { get; } = [];
        public HashSet<long> ItemIds { get; } = [];
        public HashSet<long> GroupIds { get; } = [];
    }

    private sealed class Data
    {
        public Dictionary<CatalogKind, KindData> Kinds { get; } = [];
        public List<string> Warnings { get; } = [];

        public static Data Load(IEnumerable<KeyValuePair<string, string>> files)
        {
            var d = new Data();
            foreach (var (name, json) in files) d.LoadFile(name, json);
            return d;
        }

        private static InvalidDataException Error(string file, string problem) =>
            new($"Стандартный справочник «{file}»: {problem}");

        private void LoadFile(string file, string json)
        {
            JsonDocument doc;
            try { doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }); }
            catch (JsonException ex)
            {
                throw new InvalidDataException($"Стандартный справочник «{file}»: не JSON (строка {ex.LineNumber + 1}, позиция {ex.BytePositionInLine + 1}): {ex.Message}", ex);
            }
            using (doc)
            {
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object) throw Error(file, "корень должен быть объектом");
                var kindText = Str(root, "kind");
                if (!Enum.TryParse<CatalogKind>(kindText, false, out var kind) || !Enum.IsDefined(kind) || int.TryParse(kindText, out _))
                    throw Error(file, $"неизвестный вид «kind»: «{kindText}»");
                var source = Str(root, "source");
                if (string.IsNullOrWhiteSpace(source)) throw Error(file, "не указан источник «source»");
                if (!root.TryGetProperty("groups", out var groups) || groups.ValueKind != JsonValueKind.Array)
                    throw Error(file, "нет массива «groups»");

                if (!Kinds.TryGetValue(kind, out var k)) Kinds[kind] = k = new KindData();
                if (!k.Sources.Contains(source!)) k.Sources.Add(source!);
                var allowed = CatalogSchema.Fields(kind).Select(f => f.Key).ToHashSet(StringComparer.Ordinal);
                foreach (var g in groups.EnumerateArray()) LoadGroup(file, kind, k, allowed, g, null, "");
            }
        }

        private void LoadGroup(string file, CatalogKind kind, KindData k, HashSet<string> allowed, JsonElement g, long? parentId, string parentPath)
        {
            if (g.ValueKind != JsonValueKind.Object) throw Error(file, $"группа в «{parentPath}» должна быть объектом");
            var name = Str(g, "name")?.Trim();
            if (string.IsNullOrEmpty(name)) throw Error(file, $"группа без «name» в «{(parentPath.Length == 0 ? "корне" : parentPath)}»");
            var path = parentPath.Length == 0 ? name : parentPath + "/" + name;
            var id = StableId(kind, "\u0001group", path);
            if (k.GroupIds.Add(id)) k.Groups.Add(new CatalogGroup(id, kind, parentId, name));

            if (g.TryGetProperty("items", out var items))
            {
                if (items.ValueKind != JsonValueKind.Array) throw Error(file, $"«items» группы «{path}» должен быть массивом");
                var n = 0;
                foreach (var it in items.EnumerateArray()) LoadItem(file, kind, k, allowed, it, id, path, ++n);
            }
            if (g.TryGetProperty("groups", out var sub))
            {
                if (sub.ValueKind != JsonValueKind.Array) throw Error(file, $"«groups» группы «{path}» должен быть массивом");
                foreach (var s in sub.EnumerateArray()) LoadGroup(file, kind, k, allowed, s, id, path);
            }
        }

        private void LoadItem(string file, CatalogKind kind, KindData k, HashSet<string> allowed, JsonElement it, long groupId, string path, int n)
        {
            if (it.ValueKind != JsonValueKind.Object) throw Error(file, $"запись №{n} группы «{path}» должна быть объектом");
            var name = Str(it, "name")?.Trim();
            if (string.IsNullOrEmpty(name)) throw Error(file, $"запись №{n} группы «{path}» без «name»");
            var code = Str(it, "code")?.Trim() ?? "";
            var fields = new Dictionary<string, string>(StringComparer.Ordinal);
            if (it.TryGetProperty("fields", out var f))
            {
                if (f.ValueKind != JsonValueKind.Object) throw Error(file, $"«fields» записи «{name}» должен быть объектом");
                foreach (var p in f.EnumerateObject())
                {
                    if (!allowed.Contains(p.Name)) Warnings.Add($"«{file}»: запись «{name}» — неизвестное поле «{p.Name}» для вида {kind}");
                    var v = p.Value.ValueKind switch
                    {
                        JsonValueKind.String => p.Value.GetString() ?? "",
                        JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => p.Value.GetRawText(),
                        JsonValueKind.Null => "",
                        _ => throw Error(file, $"поле «{p.Name}» записи «{name}» должно быть строкой"),
                    };
                    fields[p.Name] = v.Trim();
                }
            }
            foreach (var p in it.EnumerateObject())
                if (p.Name is not ("code" or "name" or "fields" or "verify"))
                    Warnings.Add($"«{file}»: запись «{name}» — неизвестное свойство «{p.Name}»");
            if (kind == CatalogKind.NextOperation &&
                (string.IsNullOrWhiteSpace(fields.GetValueOrDefault("After")) || string.IsNullOrWhiteSpace(fields.GetValueOrDefault("Suggest"))))
                Warnings.Add($"«{file}»: правило «{name}» без «After» или «Suggest»");

            var id = StableId(kind, code, name, fields.GetValueOrDefault("Model") ?? fields.GetValueOrDefault("Designation"));
            if (!k.ItemIds.Add(id))
            {
                Warnings.Add($"«{file}»: дубль записи «{code} {name}» в группе «{path}» — оставлена первая");
                return;
            }
            k.Items.Add(new CatalogItem(id, kind, groupId, code, name, fields) { IsStandard = true });
        }

        private static string? Str(JsonElement e, string prop) =>
            e.TryGetProperty(prop, out var v) ? v.ValueKind switch
            {
                JsonValueKind.String => v.GetString(),
                JsonValueKind.Number => v.GetRawText(),
                _ => null,
            } : null;
    }
}
