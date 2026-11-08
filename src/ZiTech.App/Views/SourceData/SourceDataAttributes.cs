using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.UI.Autocomplete;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Attributes;
using ZiTech.App.Views.Editors;
using ZiTech.App.Views.SourceData;
using ZiTech.Catalogs;
using ZiTech.Core.Calc;
using ZiTech.Core.Model;

// Пространство имён ZiTech.App — чтобы модули подключались одной строкой без правки блока using.
namespace ZiTech.App
{
    /// <summary>
    /// Заготовка и материал в «Исходных данных»: заполнители автодополнения (материал и сортамент с пересчётом заготовки)
    /// и атрибуты материала и ДСЕ. Подключается из <c>AddCatalogsUi()</c> после <c>AddAutocomplete()</c> — последний подходящий
    /// заполнитель выигрывает, поэтому <see cref="MaterialRecalcApplier"/> заменяет прежний <c>MaterialApplier</c>.
    /// </summary>
    public static class SourceDataSupportModule
    {
        public static IServiceCollection AddSourceDataSupport(this IServiceCollection services)
        {
            services.AddSingleton<ISuggestionApplier, MaterialRecalcApplier>();
            services.AddSingleton<ISuggestionApplier, BlankApplier>();
            services.AddSingleton<IAttributeSource, MaterialAttributeSource>();
            services.AddSingleton<IAttributeSource, SourceDataAttributeSource>();
            return services;
        }
    }
}

namespace ZiTech.App.Views.SourceData
{
    /// <summary>Строки атрибутов материала и сведений о ДСЕ. Каждая правка — одна команда с пересчётом заготовки.</summary>
    internal static class SourceRows
    {
        public static AttributeGroup MaterialGroup(DocumentViewModel doc, MaterialRow row, string title, IStandardCatalog? standard)
        {
            void Edit(Action<MaterialRow> change)
            {
                if (BlankAuto.Edit(standard, row, doc.Process.Source.Part, change) is { } command) doc.Execute(command);
            }

            AttributeRow Text(string key, string label, Func<string?> get, Action<MaterialRow, string> set, bool catalog = false, string? unit = null, bool required = false) =>
                new(key, label, get, v => Edit(r => set(r, (v ?? "").Trim())), unit, catalog, row) { Required = required };

            AttributeRow Number(string key, string label, Func<double?> get, Action<MaterialRow, double?> set, string? unit = null) =>
                new(key, label, () => Numbers.Format(get()), v =>
                {
                    if (Numbers.TryParse(v, out var n)) Edit(r => set(r, n));
                }, unit, false, row);

            AttributeRow Calculated(string key, string label, Func<double?> get, string? unit = null) =>
                new(key, label, () => Numbers.Format(get()), null, unit, false, row);

            return new(title,
            [
                Text(FieldKeys.MaterialName, "Основной материал", () => row.Name, (r, v) => r.Name = v, true),
                Text(FieldKeys.MaterialGrade, "Марка", () => row.Grade, (r, v) => r.Grade = v, true, required: true),
                Text(FieldKeys.MaterialStandard, "ГОСТ или ТУ", () => row.Standard, (r, v) => r.Standard = v, true),
                Text(FieldKeys.MaterialHardness, "Твёрдость", () => row.Hardness, (r, v) => r.Hardness = v, true),
                Text(FieldKeys.MaterialKd, "КД", () => row.Kd, (r, v) => r.Kd = v),
                Text(FieldKeys.MaterialUnit, "ЕН (единица нормирования)", () => row.Unit, (r, v) => r.Unit = v),
                Number("material.density", "Плотность", () => row.Density, (r, v) => r.Density = v is { } d ? BlankCalculator.DensityKgPerM3(d) : null, "кг/м³"),
                Text("blank.shape", "Вид заготовки", () => ShapeTitle(row.Shape), (r, v) => r.Shape = ParseShape(v, r.Shape)),
                Text(FieldKeys.BlankStandard, "Стандарт сортамента", () => row.BlankStandard, (r, v) => r.BlankStandard = v.Length > 0 ? v : null, true),
                Text(FieldKeys.BlankCode, "Код заготовки", () => row.BlankCode, (r, v) => r.BlankCode = v, true),
                Text(FieldKeys.BlankSize, "Размер заготовки", () => row.BlankSize, (r, v) => r.BlankSize = v, true, "мм"),
                Number("blank.pipeWall", "Стенка трубы", () => row.PipeWall, (r, v) => r.PipeWall = v, "мм"),
                Number(FieldKeys.BlankLength, "Длина заготовки (пусто - расчёт)", () => row.BlankLength, (r, v) => r.BlankLength = v, "мм"),
                Number("blank.mass", "Масса заготовки", () => row.BlankMass, (r, v) => r.BlankMass = v, "кг"),
                Calculated("material.rate", "Норма расхода", () => row.Rate, "кг"),
                // Пустой КИМ при посчитанной норме — подсказка «впишите массу детали» прямо в строке КИМ.
                new("material.kim", "КИМ", () => BlankAdvisor.KimNote(row, doc.Process.Source.Part) ?? Numbers.Format(row.Kim), null, null, false, row),
                new("blank.line", "Заготовка в картах", () => BlankAdvisor.BlankLine(row), null, Target: row),
            ]);
        }

        public static AttributeGroup PartGroup(DocumentViewModel doc)
        {
            var part = doc.Process.Source.Part;

            void Edit(Action<PartInfo> change)
            {
                if (CalcOps.EditPart(doc.Process, change) is { } command) doc.Execute(command);
            }

            AttributeRow Text(string key, string label, Func<string> get, Action<PartInfo, string> set) =>
                new(key, label, get, v => Edit(p => set(p, (v ?? "").Trim())), Target: part);

            AttributeRow Number(string key, string label, Func<double?> get, Action<PartInfo, double?> set, string unit) =>
                new(key, label, () => Numbers.Format(get()), v =>
                {
                    if (Numbers.TryParse(v, out var n)) Edit(p => set(p, n));
                }, unit, Target: part);

            return new("ДСЕ",
            [
                Text(FieldKeys.PartName, "Наименование", () => part.Name, (p, v) => p.Name = v),
                Text(FieldKeys.PartDesignation, "Обозначение", () => part.Designation, (p, v) => p.Designation = v),
                Number("part.volume", "Объём ДСЕ", () => part.Volume, (p, v) => p.Volume = v, "м³"),
                Number(FieldKeys.PartMass, "Масса детали", () => part.Mass, (p, v) => p.Mass = v, "кг"),
                Number(FieldKeys.PartLength, "Длина", () => part.Length, (p, v) => p.Length = v, "мм"),
                Number(FieldKeys.PartHeight, "Высота (диаметр)", () => part.Height, (p, v) => p.Height = v, "мм"),
                Number(FieldKeys.PartWidth, "Ширина", () => part.Width, (p, v) => p.Width = v, "мм"),
            ]);
        }

        public static string ShapeTitle(BlankShape shape) => BlankShapeOption.All.First(o => o.Shape == shape).Title;

        /// <summary>Вид заготовки по названию из списка (без учёта регистра) или по короткому («Круг»); непонятное — прежний.</summary>
        public static BlankShape ParseShape(string text, BlankShape current)
        {
            var t = text.Trim();
            if (t.Length == 0 || t == "—") return BlankShape.None;
            foreach (var o in BlankShapeOption.All)
                if (string.Equals(o.Title, t, StringComparison.CurrentCultureIgnoreCase) ||
                    (o.Shape != BlankShape.None && string.Equals(BlankAdvisor.Title(o.Shape), t, StringComparison.CurrentCultureIgnoreCase)))
                    return o.Shape;
            return current;
        }
    }

    /// <summary>Атрибуты выбранного узла «Материал»: марка, стандарт, заготовка, масса, норма, КИМ.</summary>
    public sealed class MaterialAttributeSource(IStandardCatalog? standard = null) : IAttributeSource
    {
        public bool AppliesTo(object? target) => target is MaterialRow;

        public IReadOnlyList<AttributeGroup> Build(EditorContext ctx) =>
            [SourceRows.MaterialGroup(ctx.Document, (MaterialRow)ctx.Target, "Материал и заготовка", standard)];
    }

    /// <summary>«Исходные данные» ТП: сведения о ДСЕ и каждый материал с заготовкой.</summary>
    public sealed class SourceDataAttributeSource(IStandardCatalog? standard = null) : IAttributeSource
    {
        public bool AppliesTo(object? target) => target is TechProcess;

        public IReadOnlyList<AttributeGroup> Build(EditorContext ctx)
        {
            var doc = ctx.Document;
            var groups = new List<AttributeGroup> { SourceRows.PartGroup(doc) };
            var materials = doc.Process.Source.Materials;
            for (var i = 0; i < materials.Count; i++)
                groups.Add(SourceRows.MaterialGroup(doc, materials[i], materials.Count == 1 ? "Материал и заготовка" : $"Материал и заготовка {i + 1}", standard));
            return groups;
        }
    }
}
