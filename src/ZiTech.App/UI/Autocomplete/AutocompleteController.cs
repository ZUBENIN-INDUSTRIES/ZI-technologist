using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using ZiTech.Catalogs;
using ZiTech.Core.Model;

namespace ZiTech.App.UI.Autocomplete;

/// <summary>
/// Поведение поля ввода: набранное → <see cref="ISuggestionService"/> → список под полем → выбор клавишами или мышью.
/// Подключается через <see cref="Autocomplete.FieldProperty"/>.
/// </summary>
public sealed class AutocompleteController : IDisposable
{
    private const int Limit = 12;

    private readonly TextBox _box;
    private readonly Func<string?> _key;
    private readonly SuggestionList _list;
    private bool _applying;
    private string _startText = "";

    public AutocompleteController(TextBox box, Func<string?>? key = null)
    {
        _box = box;
        _key = key ?? (() => Autocomplete.GetField(box));
        _list = new SuggestionList(box);
        _list.Chosen += (_, s) => Accept(s);
        box.TextChanged += OnTextChanged;
        box.PreviewKeyDown += OnKey;
        box.GotKeyboardFocus += OnGotFocus;
        box.LostKeyboardFocus += OnLostFocus;
    }

    /// <summary>Ключ поля (<see cref="FieldKeys"/>).</summary>
    public string? FieldKey => _key();

    public bool IsOpen => _list.IsOpen;
    public IReadOnlyList<Suggestion> Items => _list.Items;
    public Suggestion? Selected => _list.Selected;

    // ── Список ──

    /// <summary>Показать подсказки по набранному; <paramref name="force"/> — и на пустом поле (Ctrl+Space, ↓).</summary>
    public void Query(bool force = false)
    {
        if (_box.IsReadOnly || !_box.IsEnabled || Service() is not { } service || _key() is not { } key) { _list.Close(); return; }
        var text = _box.Text ?? "";
        if (!force && text.Trim().Length == 0) { _list.Close(); return; }

        var scope = Autocomplete.GetScope(_box);
        var typed = CatalogText.Normalize(text);
        // Строка без записи справочника, равная введённому (то же «Ток», что уже стоит в ТП), ничего не даёт —
        // и не должна стоять первой: Enter по подсвеченной строке взял бы набранное вместо «Токарь».
        var items = service.Suggest(key, text, ContextOf(key, scope), Limit)
            .Where(s => s.Item is not null || CatalogText.Normalize(s.Text) != typed)
            .Select(s => WithCatalogItem(key, scope, s))
            .ToList();
        if (items.Count == 0)
        {
            _list.Close();
            return;
        }
        _list.Show(items, _box.ActualWidth);
    }

    /// <summary>
    /// Значение из ТП с кодом («Токарь 19149» у другой операции) — та же запись справочника: подставляется она, чтобы выбор
    /// заполнил и связанные поля (код), а не только текст.
    /// </summary>
    private static Suggestion WithCatalogItem(string key, AutocompleteScope? scope, Suggestion s)
    {
        if (s.Item is not null || s.Source != SuggestionSource.Process || string.IsNullOrWhiteSpace(s.Code) ||
            Autocomplete.Current?.Standard is not { } standard || FieldKeys.KindOf(key, scope?.Target) is not { } kind)
            return s;
        var text = CatalogText.Normalize(s.Text);
        var item = standard.Search(kind, s.Code, 20).FirstOrDefault(i =>
            CatalogText.Comparer.Equals(i.Code, s.Code) &&
            (CatalogText.Normalize(i.Name) == text || CatalogText.Normalize(Autocomplete.SuggestionFor(key, i).Text) == text));
        return item is null ? s : s with { Item = item };
    }

    public void Close() => _list.Close();

    /// <summary>Принять строку (по умолчанию — выбранную): текст в поле, связанные поля — одной командой.</summary>
    public bool Accept(Suggestion? s = null)
    {
        s ??= _list.Selected;
        if (s is null || _key() is not { } key) return false;
        _list.Close();
        var scope = Autocomplete.GetScope(_box);
        _applying = true;
        bool applied;
        try
        {
            applied = Autocomplete.Apply(key, scope, s, text =>
            {
                _box.Text = text;
                _box.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
            });
            // Связанные поля записаны моделью; в самом поле — текст строки.
            if (applied && _box.Text != s.Text) _box.Text = s.Text;
            _box.CaretIndex = _box.Text.Length;
        }
        finally { _applying = false; }
        _box.RaiseEvent(new Autocomplete.AcceptedEventArgs(_box, applied));
        _box.Focus();
        return true;
    }

    private static ISuggestionService? Service() => Autocomplete.Current?.Suggestions;

    /// <summary>Контекст подсказки: ТП, объект поля и — у новой операции — предыдущая (для «обычно после …»).</summary>
    private static SuggestContext ContextOf(string key, AutocompleteScope? scope)
    {
        var process = scope?.Document?.Process;
        Operation? previous = null;
        if (process is not null && scope?.Target is Operation op && key is FieldKeys.OperationName or FieldKeys.OperationCode)
        {
            var ops = process.Operations().ToList();
            var i = ops.IndexOf(op);
            if (i > 0) previous = ops[i - 1];
        }
        return new SuggestContext(process, scope?.Target, previous);
    }

    // ── События поля ──

    private void OnTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_applying) return;
        if (!IsFocused()) return;
        Query();
    }

    private bool IsFocused()
    {
        if (_box.IsKeyboardFocusWithin) return true;
        var scope = FocusManager.GetFocusScope(_box);
        return scope is not null && ReferenceEquals(FocusManager.GetFocusedElement(scope), _box);
    }

    private void OnGotFocus(object sender, KeyboardFocusChangedEventArgs e) => _startText = _box.Text ?? "";

    private void OnLostFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        _list.Close();
        // Введённое вручную значение поля без справочника запоминается для подсказок.
        if (_key() is { } key && FieldKeys.UsesHistory(key) && !_box.IsReadOnly && (_box.Text ?? "") != _startText)
            Autocomplete.Current?.History?.Remember(key, _box.Text);
        _startText = _box.Text ?? "";
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Space && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            Query(force: true);
            e.Handled = true;
            return;
        }
        if (key == Key.F2 && Keyboard.Modifiers == ModifierKeys.None)
        {
            e.Handled = RequestCatalog();
            return;
        }
        if (!_list.IsOpen)
        {
            if (key == Key.Down && Keyboard.Modifiers == ModifierKeys.None && !_box.AcceptsReturn)
            {
                Query(force: true);
                e.Handled = _list.IsOpen;
            }
            return;
        }
        switch (key)
        {
            case Key.Down: _list.Move(1); e.Handled = true; break;
            case Key.Up: _list.Move(-1); e.Handled = true; break;
            case Key.Enter or Key.Tab when _list.Selected is not null:
                Accept();
                e.Handled = key == Key.Enter;
                break;
            case Key.Escape: _list.Close(); e.Handled = true; break;
        }
    }

    /// <summary>F2: хозяин поля (сетка атрибутов) может ответить сам, иначе — окно справочника.</summary>
    private bool RequestCatalog()
    {
        _list.Close();
        var args = new RoutedEventArgs(Autocomplete.CatalogRequestedEvent, _box);
        _box.RaiseEvent(args);
        if (args.Handled) return true;
        if (_box.IsReadOnly || _key() is not { } key || Autocomplete.Current?.Picker is not { } picker) return false;
        var scope = Autocomplete.GetScope(_box);
        if (FieldKeys.KindOf(key, scope?.Target) is not { } kind) return false;
        if (picker.Pick(kind, _box.Text) is not { } item) return true;
        Accept(Autocomplete.SuggestionFor(key, item));
        return true;
    }

    public void Dispose()
    {
        _list.Close();
        _box.TextChanged -= OnTextChanged;
        _box.PreviewKeyDown -= OnKey;
        _box.GotKeyboardFocus -= OnGotFocus;
        _box.LostKeyboardFocus -= OnLostFocus;
    }
}
