using ZiTech.App.Views.Navigator;
using ZiTech.Core.Model;

namespace ZiTech.App.Shell;

/// <summary>Звено строки пути над вкладками редактора: подпись и объект, который выбирается щелчком.</summary>
public sealed record PathSegment(string Label, object Target);

/// <summary>Строка пути выбранного объекта: <c>ТП › 010 Токарная › 1. Переход › Резец</c>.</summary>
public static class ObjectPath
{
    public const string RootLabel = "ТП";

    public static IReadOnlyList<PathSegment> For(TechProcess process, object? selected)
    {
        var path = new List<PathSegment> { new(RootLabel, process) };
        switch (selected)
        {
            case ProcessNode node:
                path.AddRange(Chain(process, node));
                break;
            case MaterialRow m when process.Source.Materials.Contains(m):
                path.Add(new("Исходные данные", process));
                path.Add(new(NavigatorTree.ResourceLabel(m), m));
                break;
            case Equipment or Worker or Tooling:
                if (OwnerOf(process, selected) is { } owner) path.AddRange(Chain(process, owner));
                path.Add(new(NavigatorTree.ResourceLabel(selected), selected));
                break;
        }
        return path;
    }

    /// <summary>Операция или переход, в котором лежит ресурс; null — не найден.</summary>
    public static ProcessNode? OwnerOf(TechProcess process, object resource)
    {
        foreach (var op in process.Operations())
        {
            if (op.Equipment.Any(x => ReferenceEquals(x, resource)) || op.Workers.Any(x => ReferenceEquals(x, resource))
                || op.Tooling.Any(x => ReferenceEquals(x, resource))) return op;
            foreach (var st in op.Children.OfType<Step>())
                if (st.Tooling.Any(x => ReferenceEquals(x, resource))) return st;
        }
        return null;
    }

    private static IEnumerable<PathSegment> Chain(TechProcess process, ProcessNode node)
    {
        var chain = new List<ProcessNode>();
        for (ProcessNode? n = node; n is not null; n = process.Locate(n.Id) is { Parent: ProcessNode parent } ? parent : null)
            chain.Insert(0, n);
        return chain.Select(n => new PathSegment(NavigatorTree.Label(n), n));
    }
}
