using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ZiTech.App.UI.Effects;
using ZiTech.App.Views.Dialogs;
using ZiTech.Core.Text;

namespace ZiTech.App.Views.StepText;

/// <summary>
/// Редактор текста с объектами. Набранное записывается в модель одной командой после паузы (0,7 с), при уходе
/// фокуса и перед горячими клавишами окна (Ctrl+Z, Ctrl+S…) — так отмена убирает набранное целиком.
/// Объекты показаны цветом акцента; двойной щелчок — правка; Backspace/Delete удаляют объект целиком (отменяемо).
/// </summary>
public partial class RichTextEditor : UserControl, ITextInsertTarget, IDisposable
{
    private readonly TextInsertService _hub;
    private readonly DispatcherTimer _timer;
    private RichText? _shown;
    private bool _dirty;
    private bool _loading;
    private bool _committing;
    private bool _disposed;

    static RichTextEditor()
    {
        // Перед обработкой клавиш окном (класс-обработчики идут раньше обработчиков экземпляра) — записать набранное.
        EventManager.RegisterClassHandler(typeof(Window), PreviewKeyDownEvent, new KeyEventHandler(OnWindowPreviewKeyDown));
    }

    public RichTextEditor(NodeTextSession session, TextInsertService hub)
    {
        InitializeComponent();
        Session = session;
        _hub = hub;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        _timer.Tick += (_, _) => Flush();

        Box.TextChanged += OnTextChanged;
        // Пустой текст перехода — «обязательно» (у комментария и ТИ текст не обязателен).
        UI.Controls.Required.SetIsRequired(Box, session.Node is ZiTech.Core.Model.Step);
        Box.LostKeyboardFocus += (_, _) => Flush();
        Box.GotKeyboardFocus += (_, _) => _hub.Activate(this);
        Box.PreviewKeyDown += OnBoxPreviewKeyDown;
        Box.Tag = this;
        Box.CommandBindings.Add(new CommandBinding(EditingCommands.ToggleSuperscript, (_, _) => ToggleScript(BaselineAlignment.Superscript)));
        Box.CommandBindings.Add(new CommandBinding(EditingCommands.ToggleSubscript, (_, _) => ToggleScript(BaselineAlignment.Subscript)));
        // Оформление, которого нет в модели (курсив, подчёркивание, размер шрифта), не включаем.
        foreach (var cmd in new[] { EditingCommands.ToggleItalic, EditingCommands.ToggleUnderline, EditingCommands.IncreaseFontSize, EditingCommands.DecreaseFontSize })
            Box.CommandBindings.Add(new CommandBinding(cmd, (_, _) => { }, (_, e) => { e.CanExecute = false; e.Handled = true; }));
        DataObject.AddCopyingHandler(Box, OnCopying);
        DataObject.AddPastingHandler(Box, OnPasting);

        Session.Document.Changed += OnDocChanged;
        Session.Document.PropertyChanged += OnDocPropertyChanged;
        Box.IsReadOnly = Session.IsReadOnly;
        Toolbar.IsEnabled = !Session.IsReadOnly;
        Reload(keepCaret: false);
        if (Session.Node is ZiTech.Core.Model.Step) Suggestions = new StepTextAutocomplete(this);
    }

    public NodeTextSession Session { get; }

    /// <summary>Типовые переходы по первым буквам (только у перехода).</summary>
    public StepTextAutocomplete? Suggestions { get; private set; }

    /// <summary>Поле ввода (для тестов и фокуса).</summary>
    public RichTextBox TextBox => Box;

    // ── Синхронизация с моделью ──

    private void OnTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_loading) return;
        _dirty = true;
        _timer.Stop();
        _timer.Start();
    }

    /// <summary>Записать набранное в модель (если есть что).</summary>
    public void Flush()
    {
        _timer.Stop();
        if (!_dirty || _disposed) return;
        _dirty = false;
        var text = FlowTextMapper.FromDocument(Box.Document);
        _committing = true;
        try
        {
            if (!Session.Commit(text)) Reload(keepCaret: true);
        }
        finally { _committing = false; }
        _shown = Session.Text;
    }

    private void OnDocChanged(object? sender, EventArgs e)
    {
        if (_committing || ReferenceEquals(Session.Text, _shown)) return;
        _dirty = false;
        Reload(keepCaret: true);
    }

    private void OnDocPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ViewModels.DocumentViewModel.IsReadOnly)) return;
        Box.IsReadOnly = Session.IsReadOnly;
        Toolbar.IsEnabled = !Session.IsReadOnly;
    }

    /// <summary>Показать текст модели (после отмены, правки в «Параметрах»).</summary>
    public void Reload(bool keepCaret)
    {
        var offset = keepCaret ? Box.Document.ContentStart.GetOffsetToPosition(Box.CaretPosition) : -1;
        _loading = true;
        try
        {
            _shown = Session.Text;
            Box.Document = FlowTextMapper.ToDocument(_shown, o => CreateObjectInline(o, null), Box.FontSize);
            ApplyWrap();
            if (offset >= 0)
                Box.CaretPosition = Box.Document.ContentStart.GetPositionAtOffset(offset) is { } p && p.CompareTo(Box.Document.ContentEnd) <= 0
                    ? p : Box.Document.ContentEnd;
            else Box.CaretPosition = Box.Document.ContentEnd;
        }
        finally { _loading = false; }
        UI.Controls.Required.Refresh(Box);
    }

    // ── Объекты ──


    /// <summary>Элемент объекта: синий текст (рамка, подчёркивание), двойной щелчок — правка.</summary>
    private InlineUIContainer CreateObjectInline(InlineObject o, TextPointer? at)
    {
        var tb = new TextBlock
        {
            Text = o.Render(new TextRenderOptions()),
            Cursor = Cursors.Hand,
            ToolTip = $"{RichTextOps.KindTitle(o)}{(string.IsNullOrEmpty(o.ParamName) ? "" : " " + o.ParamName)} — двойной щелчок: правка",
            FontSize = Box.FontSize,
            FontFamily = Box.FontFamily,
        };
        tb.SetResourceReference(TextBlock.ForegroundProperty, "Zs.Accent");
        if (o is MeasureObject { Underlined: true }) tb.TextDecorations = TextDecorations.Underline;
        UIElement child = o is MeasureObject { Framed: true }
            ? new Border { BorderThickness = new Thickness(1), Padding = new Thickness(2, 0, 2, 0), Child = tb }.Themed(Border.BorderBrushProperty, "Zs.Accent")
            : tb;
        var container = at is null ? new InlineUIContainer(child) : new InlineUIContainer(child, at);
        container.Tag = o;
        container.BaselineAlignment = BaselineAlignment.TextBottom;
        var id = o.Id;
        tb.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount >= 2)
            {
                e.Handled = true;
                EditObject(id);
            }
            else
            {
                Box.Focus();
                Box.Selection.Select(container.ElementStart, container.ElementEnd);
                e.Handled = true;
            }
        };
        return container;
    }

    private InlineUIContainer? FindContainer(Guid id) =>
        Box.Document.Blocks.OfType<Paragraph>().SelectMany(p => p.Inlines).OfType<InlineUIContainer>()
            .FirstOrDefault(c => c.Tag is InlineObject o && o.Id == id);

    /// <summary>Выделить объект в тексте (строка «Параметров»).</summary>
    public void Highlight(Guid id)
    {
        if (FindContainer(id) is not { } c) return;
        Box.Selection.Select(c.ElementStart, c.ElementEnd);
        c.BringIntoView();
    }

    /// <summary>Правка объекта в диалоге.</summary>
    public void EditObject(Guid id)
    {
        Flush();
        Session.Edit(id);
    }

    /// <summary>Вставить объект в позицию курсора (кнопка, лента, Alt-клавиша).</summary>
    public void Insert(InlineKind kind)
    {
        if (Session.IsReadOnly) { Session.InsertAtEnd(kind); return; }
        Flush();
        if (kind == InlineKind.Symbol)
        {
            Session.Dialogs.PickSymbols(InsertText);
            Box.Focus();
            return;
        }
        if (Session.Dialogs.Create(kind, Session.Text) is not { } obj) { Box.Focus(); return; }
        InsertSegments([obj]);
        Box.Focus();
    }

    /// <summary>Вставить простой текст (спецсимвол) в позицию курсора.</summary>
    public void InsertText(string text)
    {
        if (Session.IsReadOnly) return;
        Box.Selection.Text = text;
        Box.CaretPosition = Box.Selection.End;
        Box.Selection.Select(Box.CaretPosition, Box.CaretPosition);
        _dirty = true;
        Flush();
    }

    /// <summary>Вставить куски текста и объекты в позицию курсора одной правкой.</summary>
    private void InsertSegments(IEnumerable<TextSegment> segments)
    {
        _loading = true;
        try
        {
            if (!Box.Selection.IsEmpty) Box.Selection.Text = "";
            var pos = Box.Selection.Start.GetInsertionPosition(LogicalDirection.Forward);
            foreach (var s in segments)
            {
                switch (s)
                {
                    case TextRun r:
                        var parts = r.Text.Split('\n');
                        for (var i = 0; i < parts.Length; i++)
                        {
                            if (i > 0) pos = pos.InsertParagraphBreak();
                            if (parts[i].Length == 0) continue;
                            var run = FlowTextMapper.MakeRun(parts[i], r.Bold, r.Script, Box.FontSize, pos);
                            pos = run.ElementEnd;
                        }
                        break;
                    case InlineObject o:
                        pos = CreateObjectInline(o, pos).ElementEnd;
                        break;
                }
            }
            Box.CaretPosition = pos;
        }
        finally { _loading = false; }
        _dirty = true;
        Flush();
    }

    // ── Оформление ──

    private void ToggleScript(BaselineAlignment target)
    {
        if (Session.IsReadOnly) return;
        var sel = Box.Selection;
        var on = sel.GetPropertyValue(Inline.BaselineAlignmentProperty) is not BaselineAlignment b || b != target;
        sel.ApplyPropertyValue(Inline.BaselineAlignmentProperty, on ? target : BaselineAlignment.Baseline);
        sel.ApplyPropertyValue(TextElement.FontSizeProperty, on ? Box.FontSize * FlowTextMapper.ScriptScale : Box.FontSize);
        _dirty = true;
        _timer.Stop();
        _timer.Start();
        Box.Focus();
    }

    private void OnSuper(object sender, RoutedEventArgs e) => ToggleScript(BaselineAlignment.Superscript);
    private void OnSub(object sender, RoutedEventArgs e) => ToggleScript(BaselineAlignment.Subscript);

    private void OnBold(object sender, RoutedEventArgs e)
    {
        if (Session.IsReadOnly) return;
        EditingCommands.ToggleBold.Execute(null, Box);
        _dirty = true;
        Box.Focus();
    }

    private void OnInsert(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string tag } && Enum.TryParse<InlineKind>(tag, out var kind)) Insert(kind);
    }

    /// <summary>Ω ▾: частые знаки, избранное, «Таблица символов…».</summary>
    private void OnSymbols(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = SymbolsButton, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        foreach (var s in SymbolMenu.Frequent)
        {
            var sym = s;
            var item = new MenuItem { Header = sym, FontSize = 15 };
            item.Click += (_, _) => { InsertText(sym); Box.Focus(); };
            menu.Items.Add(item);
        }
        menu.Items.Add(new Separator());
        var table = new MenuItem { Header = "Таблица символов…" };
        table.Click += (_, _) => Insert(InlineKind.Symbol);
        menu.Items.Add(table);
        menu.IsOpen = true;
    }

    private void OnWrapChanged(object sender, RoutedEventArgs e) => ApplyWrap();

    private void ApplyWrap()
    {
        if (Box?.Document is null || WrapBox is null) return;
        Box.Document.PageWidth = WrapBox.IsChecked == true ? double.NaN : 4000;
    }

    // ── Клавиши и буфер обмена ──

    private static void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.FocusedElement is RichTextBox { Tag: RichTextEditor ed } && (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Alt)) != 0)
            ed.Flush();
    }

    private void OnBoxPreviewKeyDown(object sender, KeyEventArgs e)
    {
        // Enter/Delete/Backspace у объекта — обычная правка текста; Ctrl+Del — удалить выделенный объект.
        if (e.Key == Key.Delete && Keyboard.Modifiers == ModifierKeys.Control && SelectedObject() is { } id)
        {
            e.Handled = true;
            Flush();
            Session.Remove(id);
        }
    }

    /// <summary>Объект, выделенный целиком или стоящий сразу за курсором.</summary>
    public Guid? SelectedObject()
    {
        var p = Box.Selection.Start;
        for (var i = 0; i < 3 && p is not null; i++)
        {
            if (p.Parent is InlineUIContainer { Tag: InlineObject o }) return o.Id;
            if (p.GetAdjacentElement(LogicalDirection.Forward) is InlineUIContainer { Tag: InlineObject o2 }) return o2.Id;
            p = p.GetNextContextPosition(LogicalDirection.Forward);
        }
        return null;
    }

    private void OnCopying(object sender, DataObjectCopyingEventArgs e)
    {
        var rich = FlowTextMapper.Extract(Box.Selection.Start, Box.Selection.End);
        if (!rich.Objects.Any()) return;
        e.DataObject.SetData(FlowTextMapper.ClipboardFormat, FlowTextMapper.Serialize(rich));
        e.DataObject.SetData(DataFormats.UnicodeText, rich.ToPlain());
    }

    private void OnPasting(object sender, DataObjectPastingEventArgs e)
    {
        if (e.DataObject.GetDataPresent(FlowTextMapper.ClipboardFormat)
            && e.DataObject.GetData(FlowTextMapper.ClipboardFormat) is string json
            && FlowTextMapper.Deserialize(json) is { } rich)
        {
            e.CancelCommand();
            InsertSegments(RichTextOps.Clone(rich, renewIds: true).Segments);
            return;
        }
        // Чужое оформление (RTF, XAML) не переносим: только текст.
        if (e.DataObject.GetDataPresent(DataFormats.UnicodeText) && e.DataObject.GetData(DataFormats.UnicodeText) is string text)
            e.DataObject = new DataObject(DataFormats.UnicodeText, text);
        else e.CancelCommand();
    }

    public void Dispose()
    {
        if (_disposed) return;
        Flush();
        _disposed = true;
        _timer.Stop();
        Session.Document.Changed -= OnDocChanged;
        Session.Document.PropertyChanged -= OnDocPropertyChanged;
        _hub.Deactivate(this);
        Suggestions?.Dispose();
    }
}
