using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using ZiTech.App.Shell;
using ZiTech.App.Views.Editors;
using ZiTech.Core.Model;

namespace ZiTech.App.Views.Calc;

/// <summary>
/// Вкладка «Трудовое нормирование» (DataContext — <see cref="NormViewModel"/>). Колонки: Наименование, То, Тв, Ктв,
/// а обс, а отл, Тшт, Тпз, ОП, Тшт.к; введённые вручную значения выделены жирным.
/// </summary>
public sealed class NormView : UserControl
{
    public NormView()
    {
        var grid = new DataGrid
        {
            AutoGenerateColumns = false,
            CanUserAddRows = false,
            CanUserDeleteRows = false,
            HeadersVisibility = DataGridHeadersVisibility.Column,
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
            SelectionUnit = DataGridSelectionUnit.Cell,
            SelectionMode = DataGridSelectionMode.Single,
            Margin = new Thickness(0, 4, 0, 0),
        };
        grid.SetBinding(ItemsControl.ItemsSourceProperty, new Binding(nameof(NormViewModel.Rows)));
        grid.SetBinding(DataGrid.IsReadOnlyProperty, new Binding(nameof(NormViewModel.CanEdit)) { Converter = InvertBool.Instance });

        grid.Columns.Add(new DataGridTextColumn
        {
            Header = "Наименование",
            Binding = new Binding(nameof(NormRow.Name)) { Mode = BindingMode.OneWay },
            IsReadOnly = true,
            Width = new DataGridLength(1, DataGridLengthUnitType.Star),
            MinWidth = 220,
        });
        AddColumn(grid, "То, мин", nameof(NormRow.To), nameof(NormRow.ToManual), "Основное время: сумма по переходам или своё значение");
        AddColumn(grid, "Тв, мин", nameof(NormRow.Tv), nameof(NormRow.TvManual), "Вспомогательное время");
        AddColumn(grid, "К тв", nameof(NormRow.Ktv), nameof(NormRow.KtvManual), "Коэффициент вспомогательного времени (по умолчанию 1)");
        AddColumn(grid, "а обс, %", nameof(NormRow.ServicePct), nameof(NormRow.ServicePctManual), "Обслуживание: по умолчанию из карточки оборудования");
        AddColumn(grid, "а отл, %", nameof(NormRow.RestPct), nameof(NormRow.RestPctManual), "Отдых и личные надобности");
        AddColumn(grid, "Тшт, мин", nameof(NormRow.Tsht), nameof(NormRow.TshtManual), "(То + Тв·Ктв)·(1 + (а обс + а отл)/100); ручное значение важнее");
        AddColumn(grid, "Тпз, мин", nameof(NormRow.Tpz), nameof(NormRow.TpzManual), "Подготовительно-заключительное время");
        AddColumn(grid, "ОП", nameof(NormRow.BatchSize), nameof(NormRow.BatchSizeManual), "Объём партии (по умолчанию 1)");
        AddColumn(grid, "Тшт.к, мин", nameof(NormRow.Tshtk), nameof(NormRow.TshtkManual), "Тшт + Тпз/ОП; ручное значение важнее");

        // Цвета таблицы — из темы: фон Zs.Panel, текст Zs.Text, линии Zs.Border, выделенная ячейка Zs.Selection.
        grid.SetResourceReference(Control.BackgroundProperty, "Zs.Panel");
        grid.SetResourceReference(Control.ForegroundProperty, "Zs.Text");
        grid.SetResourceReference(Control.BorderBrushProperty, "Zs.Border");
        grid.SetResourceReference(DataGrid.HorizontalGridLinesBrushProperty, "Zs.Border");
        grid.RowStyle = RowStyle();
        if (Application.Current?.TryFindResource("ZsDataGridCell") is Style cell) grid.CellStyle = cell;

        var summary = new TextBlock { Margin = new Thickness(2, 8, 0, 0) };
        var muted = Application.Current?.TryFindResource("MutedText") as Style;
        if (muted is not null) summary.Style = muted;
        summary.SetBinding(TextBlock.TextProperty, new Binding(nameof(NormViewModel.Summary)) { Mode = BindingMode.OneWay });

        var hint = new TextBlock
        {
            Margin = new Thickness(2, 4, 0, 0),
            TextWrapping = TextWrapping.Wrap,
            Text = "Ячейка с вручную введённым значением выделена жирным. Чтобы вернуть расчёт, очистите ячейку или введите 0.",
        };
        if (muted is not null) hint.Style = muted;

        var dock = new DockPanel();
        var badge = new ZiTech.App.UI.Controls.InDevelopmentBadge { Margin = new Thickness(2, 4, 0, 4) };
        DockPanel.SetDock(badge, Dock.Top);
        dock.Children.Add(badge);
        DockPanel.SetDock(summary, Dock.Bottom);
        DockPanel.SetDock(hint, Dock.Bottom);
        dock.Children.Add(summary);
        dock.Children.Add(hint);
        dock.Children.Add(grid);
        Content = dock;
    }

    private static void AddColumn(DataGrid grid, string header, string valueProperty, string manualProperty, string tip)
    {
        var element = new Style(typeof(TextBlock));
        element.Setters.Add(new Setter(FrameworkElement.ToolTipProperty, tip));
        element.Setters.Add(new Setter(TextBlock.HorizontalAlignmentProperty, HorizontalAlignment.Right));
        element.Setters.Add(new Setter(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center));
        var manual = new DataTrigger { Binding = new Binding(manualProperty), Value = true };
        manual.Setters.Add(new Setter(TextBlock.FontWeightProperty, FontWeights.Bold));
        element.Triggers.Add(manual);

        var editing = new Style(typeof(TextBox), (Style?)Application.Current?.TryFindResource(typeof(TextBox)));
        editing.Setters.Add(new Setter(TextBox.TextAlignmentProperty, TextAlignment.Right));
        // Редактор ячейки — по высоте строки: без отступов и минимальной высоты поля формы.
        editing.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(4, 0, 4, 0)));
        editing.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 0.0));
        editing.Setters.Add(new Setter(FrameworkElement.MinWidthProperty, 0.0));
        // Подсказки в ячейке: значения, уже введённые в это поле (история).
        editing.Setters.Add(new Setter(ZiTech.App.UI.Autocomplete.Autocomplete.FieldProperty, "norm." + char.ToLowerInvariant(valueProperty[0]) + valueProperty[1..]));

        grid.Columns.Add(new DataGridTextColumn
        {
            Header = header,
            Binding = new Binding(valueProperty) { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.LostFocus },
            ElementStyle = element,
            EditingElementStyle = editing,
            Width = new DataGridLength(96),
        });
    }

    private static Style RowStyle()
    {
        // Не неявный стиль строки (его фон — системный белый): строка темы из Effects.xaml.
        var style = new Style(typeof(DataGridRow), (Style?)Application.Current?.TryFindResource("ZsDataGridRow"));
        var root = new DataTrigger { Binding = new Binding(nameof(NormRow.IsRoot)), Value = true };
        root.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
        style.Triggers.Add(root);
        return style;
    }
}

/// <summary>Вкладка «Нормирование» (трудовое нормирование) на корне ТП, операции и переходе.</summary>
public sealed class NormTabProvider : IEditorTabProvider
{
    public string Id => "norm";
    public string Title => "Нормирование";
    public int Order => 40;
    public bool AppliesTo(object target) => target is TechProcess or Operation or Step;

    public FrameworkElement Create(EditorContext context) =>
        new NormView { DataContext = new NormViewModel(context.Document, context.Target) };
}
