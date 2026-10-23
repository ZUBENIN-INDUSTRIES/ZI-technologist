using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;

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
public enum DimensionPrint { MarkerOnly, ValueOnly, MarkerAndValue, AsInProcess }

/// <summary>Параметры вывода текста в карты.</summary>
public sealed class TextRenderOptions
{
    public DimensionPrint Mode { get; set; } = DimensionPrint.AsInProcess;
    public bool AlwaysInBrackets { get; set; }
    public bool AsOnDrawing { get; set; }
}

/// <summary>Вставленный в текст объект (размер, угол, шероховатость…). Хранится структурой, в картах — текстом.</summary>
public abstract class InlineObject : TextSegment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    /// <summary>Имя параметра для вкладки «Параметры» (например «D1»).</summary>
    public string? ParamName { get; set; }
    /// <summary>Печатать «Имя=значение».</summary>
    public bool ShowParamName { get; set; }

    /// <summary>Текст объекта для карт.</summary>
    public abstract string Render(TextRenderOptions o);

    protected string WithParam(string value) =>
        ShowParamName && !string.IsNullOrEmpty(ParamName) ? $"{ParamName}={value}" : value;

    protected static string Num(double v) => v.ToString("0.####", CultureInfo.InvariantCulture).Replace('.', ',');
}

/// <summary>Линейный размер с квалитетом/отклонениями.</summary>
public sealed class DimensionObj : InlineObject
{
    public double Nominal { get; set; }
    public bool Diameter { get; set; }
    /// <summary>Основное отклонение («h», «H», «js»…); пусто — без квалитета.</summary>
    public string Deviation { get; set; } = "";
    public int? Grade { get; set; }
    public double? Upper { get; set; }
    public double? Lower { get; set; }
    public string Before { get; set; } = "";
    public string After { get; set; } = "";
    public bool Framed { get; set; }
    public bool Underlined { get; set; }

    public override string Render(TextRenderOptions o)
    {
        var sb = new StringBuilder(Before);
        if (Diameter) sb.Append('⌀');
        sb.Append(Num(Nominal));
        if (!string.IsNullOrEmpty(Deviation) && Grade is { } g) sb.Append(Deviation).Append(g);
        if (Upper is { } u && Lower is { } l)
        {
            if (Math.Abs(u + l) < 1e-12 && u > 0) sb.Append('±').Append(Num(u));
            else sb.Append('(').Append(Signed(u)).Append('/').Append(Signed(l)).Append(')');
        }
        sb.Append(After);
        var s = WithParam(sb.ToString());
        return o.AlwaysInBrackets ? $"({s})" : s;
    }

    private static string Signed(double v) => v > 0 ? "+" + Num(v) : v < 0 ? "−" + Num(-v) : "0";
}

/// <summary>Угол.</summary>
public sealed class AngleObj : InlineObject
{
    public int Degrees { get; set; }
    public int Minutes { get; set; }
    public int Seconds { get; set; }
    public string Tolerance { get; set; } = "";

    public override string Render(TextRenderOptions o)
    {
        var s = $"{Degrees}°";
        if (Minutes != 0 || Seconds != 0) s += $"{Minutes}′";
        if (Seconds != 0) s += $"{Seconds}″";
        return WithParam(s + Tolerance);
    }
}

/// <summary>Шероховатость.</summary>
public sealed class RoughnessObj : InlineObject
{
    /// <summary>Ra, Rz, Rmax, Sm, S, tp.</summary>
    public string Parameter { get; set; } = "Ra";
    public double Value { get; set; }
    public string Method { get; set; } = "";
    public string Direction { get; set; } = "";

    public override string Render(TextRenderOptions o) => WithParam($"{Parameter} {Num(Value)}");
}

/// <summary>Резьба.</summary>
public sealed class ThreadObj : InlineObject
{
    /// <summary>«M» — метрическая; иное — ручной ввод в <see cref="Manual"/>.</summary>
    public string Type { get; set; } = "M";
    public double Diameter { get; set; }
    public double? Pitch { get; set; }
    public string Tolerance { get; set; } = "";
    /// <summary>Готовое обозначение для нестандартных типов.</summary>
    public string Manual { get; set; } = "";

    public override string Render(TextRenderOptions o)
    {
        if (!string.IsNullOrEmpty(Manual)) return WithParam(Manual);
        var s = $"{Type}{Num(Diameter)}";
        if (Pitch is { } p) s += $"×{Num(p)}";
        if (!string.IsNullOrEmpty(Tolerance)) s += $"-{Tolerance}";
        return WithParam(s);
    }
}

/// <summary>Допуск формы и расположения (ГОСТ 2.308).</summary>
public sealed class FormToleranceObj : InlineObject
{
    /// <summary>Знак допуска (⏥, ○, ⌭, ∥, ⊥, ∠, ◎, ⌯, ↗…).</summary>
    public string Symbol { get; set; } = "";
    public double Value { get; set; }
    public string Bases { get; set; } = "";

    public override string Render(TextRenderOptions o)
    {
        var s = $"{Symbol}{Num(Value)}";
        if (!string.IsNullOrEmpty(Bases)) s += " " + Bases;
        return WithParam(s);
    }
}

/// <summary>Измеряемая величина: значение и единица.</summary>
public sealed class QuantityObj : InlineObject
{
    public double Value { get; set; }
    public string Unit { get; set; } = "";

    public override string Render(TextRenderOptions o) =>
        WithParam(string.IsNullOrEmpty(Unit) ? Num(Value) : $"{Num(Value)} {Unit}");
}

/// <summary>Маркер (номер поверхности на эскизе).</summary>
public sealed class MarkerObj : InlineObject
{
    public int Number { get; set; }

    public override string Render(TextRenderOptions o) => WithParam(Number.ToString(CultureInfo.InvariantCulture));
}

/// <summary>Спецсимвол (⌀ ± ° × ≤ ≥ …).</summary>
public sealed class SymbolObj : InlineObject
{
    public string Symbol { get; set; } = "";

    public override string Render(TextRenderOptions o) => Symbol;
}
