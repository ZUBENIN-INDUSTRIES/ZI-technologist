using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace ZiTech.App.Views.Settings;

/// <summary>Служебная вкладка «Настройки».</summary>
public partial class SettingsView : UserControl
{
    private readonly SettingsViewModel _vm;

    public SettingsView(SettingsViewModel vm)
    {
        _vm = vm;
        DataContext = vm;
        InitializeComponent();
        // Список установленных шрифтов — для выбора шрифта карт (можно и вписать своё имя).
        CardFontBox.ItemsSource = Fonts.SystemFontFamilies.Select(f => f.Source).Order(StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public SettingsViewModel ViewModel => _vm;

    private void OnSave(object sender, RoutedEventArgs e)
    {
        // Принять значение из поля, где ещё стоит курсор.
        Keyboard.ClearFocus();
        _vm.Apply();
    }

    private void OnRevert(object sender, RoutedEventArgs e) => _vm.Revert();

    private void OnBrowseFolder(object sender, RoutedEventArgs e)
    {
        var d = new OpenFolderDialog { Title = "Папка ТП по умолчанию" };
        if (Directory.Exists(_vm.DefaultFolder)) d.InitialDirectory = _vm.DefaultFolder;
        if (d.ShowDialog(Window.GetWindow(this)) == true) _vm.DefaultFolder = d.FolderName;
    }

    private void OnBrowseKompas(object sender, RoutedEventArgs e)
    {
        var d = new OpenFileDialog { Title = "Путь к КОМПАС-3D", Filter = "Программы (*.exe)|*.exe|Все файлы|*.*", CheckFileExists = true };
        if (d.ShowDialog(Window.GetWindow(this)) == true) _vm.KompasPath = d.FileName;
    }
}
