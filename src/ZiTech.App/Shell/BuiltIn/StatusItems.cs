using System.Windows;
using System.Windows.Controls;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Navigator;

namespace ZiTech.App.Shell.BuiltIn;

/// <summary>Строка состояния: «Операций: N» и «Добавлено объектов: N» (созданных в этом сеансе) активного ТП.</summary>
public sealed class ProcessCountsStatusItem : IStatusBarItemProvider
{
    public string Id => "shell.counts";
    public int Order => 20;

    /// <summary>Текст для документа (null — документа нет).</summary>
    public static string? Text(DocumentViewModel? doc) => doc is null ? null
        : $"Операций: {doc.Process.Operations().Count()}    Добавлено объектов: {SessionMarks.For(doc).AddedCount(doc.Process)}";

    public FrameworkElement Create(IShell shell)
    {
        var text = new TextBlock { ToolTip = "Число операций ТП и объектов, добавленных в этом сеансе (отмечены полоской в дереве)" };
        if (Application.Current?.TryFindResource("ZsStatusText") is Style st) text.Style = st;
        DocumentViewModel? doc = null;
        void Update()
        {
            var t = Text(doc);
            text.Text = t ?? "";
            text.Visibility = t is null ? Visibility.Collapsed : Visibility.Visible;
        }
        void OnChanged(object? s, EventArgs e) => Update();
        void Rebind()
        {
            if (doc is not null) doc.Changed -= OnChanged;
            doc = shell.ActiveDocument;
            if (doc is not null)
            {
                SessionMarks.For(doc);   // снимок «как открыли» — до первой правки
                doc.Changed += OnChanged;
            }
            Update();
        }
        shell.ActiveDocumentChanged += (_, _) => Rebind();
        Rebind();
        return text;
    }
}
