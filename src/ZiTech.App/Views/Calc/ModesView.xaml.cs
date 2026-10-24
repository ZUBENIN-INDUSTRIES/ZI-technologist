using System.Windows;
using System.Windows.Controls;
using ZiTech.App.Shell;
using ZiTech.Core.Model;

namespace ZiTech.App.Views.Calc;

/// <summary>Вкладка «Режимы» перехода (DataContext — <see cref="ModesViewModel"/>).</summary>
public partial class ModesView : UserControl
{
    public ModesView() => InitializeComponent();
}

/// <summary>Вкладка «Режимы» перехода: вид обработки, параметры резания, строка режима, То/Тв.</summary>
public sealed class ModesTabProvider : IEditorTabProvider
{
    public string Id => "step.modes";
    public string Title => "Режимы";
    public int Order => 30;
    public bool AppliesTo(object target) => target is Step;

    public FrameworkElement Create(EditorContext context) =>
        new ModesView { DataContext = new ModesViewModel(context.Document, (Step)context.Target) };
}
