using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.Views.Kompas;
using ZiTech.App.Views.Sketches;
using ZiTech.Core.Model;
using ZiTech.Kompas;

// Пространство имён ZiTech.App — чтобы App.ConfigureServices вызывал AddSketches() без правки блока using.
namespace ZiTech.App;

/// <summary>Эскизы операций: вкладка «Эскизы» у операции, «Эскизы» (эскизы операции) у перехода и вкладка «Эскиз» правой панели.</summary>
public static class SketchesModule
{
    public static IServiceCollection AddSketches(this IServiceCollection services)
    {
        services.AddSingleton<ISketchPlatform, SketchPlatform>();
        services.AddSingleton<IEditorTabProvider, OperationSketchesTabProvider>();
        services.AddSingleton<IEditorTabProvider, StepSketchesTabProvider>();
        services.AddSingleton<IRightPanelProvider, SketchPanelProvider>();
        return services;
    }
}

/// <summary>Вкладка «Эскизы» операции.</summary>
internal sealed class OperationSketchesTabProvider(ISketchPlatform platform, IKompasBridge kompas, DrawingLinks? links = null) : IEditorTabProvider
{
    public string Id => "operation.sketches";
    public string Title => "Эскизы";
    public int Order => 40;
    public bool AppliesTo(object target) => target is Operation;

    public FrameworkElement Create(EditorContext c) => SketchesTab.Create(c, (Operation)c.Target, platform, kompas, links);
}

/// <summary>У перехода — те же эскизы его операции.</summary>
internal sealed class StepSketchesTabProvider(ISketchPlatform platform, IKompasBridge kompas, DrawingLinks? links = null) : IEditorTabProvider
{
    public string Id => "step.sketches";
    public string Title => "Эскизы";
    public int Order => 40;
    public bool AppliesTo(object target) => target is Step;

    public FrameworkElement Create(EditorContext c)
    {
        var step = (Step)c.Target;
        var op = SketchesTab.ParentOperation(c.Document.Process, step);
        if (op is null)
            return new System.Windows.Controls.TextBlock { Text = "Операция перехода не найдена.", Margin = new Thickness(0, 12, 0, 0) };
        return SketchesTab.Create(c, op, platform, kompas, links);
    }
}

internal static class SketchesTab
{
    public static FrameworkElement Create(EditorContext c, Operation op, ISketchPlatform platform, IKompasBridge kompas, DrawingLinks? links = null)
    {
        var vm = new SketchesViewModel(c.Document, op, c.Shell.Dialogs, platform, kompas, c.Shell.Log, links: links);
        return new SketchesView(vm);
    }

    /// <summary>Операция, в которой лежит переход (на любой глубине).</summary>
    public static Operation? ParentOperation(TechProcess p, Step step) =>
        p.Operations().FirstOrDefault(o => Contains(o.Children, step));

    private static bool Contains(IEnumerable<ProcessNode> nodes, ProcessNode target) =>
        nodes.Any(n => n == target || (n is Step s && Contains(s.Children, target)));
}
