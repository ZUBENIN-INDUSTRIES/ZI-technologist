using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Core.Text;

namespace ZiTech.Core.Drawings;

/// <summary>Что сверка выяснила про одну ссылку.</summary>
public enum SyncStatus
{
    /// <summary>Значение совпадает с чертежом.</summary>
    Unchanged,
    /// <summary>Размер найден, значение другое — будет обновлено.</summary>
    Changed,
    /// <summary>Размер в чертеже не найден — останется последнее значение с пометкой.</summary>
    Lost,
    /// <summary>Ссылка восстановлена: размер найден запасным сопоставлением (новый Id) либо потерянный вернулся в чертёж.</summary>
    Relinked,
    /// <summary>Чертёж не прочитался — ссылка не проверялась, модель не меняется.</summary>
    FileUnavailable,
}

/// <summary>Размер со ссылкой и его место в ТП.</summary>
/// <param name="NodeId">Узел с текстом: переход, комментарий или технологическая инструкция.</param>
/// <param name="OperationId">Операция, в которой лежит узел; null — узел верхнего уровня.</param>
/// <param name="SegmentIndex">Индекс сегмента в тексте узла.</param>
/// <param name="Dimension">Сам размер (у него <see cref="DimensionObj.Link"/> не null).</param>
/// <param name="Where">Место словами: «Операция 010, переход 2».</param>
public sealed record LinkedDimension(Guid NodeId, Guid? OperationId, int SegmentIndex, DimensionObj Dimension, string Where);

/// <summary>Строка отчёта сверки.</summary>
/// <param name="Place">Где ссылка.</param>
/// <param name="Status">Что с ней.</param>
/// <param name="OldText">Значение в технологии сейчас («⌀30k6(+0,015/+0,002)»).</param>
/// <param name="NewText">Значение с чертежа; у потерянной — пусто, у непроверенной — прежнее.</param>
public sealed record SyncChange(LinkedDimension Place, SyncStatus Status, string OldText, string NewText);

/// <summary>План сверки: отчёт по каждой ссылке и одна команда на все правки.</summary>
/// <param name="Changes">Все ссылки процесса в порядке обхода ТП (включая не изменившиеся).</param>
/// <param name="Command">Команда, обновляющая значения, статусы и Id; null — менять нечего.</param>
public sealed record SyncPlan(IReadOnlyList<SyncChange> Changes, IEditCommand? Command)
{
    /// <summary>Есть что применять.</summary>
    public bool HasChanges => Command is not null;
}

/// <summary>
/// Сверка размеров-ссылок ТП с чертежами КОМПАС. Сам в КОМПАС не ходит: чертёж читает переданная функция
/// (мост <c>IKompasBridge.ReadDrawingAsync</c>). Стратегия — <c>docs/research/kompas-dimensions.md</c>, п. 4.
/// </summary>
public static class DimensionSync
{
    /// <summary>Все размеры со ссылкой: тексты переходов, комментариев и технологических инструкций.</summary>
    public static IReadOnlyList<LinkedDimension> FindLinks(TechProcess process)
    {
        var result = new List<LinkedDimension>();
        Walk(process.Children, null, "", result);
        return result;
    }

    /// <summary>
    /// Построить план сверки; модель не меняется, пока не выполнена <see cref="SyncPlan.Command"/>.
    /// <paramref name="read"/> вызывается один раз на каждый чертёж (пути сравниваются без регистра); null — файл недоступен.
    /// Сопоставление: по <see cref="DrawingLink.ObjectId"/> (и тому же виду размера); нет — тот же вид + вид размера +
    /// <see cref="DrawingLink.Anchor"/>, ровно один свободный кандидат → перепривязка; иначе ссылка потеряна.
    /// Повторный план после применения изменений не содержит.
    /// </summary>
    public static SyncPlan Plan(TechProcess process, Func<string, DrawingSnapshot?> read)
    {
        var links = FindLinks(process);
        var changes = new SyncChange[links.Count];
        var entries = new List<Entry>();

        var files = links.Select((l, i) => (Link: l, Index: i))
            .GroupBy(x => x.Link.Dimension.Link!.CdwPath, StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            var items = file.ToList();
            var snapshot = read(items[0].Link.Dimension.Link!.CdwPath);
            if (snapshot is null)
            {
                foreach (var (place, index) in items)
                {
                    var text = Display(place.Dimension);
                    changes[index] = new SyncChange(place, SyncStatus.FileUnavailable, text, text);
                }
                continue;
            }

            var byId = new Dictionary<long, DrawingDimension>();
            foreach (var d in snapshot.Dimensions) byId.TryAdd(d.Id, d);

            // Сначала ссылки, нашедшиеся по Id: их размеры в запасное сопоставление не идут.
            var found = new DrawingDimension?[items.Count];
            var claimed = new HashSet<long>();
            for (var i = 0; i < items.Count; i++)
            {
                var link = items[i].Link.Dimension.Link!;
                if (byId.TryGetValue(link.ObjectId, out var d) && d.Kind == link.Kind && LinkedDimensionFactory.CanLink(d))
                {
                    found[i] = d;
                    claimed.Add(d.Id);
                }
            }

            // Ссылки на один и тот же пропавший размер перепривязываются вместе.
            var fallback = new Dictionary<(long, int, DrawingDimensionKind, string), DrawingDimension?>();
            for (var i = 0; i < items.Count; i++)
            {
                var (place, index) = items[i];
                var obj = place.Dimension;
                var link = obj.Link!;
                var oldValues = DimensionValues.Of(obj);
                var oldLink = LinkState.Of(link);
                var oldText = Display(obj);

                var dim = found[i];
                var relinked = false;
                if (dim is null)
                {
                    var key = (link.ObjectId, link.ViewNumber, link.Kind, link.Anchor);
                    if (!fallback.TryGetValue(key, out dim))
                    {
                        dim = FindByAnchor(snapshot.Dimensions, link, claimed);
                        if (dim is not null) claimed.Add(dim.Id);
                        fallback[key] = dim;
                    }
                    relinked = dim is not null;
                }

                if (dim is null)
                {
                    changes[index] = new SyncChange(place, SyncStatus.Lost, oldText, "");
                    if (link.Status != DrawingLinkStatus.Lost)
                        entries.Add(new Entry(obj, oldLink, oldValues,
                            oldLink with { Status = DrawingLinkStatus.Lost, CheckedAtUtc = snapshot.ReadAtUtc }, oldValues));
                    continue;
                }

                var newValues = DimensionValues.From(dim)!;
                var differs = !newValues.Same(oldValues);
                var wasLost = link.Status == DrawingLinkStatus.Lost;
                var newLink = oldLink with
                {
                    ObjectId = dim.Id,
                    ViewNumber = dim.ViewNumber,
                    Anchor = dim.Anchor,
                    Status = differs ? DrawingLinkStatus.Changed : relinked || wasLost ? DrawingLinkStatus.Ok : link.Status,
                };
                var status = relinked ? SyncStatus.Relinked
                    : differs ? SyncStatus.Changed
                    : wasLost ? SyncStatus.Relinked
                    : SyncStatus.Unchanged;
                changes[index] = new SyncChange(place, status, oldText, differs ? newValues.Display(obj) : oldText);
                if (differs || newLink != oldLink)
                    entries.Add(new Entry(obj, oldLink, oldValues, newLink with { CheckedAtUtc = snapshot.ReadAtUtc }, differs ? newValues : oldValues));
            }
        }

        return new SyncPlan(changes, entries.Count > 0 ? new LinkCommand("Обновить размеры из КОМПАС", entries) : null);
    }

    /// <summary>
    /// Перепривязать ссылку (обычно потерянную) к выбранному размеру чертежа: значение, Id, вид и привязка берутся
    /// с <paramref name="target"/>, статус — <see cref="DrawingLinkStatus.Ok"/>. Другой чертёж или эскиз — через
    /// <paramref name="cdwPath"/> / <paramref name="sketchId"/> (null — прежние).
    /// null — у размера нет ссылки или вид размера не поддержан.
    /// </summary>
    public static IEditCommand? Relink(DimensionObj dimension, DrawingDimension target, DateTime checkedAtUtc,
        string? cdwPath = null, Guid? sketchId = null)
    {
        if (dimension.Link is not { } link || DimensionValues.From(target) is not { } values) return null;
        var oldLink = LinkState.Of(link);
        var newLink = oldLink with
        {
            SketchId = sketchId ?? oldLink.SketchId,
            CdwPath = cdwPath ?? oldLink.CdwPath,
            ObjectId = target.Id,
            ViewNumber = target.ViewNumber,
            Kind = target.Kind,
            Anchor = target.Anchor,
            Status = DrawingLinkStatus.Ok,
            CheckedAtUtc = checkedAtUtc,
        };
        return new LinkCommand("Перепривязать размер", [new Entry(dimension, oldLink, DimensionValues.Of(dimension), newLink, values)]);
    }

    /// <summary>
    /// Снять пометки «изменён» (<see cref="DrawingLinkStatus.Changed"/> → <see cref="DrawingLinkStatus.Ok"/>) —
    /// технолог просмотрел обновлённые размеры. null — пометок нет.
    /// </summary>
    public static IEditCommand? Acknowledge(TechProcess process)
    {
        var entries = FindLinks(process)
            .Where(l => l.Dimension.Link!.Status == DrawingLinkStatus.Changed)
            .Select(l =>
            {
                var state = LinkState.Of(l.Dimension.Link!);
                var values = DimensionValues.Of(l.Dimension);
                return new Entry(l.Dimension, state, values, state with { Status = DrawingLinkStatus.Ok }, values);
            })
            .ToList();
        return entries.Count > 0 ? new LinkCommand("Снять пометки изменённых размеров", entries) : null;
    }

    /// <summary>Значение размера для отчёта: текст до + значение + текст после, без маркера и имени параметра.</summary>
    public static string Display(DimensionObj dimension) => dimension.Before + dimension.ValueText() + dimension.After;

    private static DrawingDimension? FindByAnchor(IReadOnlyList<DrawingDimension> dims, DrawingLink link, HashSet<long> claimed)
    {
        if (string.IsNullOrEmpty(link.Anchor)) return null;
        DrawingDimension? one = null;
        foreach (var d in dims)
        {
            if (claimed.Contains(d.Id) || d.ViewNumber != link.ViewNumber || d.Kind != link.Kind
                || d.Anchor != link.Anchor || !LinkedDimensionFactory.CanLink(d)) continue;
            if (one is not null) return null;        // кандидатов больше одного — не угадываем
            one = d;
        }
        return one;
    }

    private static void Walk(IEnumerable<ProcessNode> nodes, Guid? operationId, string parent, List<LinkedDimension> result)
    {
        foreach (var n in nodes)
        {
            var (title, text) = n switch
            {
                Operation op => ($"Операция {op.Number}".Trim(), null),
                Step st => ($"переход {st.Number}".Trim(), st.Text),
                Comment c => ("комментарий", c.Text),
                TechInstruction ti => ("технологическая инструкция", ti.Text),
                _ => ("", (RichText?)null),
            };
            var where = parent.Length == 0 ? Capitalize(title) : $"{parent}, {title}";
            var opId = n is Operation ? n.Id : operationId;
            if (text is not null)
                for (var i = 0; i < text.Segments.Count; i++)
                    if (text.Segments[i] is DimensionObj { Link: not null } d)
                        result.Add(new LinkedDimension(n.Id, opId, i, d, where));
            Walk(n.GetChildren(), opId, where, result);
        }
    }

    private static string Capitalize(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    /// <summary>Поля ссылки одним значением — для «было/стало» команды.</summary>
    private sealed record LinkState(Guid? SketchId, string CdwPath, long ObjectId, int ViewNumber,
        DrawingDimensionKind Kind, string Anchor, DrawingLinkStatus Status, DateTime? CheckedAtUtc)
    {
        public static LinkState Of(DrawingLink l) =>
            new(l.SketchId, l.CdwPath, l.ObjectId, l.ViewNumber, l.Kind, l.Anchor, l.Status, l.CheckedAtUtc);

        public void ApplyTo(DrawingLink l)
        {
            (l.SketchId, l.CdwPath, l.ObjectId, l.ViewNumber) = (SketchId, CdwPath, ObjectId, ViewNumber);
            (l.Kind, l.Anchor, l.Status, l.CheckedAtUtc) = (Kind, Anchor, Status, CheckedAtUtc);
        }
    }

    private sealed record Entry(DimensionObj Dimension, LinkState OldLink, DimensionValues OldValues, LinkState NewLink, DimensionValues NewValues);

    /// <summary>Правка значений и ссылок набора размеров — один шаг отмены. Структуру и номера не меняет.</summary>
    private sealed class LinkCommand(string title, IReadOnlyList<Entry> entries) : IEditCommand
    {
        public string Title => title;

        public void Do(TechProcess p)
        {
            foreach (var e in entries) Apply(e.Dimension, e.NewLink, e.NewValues);
        }

        public void Undo(TechProcess p)
        {
            foreach (var e in entries) Apply(e.Dimension, e.OldLink, e.OldValues);
        }

        private static void Apply(DimensionObj d, LinkState link, DimensionValues values)
        {
            values.ApplyTo(d);
            link.ApplyTo(d.Link ??= new DrawingLink());
        }
    }
}
