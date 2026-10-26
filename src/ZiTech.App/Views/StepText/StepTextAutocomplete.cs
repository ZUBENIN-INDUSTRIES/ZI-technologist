using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using ZiTech.App.UI.Autocomplete;
using ZiTech.Catalogs;
using ZiTech.Core.Model;

namespace ZiTech.App.Views.StepText;

/// <summary>
/// Типовые переходы в тексте перехода: в начале строки после первой буквы (и по Ctrl+Space) под курсором выпадают
/// шаблоны <c>StepTemplate</c> для вида операции — «Точ» → «Точить поверхность …». ↑↓ Enter/Tab Esc, как в полях ввода.
/// Выбор заменяет набранное шаблоном и сразу записывает текст одной командой (<see cref="RichTextEditor.Flush"/>);
/// первое место для размера <c>{…}</c> выделено — его можно перепечатать.
/// </summary>
public sealed class StepTextAutocomplete : IDisposable
{
    private const int Limit = 12;

    private readonly RichTextEditor _editor;
    private readonly RichTextBox _box;
    private readonly SuggestionList _list;
    private bool _applying;

    public StepTextAutocomplete(RichTextEditor editor)
    {
        _editor = editor;
        _box = editor.TextBox;
        _list = new SuggestionList(_box);
        _list.Chosen += (_, s) => Accept(s);
        _box.TextChanged += OnTextChanged;
        _box.PreviewKeyDown += OnKey;
        _box.LostKeyboardFocus += (_, _) => _list.Close();
    }

    public bool IsOpen => _list.IsOpen;
    public IReadOnlyList<Suggestion> Items => _list.Items;
    public Suggestion? Selected => _list.Selected;

    /// <summary>Показать шаблоны по набранному в начале текущей строки.</summary>
    public void Query(bool force = false)
    {
        var service = ZiTech.App.UI.Autocomplete.Autocomplete.Current?.Suggestions;
        if (service is null || _box.IsReadOnly || LineStart() is not { } start) { _list.Close(); return; }
        var typed = new TextRange(start, _box.CaretPosition).Text.TrimEnd('\r', '\n');
        // Только начало строки: набрано из одного слова-начала или фразы без объектов; пусто — по Ctrl+Space.
        if ((!force && typed.Trim().Length == 0) || typed.Contains('\n') || typed.Contains('￼')) { _list.Close(); return; }

        var ctx = new SuggestContext(_editor.Session.Document.Process, _editor.Session.Node);
        var items = service.Suggest(FieldKeys.StepText, typed.TrimStart(), ctx, Limit).Where(i => i.Item is not null).ToList();
        if (items.Count == 0) { _list.Close(); return; }
        _list.PlacementRectangle = CaretRect();
        _list.Show(items, 420);
    }

    /// <summary>Принять строку (по умолчанию выбранную): шаблон вместо набранного, текст записан одной командой.</summary>
    public bool Accept(Suggestion? s = null)
    {
        s ??= _list.Selected;
        if (s is null || LineStart() is not { } start) return false;
        _list.Close();
        _applying = true;
        try
        {
            var range = new TextRange(start, _box.CaretPosition) { Text = s.Text };
            _box.CaretPosition = range.End;
            SelectFirstPlaceholder(range);
        }
        finally { _applying = false; }
        _editor.Flush();
        _box.Focus();
        return true;
    }

    /// <summary>Начало текущей строки (абзаца) под курсором.</summary>
    private TextPointer? LineStart() => _box.CaretPosition.Paragraph?.ContentStart;

    private Rect? CaretRect()
    {
        var r = _box.CaretPosition.GetCharacterRect(LogicalDirection.Forward);
        return r.IsEmpty ? null : new Rect(r.X, r.Y, 1, r.Height);
    }

    /// <summary>Выделить первое «место для значения» <c>{…}</c> вставленного шаблона.</summary>
    private void SelectFirstPlaceholder(TextRange inserted)
    {
        for (var p = inserted.Start; p is not null && p.CompareTo(inserted.End) < 0; p = p.GetNextContextPosition(LogicalDirection.Forward))
        {
            if (p.GetPointerContext(LogicalDirection.Forward) != TextPointerContext.Text) continue;
            var run = p.GetTextInRun(LogicalDirection.Forward);
            var open = run.IndexOf('{');
            if (open < 0) continue;
            var close = run.IndexOf('}', open);
            if (close < 0) return;
            var a = p.GetPositionAtOffset(open);
            var b = p.GetPositionAtOffset(close + 1);
            if (a is not null && b is not null) _box.Selection.Select(a, b);
            return;
        }
    }

    private void OnTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_applying) return;
        var scope = FocusManager.GetFocusScope(_box);
        var focused = _box.IsKeyboardFocusWithin || (scope is not null && ReferenceEquals(FocusManager.GetFocusedElement(scope), _box));
        if (focused) Query();
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            Query(force: true);
            e.Handled = true;
            return;
        }
        if (!_list.IsOpen) return;
        switch (e.Key)
        {
            case Key.Down: _list.Move(1); e.Handled = true; break;
            case Key.Up: _list.Move(-1); e.Handled = true; break;
            case Key.Enter or Key.Tab when _list.Selected is not null:
                Accept();
                e.Handled = true;
                break;
            case Key.Escape: _list.Close(); e.Handled = true; break;
        }
    }

    public void Dispose()
    {
        _list.Close();
        _box.TextChanged -= OnTextChanged;
        _box.PreviewKeyDown -= OnKey;
    }
}
