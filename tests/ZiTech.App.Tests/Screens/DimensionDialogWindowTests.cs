using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ZiTech.App.Tests.Hints;
using ZiTech.App.Views.Dialogs;
using ZiTech.Core.Text;

namespace ZiTech.App.Tests.Screens;

/// <summary>Окно «Размер»: предпросмотр по каждому символу, сетки всех полей допуска, ничего не обрезано.</summary>
[Collection(WpfCollection.Name)]
public sealed class DimensionDialogWindowTests(WpfApp wpf)
{
    [Fact]
    public void Preview_follows_typing_grids_show_all_fields_and_nothing_is_clipped()
    {
        wpf.Run(() =>
        {
            var vm = new DimensionDialogViewModel(new DimensionObj());
            var window = new InlineObjectWindow(vm) { Left = -20000, ShowActivated = false };
            window.Show();
            try
            {
                window.UpdateLayout();
                var boxes = InlineObjectWindow.Descendants<TextBox>(window).ToList();
                TextBox Box(string key) => boxes.Single(b => ZiTech.App.UI.Hints.Hint.GetKey(b) == key);
                var preview = (TextBlock)window.FindName("PreviewText");

                // Ввод по символу — предпросмотр меняется сразу, без потери фокуса.
                var nominal = Box("inline.nominal");
                nominal.Text = "5";
                Assert.Equal("5", preview.Text);
                nominal.Text = "55";
                Assert.Equal("55", preview.Text);
                Box("inline.deviationText").Text = "js";
                Box("inline.gradeText").Text = "6";
                Assert.Equal("55±0,0095", preview.Text);
                Assert.Equal("0,0095", Box("inline.upperDeviation").Text);
                window.UpdateLayout();
                var grids = InlineObjectWindow.Descendants<ListBox>(window).ToList();
                Assert.Equal(2, grids.Count);
                Assert.Equal("js", grids[0].SelectedItem);
                Assert.Equal(6, grids[1].SelectedItem);
                Assert.Equal(Tolerances.ShaftDeviations.Count, grids[0].Items.Count);

                // Клик в сетке (выбор элемента) — поле текста и предпросмотр.
                grids[0].SelectedItem = "g";
                Assert.Equal("g", Box("inline.deviationText").Text);
                Assert.Equal("55-0,01/-0,029", preview.Text.Replace("−", "-"));
                vm.IncludeGrade = true;
                Assert.StartsWith("55g6", preview.Text);
                Box("inline.lowerDeviation").Text = "-0,03";
                Assert.Contains("0,03", preview.Text);

                window.UpdateLayout();
                Snapshot(window, "dimension-dialog.png");

                // Ничего не обрезано: каждый элемент управления целиком в окне и не урезан ячейкой разметки.
                var root = (FrameworkElement)window.Content;
                var clipped = new List<string>();
                foreach (var e in Walk(root).OfType<FrameworkElement>()
                             .Where(e => e is Control or TextBlock && e.IsVisible && e.ActualWidth > 0)
                             .Where(e => e is not ScrollBar && !IsInsideTemplate(e)))
                {
                    var r = e.TransformToAncestor(root).TransformBounds(new Rect(e.RenderSize));
                    var name = $"{e.GetType().Name} «{(e as ContentControl)?.Content ?? (e as TextBlock)?.Text ?? ZiTech.App.UI.Hints.Hint.GetKey(e)}»";
                    if (r.Left < -0.5 || r.Right > root.ActualWidth + 0.5) clipped.Add($"{name}: за краем окна {r}");
                    else if (LayoutInformation.GetLayoutClip(e) is { } clip && clip.Bounds.Width + 0.5 < e.ActualWidth)
                        clipped.Add($"{name}: урезан до {clip.Bounds.Width:0} из {e.ActualWidth:0}");
                }
                Assert.True(clipped.Count == 0, string.Join(Environment.NewLine, clipped));
                Assert.Empty(HintAudit.Missing(window));
            }
            finally { window.Close(); }
        });
    }

    private static bool IsInsideTemplate(FrameworkElement e) => e.TemplatedParent is Control;

    private static IEnumerable<DependencyObject> Walk(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var c = VisualTreeHelper.GetChild(root, i);
            yield return c;
            foreach (var d in Walk(c)) yield return d;
        }
    }

    /// <summary>Снимок окна, если задана папка ZITECH_SNAPSHOT_DIR.</summary>
    private static void Snapshot(Window window, string file)
    {
        if (Environment.GetEnvironmentVariable("ZITECH_SNAPSHOT_DIR") is not { Length: > 0 } dir) return;
        var root = (FrameworkElement)window.Content;
        var bmp = new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth), (int)Math.Ceiling(root.ActualHeight), 96, 96, PixelFormats.Pbgra32);
        bmp.Render(root);
        Directory.CreateDirectory(dir);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bmp));
        using var fs = File.Create(Path.Combine(dir, file));
        png.Save(fs);
    }
}
