using System.Globalization;
using ZiTech.Core.Model;

namespace ZiTech.Core.Calc;

/// <summary>
/// Режимы резания: n ↔ V = π·D·n / 1000, Sм = So·n, То = (L + l1)·i / Sм. Результаты пишутся в
/// <see cref="CuttingMode.Values"/>; строка режима собирается автоматически, пока не помечена ручной.
/// </summary>
public static class CuttingCalculator
{
    /// <summary>Значение параметра или null.</summary>
    public static double? Get(CuttingMode m, string key) =>
        m.Values.TryGetValue(key, out var v) ? v.Value : null;

    /// <summary>Записать значение (null — удалить параметр).</summary>
    public static void Set(CuttingMode m, string key, double? value)
    {
        if (value is null) { m.Values.Remove(key); return; }
        if (m.Values.TryGetValue(key, out var v)) v.Value = value;
        else m.Values[key] = new ModeValue { Value = value, Unit = ModeKeys.DefaultUnit(key) };
    }

    /// <summary>Глубокая копия режима — для правки «на копии», затем одной командой.</summary>
    public static CuttingMode Clone(CuttingMode m) => new()
    {
        Kind = m.Kind,
        ModeLine = m.ModeLine,
        ModeLineManual = m.ModeLineManual,
        Values = m.Values.ToDictionary(kv => kv.Key, kv => new ModeValue { Value = kv.Value.Value, Unit = kv.Value.Unit }),
    };

    /// <summary>Начальные значения вида резания: l1 = 3 мм, i = 1.</summary>
    public static void ApplyDefaults(CuttingMode m)
    {
        if (!ModeKinds.IsCutting(m.Kind)) return;
        if (Get(m, ModeKeys.L1) is null) Set(m, ModeKeys.L1, 3);
        if (Get(m, ModeKeys.I) is null) Set(m, ModeKeys.I, 1);
    }

    /// <summary>
    /// Пересчитать режим. <paramref name="edited"/> — параметр, который только что ввёл пользователь:
    /// «V» — n считается из V; «n» — V из n; «Sm» при известном n — So из Sм; иначе (null) считается V из n,
    /// а при отсутствии n — n из V. Предупреждения о превышении паспорта станка — в <paramref name="warnings"/>.
    /// </summary>
    public static void Compute(CuttingMode m, Equipment? eq, List<string> warnings, string? edited = null)
    {
        if (!ModeKinds.IsCutting(m.Kind))
        {
            Set(m, ModeKeys.To, null);
            return;
        }

        var d = Positive(Get(m, ModeKeys.D));
        var n = Positive(Get(m, ModeKeys.N));
        var v = Positive(Get(m, ModeKeys.V));

        if (d is { } dd)
        {
            var fromSpeed = edited == ModeKeys.V || (edited != ModeKeys.N && n is null);
            if (fromSpeed && v is { } vv)
            {
                n = Math.Round(1000 * vv / (Math.PI * dd));
                Set(m, ModeKeys.N, n);
            }
            else if (n is { } nn)
            {
                Set(m, ModeKeys.V, Math.Round(Math.PI * dd * nn / 1000, 1));
            }
        }

        var so = Positive(Get(m, ModeKeys.So));
        var sm = Positive(Get(m, ModeKeys.Sm));
        if (edited == ModeKeys.Sm && sm is { } smv && n is { } nSm)
        {
            so = Math.Round(smv / nSm, 4);
            Set(m, ModeKeys.So, so);
        }
        else if (so is { } s && n is { } nFeed)
        {
            sm = Math.Round(s * nFeed, 2);
            Set(m, ModeKeys.Sm, sm);
        }

        if (Get(m, ModeKeys.L) is { } len && len > 0 && sm is { } feed)
        {
            var l1 = Get(m, ModeKeys.L1) ?? 0;
            var passes = Positive(Get(m, ModeKeys.I)) ?? 1;
            Set(m, ModeKeys.To, Math.Round((len + l1) * passes / feed, 3));
        }
        else Set(m, ModeKeys.To, null);

        CheckLimits(m, eq, warnings);
        if (!m.ModeLineManual) m.ModeLine = BuildModeLine(m);
    }

    /// <summary>Предупреждения о превышении паспорта станка (n &gt; nmax, N &gt; Nmax) без пересчёта.</summary>
    public static void CheckLimits(CuttingMode m, Equipment? eq, List<string> warnings)
    {
        if (eq is null) return;
        if (Get(m, ModeKeys.N) is { } n && eq.MaxSpindleRpm is { } nmax && nmax > 0 && n > nmax)
            warnings.Add($"Обороты n = {Fmt(n)} об/мин превышают паспорт станка (nmax = {Fmt(nmax)} об/мин).");
        if (Get(m, ModeKeys.Power) is { } power && eq.MaxPowerKw is { } pmax && pmax > 0 && power > pmax)
            warnings.Add($"Мощность резания N = {Fmt(power)} кВт превышает мощность станка (Nmax = {Fmt(pmax)} кВт).");
    }

    /// <summary>
    /// Строка режима из ненулевых параметров: «L=140 мм; t=5 мм; So=0,2 мм/об; n=1000 об/мин.».
    /// Позиция наладки и рассчитанное То в строку не входят.
    /// </summary>
    public static string BuildModeLine(CuttingMode m)
    {
        var parts = new List<string>();
        foreach (var key in ModeKinds.Parameters(m.Kind))
        {
            if (key == ModeKeys.Pi) continue;
            if (!m.Values.TryGetValue(key, out var v) || v.Value is not { } x || x == 0) continue;
            var unit = string.IsNullOrWhiteSpace(v.Unit) ? "" : " " + v.Unit.Trim();
            parts.Add($"{Label(key)}={Fmt(x)}{unit}");
        }
        return parts.Count == 0 ? "" : string.Join("; ", parts) + ".";
    }

    private static string Label(string key) => key switch
    {
        ModeKeys.Sm => "Sм",
        _ => key,
    };

    private static double? Positive(double? v) => v is > 0 ? v : null;

    /// <summary>Число с десятичной запятой, как в картах ГОСТ: «0,2».</summary>
    private static string Fmt(double v) => v.ToString("0.###", CultureInfo.InvariantCulture).Replace('.', ',');
}
