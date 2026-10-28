using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Attributes;
using ZiTech.Catalogs;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Storage;

namespace ZiTech.App.Tests.Suggesting;

/// <summary>
/// R04: «Ток» → первая строка подсвечена → Enter (или Tab) без ↓ записывает «Токарь» и код 19149. Ввод — настоящими
/// событиями клавиатуры через <see cref="InputManager"/> (текст — композицией, клавиши — PreviewKeyDown/KeyDown от окна),
/// в поле вкладки «Атрибуты», где уже введённое ранее «Ток» есть среди значений ТП.
/// </summary>
[Collection(WpfCollection.Name)]
public sealed class KeyboardAcceptTests(WpfApp wpf) : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "zi-kb-" + Guid.NewGuid().ToString("N"));
    private readonly DocumentViewModel _doc = new(TechProcess.CreateNew(), new ZitAssets(), null, null, null);
    private ServiceProvider? _sp;

    public void Dispose()
    {
        ZiTech.App.UI.Autocomplete.Autocomplete.Use(null);
        _doc.Dispose();
        _sp?.Dispose();
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private static void Type(TextBox box, string text)
    {
        foreach (var ch in text)
            TextCompositionManager.StartComposition(new TextComposition(InputManager.Current, box, ch.ToString()));
    }

    private static void Key(TextBox box, Key key)
    {
        var source = PresentationSource.FromVisual(box)!;
        foreach (var e in new[] { Keyboard.PreviewKeyDownEvent, Keyboard.KeyDownEvent })
        {
            var args = new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, key) { RoutedEvent = e };
            if (!InputManager.Current.ProcessInput(args)) break;   // обработано на Preview — KeyDown не идёт (как у настоящей клавиши)
        }
    }

    [Theory]
    [InlineData(System.Windows.Input.Key.Enter)]
    [InlineData(System.Windows.Input.Key.Tab)]
    public void Tok_then_Enter_or_Tab_on_the_highlighted_first_row_writes_Tokar_and_code(Key accept)
    {
        Directory.CreateDirectory(_dir);
        var services = new ServiceCollection();
        App.ConfigureServices(services, Path.Combine(_dir, "settings.json"));
        _sp = services.BuildServiceProvider();
        ZiTech.App.UI.Autocomplete.Autocomplete.Use(_sp);

        // Рабочий слесарной операции: раньше в поле уже ввели «Ток» (значение ТП без записи справочника).
        var worker = new Worker { Profession = "Ток" };
        var op = new Operation { Name = "Слесарная" };
        op.Workers.Add(worker);
        _doc.Execute(ProcessOps.AddOperation(op));
        // «Токарь» уже есть в ТП у другой операции — строка ТП без записи справочника, код всё равно должен записаться.
        var turning = new Operation { Name = "Токарная" };
        turning.Workers.Add(new Worker { Profession = "Токарь", ProfessionCode = "19149" });
        _doc.Execute(ProcessOps.AddOperation(turning));

        wpf.Run(() =>
        {
            var sources = _sp.GetServices<IAttributeSource>().Where(x => x.AppliesTo(worker)).ToList();
            using var vm = new AttributesViewModel(new EditorContext(_doc, worker, new FakeShellStub()), sources, null, null);
            var window = new Window { Content = vm.Grid, Left = -20000, Width = 900, Height = 700 };
            window.Show();
            try
            {
                window.Activate();
                window.UpdateLayout();
                var box = vm.Grid.Editor(FieldKeys.WorkerProfession)!;
                Assert.True(WpfApp.PumpUntil(() => box.Focus() && box.IsKeyboardFocused, TimeSpan.FromSeconds(2)), "поле не получило фокус клавиатуры");
                box.SelectAll();
                Type(box, "Ток");
                var c = ZiTech.App.UI.Autocomplete.Autocomplete.ControllerOf(box)!;
                Assert.True(c.IsOpen);
                Assert.Equal("Токарь", c.Selected?.Text);       // подсвечена первая строка — и это «Токарь»
                Key(box, accept);
                Assert.False(c.IsOpen);
            }
            finally { window.Close(); }
        });
        Assert.Equal(("Токарь", "19149"), (worker.Profession, worker.ProfessionCode));
    }
}
