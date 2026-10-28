using System.Collections.ObjectModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using ZiTech.App.Shell;
using ZiTech.App.UI.Autocomplete;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Catalogs;
using ZiTech.App.Views.Editors;
using ZiTech.Catalogs;
using ZiTech.Core.Calc;
using ZiTech.Core.Model;
using ZiTech.Core.Ops;

namespace ZiTech.App.Views.SourceData;

/// <summary>Форма заготовки в списке.</summary>
public sealed record BlankShapeOption(BlankShape Shape, string Title)
{
    public override string ToString() => Title;

    public static readonly IReadOnlyList<BlankShapeOption> All =
    [
        new(BlankShape.None, "—"),
        new(BlankShape.Round, "Прокат круглый"),
        new(BlankShape.Hexagon, "Прокат шестигранный"),
        new(BlankShape.Square, "Прокат квадратный"),
        new(BlankShape.Sheet, "Лист"),
        new(BlankShape.Strip, "Полоса"),
        new(BlankShape.Pipe, "Труба"),
        new(BlankShape.Forging, "Поковка"),
        new(BlankShape.Casting, "Отливка"),
    ];
}

/// <summary>Строка таблицы материалов. Правка поля — одна команда вместе с пересчётом заготовки.</summary>
public sealed class MaterialItemViewModel(SourceDataViewModel owner, MaterialRow row) : ObservableObject
{
    public MaterialRow Row => row;
    public bool IsEditable => owner.CanEdit;

    public string Name { get => row.Name; set => Edit(r => r.Name = (value ?? "").Trim()); }
    public string Grade { get => row.Grade; set => Edit(r => r.Grade = (value ?? "").Trim()); }
    public string Standard { get => row.Standard; set => Edit(r => r.Standard = (value ?? "").Trim()); }
    public string Hardness { get => row.Hardness; set => Edit(r => r.Hardness = (value ?? "").Trim()); }
    public string Kd { get => row.Kd; set => Edit(r => r.Kd = (value ?? "").Trim()); }
    /// <summary>ЕН — единица нормирования (множитель нормы расхода).</summary>
    public string Unit { get => row.Unit; set => Edit(r => r.Unit = (value ?? "").Trim()); }
    public string BlankCode { get => row.BlankCode; set => Edit(r => r.BlankCode = (value ?? "").Trim()); }
    public string BlankSize { get => row.BlankSize; set => Edit(r => r.BlankSize = (value ?? "").Trim()); }
    /// <summary>Стандарт сортамента заготовки («ГОСТ 2590-2006»).</summary>
    public string BlankStandard { get => row.BlankStandard ?? ""; set => Edit(r => r.BlankStandard = (value ?? "").Trim() is { Length: > 0 } t ? t : null); }
    /// <summary>Толщина стенки трубы, мм.</summary>
    public string PipeWall { get => Numbers.Format(row.PipeWall); set => EditNumber(value, (r, v) => r.PipeWall = v); }
    /// <summary>Длина введена вручную — расчёт её не трогает (пустое поле возвращает расчёт).</summary>
    public bool BlankLengthManual => row.BlankLengthManual;
    /// <summary>Строка заготовки для карт: «Круг 50 ГОСТ 2590-2006».</summary>
    public string BlankLine => BlankAdvisor.BlankLine(row);
    /// <summary>Ряд размеров стандарта для вида и стандарта строки; предложенный по размерам детали — первым.</summary>
    public IReadOnlyList<string> SizeOptions => Series.Options;
    /// <summary>Размер, предложенный по детали с припуском (null — нечего предложить).</summary>
    public string? SuggestedSize => Series.Suggested;
    internal BlankSeries Series => _series ??= owner.SeriesFor(row);
    private BlankSeries? _series;
    /// <summary>Где вводят: документ и строка — для автодополнения полей ячеек.</summary>
    public AutocompleteScope Scope => new(owner.Document, row);
    public string BlankLength { get => Numbers.Format(row.BlankLength); set => EditNumber(value, (r, v) => r.BlankLength = v); }
    public string BlankMass { get => Numbers.Format(row.BlankMass); set => EditNumber(value, (r, v) => r.BlankMass = v); }
    /// <summary>Плотность, кг/м³; введённое меньше 100 — г/см³ (как при подстановке из справочника).</summary>
    public string Density { get => Numbers.Format(row.Density); set => EditNumber(value, (r, v) => r.Density = v is { } d ? BlankCalculator.DensityKgPerM3(d) : null); }

    /// <summary>Норма расхода и КИМ считаются; ввод вручную не принимается.</summary>
    public string Rate => Numbers.Format(row.Rate);
    public string Kim => Numbers.Format(row.Kim);

    public BlankShapeOption Shape
    {
        get => BlankShapeOption.All.First(o => o.Shape == row.Shape);
        set { if (value is not null) Edit(r => { r.Shape = value.Shape; owner.DefaultStandard(r); }); }
    }

    public IReadOnlyList<BlankShapeOption> Shapes => BlankShapeOption.All;

    public void Refresh()
    {
        _series = null;
        OnPropertyChanged(string.Empty);
    }

    private void Edit(Action<MaterialRow> change) => owner.EditMaterial(this, change);

    private void EditNumber(string? text, Action<MaterialRow, double?> change)
    {
        if (!Numbers.TryParse(text, out var v)) { Refresh(); return; }
        Edit(r => change(r, v));
    }
}

/// <summary>
/// «Исходные данные» ТП (общие для всех узлов): материалы с расчётом заготовки и КИМ, сведения о ДСЕ,
/// файлы чертежа и 3D-модели. Все правки — через <see cref="DocumentViewModel.Execute"/>.
/// </summary>
public sealed class SourceDataViewModel : EditorViewModelBase
{
    private readonly ICatalogPicker? _catalogs;
    private readonly IStandardCatalog? _standard;
    private MaterialItemViewModel? _selected;

    public SourceDataViewModel(DocumentViewModel doc, ICatalogPicker? catalogs, IShell? shell,
        Func<string?>? pickDrawing = null, Func<string?>? pickModel = null, Action<string>? openExternal = null,
        IStandardCatalog? standard = null) : base(doc)
    {
        _catalogs = catalogs;
        _standard = standard;
        Drawings = new AttachmentsViewModel(doc, () => doc.Process.Source.Drawings, "чертёж",
            "Чертежи и изображения|*.cdw;*.dwg;*.dxf;*.pdf;*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff|Все файлы (*.*)|*.*", shell, pickDrawing, openExternal);
        Models = new AttachmentsViewModel(doc, () => doc.Process.Source.Models, "3D-модель",
            "3D-модели|*.m3d;*.a3d;*.step;*.stp;*.iges;*.igs;*.sldprt;*.ipt;*.prt;*.stl;*.png;*.jpg|Все файлы (*.*)|*.*", shell, pickModel, openExternal);
        AddCommand = new ShellCommand(AddMaterial, () => IsEditable);
        RemoveCommand = new ShellCommand(RemoveMaterial, () => IsEditable && Selected is not null);
        CalcCommand = new ShellCommand(Recalculate, () => IsEditable && Selected is not null);
        PickCommand = new ShellCommand(PickMaterial, () => IsEditable && Selected is not null && _catalogs is not null);
        SuggestSizeCommand = new ShellCommand(SuggestSize, () => IsEditable && Selected?.SuggestedSize is not null);
        Part = new PartViewModel(this);
        Sync();
    }

    public bool CanEdit => !Doc.IsReadOnly;
    public ObservableCollection<MaterialItemViewModel> Materials { get; } = [];
    public PartViewModel Part { get; }
    public AttachmentsViewModel Drawings { get; }
    public AttachmentsViewModel Models { get; }

    public MaterialItemViewModel? Selected
    {
        get => _selected;
        set => SetProperty(ref _selected, value);
    }

    public bool IsEmpty => Materials.Count == 0;
    public bool HasCatalog => _catalogs is not null;

    /// <summary>Где вводят сведения о ДСЕ: документ и сама ДСЕ — для автодополнения.</summary>
    public AutocompleteScope PartScope => new(Doc, Doc.Process.Source.Part);

    public ICommand AddCommand { get; }
    public ICommand RemoveCommand { get; }
    /// <summary>«Рассчитать заготовку».</summary>
    public ICommand CalcCommand { get; }
    /// <summary>F2 / «Из справочника».</summary>
    public ICommand PickCommand { get; }
    /// <summary>«Подобрать размер»: поставить размер, предложенный по детали с припуском.</summary>
    public ICommand SuggestSizeCommand { get; }

    internal DocumentViewModel Document => Doc;

    public void AddMaterial()
    {
        var row = new MaterialRow();
        if (Doc.Execute(ResourceOps.Add(Doc.Process.Source.Materials, row)))
            Selected = Materials.FirstOrDefault(m => ReferenceEquals(m.Row, row));
    }

    public void RemoveMaterial()
    {
        if (Selected is not { } item) return;
        var index = Materials.IndexOf(item);
        if (!Doc.Execute(ResourceOps.Remove(Doc.Process.Source.Materials, item.Row))) return;
        Selected = Materials.Count == 0 ? null : Materials[Math.Clamp(index, 0, Materials.Count - 1)];
    }

    /// <summary>Правка поля строки материала с пересчётом массы, нормы и КИМ; ничего не изменилось — команды нет.</summary>
    internal void EditMaterial(MaterialItemViewModel item, Action<MaterialRow> change)
    {
        var command = CalcOps.EditMaterial(item.Row, Doc.Process.Source.Part, change);
        if (command is null || !Doc.Execute(command)) item.Refresh();
    }

    /// <summary>«Рассчитать заготовку» для выбранной строки.</summary>
    public void Recalculate()
    {
        if (Selected is { } item) EditMaterial(item, _ => { });
    }

    /// <summary>Ряд размеров стандарта для строки (предложенный — первым).</summary>
    internal BlankSeries SeriesFor(MaterialRow row) => BlankSeries.For(_standard, row, Doc.Process.Source.Part);

    /// <summary>Вид заготовки выбран, стандарт пуст — подставить первый стандарт сортамента этого вида.</summary>
    internal void DefaultStandard(MaterialRow edited)
    {
        if (_standard is null || !string.IsNullOrWhiteSpace(edited.BlankStandard) || !BlankAdvisor.IsRolled(edited.Shape)) return;
        var first = _standard.Search(CatalogKind.Blank, "", int.MaxValue)
            .FirstOrDefault(i => string.Equals(i.Fields.GetValueOrDefault("Shape")?.Trim(), edited.Shape.ToString(), StringComparison.OrdinalIgnoreCase));
        if (first?.Fields.GetValueOrDefault("Standard") is { Length: > 0 } std) edited.BlankStandard = std.Trim();
    }

    /// <summary>«Подобрать размер»: размер из ряда стандарта по детали с припуском; длина, масса, КИМ пересчитываются.</summary>
    public void SuggestSize()
    {
        if (Selected is not { SuggestedSize: { } size } item) return;
        EditMaterial(item, r => r.BlankSize = size);
    }

    /// <summary>F2 / «Из справочника»: марка, ГОСТ, плотность и твёрдость из записи справочника материалов.</summary>
    public void PickMaterial()
    {
        if (_catalogs is null || Selected is not { } item) return;
        var found = _catalogs.Pick(CatalogKind.Material, string.IsNullOrWhiteSpace(item.Row.Name) ? null : item.Row.Name);
        if (found is not null) ApplyCatalog(item, found);
    }

    /// <summary>Перенести запись справочника материалов в строку одной правкой.</summary>
    public void ApplyCatalog(MaterialItemViewModel item, CatalogItem found)
    {
        if (MaterialFill.FromMaterial(item.Row, Doc.Process.Source.Part, found, setName: true) is { } command) Doc.Execute(command);
        else item.Refresh();
    }

    protected override void OnModelChanged()
    {
        Sync();
        Part.Refresh();
        base.OnModelChanged();
    }

    private void Sync()
    {
        var models = Doc.Process.Source.Materials;
        var existing = Materials.ToDictionary<MaterialItemViewModel, object>(m => m.Row, ReferenceEqualityComparer.Instance);
        var desired = models.Select(r => existing.TryGetValue(r, out var vm) ? vm : new MaterialItemViewModel(this, r)).ToList();
        for (var i = 0; i < desired.Count; i++)
        {
            var at = Materials.IndexOf(desired[i]);
            if (at == i) continue;
            if (at < 0) Materials.Insert(i, desired[i]);
            else Materials.Move(at, i);
        }
        while (Materials.Count > desired.Count) Materials.RemoveAt(Materials.Count - 1);
        foreach (var m in Materials) m.Refresh();
        if (Selected is not null && !Materials.Contains(Selected)) Selected = null;
        OnPropertyChanged(nameof(IsEmpty));
    }

    public override void Dispose()
    {
        base.Dispose();
        Drawings.Dispose();
        Models.Dispose();
    }
}

/// <summary>Сведения о ДСЕ: наименование, обозначение, объём, масса, габариты. Масса пересчитывает КИМ материалов.</summary>
public sealed class PartViewModel(SourceDataViewModel owner) : ObservableObject
{
    private PartInfo P => owner.Document.Process.Source.Part;
    public bool IsEditable => owner.CanEdit;
    /// <summary>Где вводят: документ и ДСЕ — для автодополнения.</summary>
    public AutocompleteScope Scope => owner.PartScope;

    public string Name { get => P.Name; set => Edit(p => p.Name = (value ?? "").Trim()); }
    public string Designation { get => P.Designation; set => Edit(p => p.Designation = (value ?? "").Trim()); }
    public string Volume { get => Numbers.Format(P.Volume); set => EditNumber(value, (p, v) => p.Volume = v); }
    public string Mass { get => Numbers.Format(P.Mass); set => EditNumber(value, (p, v) => p.Mass = v); }
    public string Length { get => Numbers.Format(P.Length); set => EditNumber(value, (p, v) => p.Length = v); }
    public string Height { get => Numbers.Format(P.Height); set => EditNumber(value, (p, v) => p.Height = v); }
    public string Width { get => Numbers.Format(P.Width); set => EditNumber(value, (p, v) => p.Width = v); }

    public void Refresh() => OnPropertyChanged(string.Empty);

    private void Edit(Action<PartInfo> change)
    {
        var doc = owner.Document;
        if (CalcOps.EditPart(doc.Process, change) is not { } command || !doc.Execute(command)) Refresh();
    }

    private void EditNumber(string? text, Action<PartInfo, double?> change)
    {
        if (!Numbers.TryParse(text, out var v)) { Refresh(); return; }
        Edit(p => change(p, v));
    }
}
