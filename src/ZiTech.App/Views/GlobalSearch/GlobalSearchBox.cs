using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Wpf.Ui.Controls;
using ZiTech.App.Shell;
using ZiTech.App.ViewModels;
using ListBox = System.Windows.Controls.ListBox;
using TextBlock = System.Windows.Controls.TextBlock;
using TextBox = Wpf.Ui.Controls.TextBox;

namespace ZiTech.App.Views.GlobalSearch;

/// <summary>
/// Поле «Поиск по справочникам Ctrl+K» в строке вкладок документов: список находок под полем (вид, код, название, «Мои» /
/// «Стандарт»), ↑↓ — выбор, Enter — вставить в выбранный объект активного ТП, Esc — закрыть.
/// </summary>
public sealed class GlobalSearchBox : Grid
{
    private readonly GlobalSearchModel _model;
    private readonly IShell _shell;
    private readonly TextBox _box;
    private readonly Popup _popup;
    private readonly ListBox _list = new() { MaxHeight = 360, BorderThickness = new Thickness(0) };
    private readonly TextBlock _hint = new() { Margin = new Thickness(10, 6, 10, 6), FontSize = 12, TextWrapping = TextWrapping.Wrap };
    private readonly DispatcherTimer _debounce;

    public GlobalSearchBox(GlobalSearchModel model, IShell shell)
    {
        _model = model;
        _shell = shell;
        Width = 260;
        _box = new TextBox
        {
            PlaceholderText = "Поиск по справочникам  Ctrl+K",
            Icon = new SymbolIcon { Symbol = SymbolRegular.Search24, FontSize = 14 },
            ClearButtonEnabled = true,
            FontSize = 12,
            Padding = new Thickness(6, 3, 6, 3),
            MinHeight = 28,
            ToolTip = "Найти операцию, профессию, станок, материал… во всех справочниках (свои и стандартные). "
                      + "Enter — вставить в выбранный объект: операция → название и код, станок → оборудование, профессия → исполнитель.",
        };
        AutomationProperties.SetName(_box, "Поиск по справочникам");
        AutomationProperties.SetAutomationId(_box, "shell.globalSearch");
        Children.Add(_box);

        _hint.SetResourceReference(TextBlock.ForegroundProperty, "Zs.Muted");
        var content = new DockPanel { Width = 460 };
        DockPanel.SetDock(_hint, Dock.Bottom);
        content.Children.Add(_hint);
        content.Children.Add(_list);
        _list.SetResourceReference(Control.BackgroundProperty, "Zs.Panel");
        _list.SetResourceReference(Control.ForegroundProperty, "Zs.Text");
        var frame = new Border { BorderThickness = new Thickness(1), CornerRadius = ZiTech.App.UI.Effects.Theme.RadiusControl, Padding = new Thickness(2), Child = content };
        frame.SetResourceReference(Border.BackgroundProperty, "Zs.Panel");
        frame.SetResourceReference(Border.BorderBrushProperty, "Zs.Border");
        _popup = new Popup
        {
            PlacementTarget = _box,
            Placement = PlacementMode.Bottom,
            HorizontalOffset = -200,
            StaysOpen = false,
            AllowsTransparency = true,
            Child = frame,
        };
        Children.Add(_popup);

        _debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        _debounce.Tick += (_, _) => { _debounce.Stop(); Refresh(); };
        _box.TextChanged += (_, _) => { _debounce.Stop(); _debounce.Start(); };
        _box.PreviewKeyDown += OnKey;
        _list.PreviewKeyDown += OnKey;
        _list.MouseDoubleClick += (_, _) => ApplySelected();
    }

    /// <summary>Находки, которые сейчас в списке.</summary>
    public IReadOnlyList<GlobalHit> Hits { get; private set; } = [];

    /// <summary>Ctrl+K: поставить курсор в поле и выделить текст.</summary>
    public void Open()
    {
        _box.Focus();
        Keyboard.Focus(_box);
        _box.SelectAll();
        if (Hits.Count > 0) _popup.IsOpen = true;
    }

    /// <summary>Искать сразу (без паузы) — для проверок и Enter до истечения паузы.</summary>
    public void Refresh()
    {
        Hits = _model.Search(_box.Text ?? "");
        _list.Items.Clear();
        foreach (var h in Hits) _list.Items.Add(Row(h));
        if (Hits.Count > 0) _list.SelectedIndex = 0;
        var target = _shell.ActiveDocument?.SelectedObject;
        _hint.Text = Hits.Count == 0
            ? "Ничего не найдено."
            : target is null ? "Откройте ТП, чтобы вставлять найденное." : "Enter — вставить в выбранный объект, Esc — закрыть.";
        _popup.IsOpen = (_box.Text ?? "").Trim().Length > 0;
    }

    private static ListBoxItem Row(GlobalHit h)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var name = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis };
        name.Inlines.Add(new System.Windows.Documents.Run(h.Item.Code.Length > 0 ? h.Item.Code + "  " : "") { FontWeight = FontWeights.SemiBold });
        name.Inlines.Add(new System.Windows.Documents.Run(h.Item.Name));
        var kind = new TextBlock { Text = h.KindTitle, FontSize = 11 };
        kind.SetResourceReference(TextBlock.ForegroundProperty, "Zs.Muted");
        var left = new StackPanel();
        left.Children.Add(name);
        left.Children.Add(kind);
        var badge = new Border { CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        badge.SetResourceReference(Border.BackgroundProperty, "Zs.ChipBg");
        var badgeText = new TextBlock { Text = h.SourceLabel, FontSize = 11 };
        badgeText.SetResourceReference(TextBlock.ForegroundProperty, "Zs.Accent");
        badge.Child = badgeText;
        Grid.SetColumn(badge, 1);
        grid.Children.Add(left);
        grid.Children.Add(badge);
        return new ListBoxItem { Content = grid, Tag = h, Padding = new Thickness(8, 3, 8, 3) };
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Down when Hits.Count > 0:
                _popup.IsOpen = true;
                _list.SelectedIndex = Math.Min(Hits.Count - 1, _list.SelectedIndex + 1);
                _list.ScrollIntoView(_list.SelectedItem);
                e.Handled = true;
                break;
            case Key.Up when Hits.Count > 0:
                _list.SelectedIndex = Math.Max(0, _list.SelectedIndex - 1);
                _list.ScrollIntoView(_list.SelectedItem);
                e.Handled = true;
                break;
            case Key.Enter:
                if (_debounce.IsEnabled) { _debounce.Stop(); Refresh(); }
                ApplySelected();
                e.Handled = true;
                break;
            case Key.Escape:
                _popup.IsOpen = false;
                e.Handled = true;
                break;
        }
    }

    /// <summary>Вставить выбранную находку в выбранный объект активного документа.</summary>
    public void ApplySelected()
    {
        if (_list.SelectedItem is not ListBoxItem { Tag: GlobalHit hit }) return;
        if (_shell.ActiveDocument is not DocumentViewModel doc)
        {
            _shell.Dialogs.Info("Сначала откройте или создайте ТП.");
            return;
        }
        var error = GlobalSearchModel.Apply(hit, doc.SelectedObject, doc);
        if (error is not null)
        {
            _hint.Text = error;
            return;
        }
        _shell.Log($"Из справочника вставлено: {hit.Item.Name} ({hit.KindTitle}).");
        _popup.IsOpen = false;
    }
}
