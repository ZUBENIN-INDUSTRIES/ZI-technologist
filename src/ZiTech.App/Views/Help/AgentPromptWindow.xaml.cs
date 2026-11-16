using System.IO;
using System.Windows;
using System.Windows.Threading;
using Wpf.Ui.Controls;

namespace ZiTech.App.Views.Help;

/// <summary>Окно «Промт для ИИ-агента»: готовый текст для вставки в Claude Code, Codex и т. п. и кнопка «Копировать».</summary>
public partial class AgentPromptWindow : FluentWindow
{
    private const string ResourceName = "ZiTech.App.agent-prompt.ru.md";

    /// <summary>Папка помощника ИИ-агента (<c>zitagent.exe</c> + <c>skill\</c>) рядом с exe — её кладёт установщик.
    /// При запуске из исходников её нет; путь всё равно этот, а в промте есть запасной вариант через репозиторий.</summary>
    public static string AgentDir => Path.Combine(AppContext.BaseDirectory, "agent");

    /// <summary>Текст промта: ресурс сборки, <c>{version}</c> заменён версией программы, <c>{agentDir}</c> — <see cref="AgentDir"/>.</summary>
    public static string PromptText(string? version = null, string? agentDir = null)
    {
        using var s = typeof(AgentPromptWindow).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException("Нет ресурса " + ResourceName);
        using var r = new StreamReader(s);
        return r.ReadToEnd()
            .Replace("{version}", version ?? AboutInfo.Version)
            .Replace("{agentDir}", (agentDir ?? AgentDir).TrimEnd('\\', '/'));
    }

    public AgentPromptWindow()
    {
        InitializeComponent();
        PromptBox.Text = PromptText();
    }

    public static void ShowFor(Window? owner)
    {
        var w = new AgentPromptWindow();
        if (owner is { IsVisible: true }) w.Owner = owner;
        else w.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        w.ShowDialog();
    }

    /// <summary>Положить текст в буфер обмена; false — буфер занят другим приложением.</summary>
    public bool CopyPrompt()
    {
        try { Clipboard.SetDataObject(PromptBox.Text, true); }
        catch (System.Runtime.InteropServices.COMException) { return false; }
        CopiedText.Visibility = Visibility.Visible;
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        t.Tick += (_, _) => { t.Stop(); CopiedText.Visibility = Visibility.Hidden; };
        t.Start();
        return true;
    }

    private void Copy_Click(object sender, RoutedEventArgs e) => CopyPrompt();
}
