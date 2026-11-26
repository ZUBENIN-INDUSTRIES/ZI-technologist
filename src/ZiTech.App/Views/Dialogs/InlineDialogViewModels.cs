using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using ZiTech.App.Views.Editors;
using ZiTech.Core.Text;

namespace ZiTech.App.Views.Dialogs;

/// <summary>
/// Основа диалога объекта текста: поля → объект (<see cref="Build"/>), предпросмотр, ошибка, доступность ОК.
/// Правится копия объекта (тот же Id, имя параметра и комментарий) — модель меняется только после ОК.
/// </summary>
public abstract class InlineDialogViewModel : ObservableObject
{
    private static readonly HashSet<string> Derived = [nameof(Preview), nameof(Error), nameof(CanAccept)];

    public abstract string Title { get; }

    /// <summary>Как объект будет напечатан в карте.</summary>
    public string Preview => Build(out _) is { } o ? o.Render(new TextRenderOptions()) : "—";

    /// <summary>Что не так с полями; null — всё верно.</summary>
    public string? Error
    {
        get
        {
            Build(out var e);
            return e;
        }
    }

    public bool CanAccept => Build(out _) is not null;

    /// <summary>Объект по полям диалога; null и <paramref name="error"/> — поля неверны.</summary>
    public abstract InlineObject? Build(out string? error);

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is { } n && !Derived.Contains(n))
        {
            base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(Preview)));
            base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(Error)));
            base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(CanAccept)));
        }
    }

    protected static string F(double? v) => v is { } d ? InlineObject.Num(d) : "";

    /// <summary>Число из поля (точка или запятая); пусто — null; неверно — false.</summary>
    protected static bool Parse(string? text, out double? value) => Numbers.TryParse(text?.Replace('−', '-'), out value);

    protected static bool ParseInt(string? text, out int value) =>
        int.TryParse((text ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
}

/// <summary>Общие поля размера и угла: маркер, «Размер», отклонения, текст до/после, рамка, подчёркивание.</summary>
public abstract partial class MeasureDialogViewModel : InlineDialogViewModel
{
    protected MeasureDialogViewModel(MeasureObject o, int nextMarker)
    {
        _useMarker = o.Marker is not null;
        _markerText = (o.Marker ?? nextMarker).ToString(CultureInfo.InvariantCulture);
        _showValue = o.ShowValue;
        _includeDeviations = o.ShowDeviations;
        _before = o.Before;
        _after = o.After;
        _underlined = o.Underlined;
        _framed = o.Framed;
    }

    [ObservableProperty] private bool _useMarker;
    [ObservableProperty] private string _markerText;
    [ObservableProperty] private bool _showValue;
    [ObservableProperty] private bool _includeDeviations;
    [ObservableProperty] private string _before;
    [ObservableProperty] private string _after;
    [ObservableProperty] private bool _underlined;
    [ObservableProperty] private bool _framed;

    /// <summary>Записать общие поля в объект; false и ошибка — поля неверны.</summary>
    protected bool ApplyCommon(MeasureObject o, out string? error)
    {
        error = null;
        if (UseMarker)
        {
            if (!ParseInt(MarkerText, out var m) || m < 0) { error = "Номер маркера — целое число ≥ 0."; return false; }
            o.Marker = m;
        }
        else o.Marker = null;
        if (!UseMarker && !ShowValue) { error = "Отметьте «Маркер» или «Размер»."; return false; }
        o.ShowValue = ShowValue;
        o.ShowDeviations = IncludeDeviations;
        o.Before = Before ?? "";
        o.After = After ?? "";
        o.Underlined = Underlined;
        o.Framed = Framed;
        return true;
    }
}

/// <summary>
/// «Размер» (история 13.1): номинал (ряды Ra5…Ra40 ГОСТ 6636), отклонения, поле допуска по ГОСТ 25346/25347 с подстановкой
/// предельных отклонений, текст до/после, рамка, подчёркивание. Поле допуска выбирают в сетках всех основных отклонений
/// и квалитетов или вводят текстом («js», «6»); регистр буквы — вал (строчная) или отверстие (прописная).
/// </summary>
public sealed partial class DimensionDialogViewModel : MeasureDialogViewModel
{
    private readonly DimensionObj _original;
    private bool _updating;
    private bool _syncing;

    public DimensionDialogViewModel(DimensionObj o, int nextMarker = 1) : base(o, nextMarker)
    {
        _original = RichTextOps.CloneObject(o);
        _nominalText = o.Nominal > 0 ? F(o.Nominal) : "";
        _diameter = o.Diameter;
        _upperText = F(o.Upper);
        _lowerText = F(o.Lower);
        _hole = o.Hole || (o.Deviation.Length > 0 && char.IsUpper(o.Deviation[0]));
        _includeGrade = o.Deviation.Length > 0 && o.Grade is not null && o.ShowGrade;
        _deviations = DeviationsFor(_hole);
        var dev = _deviations.FirstOrDefault(d => string.Equals(d, o.Deviation, StringComparison.OrdinalIgnoreCase));
        _selectedDeviation = dev;
        _deviationText = dev ?? "";
        _selectedGrade = dev is not null && o.Grade is { } g && Tolerances.Grades.Contains(g) ? g : null;
        _gradeText = _selectedGrade?.ToString(CultureInfo.InvariantCulture) ?? "";
    }

    public override string Title => "Размер";

    [ObservableProperty] private string _nominalText;
    [ObservableProperty] private bool _diameter;
    [ObservableProperty] private string _upperText;
    [ObservableProperty] private string _lowerText;
    [ObservableProperty] private bool _includeGrade;
    [ObservableProperty] private bool _hole;
    [ObservableProperty] private IReadOnlyList<string> _deviations;
    [ObservableProperty] private string? _selectedDeviation;
    [ObservableProperty] private int? _selectedGrade;
    /// <summary>Основное отклонение текстом: «js» — вал, «JS» — отверстие.</summary>
    [ObservableProperty] private string _deviationText;
    /// <summary>Квалитет текстом: «6» или «IT6».</summary>
    [ObservableProperty] private string _gradeText;
    [ObservableProperty] private bool _deviationInvalid;
    [ObservableProperty] private bool _gradeInvalid;

    /// <summary>Все квалитеты таблиц допусков (IT1…IT18).</summary>
    public IReadOnlyList<int> Grades => Tolerances.Grades;

    /// <summary>0 — вал, 1 — отверстие.</summary>
    public int SurfaceIndex
    {
        get => Hole ? 1 : 0;
        set => Hole = value == 1;
    }

    private static IReadOnlyList<string> DeviationsFor(bool hole) => hole ? Tolerances.HoleDeviations : Tolerances.ShaftDeviations;

    public static IReadOnlyList<string> SeriesNames => PreferredNumbers.SeriesNames;

    /// <summary>Ряд нормальных размеров по декадам — для меню «Стандартные значения».</summary>
    public static IReadOnlyList<(string decade, IReadOnlyList<double> values)> SeriesByDecade(string series) =>
        PreferredNumbers.ByName(series)
            .GroupBy(v => v < 1 ? "0,1…1" : v < 10 ? "1…10" : v < 100 ? "10…100" : "100…800")
            .Select(g => (g.Key, (IReadOnlyList<double>)g.ToList())).ToList();

    /// <summary>Выбрать нормальный размер из ряда.</summary>
    public void PickStandard(double value) => NominalText = InlineObject.Num(value);

    /// <summary>Предельные размеры («>>>» в Timeline): наибольший / наименьший.</summary>
    public string LimitsText
    {
        get
        {
            if (!Parse(NominalText, out var n) || n is not { } nom || !Parse(UpperText, out var u) || !Parse(LowerText, out var l)) return "";
            if (u is null && l is null) return "";
            return $"Наибольший {InlineObject.Num(nom + (u ?? 0))}   ·   наименьший {InlineObject.Num(nom + (l ?? 0))}   ·   допуск {InlineObject.Num((u ?? 0) - (l ?? 0))}";
        }
    }

    /// <summary>Поле допуска не установлено стандартом для этого размера.</summary>
    [ObservableProperty] private string? _gradeNotice;

    partial void OnNominalTextChanged(string value) { ApplyField(); OnPropertyChanged(nameof(LimitsText)); }
    partial void OnUpperTextChanged(string value) => OnPropertyChanged(nameof(LimitsText));
    partial void OnLowerTextChanged(string value) => OnPropertyChanged(nameof(LimitsText));

    partial void OnHoleChanged(bool value)
    {
        OnPropertyChanged(nameof(SurfaceIndex));
        Deviations = DeviationsFor(value);
        // Та же буква в регистре поверхности: js ↔ JS.
        var same = SelectedDeviation is { } d ? Deviations.FirstOrDefault(x => string.Equals(x, d, StringComparison.OrdinalIgnoreCase)) : null;
        if (same != SelectedDeviation) SelectedDeviation = same;
        else ApplyField();
    }

    partial void OnSelectedDeviationChanged(string? value)
    {
        if (!_syncing) Sync(() => { DeviationText = value ?? ""; DeviationInvalid = false; });
        ApplyField();
    }

    partial void OnSelectedGradeChanged(int? value)
    {
        if (!_syncing) Sync(() => { GradeText = value?.ToString(CultureInfo.InvariantCulture) ?? ""; GradeInvalid = false; });
        ApplyField();
    }

    partial void OnDeviationTextChanged(string value)
    {
        if (_syncing) return;
        var t = (value ?? "").Trim();
        if (t.Length == 0) { DeviationInvalid = false; Sync(() => SelectedDeviation = null); return; }
        var lower = t.ToLowerInvariant();
        // Неизвестная буква — подсветка поля, отклонения не пересчитываются.
        if (!Tolerances.ShaftDeviations.Contains(lower)) { DeviationInvalid = true; return; }
        DeviationInvalid = false;
        Sync(() =>
        {
            // Регистр первой буквы — поверхность: строчная — вал, прописная — отверстие.
            var hole = char.IsUpper(t[0]);
            var dev = hole ? lower.ToUpperInvariant() : lower;
            if (hole != Hole) { _selectedDeviation = dev; Hole = hole; OnPropertyChanged(nameof(SelectedDeviation)); }
            else SelectedDeviation = dev;
        });
    }

    partial void OnGradeTextChanged(string value)
    {
        if (_syncing) return;
        var t = (value ?? "").Trim();
        if (t.StartsWith("IT", StringComparison.OrdinalIgnoreCase)) t = t[2..].Trim();
        if (t.Length == 0) { GradeInvalid = false; Sync(() => SelectedGrade = null); return; }
        if (!ParseInt(t, out var g) || !Grades.Contains(g)) { GradeInvalid = true; return; }
        GradeInvalid = false;
        Sync(() => SelectedGrade = g);
    }

    private void Sync(Action action)
    {
        var was = _syncing;
        _syncing = true;
        try { action(); }
        finally { _syncing = was; }
    }

    private double? Nominal => Parse(NominalText, out var n) && n is > 0 ? n : null;

    /// <summary>
    /// Выбраны отклонение и квалитет — подставить предельные отклонения по ГОСТ 25347, независимо от «Включить в обозначение»
    /// (раньше при снятом флажке выбор поля не пересчитывал отклонения — в полях оставались числа прежнего поля).
    /// Ручная правка отклонений живёт, пока не сменили поле допуска, поверхность или номинал.
    /// </summary>
    private void ApplyField()
    {
        if (_updating) return;
        GradeNotice = null;
        if (SelectedDeviation is not { } d || SelectedGrade is not { } g || Nominal is not { } n) return;
        if (!Tolerances.TryGet(n, d, g, Hole, out var lim))
        {
            GradeNotice = $"Поле {d}{g} для {InlineObject.Num(n)} мм стандартом не установлено.";
            return;
        }
        _updating = true;
        try
        {
            UpperText = InlineObject.Num(lim.upper);
            LowerText = InlineObject.Num(lim.lower);
            IncludeDeviations = true;
        }
        finally { _updating = false; }
    }

    public override InlineObject? Build(out string? error)
    {
        var o = RichTextOps.CloneObject(_original);
        if (!ApplyCommon(o, out error)) return null;
        if (!Parse(NominalText, out var n) || n is not { } nom || nom <= 0) { error = "Введите номинальный размер больше нуля."; return null; }
        if (DeviationInvalid) { error = "Нет такого основного отклонения: a…zc — вал, A…ZC — отверстие."; return null; }
        if (GradeInvalid) { error = "Квалитет — целое число от 1 до 18."; return null; }
        if (!Parse(UpperText, out var u) || !Parse(LowerText, out var l)) { error = "Отклонения — числа, например 0,021 или −0,1."; return null; }
        if (u is { } uu && l is { } ll && uu < ll) { error = "Верхнее отклонение меньше нижнего."; return null; }
        o.Nominal = nom;
        o.Diameter = Diameter;
        o.Upper = u;
        o.Lower = l;
        o.Hole = Hole;
        if (SelectedDeviation is { } d && SelectedGrade is { } g)
        {
            o.Deviation = d;
            o.Grade = g;
            o.ShowGrade = IncludeGrade;
        }
        else
        {
            o.Deviation = "";
            o.Grade = null;
        }
        return o;
    }
}

/// <summary>«Угол»: ° ′ ″, вид записи, отклонения, маркер, текст до/после.</summary>
public sealed partial class AngleDialogViewModel : MeasureDialogViewModel
{
    private readonly AngleObj _original;

    public AngleDialogViewModel(AngleObj o, int nextMarker = 1) : base(o, nextMarker)
    {
        _original = RichTextOps.CloneObject(o);
        _unitIndex = (int)o.Unit;
        _degreesText = o.Degrees.ToString(CultureInfo.InvariantCulture);
        _minutesText = o.Minutes.ToString(CultureInfo.InvariantCulture);
        _secondsText = o.Seconds.ToString(CultureInfo.InvariantCulture);
        (_upperNegative, _upperDeg, _upperMin, _upperSec) = Split(o.Upper, false);
        (_lowerNegative, _lowerDeg, _lowerMin, _lowerSec) = Split(o.Lower, true);
    }

    public override string Title => "Угол";

    public static IReadOnlyList<string> UnitTitles { get; } = ["Градусы / минуты / секунды", "Градусы", "Радианы"];

    [ObservableProperty] private int _unitIndex;
    [ObservableProperty] private string _degreesText;
    [ObservableProperty] private string _minutesText;
    [ObservableProperty] private string _secondsText;
    [ObservableProperty] private bool _upperNegative;
    [ObservableProperty] private string _upperDeg;
    [ObservableProperty] private string _upperMin;
    [ObservableProperty] private string _upperSec;
    [ObservableProperty] private bool _lowerNegative;
    [ObservableProperty] private string _lowerDeg;
    [ObservableProperty] private string _lowerMin;
    [ObservableProperty] private string _lowerSec;

    private static (bool neg, string d, string m, string s) Split(double? v, bool defaultNegative)
    {
        if (v is not { } x) return (defaultNegative, "", "", "");
        var total = (long)Math.Round(Math.Abs(x) * 3600);
        return (x < 0, (total / 3600).ToString(CultureInfo.InvariantCulture), (total / 60 % 60).ToString(CultureInfo.InvariantCulture), (total % 60).ToString(CultureInfo.InvariantCulture));
    }

    private static bool Join(bool neg, string d, string m, string s, out double? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(d) && string.IsNullOrWhiteSpace(m) && string.IsNullOrWhiteSpace(s)) return true;
        int Part(string t) => string.IsNullOrWhiteSpace(t) ? 0 : ParseInt(t, out var v) && v >= 0 ? v : -1;
        int dd = Part(d), mm = Part(m), ss = Part(s);
        if (dd < 0 || mm is < 0 or > 59 || ss is < 0 or > 59) return false;
        var abs = dd + mm / 60.0 + ss / 3600.0;
        value = neg ? -abs : abs;
        return true;
    }

    public override InlineObject? Build(out string? error)
    {
        var o = RichTextOps.CloneObject(_original);
        if (!ApplyCommon(o, out error)) return null;
        int Part(string t) => string.IsNullOrWhiteSpace(t) ? 0 : ParseInt(t, out var v) && v >= 0 ? v : -1;
        int d = Part(DegreesText), m = Part(MinutesText), s = Part(SecondsText);
        if (d < 0 || m is < 0 or > 59 || s is < 0 or > 59) { error = "Угол: градусы ≥ 0, минуты и секунды 0…59."; return null; }
        if (!Join(UpperNegative, UpperDeg, UpperMin, UpperSec, out var up) || !Join(LowerNegative, LowerDeg, LowerMin, LowerSec, out var low))
        { error = "Отклонения: градусы ≥ 0, минуты и секунды 0…59."; return null; }
        o.Degrees = d;
        o.Minutes = m;
        o.Seconds = s;
        o.Unit = (AngleUnit)Math.Clamp(UnitIndex, 0, 2);
        o.Upper = up;
        o.Lower = low;
        return o;
    }
}

/// <summary>«Шероховатость» (ГОСТ 2789, 2.309): параметр, значение из ряда, допуск, базовая длина, способ обработки, направление.</summary>
public sealed partial class RoughnessDialogViewModel : InlineDialogViewModel
{
    private readonly RoughnessObj _original;

    public RoughnessDialogViewModel(RoughnessObj o)
    {
        _original = RichTextOps.CloneObject(o);
        _parameter = Parameters.Any(p => p.Code == o.Parameter) ? o.Parameter : "Ra";
        _valueText = o.Value > 0 ? F(o.Value) : "";
        _toleranceText = o.Tolerance;
        _baseLengthText = F(o.BaseLength);
        _methodIndex = (int)o.Method;
        _direction = Directions.Any(d => d.Code == o.Direction) ? o.Direction : "";
        _values = PreferredNumbers.Roughness(_parameter, _preferredOnly);
    }

    public override string Title => "Шероховатость";

    public sealed record Choice(string Code, string Title)
    {
        public override string ToString() => Title;
    }

    public static IReadOnlyList<Choice> Parameters { get; } =
    [
        new("Ra", "Ra — среднее арифметическое отклонение профиля, мкм"),
        new("Rz", "Rz — высота неровностей профиля по десяти точкам, мкм"),
        new("Rmax", "Rmax — наибольшая высота профиля, мкм"),
        new("Sm", "Sm — средний шаг неровностей, мм"),
        new("S", "S — средний шаг местных выступов профиля, мм"),
        new("tp", "tp — относительная опорная длина профиля, %"),
    ];

    public static IReadOnlyList<string> TolerancesList { get; } = ["", "+10 %", "+20 %", "+40 %", "±10 %", "±20 %", "±40 %", "−10 %", "−20 %", "−40 %"];

    public static IReadOnlyList<string> BaseLengths { get; } = ["", .. PreferredNumbers.BaseLengths.Select(InlineObject.Num)];

    public static IReadOnlyList<string> MethodTitles { get; } = ["Без указания способа", "С удалением слоя материала", "Без удаления слоя материала"];

    public static IReadOnlyList<Choice> Directions { get; } =
    [
        new("", "Без указания"), new("=", "Параллельное (=)"), new("⊥", "Перпендикулярное (⊥)"), new("X", "Перекрещивающееся (X)"),
        new("M", "Произвольное (M)"), new("C", "Кругообразное (C)"), new("R", "Радиальное (R)"),
    ];

    [ObservableProperty] private string _parameter;
    [ObservableProperty] private bool _preferredOnly = true;
    [ObservableProperty] private IReadOnlyList<double> _values;
    [ObservableProperty] private string _valueText;
    [ObservableProperty] private string _toleranceText;
    [ObservableProperty] private string _baseLengthText;
    [ObservableProperty] private int _methodIndex;
    [ObservableProperty] private string _direction;

    partial void OnParameterChanged(string value) => Values = PreferredNumbers.Roughness(value, PreferredOnly);
    partial void OnPreferredOnlyChanged(bool value) => Values = PreferredNumbers.Roughness(Parameter, value);

    /// <summary>Знак шероховатости для подписи предпросмотра.</summary>
    public string Sign => MethodIndex switch { 1 => "√ (с удалением слоя)", 2 => "√○ (без удаления слоя)", _ => "√" };

    partial void OnMethodIndexChanged(int value) => OnPropertyChanged(nameof(Sign));

    public override InlineObject? Build(out string? error)
    {
        error = null;
        if (!Parse(ValueText, out var v) || v is not { } val || val <= 0) { error = "Введите значение параметра больше нуля."; return null; }
        if (!Parse(BaseLengthText, out var bl)) { error = "Базовая длина — число, мм."; return null; }
        var o = RichTextOps.CloneObject(_original);
        o.Parameter = Parameter;
        o.Value = val;
        o.Tolerance = (ToleranceText ?? "").Trim();
        o.BaseLength = bl;
        o.Method = (RoughnessMethod)Math.Clamp(MethodIndex, 0, 2);
        o.Direction = Direction ?? "";
        return o;
    }
}

/// <summary>«Резьба»: метрическая по таблицам ГОСТ 8724 (диаметр, шаг, поле допуска), прочие типы — ввод обозначения.</summary>
public sealed partial class ThreadDialogViewModel : InlineDialogViewModel
{
    private readonly ThreadObj _original;

    public ThreadDialogViewModel(ThreadObj o)
    {
        _original = RichTextOps.CloneObject(o);
        _typeCode = ThreadTables.Types.Any(t => t.code == o.Type) ? o.Type : "M";
        _internal = o.Internal;
        _leftHand = o.LeftHand;
        var row = ThreadTables.Find(o.Diameter);
        _fine = row is not null && o.Pitch is { } p && (row.Coarse is null || Math.Abs(row.Coarse.Value - p) > 1e-9);
        _toleranceText = o.Tolerance.Length > 0 ? o.Tolerance : (o.Internal ? "6H" : "6g");
        _lengthText = F(o.Length);
        _manual = o.Manual;
        RefreshDiameters();
        _selectedDiameter = row?.D ?? (o.Diameter > 0 ? null : 10);
        RefreshPitches();
        if (o.Pitch is { } pp && Pitches.Contains(pp)) _selectedPitch = pp;
        if (_typeCode != "M" && _manual.Length == 0) _manual = Example(_typeCode);
    }

    public override string Title => "Резьба";

    public sealed record TypeChoice(string Code, string Title)
    {
        public override string ToString() => Title;
    }

    public static IReadOnlyList<TypeChoice> Types { get; } = ThreadTables.Types.Select(t => new TypeChoice(t.code, t.title)).ToList();

    private static string Example(string code) => ThreadTables.Types.FirstOrDefault(t => t.code == code).example ?? "";

    [ObservableProperty] private string _typeCode;
    [ObservableProperty] private bool _internal;
    [ObservableProperty] private bool _leftHand;
    [ObservableProperty] private bool _fine;
    [ObservableProperty] private bool _series1 = true;
    [ObservableProperty] private bool _series2 = true;
    [ObservableProperty] private bool _series3 = true;
    [ObservableProperty] private IReadOnlyList<double> _diameters = [];
    [ObservableProperty] private double? _selectedDiameter;
    [ObservableProperty] private IReadOnlyList<double> _pitches = [];
    [ObservableProperty] private double? _selectedPitch;
    [ObservableProperty] private string _toleranceText;
    [ObservableProperty] private string _lengthText;
    [ObservableProperty] private string _manual;

    public bool IsMetric => TypeCode == "M";
    public bool IsManual => !IsMetric;
    public IReadOnlyList<string> ToleranceList => Internal ? ThreadTables.InternalTolerances : ThreadTables.ExternalTolerances;

    /// <summary>0 — наружная, 1 — внутренняя.</summary>
    public int KindIndex { get => Internal ? 1 : 0; set => Internal = value == 1; }
    /// <summary>0 — правая, 1 — левая.</summary>
    public int HandIndex { get => LeftHand ? 1 : 0; set => LeftHand = value == 1; }
    /// <summary>0 — крупный шаг, 1 — мелкий.</summary>
    public int PitchKindIndex { get => Fine ? 1 : 0; set => Fine = value == 1; }

    partial void OnTypeCodeChanged(string value)
    {
        OnPropertyChanged(nameof(IsMetric));
        OnPropertyChanged(nameof(IsManual));
        if (value != "M" && (Manual.Length == 0 || ThreadTables.Types.Any(t => t.example == Manual))) Manual = Example(value);
    }

    partial void OnInternalChanged(bool value)
    {
        OnPropertyChanged(nameof(KindIndex));
        OnPropertyChanged(nameof(ToleranceList));
        // Поле допуска — того же вида поверхности: 6g ↔ 6H.
        if (!ToleranceList.Contains(ToleranceText)) ToleranceText = value ? "6H" : "6g";
    }

    partial void OnLeftHandChanged(bool value) => OnPropertyChanged(nameof(HandIndex));
    partial void OnFineChanged(bool value) { OnPropertyChanged(nameof(PitchKindIndex)); RefreshDiameters(); RefreshPitches(); }
    partial void OnSeries1Changed(bool value) => RefreshDiameters();
    partial void OnSeries2Changed(bool value) => RefreshDiameters();
    partial void OnSeries3Changed(bool value) => RefreshDiameters();
    partial void OnSelectedDiameterChanged(double? value) => RefreshPitches();

    private void RefreshDiameters()
    {
        var keep = SelectedDiameter;
        Diameters = ThreadTables.MetricSizes
            .Where(t => (t.Series == 1 && Series1) || (t.Series == 2 && Series2) || (t.Series == 3 && Series3))
            .Where(t => Fine ? t.Fine.Length > 0 : t.Coarse is not null)
            .Select(t => t.D).ToList();
        if (keep is { } k && Diameters.Contains(k)) return;
        SelectedDiameter = Diameters.Count > 0 ? Diameters.OrderBy(d => Math.Abs(d - (keep ?? 10))).First() : null;
    }

    private void RefreshPitches()
    {
        var keep = SelectedPitch;
        var row = SelectedDiameter is { } d ? ThreadTables.Find(d) : null;
        Pitches = row is null ? [] : Fine ? row.Fine : row.Coarse is { } c ? [c] : [];
        SelectedPitch = keep is { } k && Pitches.Contains(k) ? k : Pitches.Count > 0 ? Pitches[0] : null;
    }

    public override InlineObject? Build(out string? error)
    {
        error = null;
        var o = RichTextOps.CloneObject(_original);
        o.Type = TypeCode;
        o.Internal = Internal;
        o.LeftHand = LeftHand;
        if (!IsMetric)
        {
            if (string.IsNullOrWhiteSpace(Manual)) { error = "Введите обозначение резьбы."; return null; }
            o.Manual = Manual.Trim();
            return o;
        }
        if (SelectedDiameter is not { } dia || SelectedPitch is not { } p) { error = "Выберите диаметр и шаг."; return null; }
        if (!Parse(LengthText, out var len)) { error = "Длина свинчивания — число, мм."; return null; }
        o.Manual = "";
        o.Diameter = dia;
        o.Pitch = p;
        o.Tolerance = (ToleranceText ?? "").Trim();
        o.Length = len;
        return o;
    }
}

/// <summary>«Допуск формы и расположения» (ГОСТ 2.308): вид, значение, текст до/после, базы.</summary>
public sealed partial class FormToleranceDialogViewModel : InlineDialogViewModel
{
    private readonly FormToleranceObj _original;

    public FormToleranceDialogViewModel(FormToleranceObj o)
    {
        _original = RichTextOps.CloneObject(o);
        _selectedKind = Kinds.FirstOrDefault(k => k.Symbol == o.Symbol) ?? Kinds[0];
        _valueText = o.Value > 0 ? F(o.Value) : "";
        _value2Text = F(o.Value2);
        _textBefore = BeforeOptions.Contains(o.TextBefore) ? o.TextBefore : "";
        _textAfter = AfterOptions.Contains(o.TextAfter) ? o.TextAfter : "";
        _base1 = o.Bases;
        _base2 = o.Base2;
    }

    public override string Title => "Допуск формы и расположения";

    public sealed record Kind(string Symbol, string Title, string Group)
    {
        public override string ToString() => $"{Symbol}   {Title}";
    }

    public static IReadOnlyList<Kind> Kinds { get; } =
    [
        new("⏤", "Прямолинейности", "Допуски формы"),
        new("⏥", "Плоскостности", "Допуски формы"),
        new("○", "Круглости", "Допуски формы"),
        new("⌭", "Цилиндричности", "Допуски формы"),
        new("═", "Профиля продольного сечения", "Допуски формы"),
        new("∥", "Параллельности", "Допуски расположения"),
        new("⊥", "Перпендикулярности", "Допуски расположения"),
        new("∠", "Наклона", "Допуски расположения"),
        new("◎", "Соосности", "Допуски расположения"),
        new("⌯", "Симметричности", "Допуски расположения"),
        new("⌖", "Позиционный", "Допуски расположения"),
        new("✕", "Пересечения осей", "Допуски расположения"),
        new("↗", "Радиального (торцового) биения", "Суммарные допуски"),
        new("⌰", "Полного радиального (торцового) биения", "Суммарные допуски"),
        new("⌒", "Формы заданного профиля", "Суммарные допуски"),
        new("⌓", "Формы заданной поверхности", "Суммарные допуски"),
    ];

    public static IReadOnlyList<string> BeforeOptions { get; } = ["", "R", "⌀", "T", "T/2", "сфера R", "сфера ⌀"];
    public static IReadOnlyList<string> AfterOptions { get; } = ["", "Ⓜ", "Ⓟ"];

    [ObservableProperty] private Kind _selectedKind;
    [ObservableProperty] private string _valueText;
    [ObservableProperty] private string _value2Text;
    [ObservableProperty] private string _textBefore;
    [ObservableProperty] private string _textAfter;
    [ObservableProperty] private string _base1;
    [ObservableProperty] private string _base2;

    /// <summary>Базы нужны допускам расположения и суммарным.</summary>
    public bool BasesEnabled => SelectedKind.Group != "Допуски формы";

    partial void OnSelectedKindChanged(Kind value) => OnPropertyChanged(nameof(BasesEnabled));

    public override InlineObject? Build(out string? error)
    {
        error = null;
        if (!Parse(ValueText, out var v) || v is not { } val || val <= 0) { error = "Введите значение допуска больше нуля, мм."; return null; }
        if (!Parse(Value2Text, out var v2)) { error = "Нормируемый участок — число, мм."; return null; }
        var o = RichTextOps.CloneObject(_original);
        o.Symbol = SelectedKind.Symbol;
        o.Value = val;
        o.Value2 = v2;
        o.TextBefore = TextBefore ?? "";
        o.TextAfter = TextAfter ?? "";
        o.Bases = BasesEnabled ? (Base1 ?? "").Trim() : "";
        o.Base2 = BasesEnabled ? (Base2 ?? "").Trim() : "";
        return o;
    }
}

/// <summary>«Измеряемая величина»: значение, отклонения, единица.</summary>
public sealed partial class QuantityDialogViewModel : InlineDialogViewModel
{
    private readonly QuantityObj _original;

    public QuantityDialogViewModel(QuantityObj o)
    {
        _original = RichTextOps.CloneObject(o);
        _valueText = F(o.Value);
        _unit = o.Unit;
        _upperText = F(o.Upper);
        _lowerText = F(o.Lower);
        _includeDeviations = o.ShowDeviations;
    }

    public override string Title => "Измеряемая величина";

    public static IReadOnlyList<string> Units { get; } =
    [
        "мм", "см", "м", "км", "мкм", "дюйм",
        "г", "кг", "т",
        "мл", "л", "м³",
        "с", "мин", "ч",
        "°C", "K",
        "Н", "кН", "Н·м", "кгс",
        "Па", "кПа", "МПа", "бар",
        "Вт", "кВт",
        "А", "В", "Ом", "пФ", "нФ", "мкФ",
        "об/мин", "м/мин", "мм/об", "мм/мин",
        "%", "шт.",
    ];

    [ObservableProperty] private string _valueText;
    [ObservableProperty] private string _unit;
    [ObservableProperty] private string _upperText;
    [ObservableProperty] private string _lowerText;
    [ObservableProperty] private bool _includeDeviations;

    public override InlineObject? Build(out string? error)
    {
        error = null;
        if (!Parse(ValueText, out var v) || v is not { } val) { error = "Введите значение."; return null; }
        if (!Parse(UpperText, out var u) || !Parse(LowerText, out var l)) { error = "Отклонения — числа."; return null; }
        var o = RichTextOps.CloneObject(_original);
        o.Value = val;
        o.Unit = (Unit ?? "").Trim();
        o.Upper = u;
        o.Lower = l;
        o.ShowDeviations = IncludeDeviations;
        return o;
    }
}

/// <summary>«Маркер»: номер поверхности «(N)»; новый — следующий свободный номер текста.</summary>
public sealed partial class MarkerDialogViewModel : InlineDialogViewModel
{
    private readonly MarkerObj _original;

    public MarkerDialogViewModel(MarkerObj o)
    {
        _original = RichTextOps.CloneObject(o);
        _numberText = o.Number.ToString(CultureInfo.InvariantCulture);
    }

    public override string Title => "Маркер";

    [ObservableProperty] private string _numberText;

    public override InlineObject? Build(out string? error)
    {
        error = null;
        if (!ParseInt(NumberText, out var n) || n < 0) { error = "Номер маркера — целое число ≥ 0."; return null; }
        var o = RichTextOps.CloneObject(_original);
        o.Number = n;
        return o;
    }
}
