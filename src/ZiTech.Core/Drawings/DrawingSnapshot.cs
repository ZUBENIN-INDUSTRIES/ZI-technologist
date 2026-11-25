using System.Text.Json.Serialization;

namespace ZiTech.Core.Drawings;

/// <summary>Прямоугольник в мм листа КОМПАС (начало — низ-лево листа, ось Y вверх).</summary>
public readonly record struct RectMm(double X1, double Y1, double X2, double Y2)
{
    /// <summary>Ширина, мм (углы могут быть заданы в любом порядке).</summary>
    [JsonIgnore]
    public double Width => Math.Abs(X2 - X1);
    /// <summary>Высота, мм.</summary>
    [JsonIgnore]
    public double Height => Math.Abs(Y2 - Y1);
}

/// <summary>Вид размера.</summary>
public enum DrawingDimensionKind { Linear, Diametral, Radial, Angular, Other }

/// <summary>Размер чертежа, как его прочитал мост КОМПАС.</summary>
/// <param name="Id"><c>IDrawingObject1.Id</c> — устойчив внутри файла.</param>
/// <param name="ViewNumber">Номер вида.</param>
/// <param name="Kind">Вид размера.</param>
/// <param name="Sign">0 нет, 1 Ø, 2 □, 3 R, 4 M (<c>IDimensionText.Sign</c>).</param>
/// <param name="Nominal"><c>NominalValue</c> (угол — градусы).</param>
/// <param name="NominalText">Как на чертеже, со знаком ° уже раскрытым.</param>
/// <param name="Tolerance">Квалитет «k6» или "".</param>
/// <param name="Upper">Верхнее отклонение, мм (null — нет).</param>
/// <param name="Lower">Нижнее отклонение, мм (null — нет).</param>
/// <param name="Prefix">Текст до.</param>
/// <param name="Suffix">Текст после.</param>
/// <param name="Anchor">Отпечаток геометрии привязки в координатах вида (округление 0,01 мм) — для запасного сопоставления.</param>
/// <param name="TextRect">Габарит надписи в мм листа (null, если не запрашивали).</param>
public sealed record DrawingDimension(
    long Id,
    int ViewNumber,
    DrawingDimensionKind Kind,
    int Sign,
    double Nominal,
    string NominalText,
    string Tolerance,
    double? Upper, double? Lower,
    string Prefix, string Suffix,
    string Anchor,
    RectMm? TextRect);

/// <summary>Снимок чертежа.</summary>
/// <param name="Path">Путь к <c>.cdw</c>.</param>
/// <param name="DocumentGabarit"><c>GetDocumentGabarit</c> — именно его покрывает PNG.</param>
/// <param name="Dimensions">Размеры всех видов.</param>
/// <param name="ReadAtUtc">Когда прочитан.</param>
/// <param name="Content">
/// Сам чертёж без оформления листа: объединённый габарит видов и технических требований, мм листа
/// (рамка и основная надпись — не объекты видов, в него не входят). null — мост его не прочитал.
/// </param>
/// <param name="Frame">Оформление листа (рамка, основная надпись) с блоками ТТ и знака шероховатости в <see cref="SheetFrame.Keep"/>; null — не прочитано.</param>
/// <param name="Rough">Знак неуказанной шероховатости «в остальном», мм листа; null — его нет.</param>
public sealed record DrawingSnapshot(
    string Path,
    RectMm DocumentGabarit,
    IReadOnlyList<DrawingDimension> Dimensions,
    DateTime ReadAtUtc,
    RectMm? Content = null,
    SheetFrame? Frame = null,
    RectMm? Rough = null);
