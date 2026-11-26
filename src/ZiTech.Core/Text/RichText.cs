using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;
using ZiTech.Core.Drawings;

namespace ZiTech.Core.Text;

/// <summary>Текст перехода/комментария: последовательность кусков текста и вставленных объектов.</summary>
public sealed class RichText
{
    public List<TextSegment> Segments { get; set; } = [];

    public RichText() { }

    /// <summary>Текст из одной простой строки.</summary>
    public RichText(string plain)
    {
        if (!string.IsNullOrEmpty(plain)) Segments.Add(new TextRun { Text = plain });
    }

    /// <summary>Текст для карт и подписей дерева: объекты выводятся через <see cref="InlineObject.Render"/>.</summary>
    public string ToPlain(TextRenderOptions o)
    {
        var sb = new StringBuilder();
        foreach (var s in Segments)
            sb.Append(s switch
            {
                TextRun r => r.Text,
                InlineObject io => io.Render(o),
                _ => "",
            });
        return sb.ToString();
    }

    /// <summary>То же с настройками по умолчанию.</summary>
    public string ToPlain() => ToPlain(new TextRenderOptions());

    /// <summary>Объекты текста по порядку (для вкладки «Параметры»).</summary>
    [JsonIgnore]
    public IEnumerable<InlineObject> Objects => Segments.OfType<InlineObject>();

    [JsonIgnore]
    public bool IsEmpty => Segments.Count == 0 || string.IsNullOrWhiteSpace(ToPlain());
}

/// <summary>Положение текста по вертикали.</summary>
public enum Script { Normal, Super, Sub }

/// <summary>
/// Кусок текста. В JSON тип пишется в <c>"$type"</c>; новый вид объекта обязан получить здесь
/// свой <see cref="JsonDerivedTypeAttribute"/>.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]
[JsonDerivedType(typeof(TextRun), "run")]
[JsonDerivedType(typeof(DimensionObj), "dimension")]
[JsonDerivedType(typeof(AngleObj), "angle")]
[JsonDerivedType(typeof(RoughnessObj), "roughness")]
[JsonDerivedType(typeof(ThreadObj), "thread")]
[JsonDerivedType(typeof(FormToleranceObj), "formTolerance")]
[JsonDerivedType(typeof(QuantityObj), "quantity")]
[JsonDerivedType(typeof(MarkerObj), "marker")]
[JsonDerivedType(typeof(SymbolObj), "symbol")]
public abstract class TextSegment { }

/// <summary>Обычный текст.</summary>
public sealed class TextRun : TextSegment
{
    public string Text { get; set; } = "";
    public bool Bold { get; set; }
    public Script Script { get; set; }
}

/// <summary>Как печатать размеры с маркерами.</summary>
public enum DimensionPrint
{
    /// <summary>Только маркер «(3)»; размер без маркера печатается значением.</summary>
    MarkerOnly,
    /// <summary>Только значение.</summary>
    ValueOnly,
    /// <summary>Маркер и значение «(3) ⌀40».</summary>
    MarkerAndValue,
    /// <summary>Как отмечено у объекта в ТП (флажки «Маркер» и «Размер»).</summary>
    AsInProcess,
}

/// <summary>Параметры вывода текста в карты.</summary>
public sealed class TextRenderOptions
{
    public DimensionPrint Mode { get; set; } = DimensionPrint.AsInProcess;
    /// <summary>«Размеры всегда в скобках».</summary>
    public bool AlwaysInBrackets { get; set; }
    /// <summary>«Как на чертеже»: маркеры в кружках (①…⑳).</summary>
    public bool AsOnDrawing { get; set; }
    /// <summary>
    /// Отклонения размера столбиком (верхний и нижний индекс, ЕСКД) — разметкой <see cref="StackedText"/>.
    /// Включают карты и редактор текста; без флажка — «+a/−b» в строку (дерево, поиск).
    /// </summary>
    public bool StackedDeviations { get; set; }
}

/// <summary>Вставленный в текст объект (размер, угол, шероховатость…). Хранится структурой, в картах — текстом.</summary>
public abstract class InlineObject : TextSegment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    /// <summary>Имя параметра для вкладки «Параметры» (например «D1»).</summary>
    public string? ParamName { get; set; }
    /// <summary>Печатать «Имя=значение».</summary>
    public bool ShowParamName { get; set; }
    /// <summary>Комментарий во вкладке «Параметры» (в карты не печатается).</summary>
    public string? Comment { get; set; }

    /// <summary>Текст объекта для карт.</summary>
    public abstract string Render(TextRenderOptions o);

    protected string WithParam(string value) =>
        ShowParamName && !string.IsNullOrEmpty(ParamName) ? $"{ParamName}={value}" : value;

    /// <summary>Число с запятой, без лишних нулей: 0,0065; 25.</summary>
    public static string Num(double v) => Math.Round(v, 6).ToString("0.######", CultureInfo.InvariantCulture).Replace('.', ',');

    /// <summary>Число со знаком «+» / «−» (ноль — «0»).</summary>
    public static string Signed(double v) => v > 0 ? "+" + Num(v) : v < 0 ? "−" + Num(-v) : "0";

    /// <summary>Пара отклонений: «±0,1», «−0,21» (нулевое не пишется), «+0,2/−0,1».</summary>
    public static string Deviations(double upper, double lower) => Deviations(upper, lower, false);

    /// <summary>
    /// Пара отклонений; <paramref name="stacked"/> — столбиком (<see cref="StackedText"/>): верхнее над нижним,
    /// нулевое не пишется, но остаётся на своём месте; «±» — всегда в строку.
    /// </summary>
    public static string Deviations(double upper, double lower, bool stacked)
    {
        if (Math.Abs(upper + lower) < 1e-9 && upper > 0) return "±" + Num(upper);
        if (Math.Abs(upper) < 1e-9 && Math.Abs(lower) < 1e-9) return "";
        if (stacked)
            return StackedText.Make(Math.Abs(upper) < 1e-9 ? "" : Signed(upper), Math.Abs(lower) < 1e-9 ? "" : Signed(lower));
        if (Math.Abs(upper) < 1e-9) return Signed(lower);
        if (Math.Abs(lower) < 1e-9) return Signed(upper);
        return Signed(upper) + "/" + Signed(lower);
    }

    /// <summary>Маркер текстом: «(3)» или «③» в режиме «как на чертеже».</summary>
    public static string MarkerText(int n, bool circled) =>
        circled && n is >= 1 and <= 20 ? ((char)('①' + n - 1)).ToString()
        : circled && n == 0 ? "⓪"
        : $"({n.ToString(CultureInfo.InvariantCulture)})";
}

/// <summary>
/// Объект-размер (линейный размер, угол): маркер поверхности, значение, текст до/после, рамка, подчёркивание.
/// Печать зависит от <see cref="TextRenderOptions.Mode"/>.
/// </summary>
public abstract class MeasureObject : InlineObject
{
    /// <summary>Номер маркера (поверхности на эскизе); null — без маркера.</summary>
    public int? Marker { get; set; }
    /// <summary>Флажок «Размер»: печатать значение (при режиме «как в ТП»).</summary>
    public bool ShowValue { get; set; } = true;
    /// <summary>Текст до значения; спецзнаки КОМПАС («@4~») раскрываются (<see cref="KompasSymbols.Expand"/>) — и в старых файлах.</summary>
    public string Before { get => _before; set => _before = KompasSymbols.Expand(value); }
    /// <summary>Текст после значения («×45°»); спецзнаки КОМПАС раскрываются.</summary>
    public string After { get => _after; set => _after = KompasSymbols.Expand(value); }
    private string _before = "", _after = "";
    public bool Framed { get; set; }
    public bool Underlined { get; set; }
    public double? Upper { get; set; }
    public double? Lower { get; set; }
    /// <summary>Флажок «Включить отклонения в обозначение».</summary>
    public bool ShowDeviations { get; set; } = true;

    /// <summary>Значение без текста до/после («⌀25h12(−0,21)»).</summary>
    public string ValueText() => ValueText(false);

    /// <summary>Значение; <paramref name="stacked"/> — отклонения столбиком (<see cref="StackedText"/>).</summary>
    public abstract string ValueText(bool stacked);

    public sealed override string Render(TextRenderOptions o)
    {
        var value = WithParam(Before + ValueText(o.StackedDeviations) + After);
        if (o.AlwaysInBrackets) value = $"({value})";
        if (Marker is not { } m) return value;
        var marker = MarkerText(m, o.AsOnDrawing);
        var (showMarker, showValue) = o.Mode switch
        {
            DimensionPrint.MarkerOnly => (true, false),
            DimensionPrint.ValueOnly => (false, true),
            DimensionPrint.MarkerAndValue => (true, true),
            _ => (true, ShowValue),
        };
        return showMarker && showValue ? marker + " " + value : showMarker ? marker : value;
    }

    protected bool HasDeviations => ShowDeviations && (Upper is not null || Lower is not null);
}

/// <summary>Линейный размер с квалитетом/отклонениями (ГОСТ 25346/25347).</summary>
public sealed class DimensionObj : MeasureObject
{
    public double Nominal { get; set; }
    public bool Diameter { get; set; }
    /// <summary>Основное отклонение («h», «H», «js»…); пусто — без квалитета.</summary>
    public string Deviation { get; set; } = "";
    public int? Grade { get; set; }
    /// <summary>Поверхность: отверстие (true) или вал.</summary>
    public bool Hole { get; set; }
    /// <summary>Флажок «Включить квалитет в обозначение».</summary>
    public bool ShowGrade { get; set; } = true;
    /// <summary>
    /// Ссылка на размер чертежа КОМПАС; null — обычный размер (и все старые .zit). Значения самого объекта —
    /// последний снимок чертежа, обновляет их <see cref="DimensionSync"/>. На печать в карты не влияет.
    /// </summary>
    public DrawingLink? Link { get; set; }

    public override string ValueText(bool stacked)
    {
        var sb = new StringBuilder();
        if (Diameter) sb.Append('⌀');
        sb.Append(Num(Nominal));
        var grade = ShowGrade && !string.IsNullOrEmpty(Deviation) && Grade is not null;
        if (grade) sb.Append(Deviation).Append(Grade!.Value.ToString(CultureInfo.InvariantCulture));
        if (HasDeviations)
        {
            var dev = Deviations(Upper ?? 0, Lower ?? 0, stacked);
            if (dev.Length > 0) sb.Append(grade ? $"({dev})" : dev);
        }
        return sb.ToString();
    }
}

/// <summary>Вид записи угла.</summary>
public enum AngleUnit { Dms, Degrees, Radians }

/// <summary>Угол: градусы, минуты, секунды; отклонения — в градусах.</summary>
public sealed class AngleObj : MeasureObject
{
    public int Degrees { get; set; }
    public int Minutes { get; set; }
    public int Seconds { get; set; }
    public AngleUnit Unit { get; set; }

    /// <summary>Угол в градусах.</summary>
    [JsonIgnore]
    public double TotalDegrees => Degrees + Minutes / 60.0 + Seconds / 3600.0;

    public override string ValueText(bool stacked)
    {
        var s = Format(TotalDegrees, Unit, keepZero: true);
        if (!HasDeviations) return s;
        double u = Upper ?? 0, l = Lower ?? 0;
        if (Math.Abs(u + l) < 1e-9 && u > 0) return s + "±" + Format(u, Unit, false);
        string Sg(double v) => v > 0 ? "+" + Format(v, Unit, false) : v < 0 ? "−" + Format(-v, Unit, false) : "";
        if (stacked && (Math.Abs(u) > 1e-9 || Math.Abs(l) > 1e-9)) return s + StackedText.Make(Sg(u), Sg(l));
        var parts = new[] { Sg(u), Sg(l) }.Where(x => x.Length > 0).ToArray();
        return parts.Length == 0 ? s : s + string.Join("/", parts);
    }

    /// <summary>Угол текстом: «45°30′», «0°30′» → «30′» (для отклонений), «45,5°», «0,7854 рад».</summary>
    public static string Format(double degrees, AngleUnit unit, bool keepZero)
    {
        switch (unit)
        {
            case AngleUnit.Degrees: return Num(Math.Round(degrees, 4)) + "°";
            case AngleUnit.Radians: return Num(Math.Round(degrees * Math.PI / 180, 4)) + " рад";
        }
        var totalSec = (long)Math.Round(Math.Abs(degrees) * 3600);
        long d = totalSec / 3600, m = totalSec / 60 % 60, sec = totalSec % 60;
        var sb = new StringBuilder();
        if (d != 0 || keepZero) sb.Append(d).Append('°');
        if (m != 0 || (sec != 0 && sb.Length > 0)) sb.Append(m).Append('′');
        if (sec != 0) sb.Append(sec).Append('″');
        if (sb.Length == 0) sb.Append("0°");
        return (degrees < 0 ? "−" : "") + sb;
    }
}

/// <summary>Способ обработки поверхности (знак шероховатости ГОСТ 2.309).</summary>
public enum RoughnessMethod { Unspecified, Removal, NoRemoval }

/// <summary>Шероховатость (ГОСТ 2789, 2.309).</summary>
public sealed class RoughnessObj : InlineObject
{
    /// <summary>Ra, Rz, Rmax, Sm, S, tp.</summary>
    public string Parameter { get; set; } = "Ra";
    public double Value { get; set; }
    /// <summary>Допуск значения: «+20 %», «±10 %».</summary>
    public string Tolerance { get; set; } = "";
    /// <summary>Базовая длина, мм; null — не указана.</summary>
    public double? BaseLength { get; set; }
    public RoughnessMethod Method { get; set; }
    /// <summary>Знак направления неровностей: «=», «⊥», «X», «M», «C», «R»; пусто — без указания.</summary>
    public string Direction { get; set; } = "";

    public override string Render(TextRenderOptions o)
    {
        var s = $"{Parameter} {Num(Value)}";
        if (Parameter == "tp") s += " %";
        if (!string.IsNullOrWhiteSpace(Tolerance)) s += " " + Tolerance.Trim();
        return WithParam(s);
    }
}

/// <summary>Резьба.</summary>
public sealed class ThreadObj : InlineObject
{
    /// <summary>«M» — метрическая (ГОСТ 8724); иное — тип с ручным обозначением в <see cref="Manual"/>.</summary>
    public string Type { get; set; } = "M";
    public double Diameter { get; set; }
    public double? Pitch { get; set; }
    public string Tolerance { get; set; } = "";
    /// <summary>Левая резьба (LH).</summary>
    public bool LeftHand { get; set; }
    /// <summary>Внутренняя (в отверстии).</summary>
    public bool Internal { get; set; }
    /// <summary>Длина свинчивания, мм (S, N, L — в допуске); null — не указана.</summary>
    public double? Length { get; set; }
    /// <summary>Готовое обозначение для нестандартных типов.</summary>
    public string Manual { get; set; } = "";

    public override string Render(TextRenderOptions o)
    {
        if (!string.IsNullOrEmpty(Manual)) return WithParam(Manual);
        var s = $"{Type}{Num(Diameter)}";
        // Крупный шаг метрической резьбы по ГОСТ 8724 не указывается.
        var coarse = Type == "M" ? ThreadTables.Find(Diameter)?.Coarse : null;
        if (Pitch is { } p && (coarse is null || Math.Abs(coarse.Value - p) > 1e-9)) s += $"×{Num(p)}";
        if (LeftHand) s += "LH";
        if (!string.IsNullOrEmpty(Tolerance)) s += $"-{Tolerance}";
        if (Length is { } len) s += $"-{Num(len)}";
        return WithParam(s);
    }
}

/// <summary>Допуск формы и расположения (ГОСТ 2.308): рамка «[знак|значение|базы]».</summary>
public sealed class FormToleranceObj : InlineObject
{
    /// <summary>Знак допуска (⏤, ⏥, ○, ⌭, ⌓, ∥, ⊥, ∠, ⌖, ◎, ⌯, ↗, ⌰, ⌒, ⌓).</summary>
    public string Symbol { get; set; } = "";
    public double Value { get; set; }
    /// <summary>Вторая часть значения «0,01/100» (на длине); null — нет.</summary>
    public double? Value2 { get; set; }
    /// <summary>Перед значением: R, ⌀, T, T/2, сфера R, сфера ⌀.</summary>
    public string TextBefore { get; set; } = "";
    /// <summary>После значения: Ⓜ, Ⓟ.</summary>
    public string TextAfter { get; set; } = "";
    /// <summary>База 1.</summary>
    public string Bases { get; set; } = "";
    /// <summary>База 2.</summary>
    public string Base2 { get; set; } = "";

    public override string Render(TextRenderOptions o)
    {
        var value = TextBefore + Num(Value) + (Value2 is { } v2 ? "/" + Num(v2) : "") + TextAfter;
        var cells = new List<string> { Symbol, value };
        if (!string.IsNullOrWhiteSpace(Bases)) cells.Add(Bases.Trim());
        if (!string.IsNullOrWhiteSpace(Base2)) cells.Add(Base2.Trim());
        return WithParam("[" + string.Join("|", cells) + "]");
    }
}

/// <summary>Измеряемая величина: значение, отклонения и единица.</summary>
public sealed class QuantityObj : InlineObject
{
    public double Value { get; set; }
    public string Unit { get; set; } = "";
    public double? Upper { get; set; }
    public double? Lower { get; set; }
    public bool ShowDeviations { get; set; } = true;

    public override string Render(TextRenderOptions o)
    {
        var s = Num(Value);
        if (ShowDeviations && (Upper is not null || Lower is not null)) s += Deviations(Upper ?? 0, Lower ?? 0);
        return WithParam(string.IsNullOrEmpty(Unit) ? s : $"{s} {Unit}");
    }
}

/// <summary>Маркер (номер поверхности на эскизе): «(3)».</summary>
public sealed class MarkerObj : InlineObject
{
    public int Number { get; set; }

    public override string Render(TextRenderOptions o) => WithParam(MarkerText(Number, o.AsOnDrawing));
}

/// <summary>Спецсимвол (⌀ ± ° × ≤ ≥ …).</summary>
public sealed class SymbolObj : InlineObject
{
    public string Symbol { get; set; } = "";

    public override string Render(TextRenderOptions o) => Symbol;
}
