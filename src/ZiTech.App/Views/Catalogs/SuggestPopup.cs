using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using ZiTech.App.UI.Effects;
using ZiTech.Catalogs;

namespace ZiTech.App.Views.Catalogs;

/// <summary>Выпадающие подсказки под полем ввода + F2 для выбора из справочника. Освобождение отключает всё от поля.</summary>
internal sealed class SuggestPopup : IDisposable
{
    private readonly TextBox _box;
    private readonly CatalogKind _kind;
    private readonly ICatalogSuggest _suggest;
    private readonly ICatalogPicker _picker;
    private readonly Func<IEnumerable<string>>? _fromProcess;
    private readonly Action<CatalogItem>? _picked;
    private readonly Popup _popup;
    private readonly ListBox _list;
    private bool _applying;

    public SuggestPopup(TextBox box, CatalogKind kind, ICatalogSuggest suggest, ICatalogPicker picker,
        Func<IEnumerable<string>>? fromProcess, Action<CatalogItem>? picked)
    {
        _box = box;
        _kind = kind;
        _suggest = suggest;
        _picker = picker;
        _fromProcess = fromProcess;
        _picked = picked;

        _list = new ListBox
        {
            MaxHeight = 220,
            MinWidth = 160,
            BorderThickness = new Thickness(1),
        };
        _list.Themed(Control.BackgroundProperty, "Zs.Panel").Themed(Control.ForegroundProperty, "Zs.Text").Themed(Control.BorderBrushProperty, "Zs.Border");
        _list.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (ItemsControl.ContainerFromElement(_list, (DependencyObject)e.OriginalSource) is ListBoxItem) Accept();
        };
        _popup = new Popup
        {
            PlacementTarget = box,
            Placement = PlacementMode.Bottom,
            StaysOpen = false,
            AllowsTransparency = true,
            Child = _list,
        };

        box.TextChanged += OnTextChanged;
        box.PreviewKeyDown += OnKey;
        box.LostKeyboardFocus += OnLostFocus;
    }

    private void OnTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_applying || !_box.IsKeyboardFocusWithin) return;
        var items = _suggest.Suggest(_kind, _box.Text, _fromProcess?.Invoke());
        // Единственная подсказка, равная введённому тексту, не нужна.
        if (items.Count == 0 || (items.Count == 1 && string.Equals(items[0], _box.Text.Trim(), StringComparison.CurrentCultureIgnoreCase)))
        {
            _popup.IsOpen = false;
            return;
        }
        _list.ItemsSource = items;
        _list.MinWidth = Math.Max(160, _box.ActualWidth);
        _list.SelectedIndex = -1;
        _popup.IsOpen = true;
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F2)
        {
            e.Handled = true;
            _popup.IsOpen = false;
            var item = _picker.Pick(_kind, _box.Text);
            if (item is null) return;
            Apply(item.Name);
            _picked?.Invoke(item);
            return;
        }
        if (!_popup.IsOpen) return;
        switch (e.Key)
        {
            case Key.Down:
                _list.SelectedIndex = Math.Min(_list.SelectedIndex + 1, _list.Items.Count - 1);
                _list.ScrollIntoView(_list.SelectedItem);
                e.Handled = true;
                break;
            case Key.Up:
                _list.SelectedIndex = Math.Max(_list.SelectedIndex - 1, 0);
                _list.ScrollIntoView(_list.SelectedItem);
                e.Handled = true;
                break;
            case Key.Enter or Key.Tab when _list.SelectedItem is not null:
                Accept();
                e.Handled = e.Key == Key.Enter;
                break;
            case Key.Escape:
                _popup.IsOpen = false;
                e.Handled = true;
                break;
        }
    }

    private void OnLostFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (!_list.IsKeyboardFocusWithin) _popup.IsOpen = false;
    }

    private void Accept()
    {
        if (_list.SelectedItem is string s) Apply(s);
        _popup.IsOpen = false;
        _box.Focus();
    }

    private void Apply(string text)
    {
        _applying = true;
        try { _box.Text = text; _box.CaretIndex = text.Length; }
        finally { _applying = false; }
    }

    public void Dispose()
    {
        _popup.IsOpen = false;
        _box.TextChanged -= OnTextChanged;
        _box.PreviewKeyDown -= OnKey;
        _box.LostKeyboardFocus -= OnLostFocus;
    }
}
