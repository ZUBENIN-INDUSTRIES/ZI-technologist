using System.Globalization;
using ZiTech.App.Shell;
using ZiTech.App.Views.Catalogs;
using ZiTech.App.Views.Editors;
using ZiTech.Catalogs;
using ZiTech.Core.Model;
using ZiTech.Core.Ops;

namespace ZiTech.App.Views.Calc;

/// <summary>
/// Выбор из справочника для карточек оборудования, профессии и оснащения (F2, «Из справочника») поверх
/// <see cref="ICatalogPicker"/>. Возвращает копию карточки с полями записи; выбор оборудования приносит
/// nmax, Nmax и а обс (ключи MaxRpm, MaxPowerKw, ServicePct).
/// </summary>
internal sealed class ResourceCatalogPicker(ICatalogPicker picker) : IResourceCatalogPicker
{
    public object? Pick(object card, IShell shell) => card switch
    {
        Equipment e => PickEquipment(e),
        Worker w => PickWorker(w),
        Tooling t => PickTooling(t, shell),
        _ => null,
    };

    private Equipment? PickEquipment(Equipment card)
    {
        if (picker.Pick(CatalogKind.Equipment, Search(card.Name, card.Code)) is not { } item) return null;
        return new Equipment
        {
            Id = card.Id,
            Code = item.Code,
            Name = item.Name,
            Model = Field(item, "Model"),
            CncDevice = Field(item, "CncDevice"),
            InventoryNo = Field(item, "InventoryNo"),
            MaxSpindleRpm = Number(item, "MaxRpm"),
            MaxPowerKw = Number(item, "MaxPowerKw"),
            ServiceAllowancePct = Number(item, "ServicePct"),
        };
    }

    private Worker? PickWorker(Worker card)
    {
        if (picker.Pick(CatalogKind.Profession, Search(card.Profession, card.ProfessionCode)) is not { } item) return null;
        return new Worker
        {
            Id = card.Id,
            ProfessionCode = item.Code,
            Profession = item.Name,
            Grade = Field(item, "Grade"),
            Sm = Field(item, "Sm"),
            Ut = Field(item, "Ut"),
            Kr = card.Kr,
            Kpc = card.Kpc,
        };
    }

    private Tooling? PickTooling(Tooling card, IShell shell)
    {
        var kind = CatalogKindFor(card.Kind);
        if (kind is null)
        {
            shell.Log($"Для оснастки «{ToolingKinds.Title(card.Kind)}» справочника нет — заполните карточку вручную.", MessageSeverity.Warning);
            return null;
        }
        if (picker.Pick(kind.Value, Search(card.Name, card.Designation)) is not { } item) return null;
        var result = new Tooling
        {
            Id = card.Id,
            Kind = card.Kind,
            Name = item.Name,
            Designation = card.Designation,
            Standard = Field(item, "Standard"),
            Quantity = card.Quantity,
            Unit = card.Unit,
            ConsumptionRate = card.ConsumptionRate,
            ConsumptionUnit = card.ConsumptionUnit,
        };
        if (kind is CatalogKind.Material or CatalogKind.Coolant)
        {
            if (Field(item, "Unit") is { Length: > 0 } unit) result.ConsumptionUnit = unit;
        }
        else
        {
            result.Designation = Field(item, "Designation") is { Length: > 0 } d ? d : item.Code;
        }
        return result;
    }

    /// <summary>Вид справочника для вида оснащения; null — справочника нет (специальный, слесарный).</summary>
    internal static CatalogKind? CatalogKindFor(ToolingKind kind) => kind switch
    {
        ToolingKind.Fixture => CatalogKind.Fixture,
        ToolingKind.CuttingTool => CatalogKind.CuttingTool,
        ToolingKind.AuxTool => CatalogKind.AuxTool,
        ToolingKind.MeasuringTool => CatalogKind.MeasuringTool,
        ToolingKind.Material => CatalogKind.Material,
        ToolingKind.Coolant => CatalogKind.Coolant,
        _ => null,
    };

    private static string? Search(string name, string code) =>
        !string.IsNullOrWhiteSpace(name) ? name.Trim() : !string.IsNullOrWhiteSpace(code) ? code.Trim() : null;

    private static string Field(CatalogItem item, string key) =>
        item.Fields.TryGetValue(key, out var v) ? (v ?? "").Trim() : "";

    /// <summary>Число поля справочника (точка или запятая); пусто или не число — null.</summary>
    internal static double? Number(CatalogItem item, string key) =>
        double.TryParse(Field(item, key).Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;
}
