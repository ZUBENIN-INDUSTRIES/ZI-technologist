using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Editors;
using ZiTech.Core.Calc;
using ZiTech.Core.Model;

namespace ZiTech.App.Views.Calc;

/// <summary>Строка сетки параметров режима резания: подпись, значение, единица.</summary>
public sealed class ModeParamRow(ModesViewModel owner, string key) : ObservableObject
{
    public string Key => key;
    public string Title => ModeKinds.Title(key);
    public string Unit => owner.UnitOf(key);

    /// <summary>Значение; пусто — параметр не задан.</summary>
    public string Text
    {
        get => Numbers.Format(owner.ValueOf(key));
        set => owner.EditParam(key, value);
    }

    public bool IsEditable => owner.IsEditable;

    public void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>
/// Вкладка «Режимы» перехода: вид обработки, параметры (резание считается, остальное — строкой режима),
/// То/Тв, предупреждения о паспорте станка. Каждая правка — одна отменяемая команда (<see cref="CalcOps.SetMode"/>).
/// </summary>
public sealed class ModesViewModel : EditorViewModelBase
{
    private readonly Step _step;

    public ModesViewModel(DocumentViewModel doc, Step step) : base(doc)
    {
        _step = step;
        KindsView = new ListCollectionView(ModeKinds.All.ToList());
        KindsView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(ModeKind.Group)));
        RecalcCommand = new ShellCommand(Recalculate, () => IsEditable && IsCutting);
        SyncRows();
    }

    public ICollectionView KindsView { get; }

    public ObservableCollection<ModeParamRow> Rows { get; } = [];

    public ICommand RecalcCommand { get; }

    /// <summary>Станок операции: первый, у которого заданы паспортные данные, иначе первый в списке.</summary>
    public Equipment? Machine
    {
        get
        {
            if (Doc.Process.Locate(_step.Id)?.Parent is not Operation op) return null;
            return op.Equipment.FirstOrDefault(e => e.MaxSpindleRpm is not null || e.MaxPowerKw is not null) ?? op.Equipment.FirstOrDefault();
        }
    }

    public string KindId
    {
        get => _step.Mode.Kind;
        set
        {
            if (value == _step.Mode.Kind) return;
            var m = value == ModeKinds.None ? new CuttingMode { Kind = value } : CuttingCalculator.Clone(_step.Mode);
            m.Kind = value;
            if (!ModeKinds.IsCutting(value) && value != ModeKinds.None) m.ModeLineManual = true;
            if (ModeKinds.IsCutting(value))
            {
                CuttingCalculator.ApplyDefaults(m);
                if (!ModeKinds.IsCutting(_step.Mode.Kind)) m.ModeLineManual = false;
                CuttingCalculator.Compute(m, Machine, []);
            }
            Apply(m);
        }
    }

    public bool IsCutting => ModeKinds.IsCutting(_step.Mode.Kind);
    public bool HasKind => _step.Mode.Kind != ModeKinds.None;
    public bool IsLineEditable => IsEditable && HasKind;

    // ── Параметры резания ──

    internal double? ValueOf(string key) => CuttingCalculator.Get(_step.Mode, key);

    internal string UnitOf(string key) =>
        _step.Mode.Values.TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v.Unit) ? v.Unit : ModeKeys.DefaultUnit(key);

    /// <summary>Правка параметра: пересчёт зависимых значений, строка режима, одна команда.</summary>
    internal void EditParam(string key, string? text)
    {
        if (!Numbers.TryParse(text, out var value)) { OnPropertyChanged(string.Empty); return; }
        if (Nullable.Equals(CuttingCalculator.Get(_step.Mode, key), value)) return;
        var m = CuttingCalculator.Clone(_step.Mode);
        CuttingCalculator.Set(m, key, value);
        if (m.Values.TryGetValue(key, out var mv) && string.IsNullOrWhiteSpace(mv.Unit)) mv.Unit = ModeKeys.DefaultUnit(key);
        CuttingCalculator.Compute(m, Machine, [], key);
        Apply(m);
    }

    /// <summary>«Выполнить расчёт режимов обработки»: пересчитать всё по введённым параметрам.</summary>
    public void Recalculate()
    {
        var m = CuttingCalculator.Clone(_step.Mode);
        CuttingCalculator.Compute(m, Machine, []);
        Apply(m);
    }

    private void Apply(CuttingMode m)
    {
        Doc.Execute(CalcOps.SetMode(_step, m));
        OnPropertyChanged(string.Empty);
    }

    // ── Строка режима ──

    public string ModeLine
    {
        get => _step.Mode.ModeLine;
        set
        {
            var v = (value ?? "").Trim();
            if (v == _step.Mode.ModeLine) return;
            var m = CuttingCalculator.Clone(_step.Mode);
            m.ModeLine = v;
            m.ModeLineManual = true;
            Apply(m);
        }
    }

    /// <summary>«Редактировать строку вручную»: включено — строка не пересобирается; выключено — собирается заново.</summary>
    public bool ModeLineManual
    {
        get => _step.Mode.ModeLineManual || (HasKind && !IsCutting);
        set
        {
            if (!IsCutting || value == _step.Mode.ModeLineManual) return;
            var m = CuttingCalculator.Clone(_step.Mode);
            m.ModeLineManual = value;
            if (!value) CuttingCalculator.Compute(m, Machine, []);
            Apply(m);
        }
    }

    public bool CanToggleManual => IsEditable && IsCutting;
    public bool IsLineReadOnly => !IsEditable || (IsCutting && !_step.Mode.ModeLineManual);

    // ── Предупреждения ──

    public IReadOnlyList<string> Warnings
    {
        get
        {
            var w = new List<string>();
            if (IsCutting) CuttingCalculator.CheckLimits(_step.Mode, Machine, w);
            return w;
        }
    }

    public bool HasWarnings => Warnings.Count > 0;
    public string WarningsText => string.Join(Environment.NewLine, Warnings);

    // ── То и Тв (передаются в нормирование) ──

    public string ToText
    {
        get => Numbers.Format(NormCalculator.Compute(_step).To is 0 ? null : NormCalculator.Compute(_step).To);
        set => SetNorm(nameof(TimeNorm.To), value, NormCalculator.Compute(_step).To);
    }

    public string TvText
    {
        get => Numbers.Format(NormCalculator.Compute(_step).Tv is 0 ? null : NormCalculator.Compute(_step).Tv);
        set => SetNorm(nameof(TimeNorm.Tv), value, NormCalculator.Compute(_step).Tv);
    }

    public string ToHint => NormCalculator.Compute(_step).ToManual
        ? "Введено вручную; очистите поле, чтобы вернуть расчёт по режимам."
        : CuttingCalculator.Get(_step.Mode, ModeKeys.To) is not null ? "Рассчитано по режимам резания." : "";

    private void SetNorm(string property, string? text, double current)
    {
        if (!Numbers.TryParse(text, out var v)) { OnPropertyChanged(string.Empty); return; }
        if (Math.Abs((v ?? 0) - current) < 1e-9) return;
        Doc.Execute(CalcOps.SetNorm(_step.Norm, property, v));
    }

    protected override void OnModelChanged()
    {
        SyncRows();
        base.OnModelChanged();
    }

    private void SyncRows()
    {
        var keys = ModeKinds.Parameters(_step.Mode.Kind);
        if (!Rows.Select(r => r.Key).SequenceEqual(keys))
        {
            Rows.Clear();
            foreach (var k in keys) Rows.Add(new ModeParamRow(this, k));
        }
        else foreach (var r in Rows) r.Refresh();
    }
}
