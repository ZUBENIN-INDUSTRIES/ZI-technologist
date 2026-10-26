using System.Windows;
using System.Windows.Controls;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Input;
using Wpf.Ui.Controls;
using ZiTech.Catalogs;

namespace ZiTech.App.Views.Catalogs;

/// <summary>Окно выбора записи справочника: поиск по мере набора, Enter/двойной щелчок — выбрать, Esc — отмена.</summary>
public partial class CatalogPickerWindow : FluentWindow
{
    private readonly ICatalogStore _store;
    private readonly CatalogKind _kind;
    private readonly IStandardCatalog? _standard;
    private CatalogItem? _result;

    private CatalogPickerWindow(ICatalogStore store, CatalogKind kind) : this(store, kind, null) { }

    private CatalogPickerWindow(ICatalogStore store, CatalogKind kind, IStandardCatalog? standard)
    {
        _store = store;
        _kind = kind;
        _standard = standard is { } std && std.Count(kind) > 0 ? std : null;
        InitializeComponent();
        if (_standard is not null)
            Grid.Columns.Add(new DataGridTextColumn { Header = "Источник", Binding = new Binding(nameof(CatalogItem.IsStandard)) { Converter = SourceLabel.Instance }, Width = 90 });
        var title = "Выбор: " + CatalogSchema.Title(kind);
        Title = title;
        TitleText.Text = title;
        CodeColumn.Header = CatalogSchema.CodeLabel(kind);
        NameColumn.Header = CatalogSchema.NameLabel(kind);
        EmptyText.Text = CatalogsViewModel.EmptyHint;
        Loaded += (_, _) => { SearchBox.Focus(); SearchBox.SelectAll(); };
    }

    /// <summary>Показать окно; null — отказ.</summary>
    public static CatalogItem? Show(Window? owner, ICatalogStore store, CatalogKind kind, string? initialSearch, IStandardCatalog? standard = null)
    {
        var w = new CatalogPickerWindow(store, kind, standard);
        if (owner is { IsVisible: true }) w.Owner = owner;
        else w.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        w.SearchBox.Text = initialSearch ?? "";
        w.Refresh();
        w.ShowDialog();
        return w._result;
    }

    private void Refresh()
    {
        // «Мои» ищутся первыми, затем стандартные (только чтение); одинаковые код и наименование показываются один раз.
        var items = _store.Search(_kind, SearchBox.Text, 500).ToList();
        if (_standard is not null)
        {
            var seen = items.Select(i => CatalogText.Normalize(i.Code) + "|" + CatalogText.Normalize(i.Name)).ToHashSet();
            items.AddRange(_standard.Search(_kind, SearchBox.Text, 500)
                .Where(i => seen.Add(CatalogText.Normalize(i.Code) + "|" + CatalogText.Normalize(i.Name))).Take(Math.Max(0, 500 - items.Count)));
        }
        Grid.ItemsSource = items;
        if (items.Count > 0) Grid.SelectedIndex = 0;
        var empty = _store.Count(_kind) == 0 && _standard is null;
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

/// <summary>Метка источника записи в окне выбора: «Мои» / «Стандарт».</summary>
internal sealed class SourceLabel : IValueConverter
{
    public static readonly SourceLabel Instance = new();
    public object Convert(object value, Type t, object? p, CultureInfo c) => value is true ? "Стандарт" : "Мои";
    public object ConvertBack(object value, Type t, object? p, CultureInfo c) => throw new NotSupportedException();
}
