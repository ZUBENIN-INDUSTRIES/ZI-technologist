using System.Windows.Input;
using Wpf.Ui.Controls;
using ZiTech.App.Shell;

namespace ZiTech.App.Views.Search;

/// <summary>Одно окно поиска на программу: следует за активным документом.</summary>
public sealed class SearchController
{
    private readonly IShell _shell;
    private SearchWindow? _window;
    private readonly SearchViewModel _vm = new();

    public SearchController(IShell shell)
    {
        _shell = shell;
        _shell.ActiveDocumentChanged += (_, _) => _vm.Document = _shell.ActiveDocument;
    }

    public SearchViewModel ViewModel => _vm;

    public bool CanShow => _shell.ActiveDocument is not null;

    /// <summary>Открыть окно (Ctrl+F — курсор в «Найти», Ctrl+H — в «Заменить на»).</summary>
    public void Show(bool replaceMode)
    {
        if (_shell.ActiveDocument is null) return;
        _vm.Document = _shell.ActiveDocument;
        if (_window is null)
        {
            _window = new SearchWindow(_vm);
            if (System.Windows.Application.Current?.MainWindow is { IsVisible: true } owner)
            {
                _window.Owner = owner;
                owner.Closing += (_, _) => _window.AllowClose = true;
            }
        }
        _window.Activate(replaceMode);
    }
}

/// <summary>«Техпроцесс → Поиск»: «Найти» (Ctrl+F) и «Заменить» (Ctrl+H).</summary>
internal sealed class SearchRibbon(SearchController search) : IRibbonContributor
{
    public IEnumerable<RibbonItem> GetItems()
    {
        yield return new RibbonItem(RibbonTabs.Process, "Поиск", "Найти", SymbolRegular.Search24,
            new ShellCommand(() => search.Show(replaceMode: false), () => search.CanShow))
        {
            Id = "search.find", Order = 40, Large = false, ToolTip = "Найти в текстах переходов и полях ресурсов", Gesture = new KeyGesture(Key.F, ModifierKeys.Control),
        };
        yield return new RibbonItem(RibbonTabs.Process, "Поиск", "Заменить", SymbolRegular.TextEditStyle24,
            new ShellCommand(() => search.Show(replaceMode: true), () => search.CanShow))
        {
            Id = "search.replace", Order = 41, Large = false, ToolTip = "Заменить во всём ТП одной отменяемой командой", Gesture = new KeyGesture(Key.H, ModifierKeys.Control),
        };
    }
}
