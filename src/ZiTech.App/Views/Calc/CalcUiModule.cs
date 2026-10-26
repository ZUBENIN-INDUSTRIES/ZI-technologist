using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Calc;
using ZiTech.App.Views.Catalogs;
using ZiTech.App.Views.Editors;
using ZiTech.App.Views.SourceData;
using ZiTech.Catalogs;
using ZiTech.Core.Calc;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;

// Пространство имён ZiTech.App — чтобы App.ConfigureServices вызывал AddCalcUi() без правки блока using.
namespace ZiTech.App;

/// <summary>
/// Расчёты и исходные данные: вкладки «Режимы», «Трудовое нормирование», «Исходные данные», выбор из справочников
/// для ресурсов операции, итоговое Тшт в строке состояния.
/// </summary>
public static class CalcUiModule
{
    public static IServiceCollection AddCalcUi(this IServiceCollection services)
    {
        services.AddSingleton<IResourceCatalogPicker, ResourceCatalogPicker>();
        services.AddSingleton<IEditorTabProvider, ModesTabProvider>();
        services.AddSingleton<IEditorTabProvider, NormTabProvider>();
        services.AddSingleton<IEditorTabProvider, SourceDataTabProvider>();
        services.AddSingleton<IRibbonContributor, CalcRibbon>();
        services.AddSingleton<IStatusBarItemProvider, NormTotalStatusItem>();
        return services;
    }
}

/// <summary>Строка состояния: «Тшт по ТП: … мин» — сумма норм штучного времени операций активного документа.</summary>
internal sealed class NormTotalStatusItem : IStatusBarItemProvider
{
    public string Id => "norm.total";
    public int Order => 30;

    public FrameworkElement Create(IShell shell)
    {
        var text = new TextBlock();
        if (Application.Current?.TryFindResource("ZsStatusText") is Style st) text.Style = st;
        DocumentViewModel? tracked = null;

        void Update()
        {
            if (shell.ActiveDocument is not { } doc) { text.Visibility = Visibility.Collapsed; return; }
            var total = NormCalculator.Total(doc.Process);
            text.Visibility = Visibility.Visible;
            text.Text = $"Тшт по ТП: {TotalText(total.Tsht)} мин";
            text.ToolTip = $"Сумма Тшт операций. Тшт.к по ТП: {TotalText(total.Tshtk)} мин";
        }

        void OnDocChanged(object? s, EventArgs e) => text.Dispatcher.BeginInvoke(Update);
        void OnActiveChanged(object? s, EventArgs e)
        {
            if (tracked is not null) tracked.Changed -= OnDocChanged;
            tracked = shell.ActiveDocument;
            if (tracked is not null) tracked.Changed += OnDocChanged;
            Update();
        }

        shell.ActiveDocumentChanged += OnActiveChanged;
        OnActiveChanged(null, EventArgs.Empty);
        return text;
    }

    /// <summary>Число для строки состояния: до тысячных, без лишних нулей.</summary>
    internal static string TotalText(double v) => ZiTech.App.Views.Editors.Numbers.Format(Math.Round(v, 3)) is { Length: > 0 } s ? s : "0";
}
