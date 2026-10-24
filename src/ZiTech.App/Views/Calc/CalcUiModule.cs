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
/// для карточек оборудования, профессии и оснащения, автодополнение наименования операции, итоговое Тшт в строке состояния.
/// </summary>
public static class CalcUiModule
{
    public static IServiceCollection AddCalcUi(this IServiceCollection services)
    {
        services.AddSingleton<IResourceCatalogPicker, ResourceCatalogPicker>();
        services.AddSingleton<IEditorTabProvider, ModesTabProvider>();
        services.AddSingleton<IEditorTabProvider, NormTabProvider>();
        services.AddSingleton<IEditorTabProvider, SourceDataTabProvider>();
        services.AddSingleton<IEditorTabProvider, OperationInfoCatalogTabProvider>();
        services.AddSingleton<IRibbonContributor, CalcRibbon>();
        services.AddSingleton<IStatusBarItemProvider, NormTotalStatusItem>();
        return services;
    }
}

/// <summary>
/// «Информация об операции» с подсказками из справочника операций в поле «Операция» (F2 — окно выбора, код операции
/// подставляется). Заменяет вкладку навигатора с тем же Id, строя её же редактор.
/// </summary>
internal sealed class OperationInfoCatalogTabProvider(IEnumerable<IResourceCatalogPicker> pickers, ICatalogSuggest suggest,
    IEnumerable<ICatalogPicker> catalogs) : IEditorTabProvider
{
    // Тот же редактор, что у навигатора, — со справочником: «…» у наименования и подсказки в карточках ресурсов.
    private readonly OperationEditorTabProvider _inner = new(pickers, [suggest], catalogs);

    public string Id => _inner.Id;
    public string Title => _inner.Title;
    public int Order => _inner.Order;
    public bool AppliesTo(object target) => _inner.AppliesTo(target);

    public FrameworkElement Create(EditorContext context)
    {
        var view = _inner.Create(context);
        if (view is OperationEditor editor && context.Target is Operation op && !context.Document.IsReadOnly)
        {
            suggest.Attach(editor.NameBox, CatalogKind.Operation,
                () => context.Document.Process.Operations().Select(o => o.Name),
                item =>
                {
                    if (item.Code.Length > 0 && item.Code != op.Code)
                        context.Document.Execute(ProcessOps.SetProperty(op, nameof(Operation.Code), item.Code));
                });
        }
        return view;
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
