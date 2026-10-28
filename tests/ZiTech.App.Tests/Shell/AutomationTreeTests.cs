using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Document;
using ZiTech.Core.Model;

namespace ZiTech.App.Tests.Shell;

/// <summary>
/// G03: поля редакторов видны внешнему инструменту (UI Automation, Control view) — обход идёт от пира окна,
/// как его видит UIA-клиент, а не по визуальному дереву.
/// </summary>
[Collection(WpfCollection.Name)]
public sealed class AutomationTreeTests(WpfApp wpf) : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "zitech-uia-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    private sealed class QuietDialogs : IDialogService
    {
        public SaveChoice AskSave(string documentTitle) => SaveChoice.Discard;
        public bool Confirm(string text, string title = "") => true;
        public void Info(string text, string title = "") { }
        public void Error(string text, string title = "") { }
        public string? OpenFile(string filter, string? initialFolder = null) => null;
        public string? SaveFile(string filter, string defaultName, string? initialFolder = null) => null;
    }

    /// <summary>Control view: элементы, у которых <see cref="AutomationPeer.IsControlElement"/>, с их потомками.</summary>
    private static IEnumerable<AutomationPeer> Peers(AutomationPeer root)
    {
        var stack = new Stack<AutomationPeer>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var p = stack.Pop();
            if (p.IsControlElement()) yield return p;
            p.ResetChildrenCache();   // клиент UIA получает свежее дерево после раскладки; здесь слушателей нет — сбрасываем сами
            foreach (var c in p.GetChildren() ?? []) stack.Push(c);
        }
    }

    private static AutomationPeer? Find(Window window, string automationId) =>
        Peers(UIElementAutomationPeer.CreatePeerForElement(window)).FirstOrDefault(p => p.GetAutomationId() == automationId);

    [Fact]
    public void Attribute_fields_material_cells_and_advice_buttons_are_in_the_automation_tree()
    {
        Directory.CreateDirectory(_dir);
        wpf.Run(() =>
        {
            var services = new ServiceCollection();
            App.ConfigureServices(services, Path.Combine(_dir, "settings.json"));
            services.AddSingleton<IDialogService, QuietDialogs>();
            using var sp = services.BuildServiceProvider();
            var window = sp.GetRequiredService<MainWindow>();
            window.Left = -20000;
            window.Width = 1500;
            window.Height = 900;
            window.ShowActivated = false;
            window.Show();
            try
            {
                var doc = sp.GetRequiredService<MainViewModel>().NewDocument();
                var worker = new Worker { Profession = "Токарь", ProfessionCode = "19149" };
                var op = new Operation { Number = "005", Name = "Токарная" };
                op.Workers.Add(worker);
                doc.Process.Source.Materials.Add(new MaterialRow { Name = "Сталь", Grade = "45" });
                doc.Execute(ZiTech.Core.Ops.ResourceOps.Add(doc.Process.Children, (ProcessNode)op));
                window.UpdateLayout();
                WpfApp.PumpUntil(() => HintsWalk(window).OfType<DocumentView>().Any(), TimeSpan.FromSeconds(5));

                // поле вкладки «Атрибуты»
                doc.SelectedObject = worker;
                window.UpdateLayout();
                WpfApp.PumpUntil(() => Find(window, "worker.profession") is not null, TimeSpan.FromSeconds(3));
                var profession = Find(window, "worker.profession");
                Assert.NotNull(profession);
                Assert.Equal(AutomationControlType.Edit, profession!.GetAutomationControlType());
                Assert.Equal("Профессия", profession.GetName());

                // ячейка таблицы материалов «Исходных данных»
                doc.SelectedObject = doc.Process;
                window.UpdateLayout();
                Assert.True(WpfApp.PumpUntil(() => EditorTabSelector.Select(window, "Исходные данные"), TimeSpan.FromSeconds(3)));
                window.UpdateLayout();
                WpfApp.PumpUntil(() => Find(window, "material.grade") is not null, TimeSpan.FromSeconds(3));
                var grade = Find(window, "material.grade");
                Assert.True(grade is not null, string.Join(" | ", Peers(UIElementAutomationPeer.CreatePeerForElement(window)).Select(p => p.GetAutomationControlType() + ":" + p.GetName() + "#" + p.GetAutomationId())));
                Assert.Equal("Марка", grade!.GetName());

                // кнопки советов в панели «Проверка ТП»
                WpfApp.PumpUntil(() => Find(window, "check.advice.add") is not null, TimeSpan.FromSeconds(3));
                Assert.NotNull(Find(window, "check.advice.add"));
                Assert.NotNull(Find(window, "check.advice.dismiss"));
            }
            finally { window.Close(); }
        });
    }

    private static IEnumerable<DependencyObject> HintsWalk(DependencyObject root) => ZiTech.App.Tests.Hints.HintAudit.Walk(root);
}
