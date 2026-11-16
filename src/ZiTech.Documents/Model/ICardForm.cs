using ZiTech.Core.Model;
using ZiTech.Core.Text;

namespace ZiTech.Documents;

/// <summary>Форма карты ГОСТ: раскладывает ТП в листы.</summary>
public interface ICardForm
{
    /// <summary>Идентификатор формы (<see cref="CardDef.FormId"/>).</summary>
    string FormId { get; }
    /// <summary>Название для списка шаблонов: «МК (ГОСТ 3.1118-82 ф.1/1б)».</summary>
    string Title { get; }
    /// <summary>Листы строятся по операциям (ОК, КЭ, ОКК): у каждого листа задан <see cref="Page.OperationId"/>.</summary>
    bool PerOperation { get; }
    /// <summary>
    /// Листы карты. Номера листов («Лист/Листов», сквозной) не проставлены — это делает <see cref="DocumentSetBuilder"/>.
    /// Операции из <see cref="CardDef.ExcludedOperations"/> пропускаются.
    /// </summary>
    IEnumerable<Page> Layout(TechProcess p, CardDef card, DocContext ctx);
}

/// <summary>Общие для всех карт параметры вывода.</summary>
public sealed class DocContext
{
    /// <summary>Печать объектов текста (размеры). Режим размеров карта берёт из своих параметров, если он задан.</summary>
    public TextRenderOptions Text { get; set; } = new() { StackedDeviations = true };
    /// <summary>Наименование предприятия для штампа (настройки); «Организация» ТП важнее.</summary>
    public string Organization { get; set; } = "";
    /// <summary>Содержимое ресурса документа (эскизы) по имени; null — ресурсов нет.</summary>
    public Func<string, byte[]>? Asset { get; set; }
    /// <summary>Шрифт карт (семейство). По умолчанию — <see cref="CardFonts.Choose"/>.</summary>
    public string FontFamily { get; set; } = CardFonts.Choose(null).Family;
    /// <summary>Горизонтальное сжатие шрифта (1 — шрифты GOST type A/B, меньше — для Arial).</summary>
    public double Condense { get; set; } = CardFonts.Choose(null).Condense;
    /// <summary>Журнал хода формирования (сообщения для пользователя).</summary>
    public IProgress<string>? Log { get; set; }

    /// <summary>Контекст со шрифтом из настроек (пусто — «GOST type A», если установлен, иначе «GOST type B», иначе Arial Italic со сжатием).</summary>
    public static DocContext Create(string? cardFont)
    {
        var (family, condense) = CardFonts.Choose(cardFont);
        return new DocContext { FontFamily = family, Condense = condense };
    }
}
