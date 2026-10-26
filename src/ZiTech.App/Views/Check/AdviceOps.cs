using ZiTech.App.ViewModels;
using ZiTech.Catalogs;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Core.Ops;

namespace ZiTech.App.Views.Check;

/// <summary>
/// Действия над советами «после этой операции обычно следует…»: собрать операцию по совету, вставить её следом
/// за нужной одной командой, скрыть совет в этом ТП. Все правки — через <see cref="DocumentViewModel.Execute"/>.
/// </summary>
public static class AdviceOps
{
    /// <summary>Новая операция по совету: название, код и типовая профессия из стандартного справочника (если он есть).</summary>
    public static Operation NewOperation(NextOperationHint hint, IStandardCatalog? standard)
    {
        var op = new Operation { Name = hint.Name, Code = hint.Code ?? "" };
        if (standard is null) return op;

        var item = FindOperation(hint, standard);
        if (item is null) return op;
        if (op.Code.Length == 0) op.Code = item.Code;

        var professionCode = (item.Fields.GetValueOrDefault("ProfessionCodes") ?? "")
            .Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        if (professionCode is null) return op;
        var profession = standard.Search(CatalogKind.Profession, professionCode, 20)
            .FirstOrDefault(p => string.Equals(p.Code.Trim(), professionCode, StringComparison.Ordinal));
        op.Workers.Add(new Worker { ProfessionCode = professionCode, Profession = profession?.Name ?? "" });
        return op;
    }

    private static CatalogItem? FindOperation(NextOperationHint hint, IStandardCatalog standard)
    {
        var found = standard.Search(CatalogKind.Operation, hint.Name, 50);
        var name = CatalogText.Normalize(hint.Name);
        return found.FirstOrDefault(i => CatalogText.Normalize(i.Name) == name)
               ?? (hint.Code is { Length: > 0 } code ? found.FirstOrDefault(i => i.Code.Trim() == code) : null)
               ?? found.FirstOrDefault(i => CatalogText.Normalize(i.Name).StartsWith(name, StringComparison.Ordinal));
    }

    /// <summary>
    /// «Добавить»: операция по совету встаёт сразу после операции <paramref name="afterOperationId"/> одной командой
    /// (undo убирает её) и выбирается в дереве. false — операции уже нет или правка не выполнена.
    /// </summary>
    public static bool Insert(DocumentViewModel doc, Guid afterOperationId, NextOperationHint hint, IStandardCatalog? standard)
    {
        if (doc.Process.Find(afterOperationId) is not Operation after) return false;
        var at = NodePlacement.ForAdd(doc.Process, after.Id, NodeKind.Operation);
        if (at is null) return false;
        var cmd = ProcessOps.AddOperation(NewOperation(hint, standard), at.Value.Index);
        if (!doc.Execute(cmd)) return false;
        doc.SelectedObject = cmd.Inserted[0];
        return true;
    }

    /// <summary>«Не советовать»: ключ совета попадает в <see cref="TechProcess.DismissedAdvice"/> командой (отменяемо, ТП «грязный»).</summary>
    public static bool Dismiss(DocumentViewModel doc, ProcessAdvice advice)
    {
        if (doc.Process.DismissedAdvice.Contains(advice.Key)) return false;
        var list = new List<string>(doc.Process.DismissedAdvice) { advice.Key };
        return doc.Execute(ProcessOps.Composite("Не советовать", ProcessOps.SetProperty(doc.Process, nameof(TechProcess.DismissedAdvice), list)));
    }
}
