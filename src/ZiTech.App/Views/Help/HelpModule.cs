using System.Diagnostics;
using System.IO;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Wpf.Ui.Controls;
using ZiTech.App.Shell;
using ZiTech.App.Views.Help;

// Пространство имён ZiTech.App — чтобы App.ConfigureServices вызывал AddHelpUi() без правки блока using.
namespace ZiTech.App
{
    /// <summary>«Сервис → Справка»: «Руководство» и «О программе».</summary>
    public static class HelpUiModule
    {
        public static IServiceCollection AddHelpUi(this IServiceCollection services)
        {
            services.AddSingleton<IRibbonContributor, HelpRibbon>();
            return services;
        }
    }
}

namespace ZiTech.App.Views.Help
{
    /// <summary>Сведения о программе: версия и где лежит руководство.</summary>
    public static class AboutInfo
    {
        /// <summary>Версия сборки программы («1.0.0»).</summary>
        public static string Version
        {
            get
            {
                var asm = typeof(AboutInfo).Assembly;
                var v = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                    ?? asm.GetName().Version?.ToString() ?? "";
                var plus = v.IndexOf('+');      // без хеша коммита
                return plus > 0 ? v[..plus] : v;
            }
        }

        /// <summary>
        /// Руководство: README.txt рядом с программой (установка и переносная папка), иначе README.md
        /// в папке выше (запуск из исходников); null — не найдено.
        /// </summary>
        public static string? ReadmePath(string? baseDir = null)
        {
            var dir = new DirectoryInfo(baseDir ?? AppContext.BaseDirectory);
            var near = Path.Combine(dir.FullName, "README.txt");
            if (File.Exists(near)) return near;
            for (var d = dir; d is not null; d = d.Parent)
            {
                var md = Path.Combine(d.FullName, "README.md");
                if (File.Exists(md)) return md;
            }
            return null;
        }

        /// <summary>Пометка разработчика (окно «О программе»; в сборке — <c>Company</c>/<c>Authors</c>).</summary>
        public const string DevelopedBy = "Developed by ZUBENIN INDUSTRIES";

        /// <summary>Текст окна «О программе».</summary>
        public static string Text(string? baseDir = null)
        {
            var readme = ReadmePath(baseDir);
            return $"ZI-technologist {Version}\n" +
                   "САПР ТП: технологические процессы и комплект документации по ЕСТД (ГОСТ 3.1xxx).\n" +
                   $"{DevelopedBy}.\n\n" +
                   $"Программа: {Path.GetFullPath(baseDir ?? AppContext.BaseDirectory)}\n" +
                   $"Руководство: {readme ?? "файл README не найден"}";
        }
    }

    /// <summary>«Сервис → Справка»: Руководство, О программе.</summary>
    public sealed class HelpRibbon(IShell shell) : IRibbonContributor
    {
        public IEnumerable<RibbonItem> GetItems()
        {
            const string tab = RibbonTabs.Service;
            yield return new RibbonItem(tab, "Справка", "О программе", SymbolRegular.Info24,
                new ShellCommand(() => shell.Dialogs.Info(AboutInfo.Text(), "О программе")))
            {
                Id = "help.about", Order = 41, Large = false, ToolTip = "Версия программы и где лежит руководство",
            };
            yield return new RibbonItem(tab, "Справка", "Промт для ИИ-агента", SymbolRegular.Bot24,
                new ShellCommand(() => AgentPromptWindow.ShowFor(System.Windows.Application.Current?.MainWindow)))
            {
                Id = "help.agentPrompt", Order = 42, Large = false, ToolTip = "Готовый текст для ИИ-агента: он скачает инструменты и начнёт работу",
            };
            yield return new RibbonItem(tab, "Справка", "Руководство", SymbolRegular.BookQuestionMark24,
                new ShellCommand(OpenManual, () => AboutInfo.ReadmePath() is not null))
            {
                Id = "help.manual", Order = 40, Large = false, ToolTip = "Открыть руководство (README)",
            };
        }

        private void OpenManual()
        {
            if (AboutInfo.ReadmePath() is not { } path) return;
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
            catch (Exception ex) { shell.Log($"Не удалось открыть руководство: {ex.Message}", MessageSeverity.Error); }
        }
    }
}
