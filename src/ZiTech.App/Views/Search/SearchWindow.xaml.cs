using System.Windows;
using System.Windows.Input;
using Wpf.Ui.Controls;
using ZiTech.Core.Search;

namespace ZiTech.App.Views.Search;

/// <summary>Окно «Найти и заменить» (Ctrl+F / Ctrl+H): не блокирует главное окно, работает с активным документом.</summary>
public partial class SearchWindow : FluentWindow
{
    public SearchWindow(SearchViewModel vm)
    {
        ViewModel = vm;
        DataContext = vm;
        InitializeComponent();
        Title = "Найти и заменить";
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { Hide(); e.Handled = true; } };
        Closing += (_, e) => { if (!AllowClose) { e.Cancel = true; Hide(); } };   // окно переиспользуется, пока работает программа
    }

    public SearchViewModel ViewModel { get; }

    /// <summary>Главное окно закрывается — окно поиска можно закрыть по-настоящему.</summary>
    public bool AllowClose { get; set; }

    /// <summary>Показать и поставить курсор в нужное поле.</summary>
    public void Activate(bool replaceMode)
    {
        if (!IsVisible) Show();
        Activate();
        var box = replaceMode ? ReplaceBox : FindBox;
        box.Focus();
        if (!replaceMode) box.SelectAll();
    }

    private void OnFind(object sender, RoutedEventArgs e) => ViewModel.Find();

    private void OnReplaceAll(object sender, RoutedEventArgs e) => ViewModel.ReplaceAll();

    private void OnClose(object sender, RoutedEventArgs e) => Hide();

    private void OnFindKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        ViewModel.Find();
        e.Handled = true;
    }

    private void OnResultDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ResultList.SelectedItem is Match m) ViewModel.Navigate(m);
    }
}
