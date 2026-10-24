using System.Text.Json;
using System.Text.Json.Serialization;

namespace ZiTech.Core.Text;

/// <summary>
/// Правка текста перехода без изменения исходного <see cref="RichText"/>: каждая операция возвращает новый текст,
/// который записывается в модель командой (<c>ProcessOps.SetProperty(node, "Text", text)</c>) — так правка отменяема.
/// </summary>
public static class RichTextOps
{
    private static readonly JsonSerializerOptions Json = new()
    {
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Глубокая копия текста; <paramref name="renewIds"/> — новые Id объектов (вставка копии).</summary>
    public static RichText Clone(RichText text, bool renewIds = false)
    {
        var copy = JsonSerializer.Deserialize<RichText>(JsonSerializer.Serialize(text, Json), Json) ?? new RichText();
        if (renewIds)
            foreach (var o in copy.Objects) o.Id = Guid.NewGuid();
        return copy;
    }

    /// <summary>Копия объекта с тем же Id (для правки в диалоге).</summary>
    public static T CloneObject<T>(T obj) where T : InlineObject =>
        (T)JsonSerializer.Deserialize<TextSegment>(JsonSerializer.Serialize<TextSegment>(obj, Json), Json)!;

    /// <summary>Текст, где объект с Id <paramref name="id"/> заменён на <paramref name="replacement"/>.</summary>
    public static RichText Replace(RichText text, Guid id, InlineObject replacement)
    {
        var copy = Clone(text);
        var i = copy.Segments.FindIndex(s => s is InlineObject o && o.Id == id);
        if (i < 0) throw new InvalidOperationException("Объект не найден в тексте.");
        copy.Segments[i] = replacement;
        return copy;
    }

    /// <summary>Текст без объекта <paramref name="id"/>.</summary>
    public static RichText Remove(RichText text, Guid id)
    {
        var copy = Clone(text);
        copy.Segments.RemoveAll(s => s is InlineObject o && o.Id == id);
        return Normalize(copy);
    }

    /// <summary>Текст с объектом в конце (через пробел, если текст не кончается пробелом).</summary>
    public static RichText Append(RichText text, InlineObject obj)
    {
        var copy = Clone(text);
        if (copy.Segments.Count > 0 && !copy.ToPlain().EndsWith(' ') && !copy.ToPlain().EndsWith('\n'))
            copy.Segments.Add(new TextRun { Text = " " });
        copy.Segments.Add(obj);
        return Normalize(copy);
    }

    /// <summary>Склеить соседние куски с одинаковым оформлением и убрать пустые.</summary>
    public static RichText Normalize(RichText text)
    {
        var result = new RichText();
        foreach (var s in text.Segments)
        {
            if (s is TextRun r)
            {
                if (r.Text.Length == 0) continue;
                if (result.Segments.Count > 0 && result.Segments[^1] is TextRun last && last.Bold == r.Bold && last.Script == r.Script)
                {
                    result.Segments[^1] = new TextRun { Text = last.Text + r.Text, Bold = r.Bold, Script = r.Script };
                    continue;
                }
                result.Segments.Add(new TextRun { Text = r.Text, Bold = r.Bold, Script = r.Script });
            }
            else result.Segments.Add(s);
        }
        return result;
    }

    /// <summary>Тексты равны по содержанию (оформление, объекты и их свойства).</summary>
    public static bool SameContent(RichText a, RichText b) =>
        JsonSerializer.Serialize(Normalize(a), Json) == JsonSerializer.Serialize(Normalize(b), Json);

    /// <summary>Следующий свободный номер маркера: наибольший из маркеров текста + 1.</summary>
    public static int NextMarker(RichText text)
    {
        var used = text.Objects.Select(o => o switch
        {
            MarkerObj m => m.Number,
            MeasureObject { Marker: { } n } => n,
            _ => 0,
        });
        return used.DefaultIfEmpty(0).Max() + 1;
    }

    /// <summary>Вид объекта для таблицы «Параметры».</summary>
    public static string KindTitle(InlineObject o) => o switch
    {
        DimensionObj => "Размер",
        AngleObj => "Угол",
        RoughnessObj => "Шероховатость",
        ThreadObj => "Резьба",
        FormToleranceObj => "Допуск формы",
        QuantityObj => "Величина",
        MarkerObj => "Маркер",
        SymbolObj => "Символ",
        _ => "Объект",
    };
}
