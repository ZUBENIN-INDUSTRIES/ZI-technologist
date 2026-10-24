namespace ZiTech.Documents;

/// <summary>Выравнивание текста по горизонтали внутри рамки <see cref="PText"/>.</summary>
public enum HAlign { Left, Center, Right }

/// <summary>
/// Страница комплекта — единственный источник для PDF, XLSX и предпросмотра.
/// Координаты в мм от левого верхнего угла листа, ось Y вниз.
/// </summary>
/// <param name="FormId">Форма, по которой построен лист (например «OK_3.1404-86_f2a»).</param>
/// <param name="OperationId">Операция листа (ОК, КЭ, ОКК); null — лист всего ТП (ТЛ, МК).</param>
public sealed record Page(double WidthMm, double HeightMm, IReadOnlyList<PagePrimitive> Items, string FormId, Guid? OperationId)
{
    /// <summary>Ключ документа: листы с одинаковым ключом нумеруются вместе («Лист/Листов»).</summary>
    public string DocumentKey { get; init; } = "";
    /// <summary>Код документа в нижней полосе: «МК», «ОК», «КЭ», «ОКК», «ТЛ».</summary>
    public string DocCode { get; init; } = "";
    /// <summary>Графы номеров листа, которые заполняет <see cref="DocumentSetBuilder"/>.</summary>
    public IReadOnlyList<SheetSlot> Slots { get; init; } = [];
    /// <summary>Строки табличной части листа сверху вниз (для проверок и подсветки в предпросмотре).</summary>
    public IReadOnlyList<RowInfo> Rows { get; init; } = [];
    /// <summary>Номер листа в документе (графа «Лист»); заполняет <see cref="DocumentSetBuilder"/>.</summary>
    public int? SheetNo { get; init; }
    /// <summary>Число листов документа (графа «Листов» первого листа); заполняет <see cref="DocumentSetBuilder"/>.</summary>
    public int? SheetsTotal { get; init; }
    /// <summary>Сквозной номер листа в комплекте (правая клетка нижней полосы).</summary>
    public int? SeqNo { get; init; }
    /// <summary>
    /// Вариант листа на форме первого листа (полный штамп) — для листа-продолжения, который может оказаться первым
    /// в своём документе (КЭ ф.7а → ф.7). Подставляет <see cref="DocumentSetBuilder"/>.
    /// </summary>
    public Page? FirstSheetVariant { get; init; }
}

/// <summary>Примитив страницы.</summary>
public abstract record PagePrimitive;

/// <summary>Отрезок; толщина 0.2 (тонкая) или 0.4 мм (основная).</summary>
public sealed record PLine(double X1, double Y1, double X2, double Y2, double WidthMm) : PagePrimitive;

/// <summary>
/// Текст в рамке (X, Y, W, H). Базовая линия — на <see cref="BaselineOffsetMm"/> выше низа рамки.
/// <see cref="Condense"/> — горизонтальное сжатие (1 — без сжатия).
/// </summary>
public sealed record PText(double X, double Y, double W, double H, string Text, double SizePt, HAlign Align, bool Italic, double Condense)
    : PagePrimitive
{
    /// <summary>Расстояние от низа рамки до базовой линии, мм (ГОСТ-формы: 0.76).</summary>
    public const double BaselineOffsetMm = 0.76;
    /// <summary>Поворот против часовой стрелки, градусы (0 или 90); центр поворота — левый нижний угол рамки.</summary>
    public double Rotation { get; init; }
    /// <summary>Координата базовой линии.</summary>
    public double Baseline => Y + H - BaselineOffsetMm;
}

/// <summary>Растровая картинка (PNG/JPEG/BMP), вписанная в рамку.</summary>
public sealed record PImage(double X, double Y, double W, double H, byte[] Png) : PagePrimitive;

/// <summary>Какой номер подставить в графу.</summary>
public enum SheetSlotKind
{
    /// <summary>«Лист» — номер листа в документе.</summary>
    SheetNo,
    /// <summary>«Листов» — число листов документа.</summary>
    SheetsTotal,
    /// <summary>Сквозной номер листа в комплекте.</summary>
    SeqNo,
    /// <summary>Число листов всего комплекта (ТЛ).</summary>
    SetTotal,
}

/// <summary>Графа номера листа: рамка и кегль.</summary>
public sealed record SheetSlot(SheetSlotKind Kind, double X, double Y, double W, double H, double SizePt);

/// <summary>Строка табличной части: номер на листе (с 1), служебный символ («А», «Б», «О», «Т», «Р», «М», «К» или пусто), текст строки.</summary>
public sealed record RowInfo(int Number, string Symbol, string Text, Guid? SourceId);
