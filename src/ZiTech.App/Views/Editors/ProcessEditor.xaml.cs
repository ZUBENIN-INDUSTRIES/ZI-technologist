using System.Windows;
using System.Windows.Controls;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.Core.Model;

namespace ZiTech.App.Views.Editors;

/// <summary>Корень ТП: «Информация о ТП» и «Стадия проектирования» (литеры).</summary>
public partial class ProcessEditor : UserControl
{
    public ProcessEditor() => InitializeComponent();
}

/// <summary>Заменяет встроенную вкладку «Информация о ТП» (тот же Id «process.info»).</summary>
public sealed class ProcessEditorTabProvider : IEditorTabProvider
{
    public string Id => "process.info";
    public string Title => "Информация о ТП";
    public int Order => 0;
    public bool AppliesTo(object target) => target is TechProcess;

    public FrameworkElement Create(EditorContext context) =>
        new ProcessEditor { DataContext = new ProcessEditorViewModel(context.Document) };
}

/// <summary>Поля «Информации о ТП»; каждая правка — отменяемая команда.</summary>
public sealed class ProcessEditorViewModel(DocumentViewModel doc) : EditorViewModelBase(doc)
{
    private ProcessInfo Info => Doc.Process.Info;

    public string ProductDesignation { get => Info.ProductDesignation; set => SetText(Info, nameof(ProcessInfo.ProductDesignation), value); }
    public string ProductName { get => Info.ProductName; set => SetText(Info, nameof(ProcessInfo.ProductName), value); }
    public string DocumentDesignation { get => Info.DocumentDesignation; set => SetText(Info, nameof(ProcessInfo.DocumentDesignation), value); }
    public string Organization { get => Info.Organization; set => SetText(Info, nameof(ProcessInfo.Organization), value); }
    public string Note { get => Info.Note; set => Set(Info, nameof(ProcessInfo.Note), (value ?? "").TrimEnd()); }

    public string Letter1 { get => Letter(0); set => SetLetter(0, value); }
    public string Letter2 { get => Letter(1); set => SetLetter(1, value); }
    public string Letter3 { get => Letter(2); set => SetLetter(2, value); }

    private string Letter(int i) => i < Info.Letters.Length ? Info.Letters[i] : "";

    private void SetLetter(int i, string? value)
    {
        var v = (value ?? "").Trim();
        if (Letter(i) == v) return;
        var next = new string[3];
        for (var k = 0; k < 3; k++) next[k] = Letter(k);
        next[i] = v;
        Set(Info, nameof(ProcessInfo.Letters), next);
    }
}
