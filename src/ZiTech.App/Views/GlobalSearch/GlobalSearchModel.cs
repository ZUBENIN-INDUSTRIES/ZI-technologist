using Microsoft.Extensions.DependencyInjection;
using System.Globalization;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.Catalogs;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Core.Ops;

namespace ZiTech.App.Views.GlobalSearch;

/// <summary>Найденная запись справочника: вид, запись, слой («Мои» / «Стандарт»).</summary>
public sealed record GlobalHit(CatalogKind Kind, CatalogItem Item)
{
    public bool IsStandard => Item.IsStandard;
    public string KindTitle => CatalogSchema.Title(Kind);
    public string SourceLabel => IsStandard ? "Стандарт" : "Мои";
}

/// <summary>
/// Поиск Ctrl+K по всем справочникам: сначала «Мои» (<see cref="ICatalogStore"/>), затем стандартные
/// (<see cref="IStandardCatalog"/>), внутри — по <see cref="CatalogText.Rank"/>. Вставка в выбранный объект — одной командой:
/// операция → название и код операции; станок → оборудование операции; профессия → исполнитель операции.
/// </summary>
public sealed class GlobalSearchModel(ICatalogStore store, IStandardCatalog standard)
{
    public IReadOnlyList<GlobalHit> Search(string text, int limit = 60)
    {
        var q = (text ?? "").Trim();
        if (q.Length == 0) return [];
        var mine = new List<(GlobalHit Hit, int Rank)>();
        var std = new List<(GlobalHit Hit, int Rank)>();
        foreach (var kind in CatalogSchema.Kinds)
        {
            foreach (var i in store.Search(kind, q, limit)) mine.Add((new GlobalHit(kind, i with { IsStandard = false }), Rank(q, i)));
            foreach (var i in standard.Search(kind, q, limit)) std.Add((new GlobalHit(kind, i), Rank(q, i)));
        }
        IEnumerable<GlobalHit> Sorted(List<(GlobalHit Hit, int Rank)> list) =>
            list.OrderBy(x => x.Rank).ThenBy(x => x.Hit.Item.Name, CatalogText.Comparer).Select(x => x.Hit);
        return Sorted(mine).Concat(Sorted(std)).Take(limit).ToList();
    }

    private static int Rank(string q, CatalogItem i) => CatalogText.Rank(q, i.Code, i.Name) is var r and >= 0 ? r : 4;

    /// <summary>Подходит ли запись к выбранному объекту.</summary>
    public static bool CanApply(GlobalHit hit, object? target) => hit.Kind switch
    {
        CatalogKind.Operation => target is Operation,
        CatalogKind.Equipment => target is Operation or Step or Equipment,
        CatalogKind.Profession => target is Operation or Step or Worker,
        _ => false,
    };

    /// <summary>Вставить запись в объект одной командой; null — вставлено, иначе — почему нет (правки нет).</summary>
    public static string? Apply(GlobalHit hit, object? target, DocumentViewModel doc)
    {
        if (!CanApply(hit, target) || Command(hit, target, doc.Process) is not { } cmd)
            return $"«{hit.Item.Name}» ({hit.KindTitle}) нельзя вставить в выбранный объект. "
                   + "Операцию — в операцию, станок — в операцию или переход, профессию — в операцию.";
        return doc.Execute(cmd) ? null : "Вставка не выполнена.";
    }

    private static IEditCommand? Command(GlobalHit hit, object? target, TechProcess p)
    {
        var i = hit.Item;
        var op = target switch
        {
            Operation o => o,
            Step s => p.Operations().FirstOrDefault(o => o.Children.Contains(s)),
            _ => null,
        };
        switch (hit.Kind)
        {
            case CatalogKind.Operation when target is Operation o:
                return ProcessOps.Composite("Операция из справочника",
                    ProcessOps.SetProperty(o, nameof(Operation.Name), i.Name),
                    ProcessOps.SetProperty(o, nameof(Operation.Code), i.Code));
            case CatalogKind.Equipment when target is Equipment e:
                var filled = NewEquipment(i);
                return ProcessOps.Composite("Оборудование из справочника",
                    ProcessOps.SetProperty(e, nameof(Equipment.Code), filled.Code),
                    ProcessOps.SetProperty(e, nameof(Equipment.Name), filled.Name),
                    ProcessOps.SetProperty(e, nameof(Equipment.Model), filled.Model),
                    ProcessOps.SetProperty(e, nameof(Equipment.MaxSpindleRpm), filled.MaxSpindleRpm),
                    ProcessOps.SetProperty(e, nameof(Equipment.MaxPowerKw), filled.MaxPowerKw));
            case CatalogKind.Equipment when op is not null:
                return ResourceOps.Add(op.Equipment, NewEquipment(i));
            case CatalogKind.Profession when target is Worker w:
                return ProcessOps.Composite("Профессия из справочника",
                    ProcessOps.SetProperty(w, nameof(Worker.ProfessionCode), i.Code),
                    ProcessOps.SetProperty(w, nameof(Worker.Profession), i.Name));
            case CatalogKind.Profession when op is not null:
                return ResourceOps.Add(op.Workers, new Worker { ProfessionCode = i.Code, Profession = i.Name, Grade = SingleGrade(i) });
            default:
                return null;
        }
    }

    private static Equipment NewEquipment(CatalogItem i) => new()
    {
        Code = i.Code,
        Name = i.Name,
        Model = Field(i, "Model"),
        CncDevice = Field(i, "CncDevice"),
        InventoryNo = Field(i, "InventoryNo"),
        MaxSpindleRpm = Number(i, "MaxRpm"),
        MaxPowerKw = Number(i, "MaxPowerKw"),
        ServiceAllowancePct = Number(i, "ServicePct"),
    };

    /// <summary>Разряд из записи, только если он один («4»); диапазон «2–6» не подставляется.</summary>
    private static string SingleGrade(CatalogItem i) => Field(i, "Grade") is var g && int.TryParse(g, out _) ? g : "";

    private static string Field(CatalogItem i, string key) => i.Fields.TryGetValue(key, out var v) ? v.Trim() : "";

    private static double? Number(CatalogItem i, string key) =>
        double.TryParse(Field(i, key).Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : null;
}

/// <summary>Служба Ctrl+K: открывает поле поиска в строке вкладок документов (его регистрирует главное окно).</summary>
public sealed class GlobalSearchService : IGlobalSearch
{
    /// <summary>Действие «открыть поиск» — ставит главное окно.</summary>
    public Action? OpenHandler { get; set; }

    public void Open(IShell shell) => OpenHandler?.Invoke();
}

/// <summary>Кнопка «Поиск по справочникам» (Ctrl+K) на вкладке «Справочники».</summary>
public sealed class GlobalSearchRibbon(IGlobalSearch search, IShell shell) : IRibbonContributor
{
    public IEnumerable<RibbonItem> GetItems()
    {
        yield return new RibbonItem(RibbonTabs.Catalogs, "Поиск", "Найти в справочниках", Wpf.Ui.Controls.SymbolRegular.Search24,
            new ShellCommand(() => search.Open(shell)))
        {
            Id = "catalogs.globalSearch",
            Order = 50,
            Gesture = new System.Windows.Input.KeyGesture(System.Windows.Input.Key.K, System.Windows.Input.ModifierKeys.Control),
            ToolTip = "Поиск по всем справочникам (свои и стандартные); Enter вставляет найденное в выбранный объект",
        };
    }
}

/// <summary>Подключение: <c>services.AddGlobalSearch()</c>.</summary>
public static class GlobalSearchModule
{
    public static Microsoft.Extensions.DependencyInjection.IServiceCollection AddGlobalSearch(this Microsoft.Extensions.DependencyInjection.IServiceCollection services)
    {
        Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton<GlobalSearchModel>(services);
        Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton<GlobalSearchService>(services);
        Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton<IGlobalSearch>(services,
            sp => Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<GlobalSearchService>(sp));
        Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton<IRibbonContributor, GlobalSearchRibbon>(services);
        return services;
    }
}
