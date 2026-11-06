using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Wpf.Ui.Controls;
using ZiTech.App.UI.Hints;
using ZiTech.App.Shell;
using ZiTech.App.UI.Effects;
using ZiTech.App.ViewModels;
using ZiTech.Storage;
using Button = System.Windows.Controls.Button;
using TextBlock = System.Windows.Controls.TextBlock;

namespace ZiTech.App.Views.Documents;

/// <summary>Правая панель «Предпросмотр»: лист карты, листание, масштаб, подсветка выбранной операции.</summary>
public sealed class PreviewView : Grid, IDisposable
{
    private readonly PreviewViewModel _vm;
    private readonly PageVisual _page = new();
    private readonly ScrollViewer _scroll;
    private readonly TextBlock _pageText = new() { MinWidth = 52, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _zoomText = new() { MinWidth = 44, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _status = new() { Margin = new Thickness(0, 6, 0, 0) };
    private readonly Button _prev, _next;
    private readonly Button _highlight;
    private readonly PreviewHub? _hub;

    public PreviewView(PreviewViewModel vm, AppSettings settings, PreviewHub? hub = null)
    {
        _vm = vm;
        _hub = hub;
        Focusable = true;
        _page.FontFamilyName = ZiTech.Documents.CardFonts.Choose(settings.CardFont).Family;
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // ── Панель инструментов ──
        var bar = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        _prev = Tool(SymbolRegular.ChevronLeft20, "preview.prev", "PageUp", () => _vm.Prev());
        _next = Tool(SymbolRegular.ChevronRight20, "preview.next", "PageDown", () => _vm.Next());
        bar.Children.Add(_prev);
        bar.Children.Add(_pageText);
        bar.Children.Add(_next);
        bar.Children.Add(Separator());
        bar.Children.Add(Tool(SymbolRegular.Subtract20, "preview.zoomOut", "Ctrl+колесо", () => ZoomBy(1 / 1.25)));
        bar.Children.Add(_zoomText);
        bar.Children.Add(Tool(SymbolRegular.Add20, "preview.zoomIn", "Ctrl+колесо", () => ZoomBy(1.25)));
        bar.Children.Add(Tool(SymbolRegular.ArrowAutofitWidth20, "preview.fitWidth", null, () => { _vm.Fit = ZoomFit.Width; ApplyFit(); }));
        bar.Children.Add(Tool(SymbolRegular.PageFit20, "preview.fitPage", null, () => { _vm.Fit = ZoomFit.Page; ApplyFit(); }));
        bar.Children.Add(Separator());
        _highlight = Tool(SymbolRegular.Highlight20, "preview.highlight", "F5",
            () => _vm.Highlight = !_vm.Highlight);
        bar.Children.Add(_highlight);
        bar.Children.Add(Tool(SymbolRegular.ArrowSync20, "preview.refresh", "F5", () => RefreshNow()));
        Children.Add(bar);

        // ── Лист ──
        var sheet = new Border
        {
            Child = _page,
            Background = Brushes.White,
            Margin = new Thickness(12),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            Effect = new DropShadowEffect { BlurRadius = 12, ShadowDepth = 2, Opacity = 0.5 },
        };
        _scroll = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = sheet,
        };
        _scroll.SetResourceReference(Control.BackgroundProperty, "Zs.Window");
        SetRow(_scroll, 1);
        Children.Add(_scroll);

        _status.Style = (Style)Application.Current.FindResource("MutedText");
        SetRow(_status, 2);
        Children.Add(_status);

        _vm.PagesChanged += (_, _) => Dispatcher.BeginInvoke(Sync);
        _vm.ViewChanged += (_, _) => Dispatcher.BeginInvoke(Sync);
        _vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(PreviewViewModel.Status) or "")
                Dispatcher.BeginInvoke(() => _status.Text = _vm.Status);
        };
        _scroll.SizeChanged += (_, _) => ApplyFit();
        PreviewMouseWheel += OnWheel;
        PreviewKeyDown += OnKey;
        MouseDown += (_, _) => Focus();
        Sync();
    }

    private Button Tool(SymbolRegular icon, string hintKey, string? shortcut, Action click)
    {
        var b = new Button
        {
            Style = (Style)Application.Current.FindResource("ZsIconButton"),
            Content = new SymbolIcon { Symbol = icon, FontSize = 16 },
        };
        Hint.SetKey(b, hintKey);
        Hint.SetShortcut(b, shortcut);
        b.Click += (_, _) => click();
        return b;
    }

    private static Border Separator() => new Border
    {
        Width = 1,
        Margin = new Thickness(6, 4, 6, 4),
    }.Themed(Border.BackgroundProperty, "Zs.Border");

    private void RefreshNow()
    {
        _vm.Refresh(immediately: true);
        _vm.ShowSelection();
    }

    private void ZoomBy(double factor)
    {
        _vm.Fit = ZoomFit.Manual;
        _vm.Zoom *= factor;
    }

    private void ApplyFit()
    {
        if (_vm.Fit == ZoomFit.Manual || _vm.CurrentPage is not { } p) return;
        // Размер берём по ActualWidth/Height, а не по области просмотра: появление полос прокрутки не должно менять масштаб.
        var w = _scroll.ActualWidth - 24 - 24;
        var h = _scroll.ActualHeight - 24 - 24;
        if (w < 60 || h < 60) return;
        var size = PageVisual.SizeOf(p);
        var z = w / size.Width;
        if (_vm.Fit == ZoomFit.Page) z = Math.Min(z, h / size.Height);
        if (Math.Abs(z / _vm.Zoom - 1) > 0.005) _vm.Zoom = z;
    }

    private void Sync()
    {
        _page.Page = _vm.CurrentPage;
        _page.HighlightIds = _vm.HighlightIds;
        _page.Zoom = _vm.Zoom;
        _pageText.Text = _vm.PageText;
        _zoomText.Text = _vm.ZoomText;
        _prev.IsEnabled = _vm.CanPrev;
        _next.IsEnabled = _vm.CanNext;
        _status.Text = _vm.Status;
        if (_vm.Highlight) _highlight.SetResourceReference(Control.BackgroundProperty, "Zs.AccentSelection");
        else _highlight.Background = Brushes.Transparent;
        ApplyFit();
    }

    private void OnWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.Control) return;
        ZoomBy(e.Delta > 0 ? 1.1 : 1 / 1.1);
        e.Handled = true;
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.F5: RefreshNow(); break;
            case Key.PageDown: _vm.Next(); break;
            case Key.PageUp: _vm.Prev(); break;
            default: return;
        }
        e.Handled = true;
    }

    public void Dispose()
    {
        _hub?.Unregister(_vm);
        _vm.Dispose();
    }
}

/// <summary>Вкладка «Документация» правой панели — предпросмотр карт (Id <c>documents.preview</c>).</summary>
public sealed class PreviewPanelProvider(AppSettings settings, PreviewHub? hub = null) : IRightPanelProvider
{
    public const string PanelId = "documents.preview";
    public string Id => PanelId;
    public string Title => "Документация";
    public int Order => 10;

    public FrameworkElement Create(PanelContext context)
    {
        var vm = new PreviewViewModel(context.Document, settings);
        hub?.Register(vm);
        return new PreviewView(vm, settings, hub);
    }
}

/// <summary>
/// Вкладка редактора «Предпросмотр карт» (Id <c>documents.preview.tab</c>, последняя): лист карты, где находится выбранный
/// объект, с подсветкой его строк. Один вид на документ — не пересоздаётся при смене выбранного объекта.
/// </summary>
public sealed class PreviewTabProvider(AppSettings settings, PreviewHub? hub = null) : IEditorTabProvider, IPersistentEditorTab
{
    public const string TabId = "documents.preview.tab";
    public const string TabTitle = "Предпросмотр карт";
    public string Id => TabId;
    public string Title => TabTitle;
    public int Order => 1000;
    public bool AppliesTo(object target) => true;

    public FrameworkElement Create(EditorContext context)
    {
        var vm = new PreviewViewModel(context.Document, settings);
        hub?.Register(vm);
        return new PreviewView(vm, settings, hub);
    }
}

/// <summary>
/// Открытые предпросмотры по документам — для команды ленты «Предпросмотр» (F5 на уровне окна):
/// обновить панель активного документа и показать лист выбранной операции.
/// </summary>
public sealed class PreviewHub
{
    private readonly List<PreviewViewModel> _open = [];

    public void Register(PreviewViewModel vm)
    {
        if (!_open.Contains(vm)) _open.Add(vm);
    }

    public void Unregister(PreviewViewModel vm) => _open.Remove(vm);

    /// <summary>Сколько предпросмотров сейчас строит документ (панель и вкладка; скрытая панель не считается).</summary>
    internal int CountFor(DocumentViewModel doc) => _open.Count(v => ReferenceEquals(v.Document, doc));

    /// <summary>Предпросмотр документа или null (панель ещё не создана).</summary>
    public PreviewViewModel? For(DocumentViewModel doc) => _open.LastOrDefault(v => ReferenceEquals(v.Document, doc));

    /// <summary>Пересобрать сразу и перейти к листу выбранного узла; false — у документа нет панели.</summary>
    public bool Refresh(DocumentViewModel doc)
    {
        if (For(doc) is not { } vm) return false;
        vm.Refresh(immediately: true);
        vm.ShowSelection();
        return true;
    }
}

