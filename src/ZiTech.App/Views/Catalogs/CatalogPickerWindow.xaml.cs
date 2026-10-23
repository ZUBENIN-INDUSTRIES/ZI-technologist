using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Wpf.Ui.Controls;
using ZiTech.Catalogs;

namespace ZiTech.App.Views.Catalogs;

/// <summary>Окно выбора записи справочника: поиск по мере набора, Enter/двойной щелчок — выбрать, Esc — отмена.</summary>
public partial class CatalogPickerWindow : FluentWindow
{
    private readonly ICatalogStore _store;
    private readonly CatalogKind _kind;
    private CatalogItem? _result;

    private CatalogPickerWindow(ICatalogStore store, CatalogKind kind)
    {
        _store = store;
        _kind = kind;
        InitializeComponent();
        var title = "Выбор: " + CatalogSchema.Title(kind);
        Title = title;
        TitleText.Text = title;
        CodeColumn.Header = CatalogSchema.CodeLabel(kind);
        NameColumn.Header = CatalogSchema.NameLabel(kind);
        EmptyText.Text = CatalogsViewModel.EmptyHint;
        Loaded += (_, _) => { SearchBox.Focus(); SearchBox.SelectAll(); };
    }

    /// <summary>Показать окно; null — отказ.</summary>
    public static CatalogItem? Show(Window? owner, ICatalogStore store, CatalogKind kind, string? initialSearch)
    {
        var w = new CatalogPickerWindow(store, kind);
        if (owner is { IsVisible: true }) w.Owner = owner;
        else w.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        w.SearchBox.Text = initialSearch ?? "";
        w.Refresh();
        w.ShowDialog();
        return w._result;
    }

    private void Refresh()
    {
        var items = _store.Search(_kind, SearchBox.Text, 500);
        Grid.ItemsSource = items;
        if (items.Count > 0) Grid.SelectedIndex = 0;
        var empty = _store.Count(_kind) == 0;
        EmptyText.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        Grid.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        CountText.Text = empty ? "" : $"Найдено: {items.Count}";
        OkButton.IsEnabled = items.Count > 0;
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e)
    {
        if (_store is not null && Grid is not null) Refresh();
    }

    private void OnSearchKey(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Down or Key.Up && Grid.Items.Count > 0)
        {
            Grid.SelectedIndex = Math.Clamp(Grid.SelectedIndex + (e.Key == Key.Down ? 1 : -1), 0, Grid.Items.Count - 1);
            Grid.ScrollIntoView(Grid.SelectedItem);
            e.Handled = true;
        }
    }

    private void OnGridKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { Accept(); e.Handled = true; }
    }

    private void OnDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ItemsControl.ContainerFromElement(Grid, (DependencyObject)e.OriginalSource) is DataGridRow) Accept();
    }

    private void OnOk(object sender, RoutedEventArgs e) => Accept();

    private void Accept()
    {
        if (Grid.SelectedItem is not CatalogItem item) return;
        _result = item;
        Close();
    }
}
