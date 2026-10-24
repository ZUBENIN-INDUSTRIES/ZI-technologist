using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Editors;
using ZiTech.Core.Calc;
using ZiTech.Core.Model;

namespace ZiTech.App.Views.Calc;

/// <summary>
/// Строка таблицы нормирования: корень ТП (итоги), операция (все колонки) или переход (только То и Тв).
/// Значение в ячейке — действующее (введённое вручную или рассчитанное); ввод делает его ручным,
/// пустая ячейка или 0 возвращает расчёт.
/// </summary>
public sealed class NormRow : ObservableObject
{
    private readonly NormViewModel _owner;

    internal NormRow(NormViewModel owner, object node, int depth)
    {
        _owner = owner;
        Node = node;
        Depth = depth;
    }

    /// <summary><see cref="TechProcess"/>, <see cref="Operation"/> или <see cref="Step"/>.</summary>
    public object Node { get; }
    public int Depth { get; }
    public bool IsRoot => Node is TechProcess;
    public bool IsOperation => Node is Operation;
    public bool IsStep => Node is Step;

    private TimeNorm? Norm => Node switch { Operation o => o.Norm, Step s => s.Norm, _ => null };

    internal NormResult Result => Node switch
    {
        Operation o => NormCalculator.Compute(_owner.Process, o),
        Step s => NormCalculator.Compute(s),
        TechProcess p => NormCalculator.Total(p),
        _ => new NormResult(0, 0, 1, 0, 0, 0, 0, 1, 0),
    };

    public string Name => new string(' ', Depth * 4) + Node switch
    {
        TechProcess p => string.IsNullOrWhiteSpace(p.Info.DocumentDesignation) ? "Техпроцесс" : p.Info.DocumentDesignation,
        Operation o => Join(o.Number, o.Name, "Операция"),
        Step s => Join(s.Number, Short(s.Text.ToPlain()), "Переход"),
        _ => "",
    };

    public string To { get => Show(Result.To, true); set => Edit(nameof(TimeNorm.To), value, Result.To, IsOperation || IsStep); }
    public string Tv { get => Show(Result.Tv, true); set => Edit(nameof(TimeNorm.Tv), value, Result.Tv, IsOperation || IsStep); }
    public string Ktv { get => IsOperation ? Show(Result.Ktv, false) : ""; set => Edit(nameof(TimeNorm.Ktv), value, Result.Ktv, IsOperation); }
    public string ServicePct { get => IsOperation ? Show(Result.ServicePct, true) : ""; set => Edit(nameof(TimeNorm.ServicePct), value, Result.ServicePct, IsOperation); }
    public string RestPct { get => IsOperation ? Show(Result.RestPct, true) : ""; set => Edit(nameof(TimeNorm.RestPct), value, Result.RestPct, IsOperation); }
    public string Tsht { get => IsStep ? "" : Show(Result.Tsht, true); set => Edit(nameof(TimeNorm.TshtManual), value, Result.Tsht, IsOperation); }
    public string Tpz { get => IsOperation ? Show(Result.Tpz, true) : ""; set => Edit(nameof(TimeNorm.Tpz), value, Result.Tpz, IsOperation); }
    public string BatchSize { get => IsOperation ? Show(Result.BatchSize, false) : ""; set => Edit(nameof(TimeNorm.BatchSize), value, Result.BatchSize, IsOperation); }
    public string Tshtk { get => IsStep ? "" : Show(Result.Tshtk, true); set => Edit(nameof(TimeNorm.TshtkManual), value, Result.Tshtk, IsOperation); }

    // Какие ячейки введены вручную (для выделения в таблице).
    public bool ToManual => IsOperation ? Norm!.To is not (null or 0) : IsStep && Result.ToManual;
    public bool TvManual => (IsOperation || IsStep) && Result.TvManual;
    public bool KtvManual => IsOperation && Norm!.Ktv is not (null or 0);
    public bool ServicePctManual => IsOperation && Norm!.ServicePct is not null;
    public bool RestPctManual => IsOperation && Norm!.RestPct is not null;
    public bool TshtManual => IsOperation && Result.TshtManual;
    public bool TpzManual => IsOperation && Norm!.Tpz is not (null or 0);
    public bool BatchSizeManual => IsOperation && Norm!.BatchSize is not (null or 0);
    public bool TshtkManual => IsOperation && Result.TshtkManual;

    public void Refresh() => OnPropertyChanged(string.Empty);

    private static string Show(double v, bool blankZero) => blankZero && v == 0 ? "" : Numbers.Format(Math.Round(v, 3));

    private void Edit(string property, string? text, double current, bool allowed)
    {
        if (!allowed || Norm is not { } norm || !_owner.CanEdit) { Refresh(); return; }
        if (!Numbers.TryParse(text, out var v)) { Refresh(); return; }
        var stored = (double?)typeof(TimeNorm).GetProperty(property)!.GetValue(norm);
        if (v is null or 0) { if (stored is null) return; }                          // нечего очищать
        else if (Math.Abs(Math.Round(v.Value, 3) - Math.Round(current, 3)) < 1e-9) return;   // значение не менялось
        _owner.Run(CalcOps.SetNorm(norm, property, v));
    }

    private static string Join(string number, string name, string fallback)
    {
        var s = $"{number} {name}".Trim();
        return s.Length == 0 ? fallback : s;
    }

    private static string Short(string text)
    {
        var t = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return t.Length > 70 ? t[..70] + "…" : t;
    }
}

/// <summary>
/// Таблица «Трудовое нормирование»: один вид на корне, операции и переходе. На корне — все операции с переходами
/// и итоговая строка; на операции — она сама с переходами; на переходе — его операция и он сам.
/// </summary>
public sealed class NormViewModel : EditorViewModelBase
{
    private readonly object _target;

    public NormViewModel(DocumentViewModel doc, object target) : base(doc)
    {
        _target = target;
        Build();
    }

    internal TechProcess Process => Doc.Process;
    internal bool Run(ZiTech.Core.Editing.IEditCommand command) => Doc.Execute(command);
    public bool CanEdit => !Doc.IsReadOnly;

    public ObservableCollection<NormRow> Rows { get; } = [];

    public string Summary
    {
        get
        {
            var t = NormCalculator.Total(Process);
            return $"Итого по ТП: Тшт = {Numbers.Format(Math.Round(t.Tsht, 3))} мин, Тшт.к = {Numbers.Format(Math.Round(t.Tshtk, 3))} мин";
        }
    }

    protected override void OnModelChanged()
    {
        Build();
        base.OnModelChanged();
    }

    private void Build()
    {
        var wanted = new List<(object Node, int Depth)>();
        switch (_target)
        {
            case TechProcess p:
                wanted.Add((p, 0));
                foreach (var op in p.Operations()) AddOperation(wanted, op, 1);
                break;
            case Operation op:
                AddOperation(wanted, op, 0);
                break;
            case Step s:
                if (ParentOperation(s) is { } parent) wanted.Add((parent, 0));
                wanted.Add((s, ParentOperation(s) is null ? 0 : 1));
                break;
        }

        // Строки переиспользуем по узлу, чтобы не сбивать редактирование ячейки.
        var existing = Rows.ToDictionary(r => r.Node, ReferenceEqualityComparer.Instance);
        var desired = wanted.Select(w => existing.TryGetValue(w.Node, out var r) && r.Depth == w.Depth ? r : new NormRow(this, w.Node, w.Depth)).ToList();
        if (Rows.SequenceEqual(desired)) { foreach (var r in Rows) r.Refresh(); return; }
        Rows.Clear();
        foreach (var r in desired) Rows.Add(r);
    }

    private Operation? ParentOperation(Step s) => Process.Locate(s.Id)?.Parent as Operation;

    private static void AddOperation(List<(object, int)> list, Operation op, int depth)
    {
        list.Add((op, depth));
        foreach (var s in op.Children.OfType<Step>()) list.Add((s, depth + 1));
    }
}
