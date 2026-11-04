using System.Reflection;
using System.Windows;
using ZiTech.App.Shell;
using ZiTech.App.UI.Autocomplete;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Catalogs;
using ZiTech.App.Views.Editors;
using ZiTech.Catalogs;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;

namespace ZiTech.App.Views.Attributes;

/// <summary>Вкладка снята: провайдер с тем же Id заменяет прежний и ничего не показывает.</summary>
public sealed class RetiredTab(string id) : IEditorTabProvider
{
    public string Id => id;
    public string Title => "";
    public int Order => 0;
    public bool AppliesTo(object target) => false;
    public FrameworkElement Create(EditorContext context) => throw new NotSupportedException();
}

/// <summary>
/// Вкладка «Карточка» (Id <c>attributes</c>): все источники, подходящие объекту, сливаются в одну сетку. Справочники (выбор строки,
/// «Заполнить из справочника») — необязательные сервисы: без них кнопки скрыты.
/// </summary>
public sealed class AttributesTabProvider : IEditorTabProvider
{
    public const string TabId = "attributes";

    private readonly IReadOnlyList<IAttributeSource> _sources;
    private readonly ICatalogPicker? _catalog;
    private readonly IResourceCatalogPicker? _resources;
    private readonly IReadOnlyList<IAttributeSidePanel> _panels;

    public AttributesTabProvider(IEnumerable<IAttributeSource> sources, IEnumerable<ICatalogPicker> catalogs, IEnumerable<IResourceCatalogPicker> resources,
        IEnumerable<IAttributeSidePanel>? panels = null)
    {
        _sources = sources.ToList();
        _catalog = catalogs.LastOrDefault();
        _resources = resources.LastOrDefault();
        _panels = panels?.ToList() ?? [];
    }

    public string Id => TabId;
    public string Title => "Карточка";
    public int Order => 0;
    public bool AppliesTo(object target) => _sources.Any(s => s.AppliesTo(target));

    public FrameworkElement Create(EditorContext context)
    {
        var vm = new AttributesViewModel(context, _sources.Where(s => s.AppliesTo(context.Target)).ToList(), _catalog, _resources);
        // Панель справа в той же вкладке (эскиз операции); освобождается вместе с вкладкой.
        if (_panels.LastOrDefault(p => p.AppliesTo(context.Target)) is { } panel) vm.SidePanel = panel.Create(context);
        return vm.Grid;
    }
}

/// <summary>Связывает сетку с документом: пересборка при смене состава, перечитывание значений, справочники.</summary>
public sealed class AttributesViewModel : IDisposable
{
    private readonly EditorContext _ctx;
    private readonly IReadOnlyList<IAttributeSource> _sources;
    private readonly ICatalogPicker? _catalog;
    private readonly IResourceCatalogPicker? _resources;
    private string _structure = "";

    public AttributesViewModel(EditorContext ctx, IReadOnlyList<IAttributeSource> sources, ICatalogPicker? catalog, IResourceCatalogPicker? resources)
    {
        _ctx = ctx;
        _sources = sources;
        _catalog = catalog;
        _resources = resources;
        Grid = new AttributeGrid { DataContext = this, IsReadOnly = ctx.Document.IsReadOnly, CanFill = CanFill, Document = ctx.Document, Target = ctx.Target };
        Grid.CatalogRequested += (_, row) => PickRow(row);
        Grid.FillRequested += (_, _) => Fill();
        var groups = Build();
        Grid.SetGroups(groups);
        _structure = Structure(groups);
        ctx.Document.Changed += OnChanged;
        ctx.Document.PropertyChanged += OnDocPropertyChanged;
    }

    public AttributeGrid Grid { get; }

    /// <summary>Панель справа от карточки (эскиз операции); её DataContext освобождается вместе с вкладкой.</summary>
    public FrameworkElement? SidePanel
    {
        get => Grid.SidePanel;
        set => Grid.SidePanel = value;
    }

    /// <summary>Строки всех источников; кнопка справочника остаётся, только если справочники подключены.</summary>
    public IReadOnlyList<AttributeGroup> Build() => _sources.SelectMany(s => s.Build(_ctx))
        .Select(g => _catalog is not null ? g : g with { Rows = g.Rows.Select(r => r with { HasCatalog = false }).ToList() })
        .ToList();

    private bool CanFill => _ctx.Target switch
    {
        Operation => _catalog is not null,
        Equipment or Worker or Tooling => _resources is not null,
        _ => false,
    };

    private void OnChanged(object? sender, EventArgs e)
    {
        var groups = Build();
        var structure = Structure(groups);
        if (structure != _structure)
        {
            _structure = structure;
            Grid.SetGroups(groups);
        }
        else
        {
            Grid.Refresh();
            Grid.UpdateGroups(groups);      // сводки и ✓ разделов
        }
    }

    private void OnDocPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DocumentViewModel.IsReadOnly)) Grid.IsReadOnly = _ctx.Document.IsReadOnly;
    }

    /// <summary>Состав сетки: заголовки, ключи строк и сами объекты ресурсов (порядок, добавление, удаление).</summary>
    private string Structure(IReadOnlyList<AttributeGroup> groups)
    {
        var parts = groups.Select(g => g.Title + "|" + string.Join(",", g.Rows.Select(r => r.Key)));
        var ids = _ctx.Target switch
        {
            Operation op => op.Equipment.Select(e => e.Id).Concat(op.Workers.Select(w => w.Id)).Concat(op.Tooling.Select(t => t.Id)),
            Step s => s.Tooling.Select(t => t.Id),
            _ => [],
        };
        return string.Join(";", parts) + "#" + string.Join(",", ids);
    }

    /// <summary>Выбор из справочника для строки: значение поля записи (наименование, код или поле вида).</summary>
    public void PickRow(AttributeRow row)
    {
        if (_ctx.Document.IsReadOnly || _catalog is null || row.Set is null) return;
        if (FieldKeys.KindOf(row.Key, _ctx.Target) is not { } kind) return;
        if (_catalog.Pick(kind, row.Get()) is not { } item) return;

        // Запись справочника заполняет и связанные поля (станок — модель, код, пределы), и всё одной правкой.
        Autocomplete.Apply(row.Key, new AutocompleteScope(_ctx.Document, row.Target ?? _ctx.Target), Autocomplete.SuggestionFor(row.Key, item), text => row.Set(text));
        Grid.Refresh();
    }

    /// <summary>«Заполнить из справочника»: операция — наименование и код; ресурс — все поля записи одной правкой.</summary>
    public void Fill()
    {
        if (_ctx.Document.IsReadOnly) return;
        switch (_ctx.Target)
        {
            case Operation op when _catalog is not null:
                if (_catalog.Pick(CatalogKind.Operation, op.Name) is { } item) ApplyOperation(op, item);
                break;
            case Equipment or Worker or Tooling when _resources is not null:
                if (_resources.Pick(_ctx.Target, _ctx.Shell) is { } picked) ResourceFill.Apply(_ctx.Document, _ctx.Target, picked);
                break;
        }
        Grid.Refresh();
    }

    private void ApplyOperation(Operation op, CatalogItem item)
    {
        var parts = new List<IEditCommand>();
        if (item.Name.Trim() is { Length: > 0 } name && name != op.Name) parts.Add(ProcessOps.SetProperty(op, nameof(Operation.Name), name));
        if (item.Code.Trim() is { Length: > 0 } code && code != op.Code) parts.Add(ProcessOps.SetProperty(op, nameof(Operation.Code), code));
        if (parts.Count > 0) _ctx.Document.Execute(ProcessOps.Composite("Операция из справочника", parts.ToArray()));
        Grid.Refresh();
    }

    public void Dispose()
    {
        if (SidePanel is { DataContext: IDisposable side } && !ReferenceEquals(side, this)) side.Dispose();
        _ctx.Document.Changed -= OnChanged;
        _ctx.Document.PropertyChanged -= OnDocPropertyChanged;
    }
}

/// <summary>Перенос полей записи справочника в ресурс одной отменяемой правкой.</summary>
public static class ResourceFill
{
    /// <summary>Все публичные свойства <paramref name="picked"/>, кроме Id, переносятся в <paramref name="model"/>.</summary>
    public static void Apply(DocumentViewModel doc, object model, object picked)
    {
        if (picked.GetType() != model.GetType()) return;
        var parts = model.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead && p.CanWrite && p.Name != "Id" && !Equals(p.GetValue(model), p.GetValue(picked)))
            .Select(p => ProcessOps.SetProperty(model, p.Name, p.GetValue(picked)))
            .ToArray();
        if (parts.Length > 0) doc.Execute(ProcessOps.Composite("Из справочника", parts));
    }
}
