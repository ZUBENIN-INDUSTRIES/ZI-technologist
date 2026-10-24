using ZiTech.Core.Editing;
using ZiTech.Core.Model;

namespace ZiTech.Kompas;

/// <summary>Одно поле ТП, которое заменится данными КОМПАС (для предпросмотра).</summary>
public sealed record KompasFieldChange(string Field, string OldValue, string NewValue);

/// <summary>Что заменится и команда, которая это сделает (одна строка в истории отмены).</summary>
public sealed record KompasImportPlan(KompasDocInfo Source, IReadOnlyList<KompasFieldChange> Changes, IEditCommand Command)
{
    public bool HasChanges => Changes.Count > 0;
}

/// <summary>
/// Сопоставление данных КОМПАС с полями ТП: обозначение и наименование → Информация о ТП и ДСЕ,
/// масса → ДСЕ, материал → первая строка материалов (нет строк — добавляется), файл → ссылка в «Модели»/«Чертежи».
/// Пустые значения из КОМПАС ничего не затирают.
/// </summary>
public static class KompasImport
{
    private static readonly System.Globalization.CultureInfo Ru = System.Globalization.CultureInfo.GetCultureInfo("ru-RU");

    public static KompasImportPlan Plan(TechProcess process, KompasDocInfo info)
    {
        var changes = new List<KompasFieldChange>();
        var steps = new List<(Action Do, Action Undo)>();

        void Text(string field, string? value, Func<string> get, Action<string> set)
        {
            var v = KompasText.Clean(value);
            var old = get();
            if (v.Length == 0 || v == old) return;
            changes.Add(new KompasFieldChange(field, old, v));
            steps.Add((() => set(v), () => set(old)));
        }

        var info0 = process.Info;
        var part = process.Source.Part;
        Text("Изделие: обозначение", info.Designation, () => info0.ProductDesignation, v => info0.ProductDesignation = v);
        Text("Изделие: наименование", info.Name, () => info0.ProductName, v => info0.ProductName = v);
        Text("ДСЕ: обозначение", info.Designation, () => part.Designation, v => part.Designation = v);
        Text("ДСЕ: наименование", info.Name, () => part.Name, v => part.Name = v);

        if (info.MassKg is double mass && mass > 0 && part.Mass != mass)
        {
            var old = part.Mass;
            changes.Add(new KompasFieldChange("ДСЕ: масса, кг", old?.ToString("0.###", Ru) ?? "", mass.ToString("0.###", Ru)));
            steps.Add((() => part.Mass = mass, () => part.Mass = old));
        }

        AddMaterial(process, info, changes, steps);
        AddFileLink(process, info, changes, steps);
        return new KompasImportPlan(info, changes, new ImportCommand(steps));
    }

    private static string MaterialText(string name, string grade, string standard) =>
        string.Join(" ", new[] { name, grade, standard }.Where(s => !string.IsNullOrWhiteSpace(s)));

    private static void AddMaterial(TechProcess process, KompasDocInfo info, List<KompasFieldChange> changes, List<(Action, Action)> steps)
    {
        var m = KompasText.ParseMaterial(info.Material);
        if (m.Name.Length == 0 && m.Grade.Length == 0) return;
        var materials = process.Source.Materials;
        var text = MaterialText(m.Name, m.Grade, m.Standard);

        if (materials.Count == 0)
        {
            var row = new MaterialRow { Name = m.Name, Grade = m.Grade, Standard = m.Standard, BlankSize = m.Profile };
            changes.Add(new KompasFieldChange("Материал", "", text));
            steps.Add((() => materials.Insert(0, row), () => materials.Remove(row)));
            return;
        }

        var r = materials[0];
        var oldText = MaterialText(r.Name, r.Grade, r.Standard);
        if (oldText == text) return;
        var (oName, oGrade, oStd) = (r.Name, r.Grade, r.Standard);
        changes.Add(new KompasFieldChange("Материал", oldText, text));
        steps.Add((() => (r.Name, r.Grade, r.Standard) = (m.Name, m.Grade, m.Standard),
                   () => (r.Name, r.Grade, r.Standard) = (oName, oGrade, oStd)));
    }

    private static void AddFileLink(TechProcess process, KompasDocInfo info, List<KompasFieldChange> changes, List<(Action, Action)> steps)
    {
        if (string.IsNullOrWhiteSpace(info.Path)) return;
        var ext = Path.GetExtension(info.Path).ToLowerInvariant();
        var (field, list) = ext switch
        {
            ".m3d" or ".a3d" => ("Модель", process.Source.Models),
            ".cdw" => ("Чертёж", process.Source.Drawings),
            _ => ("", null as List<Attachment>),
        };
        if (list is null || list.Any(a => KompasText.SamePath(a.OriginalPath, info.Path))) return;
        var name = Path.GetFileName(info.Path);
        var link = new Attachment { Title = name, FileName = "", OriginalPath = info.Path };
        changes.Add(new KompasFieldChange(field, "", name));
        steps.Add((() => list.Add(link), () => list.Remove(link)));
    }

    private sealed class ImportCommand(List<(Action Do, Action Undo)> steps) : IEditCommand
    {
        public string Title => "Данные из КОМПАС";
        public void Do(TechProcess p) { foreach (var s in steps) s.Do(); }
        public void Undo(TechProcess p) { for (var i = steps.Count - 1; i >= 0; i--) steps[i].Undo(); }
    }
}
