using System.Globalization;
using System.Text.RegularExpressions;
using ZiTech.App.UI.Autocomplete;
using ZiTech.App.ViewModels;
using ZiTech.Catalogs;
using ZiTech.Core.Calc;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;

namespace ZiTech.App.Views.SourceData;

/// <summary>Ряд размеров сортамента для строки материала: предложенный по размерам детали стоит первым.</summary>
public sealed record BlankSeries(IReadOnlyList<string> Options, string? Suggested)
{
    public static readonly BlankSeries Empty = new([], null);

    /// <summary>
    /// Ряды стандартных записей вида «Заготовка» для вида и стандарта строки. Лист и полоса — ряд толщин
    /// (ширина вводится вручную после «×»); труба — пары «D×s», предложение — по наружному диаметру.
    /// </summary>
    public static BlankSeries For(IStandardCatalog? standard, MaterialRow row, PartInfo part)
    {
        if (standard is null || !BlankAdvisor.IsRolled(row.Shape)) return Empty;
        var wanted = (row.BlankStandard ?? "").Trim();
        var items = standard.Search(CatalogKind.Blank, "", int.MaxValue)
            .Where(i => string.Equals(i.Fields.GetValueOrDefault("Shape")?.Trim(), row.Shape.ToString(), StringComparison.OrdinalIgnoreCase))
            .Where(i => wanted.Length == 0 || string.Equals(i.Fields.GetValueOrDefault("Standard")?.Trim(), wanted, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (row.Shape is BlankShape.Sheet or BlankShape.Strip)
            items = items.Where(i => (i.Fields.GetValueOrDefault("SizeLabel") ?? "").StartsWith("Толщина", StringComparison.Ordinal)).ToList();
        var sizes = items
            .SelectMany(i => (i.Fields.GetValueOrDefault("Sizes") ?? "").Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            .Distinct().ToList();
        if (sizes.Count == 0) return Empty;
        var numbers = sizes.Select(FirstNumber).ToList();
        var pick = BlankAdvisor.SuggestSize(row.Shape, part, numbers.Where(n => n is not null).Select(n => n!.Value).Distinct().ToList());
        if (pick is not { } best) return new(sizes, null);
        var suggested = sizes[numbers.FindIndex(n => n == best)];
        return new(sizes.Prepend(suggested).Distinct().ToList(), suggested);
    }

    private static double? FirstNumber(string size)
    {
        var m = Regex.Match(size, @"\d+(?:[.,]\d+)?");
        return m.Success && double.TryParse(m.Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;
    }
}

/// <summary>
/// Правка строки материала с автоподбором заготовки: выбрали вид или стандарт сортамента, а размера нет — стандарт по умолчанию
/// для вида и размер из ряда ставятся сами в той же правке, затем длина, масса, норма и КИМ (<see cref="CalcOps.EditMaterial"/>).
/// Заданный размер не трогается; «Подобрать размер» остаётся для пересчёта.
/// </summary>
public static class BlankAuto
{
    public static IEditCommand? Edit(IStandardCatalog? standard, MaterialRow row, PartInfo part, Action<MaterialRow> change) =>
        CalcOps.EditMaterial(row, part, r =>
        {
            var (shape, std) = (r.Shape, r.BlankStandard);
            change(r);
            if (r.Shape != shape || !string.Equals(r.BlankStandard, std, StringComparison.Ordinal)) Complete(standard, r, part);
        });

    /// <summary>Дополнить правленую копию: стандарт сортамента вида (если пуст) и размер из ряда (если пуст).</summary>
    public static void Complete(IStandardCatalog? standard, MaterialRow r, PartInfo part)
    {
        if (standard is null || !BlankAdvisor.IsRolled(r.Shape)) return;
        if (string.IsNullOrWhiteSpace(r.BlankStandard))
        {
            var first = standard.Search(CatalogKind.Blank, "", int.MaxValue)
                .FirstOrDefault(i => string.Equals(i.Fields.GetValueOrDefault("Shape")?.Trim(), r.Shape.ToString(), StringComparison.OrdinalIgnoreCase));
            if (first?.Fields.GetValueOrDefault("Standard") is { Length: > 0 } s) r.BlankStandard = s.Trim();
        }
        if (string.IsNullOrWhiteSpace(r.BlankSize) && BlankSeries.For(standard, r, part).Suggested is { } size) r.BlankSize = size;
    }
}

/// <summary>Заполнение строки материала записью справочника: одна команда с пересчётом заготовки.</summary>
internal static class MaterialFill
{
    /// <summary>Запись «Материал»: марка, ГОСТ, твёрдость, плотность; наименование — если пусто или <paramref name="setName"/>.</summary>
    public static IEditCommand? FromMaterial(MaterialRow row, PartInfo part, CatalogItem item, bool setName)
    {
        string F(string key) => Field(item, key);
        var density = double.TryParse(F("Density").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && d > 0 ? d : (double?)null;
        return CalcOps.EditMaterial(row, part, r =>
        {
            if (setName || string.IsNullOrWhiteSpace(r.Name)) r.Name = item.Name;
            var grade = F("Grade");
            r.Grade = grade.Length > 0 ? grade : item.Name;
            if (F("Standard") is { Length: > 0 } std) r.Standard = std;
            if (F("Hardness") is { Length: > 0 } hb) r.Hardness = hb;
            // В справочнике плотность в г/см³ (7.85), в строке — в кг/м³ (7850).
            if (density is { } dd) r.Density = BlankCalculator.DensityKgPerM3(dd);
        });
    }

    /// <summary>Запись «Заготовка» (сортамент): вид и стандарт; код — наименование записи, если <paramref name="setCode"/>.</summary>
    public static IEditCommand? FromBlank(MaterialRow row, PartInfo part, CatalogItem item, bool setCode, IStandardCatalog? standard = null)
    {
        return BlankAuto.Edit(standard, row, part, r =>
        {
            if (Enum.TryParse<BlankShape>(Field(item, "Shape"), true, out var shape) && shape != BlankShape.None) r.Shape = shape;
            if (Field(item, "Standard") is { Length: > 0 } std) r.BlankStandard = std;
            if (setCode) r.BlankCode = item.Name;
        });
    }

    private static string Field(CatalogItem item, string key) =>
        item.Fields.TryGetValue(key, out var v) ? (v ?? "").Trim() : "";
}

/// <summary>
/// Материал из справочника → марка, ГОСТ, твёрдость, плотность и сразу пересчёт массы, нормы, КИМ.
/// Регистрируется после стандартного <see cref="MaterialApplier"/> и заменяет его (берётся последний подходящий).
/// </summary>
public sealed class MaterialRecalcApplier : ISuggestionApplier
{
    public bool CanApply(string fieldKey) => fieldKey is FieldKeys.MaterialName or FieldKeys.MaterialGrade or FieldKeys.MaterialStandard;

    public void Apply(string fieldKey, object target, Suggestion s, DocumentViewModel doc)
    {
        if (target is not MaterialRow row || s.Item is not { } item) return;
        var command = MaterialFill.FromMaterial(row, doc.Process.Source.Part, item, setName: fieldKey == FieldKeys.MaterialName);
        // Строка-заготовка («Материал» нового ТП) добавляется в исходные данные тем же шагом отмены.
        if (command is not null) PendingResources.Execute(doc, row, command);
    }
}

/// <summary>Заготовка из сортамента → вид и стандарт (и код — наименование записи); размера нет — из ряда; длина и масса пересчитываются.</summary>
public sealed class BlankApplier(IStandardCatalog? standard = null) : ISuggestionApplier
{
    public bool CanApply(string fieldKey) => fieldKey is FieldKeys.BlankCode or FieldKeys.BlankStandard;

    public void Apply(string fieldKey, object target, Suggestion s, DocumentViewModel doc)
    {
        if (target is not MaterialRow row || s.Item is not { } item) return;
        var command = MaterialFill.FromBlank(row, doc.Process.Source.Part, item, setCode: fieldKey == FieldKeys.BlankCode, standard);
        if (command is not null) doc.Execute(command);
    }
}
