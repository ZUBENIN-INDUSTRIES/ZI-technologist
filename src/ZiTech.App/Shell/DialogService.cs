using System.IO;
using System.Windows;
using Microsoft.Win32;
using Wpf.Ui.Controls;
using ZiTech.App.UI.Dialogs;

namespace ZiTech.App.Shell;

/// <summary>Диалоги оболочки на WPF: свои окна сообщений и стандартные окна выбора файлов Windows.</summary>
public sealed class DialogService : IDialogService
{
    private static Window? Owner => Application.Current?.MainWindow;

    public SaveChoice AskSave(string documentTitle) =>
        MessageDialog.Show(Owner, "Сохранить изменения?", $"Сохранить изменения в «{documentTitle}»?",
            SymbolRegular.Save24, ["Да", "Нет", "Отмена"], cancelIndex: 2) switch
        {
            0 => SaveChoice.Save,
            1 => SaveChoice.Discard,
            _ => SaveChoice.Cancel,
        };

    public bool Confirm(string text, string title = "ZI-technologist") =>
        MessageDialog.Show(Owner, title, text, SymbolRegular.QuestionCircle24, ["Да", "Нет"], cancelIndex: 1) == 0;

    public void Info(string text, string title = "ZI-technologist") =>
        MessageDialog.Show(Owner, title, text, SymbolRegular.Info24, ["ОК"], cancelIndex: 0);

    public void Error(string text, string title = "ZI-technologist — ошибка") =>
        MessageDialog.Show(Owner, title, text, SymbolRegular.ErrorCircle24, ["ОК"], cancelIndex: 0);

    public string? OpenFile(string filter, string? initialFolder = null)
    {
        var d = new OpenFileDialog { Filter = filter, Title = "Открыть", CheckFileExists = true };
        if (initialFolder is not null && Directory.Exists(initialFolder)) d.InitialDirectory = initialFolder;
        return d.ShowDialog(Owner) == true ? d.FileName : null;
    }

    public string? SaveFile(string filter, string defaultName, string? initialFolder = null)
    {
        var d = new SaveFileDialog { Filter = filter, Title = "Сохранить как", FileName = defaultName, OverwritePrompt = true, AddExtension = true };
        if (initialFolder is not null && Directory.Exists(initialFolder)) d.InitialDirectory = initialFolder;
        return d.ShowDialog(Owner) == true ? d.FileName : null;
    }
}
