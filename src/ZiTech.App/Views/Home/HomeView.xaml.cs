using System.Windows;
using System.Windows.Controls;
using ZiTech.App.ViewModels;
using ZiTech.Storage;

namespace ZiTech.App.Views.Home;

/// <summary>Стартовая вкладка «Домой»: Создать, Открыть, последние ТП и папки.</summary>
public partial class HomeView : UserControl
{
    private readonly MainViewModel _shell;
    private readonly RecentFiles _recent;

    /// <param name="importers">Не используется: файлы других программ открываются через «Открыть» (фильтр по импортёрам).</param>
    public HomeView(MainViewModel shell, RecentFiles recent, IEnumerable<IProcessImporter> importers)
    {
        _shell = shell;
        _recent = recent;
        InitializeComponent();
        DataContext = shell.Home;
    }

    private void New_Click(object sender, RoutedEventArgs e) => _shell.NewDocument();

    private void Open_Click(object sender, RoutedEventArgs e) => _shell.OpenWithDialog();

    private void Tile_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string path }) _shell.OpenFile(path);
    }

    private void Folder_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string path }) _shell.OpenWithDialog(path);
    }

    private void Forget_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string path }) _recent.Remove(path);
    }
}
