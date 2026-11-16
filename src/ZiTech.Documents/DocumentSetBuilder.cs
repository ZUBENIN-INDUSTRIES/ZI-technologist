using ZiTech.Core.Model;
using ZiTech.Core.Text;
using ZiTech.Storage;

namespace ZiTech.Documents;

/// <summary>
/// Комплект документов: порядок карт, применяемость, объединение ОК, сквозная нумерация, «Лист/Листов».
/// Карты по операциям, стоящие в комплекте подряд (ОК, КЭ, ОКК), идут по операциям: ОК 005 → КЭ 005 → ОК 010 → …;
/// листы одной операции — один документ (свои «Лист/Листов»), а при «Объединять ОК» — один документ на всю группу.
/// </summary>
public sealed class DocumentSetBuilder
{
    /// <summary>Высота строки номера в графе (номер — по центру графы по высоте).</summary>
    private const double SlotLineH = 4.25;

    /// <summary>Комплект по настройкам программы и ресурсам документа (эскизы).</summary>
    public IReadOnlyList<Page> Build(TechProcess p, ZitAssets a, AppSettings s, IProgress<string>? log)
    {
        var ctx = DocContext.Create(s.CardFont);
        ctx.Organization = s.Organization;
        ctx.Text = new TextRenderOptions
        {
            AlwaysInBrackets = s.DimensionsInBrackets,
            AsOnDrawing = s.DimensionsAsOnDrawing,
            StackedDeviations = true,
        };
        ctx.Asset = name => a.Get(name);
        ctx.Log = log;
        return Build(p, ctx);
    }

    /// <summary>Комплект с готовым контекстом. Номер первой страницы — только <see cref="CardSet.FirstPage"/>.</summary>
    public IReadOnlyList<Page> Build(TechProcess p, DocContext ctx)
    {
        var log = ctx.Log;
        log?.Report("Начало формирования документов");
        var pages = new List<Page>();
        var cards = p.Cards.Cards;
        var i = 0;
        while (i < cards.Count)
        {
            var form = FormCatalog.TryGet(cards[i].FormId);
            if (form == null)
            {
                log?.Report($"Неизвестная форма карты «{cards[i].FormId}» — пропущена.");
                i++;
                continue;
            }
            if (!form.PerOperation)
            {
                log?.Report($"Формирование: {form.Title}");
                var key = cards[i].Id.ToString("N");
                pages.AddRange(form.Layout(p, cards[i], ctx).Select(pg => pg with { DocumentKey = key }));
                i++;
                continue;
            }
            // Группа карт по операциям, стоящих подряд.
            var group = new List<(CardDef Card, List<Page> Pages)>();
            while (i < cards.Count && FormCatalog.TryGet(cards[i].FormId) is { PerOperation: true } f)
            {
                log?.Report($"Формирование: {f.Title}");
                group.Add((cards[i], f.Layout(p, cards[i], ctx).ToList()));
                i++;
            }
            var groupKey = group[0].Card.Id.ToString("N");
            foreach (var op in p.Operations())
                foreach (var (_, list) in group)
                    pages.AddRange(list.Where(pg => pg.OperationId == op.Id).Select(pg => pg with
                    {
                        DocumentKey = p.Cards.MergeOperationCards ? groupKey : $"{groupKey}:{op.Id:N}",
                    }));
        }
        pages = UseFirstSheetVariants(pages);
        var numbered = Number(pages, p.Cards, ctx);
        log?.Report($"Формирование документов завершено: листов {numbered.Count}");
        return numbered;
    }

    /// <summary>
    /// Лист-продолжение (КЭ ф.7а), оказавшийся первым в своём документе — например, КЭ отделена от ОК другой картой
    /// или операция снята с ОК, — заменяется вариантом на форме первого листа (КЭ ф.7 с полным штампом).
    /// </summary>
    private static List<Page> UseFirstSheetVariants(List<Page> pages)
    {
        var started = new HashSet<string>();
        var result = new List<Page>(pages.Count);
        foreach (var pg in pages)
        {
            var first = started.Add(pg.DocumentKey);
            result.Add(first && pg.FirstSheetVariant is { } v ? v with { DocumentKey = pg.DocumentKey } : pg with { FirstSheetVariant = null });
        }
        return result;
    }

    /// <summary>Номера листов: в документе 1..n, «Листов» — на первом листе документа, сквозной — с первой страницы комплекта.</summary>
    private static List<Page> Number(List<Page> pages, CardSet set, DocContext ctx)
    {
        var totals = pages.GroupBy(pg => pg.DocumentKey).ToDictionary(g => g.Key, g => g.Count());
        var seen = new Dictionary<string, int>();
        var result = new List<Page>(pages.Count);
        for (var k = 0; k < pages.Count; k++)
        {
            var pg = pages[k];
            seen.TryGetValue(pg.DocumentKey, out var n);
            seen[pg.DocumentKey] = ++n;
            var seq = set.ContinuousNumbering ? set.FirstPage + k : n;
            int? total = n == 1 ? totals[pg.DocumentKey] : null;
            var items = pg.Items.ToList();
            foreach (var slot in pg.Slots)
            {
                var value = slot.Kind switch
                {
                    SheetSlotKind.SheetNo => n.ToString(),
                    SheetSlotKind.SheetsTotal => total?.ToString() ?? "",
                    SheetSlotKind.SeqNo => seq.ToString(),
                    SheetSlotKind.SetTotal => pages.Count.ToString(),
                    _ => "",
                };
                if (value.Length > 0)
                    items.Add(new PText(slot.X + 0.3, slot.Y + (slot.H - SlotLineH) / 2, slot.W - 0.6, SlotLineH, value, slot.SizePt,
                        HAlign.Center, true, ctx.Condense));
            }
            result.Add(pg with
            {
                Items = items,
                SheetNo = n,
                SheetsTotal = pg.Slots.Any(sl => sl.Kind == SheetSlotKind.SetTotal) ? pages.Count : total,
                SeqNo = seq,
            });
        }
        return result;
    }

    /// <summary>Имя файла комплекта: «&lt;обозначение&gt; Комплект документов.pdf» (недопустимые символы заменены).</summary>
    public static string DefaultFileName(TechProcess p, string extension = ".pdf")
    {
        var name = string.IsNullOrWhiteSpace(p.Info.DocumentDesignation) ? "ТП" : p.Info.DocumentDesignation.Trim();
        foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        return $"{name} Комплект документов{extension}";
    }
}
