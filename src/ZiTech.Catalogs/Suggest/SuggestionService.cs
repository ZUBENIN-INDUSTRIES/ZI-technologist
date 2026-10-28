using System.Globalization;
using ZiTech.Core.Model;

namespace ZiTech.Catalogs;

/// <summary>
/// Подсказки для поля по ключу. Порядок: советы (<see cref="SuggestContext.PreviousOperation"/>, типовая профессия операции) →
/// ТП → Мои (свой справочник и <see cref="IFieldHistory"/>) → Стандарт (встроенный слой и ряды); внутри группы — по
/// <see cref="CatalogText.Rank"/>, затем по алфавиту (числа — по величине). Дубли по нормализованному тексту (для станков и
/// оснастки — с учётом модели/обозначения) убираются, остаётся более ранний.
/// </summary>
public sealed class SuggestionService : ISuggestionService
{
    private readonly ICatalogStore _mine;
    private readonly IStandardCatalog _standard;
    private readonly INextOperationAdvisor _advisor;
    private readonly IFieldHistory? _history;

    /// <summary>Сколько записей брать из справочника до ранжирования.</summary>
    private const int Window = 300;

    /// <summary>Вид режимов шаблона перехода, подходящего к любой операции.</summary>
    private const string AllStepKinds = "all";

    public SuggestionService(ICatalogStore mine, IStandardCatalog standard, INextOperationAdvisor advisor, IFieldHistory? history = null)
    {
        _mine = mine;
        _standard = standard;
        _advisor = advisor;
        _history = history;
    }

    private sealed record Candidate(Suggestion S, int Rank, string Variant);

    public IReadOnlyList<Suggestion> Suggest(string fieldKey, string text, SuggestContext ctx, int limit = 12)
    {
        limit = Math.Max(1, limit);
        var q = CatalogText.Normalize(text ?? "");
        var spec = FieldKeys.SpecOf(fieldKey);
        var kind = FieldKeys.KindOf(fieldKey, ctx.Target);
        var field = FieldKeys.CatalogField(fieldKey);
        var numeric = spec?.Series is not null || field == "Sizes";

        var result = new List<Suggestion>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        void AddGroup(IEnumerable<Candidate> group, bool keepOrder = false)
        {
            var ok = group.Where(c => c.Rank >= 0 && (!numeric || c.Rank < 3) && c.S.Text.Trim().Length > 0);
            if (!keepOrder) ok = ok.OrderBy(c => c.Rank).ThenBy(c => c.S.Text, NumberAwareComparer.Instance);
            foreach (var c in ok)
            {
                if (result.Count >= limit) return;
                if (seen.Add(CatalogText.Normalize(c.S.Text) + "|" + CatalogText.Normalize(c.Variant))) result.Add(c.S);
            }
        }

        // 0. Советы: что обычно идёт после предыдущей операции; типовая профессия операции.
        AddGroup(Advice(fieldKey, q, ctx, kind), keepOrder: true);

        // 1. Уже введённое в этом ТП.
        if (ctx.Process is { } p && spec is not null)
            AddGroup(spec.FromProcess(p, ctx.Target)
                .Where(v => !string.IsNullOrWhiteSpace(v.Text))
                .Select(v => new Candidate(new Suggestion(v.Text.Trim(), Blank(v.Code), Blank(v.Detail), SuggestionSource.Process, null),
                    CatalogText.Rank(q, v.Code, v.Text), v.Variant ?? "")));

        // 2. Мои: свой справочник и последние значения поля.
        var mine = new List<Candidate>();
        if (_history is not null)
            mine.AddRange(_history.Recent(fieldKey).Where(v => !string.IsNullOrWhiteSpace(v)).Select(v =>
                new Candidate(new Suggestion(v.Trim(), null, "ранее введено", SuggestionSource.Mine, null), CatalogText.Rank(q, null, v), "")));
        if (kind is { } k1)
            mine.AddRange(FromItems(_mine.Search(k1, q, Window), fieldKey, field, q, ctx, SuggestionSource.Mine));
        AddGroup(mine);

        // 3. Стандарт: встроенный слой и ряды значений.
        var std = new List<Candidate>();
        if (kind is { } k2)
            std.AddRange(FromItems(_standard.Search(k2, q, int.MaxValue), fieldKey, field, q, ctx, SuggestionSource.Standard));
        if (spec?.Series is { } series)
            std.AddRange(series.Select(v => new Candidate(new Suggestion(v, null, spec.SeriesDetail, SuggestionSource.Standard, null), CatalogText.Rank(q, null, v), "")));
        AddGroup(std);

        return result;
    }

    /// <summary>Строки из записей справочника: текст поля ввода берётся из названия, кода или поля записи.</summary>
    private IEnumerable<Candidate> FromItems(IEnumerable<CatalogItem> items, string fieldKey, string? field, string q, SuggestContext ctx, SuggestionSource source)
    {
        if (fieldKey == FieldKeys.BlankSize) items = items.Where(i => FitsShape(i, ctx.Target));
        if (fieldKey == FieldKeys.StepText && StepKindOf(ctx) is { } stepKind)
            items = items.Where(i => i.Fields.GetValueOrDefault("StepKind") is not { } k || string.IsNullOrWhiteSpace(k) ||
                                     CatalogText.Comparer.Equals(k.Trim(), AllStepKinds) || CatalogText.Comparer.Equals(k.Trim(), stepKind));
        foreach (var i in items)
        {
            var variant = i.Fields.GetValueOrDefault("Model") ?? i.Fields.GetValueOrDefault("Designation") ?? "";
            switch (field)
            {
                case null:
                    yield return new Candidate(new Suggestion(i.Name, Blank(i.Code), DetailOf(i), source, i), CatalogText.Rank(q, i.Code, i.Name), variant);
                    break;
                case FieldKeys.CodeField:
                    if (string.IsNullOrWhiteSpace(i.Code)) break;
                    yield return new Candidate(new Suggestion(i.Code, i.Code, i.Name, source, i), CatalogText.Rank(q, i.Code, i.Name), variant);
                    break;
                case "Sizes":
                    var std = i.Fields.GetValueOrDefault("Standard") ?? "";
                    foreach (var size in (i.Fields.GetValueOrDefault("Sizes") ?? "").Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                        yield return new Candidate(new Suggestion(size, Blank(i.Code), Join(i.Name, std), source, i), CatalogText.Rank(q, null, size), std);
                    break;
                default:
                    var value = i.Fields.GetValueOrDefault(field);
                    if (string.IsNullOrWhiteSpace(value)) break;
                    var rank = CatalogText.Rank(q, i.Code, value);
                    if (rank < 0 && CatalogText.Rank(q, null, i.Name) >= 0) rank = 3;
                    yield return new Candidate(new Suggestion(value.Trim(), Blank(i.Code), i.Name, source, i), rank, variant);
                    break;
            }
        }
    }

    /// <summary>Советы для названия/кода операции и типовая профессия для профессии рабочего.</summary>
    private IEnumerable<Candidate> Advice(string fieldKey, string q, SuggestContext ctx, CatalogKind? kind)
    {
        if (fieldKey is FieldKeys.OperationName or FieldKeys.OperationCode && ctx.PreviousOperation is { } prev)
        {
            var badge = "обычно после " + Genitive(prev.Name);
            foreach (var h in _advisor.After(prev))
            {
                var rank = CatalogText.Rank(q, h.Code, h.Name);
                if (rank < 0) continue;
                var item = FindOperation(h.Name, h.Code);
                var value = fieldKey == FieldKeys.OperationCode ? h.Code ?? "" : h.Name;
                if (value.Length == 0) continue;
                yield return new Candidate(new Suggestion(value, h.Code, Blank(h.Why) ?? (fieldKey == FieldKeys.OperationCode ? h.Name : null),
                    SuggestionSource.Standard, item, badge), rank, "");
            }
        }

        if (fieldKey is FieldKeys.WorkerProfession or FieldKeys.WorkerProfessionCode && kind == CatalogKind.Profession &&
            ctx.Target is Worker w && ctx.Process is { } p && p.Operations().FirstOrDefault(o => o.Workers.Contains(w)) is { } op &&
            FindOperation(op.Name, op.Code) is { } opItem)
        {
            var codes = (opItem.Fields.GetValueOrDefault("ProfessionCodes") ?? "").Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            var badge = "типовая для " + Genitive(op.Name);
            foreach (var code in codes)
            {
                var prof = _standard.Search(CatalogKind.Profession, code, 20).FirstOrDefault(i => i.Code == code);
                if (prof is null) continue;
                var rank = CatalogText.Rank(q, prof.Code, prof.Name);
                if (rank < 0) continue;
                var value = fieldKey == FieldKeys.WorkerProfessionCode ? prof.Code : prof.Name;
                yield return new Candidate(new Suggestion(value, prof.Code, fieldKey == FieldKeys.WorkerProfessionCode ? prof.Name : DetailOf(prof),
                    SuggestionSource.Standard, prof, badge), rank, "");
            }
        }
    }

    /// <summary>Запись стандартной операции по коду, иначе по названию.</summary>
    private CatalogItem? FindOperation(string name, string? code)
    {
        if (!string.IsNullOrWhiteSpace(code) &&
            _standard.Search(CatalogKind.Operation, code, 50).FirstOrDefault(i => CatalogText.Comparer.Equals(i.Code, code)) is { } byCode)
            return byCode;
        return string.IsNullOrWhiteSpace(name) ? null
            : _standard.Search(CatalogKind.Operation, name, 50).FirstOrDefault(i => CatalogText.Comparer.Equals(i.Name, name));
    }

    /// <summary>Вид режимов операции, которой принадлежит переход (для шаблонов текста перехода).</summary>
    private string? StepKindOf(SuggestContext ctx)
    {
        if (ctx.Target is not Step step || ctx.Process is not { } p) return null;
        var op = p.Operations().FirstOrDefault(o => Descendants(o).Contains(step));
        var item = op is null ? null : FindOperation(op.Name, op.Code);
        return Blank(item?.Fields.GetValueOrDefault("StepKind"));
    }

    private static IEnumerable<ProcessNode> Descendants(ProcessNode n) => n.GetChildren().SelectMany(c => Descendants(c).Prepend(c));

    private static bool FitsShape(CatalogItem i, object? target)
    {
        if (target is not MaterialRow { Shape: not BlankShape.None } row) return true;
        var shape = i.Fields.GetValueOrDefault("Shape");
        return string.IsNullOrWhiteSpace(shape) || string.Equals(shape.Trim(), row.Shape.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Пояснение к записи: ГОСТ, модель, плотность, пределы станка.</summary>
    private static string? DetailOf(CatalogItem i)
    {
        var f = i.Fields;
        var parts = new List<string?>
        {
            f.GetValueOrDefault("Model"), f.GetValueOrDefault("Designation"), f.GetValueOrDefault("Standard"),
            f.TryGetValue("Density", out var d) && d.Length > 0 ? $"ρ {d} г/см³" : null,
            f.TryGetValue("MaxRpm", out var n) && n.Length > 0 ? $"nmax {n} об/мин" : null,
            f.TryGetValue("MaxPowerKw", out var kw) && kw.Length > 0 ? $"{kw} кВт" : null,
        };
        return Join(parts.ToArray());
    }

    private static string? Join(params string?[] parts)
    {
        var s = string.Join(", ", parts.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!.Trim()));
        return s.Length == 0 ? null : s;
    }

    private static string? Blank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    /// <summary>«Токарная» → «Токарной», «Токарно-винторезная» → «Токарно-винторезной»; не прилагательное — в кавычках.</summary>
    internal static string Genitive(string name)
    {
        var words = (name ?? "").Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0 || !words[0].EndsWith("ая", StringComparison.Ordinal)) return $"«{string.Join(' ', words)}»";
        return string.Join(' ', words.Select(w => w.EndsWith("ая", StringComparison.Ordinal) ? w[..^2] + "ой" : w));
    }

    /// <summary>Числа — по величине («45» раньше «100»), остальное — <see cref="CatalogText.Comparer"/>.</summary>
    private sealed class NumberAwareComparer : IComparer<string>
    {
        public static readonly NumberAwareComparer Instance = new();

        public int Compare(string? x, string? y)
        {
            if (TryNum(x, out var a) && TryNum(y, out var b) && a != b) return a.CompareTo(b);
            return CatalogText.Comparer.Compare(x, y);
        }

        private static bool TryNum(string? s, out double v) =>
            double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
    }
}
