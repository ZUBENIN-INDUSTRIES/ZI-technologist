using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using ZiTech.App.Shell;
using ZiTech.App.UI.Effects;
using ZiTech.App.ViewModels;
using ZiTech.App.Views.Navigator;
using ZiTech.Core.Model;
using ZiTech.Core.Ops;
using ZiTech.Core.Text;
using ZiTech.Documents;
using ZiTech.Storage;

namespace ZiTech.App.Views.Technology;

/// <summary>Строка «Текста технологии»: служебный символ карты (А, Б, О, Т, Р), текст и узел-источник.</summary>
public sealed record TechLine(string Symbol, string Text, Guid? SourceId, bool IsHeader = false);

/// <summary>
/// Собранный текст операции, как он уходит в маршрутную карту: строки берутся из <see cref="RouteText.Lines"/> — того же
/// источника, по которому МК строит свои ряды (параметры карты МК этого ТП, переходы печатаются всегда).
/// А — номер, код и наименование операции; Б — оборудование (код, наименование, модель) и профессия пары; О, Т, Р и
/// комментарии — дословно как в карте. Для перехода и ресурса показывается их операция; для ТП — вся карта.
/// </summary>
public static class TechnologyText
{
    /// <param name="text">Печать объектов текста (размеры) по настройкам программы; null — по умолчанию.</param>
    public static IReadOnlyList<TechLine> Build(TechProcess process, object? target, TextRenderOptions? text = null)
    {
        var card = process.Cards.Cards.FirstOrDefault(c => c.FormId == FormIds.RouteCard);
        var settings = CardSettings.From(card?.Options);
        settings.PrintSteps = true;
        var options = settings.TextOptions(new DocContext { Text = text ?? new TextRenderOptions() });
        var lines = RouteText.Lines(process, settings, options, card?.ExcludedOperations);

        Operation? only = target switch
        {
            Operation op => op,
            ProcessNode n => OperationOf(process, n),
            Equipment or Worker or Tooling => ObjectPath.OwnerOf(process, target) is { } owner ? OperationOf(process, owner) : null,
            _ => null,
        };
        if (target is not TechProcess && only is null) return [];
        return lines
            .Where(l => only is null || ReferenceEquals(l.Operation, only))
            .Select(ToTechLine)
            .ToList();
    }

    private static TechLine ToTechLine(RouteLine l) => l.Kind switch
    {
        RouteLineKind.Operation => new TechLine(l.Symbol, Join(l.Operation!.Number, l.Text) is { Length: > 0 } h ? h : "Операция", l.SourceId, IsHeader: true),
        RouteLineKind.Equipment => new TechLine(l.Symbol, Join(l.Text, l.Worker is { } w ? WorkerText(w) : ""), l.SourceId),
        _ => new TechLine(l.Symbol, l.Text, l.SourceId),
    };

    /// <summary>Профессия пары Б (в карте — графы «Проф.», «Р»): «19149 Токарь, 4 р.».</summary>
    private static string WorkerText(Worker w) =>
        Join(w.ProfessionCode, w.Profession) + ((w.Grade ?? "").Trim() is { Length: > 0 } g ? $", {g} р." : "");

    private static string Join(params string?[] parts) =>
        string.Join(" ", parts.Select(x => (x ?? "").Trim()).Where(x => x.Length > 0));

    private static Operation? OperationOf(TechProcess process, ProcessNode node)
    {
        for (ProcessNode? n = node; n is not null; n = process.Locate(n.Id) is { Parent: ProcessNode parent } ? parent : null)
            if (n is Operation op) return op;
        return null;
    }
}

/// <summary>Вкладка «Текст технологии»: собранный текст операции; строки выбранного перехода подсвечены.</summary>
public sealed class TechnologyTextTabProvider(AppSettings settings) : IEditorTabProvider
{
    public string Id => "technology.text";
    public string Title => "Текст технологии";
    public int Order => 42;
    public bool AppliesTo(object target) => target is TechProcess or Operation or Step or Equipment or Worker or Tooling;
    public FrameworkElement Create(EditorContext context) => new TechnologyTextView(context.Document, context.Target, new TextRenderOptions
    {
        AlwaysInBrackets = settings.DimensionsInBrackets,
        AsOnDrawing = settings.DimensionsAsOnDrawing,
    });
}

/// <summary>Вид «Текста технологии»: таблица «символ | текст» на панели, обновляется после правки.</summary>
public sealed class TechnologyTextView : ScrollViewer, IDisposable
{
    private readonly DocumentViewModel _doc;
    private readonly object _target;
    private readonly StackPanel _rows = new();

    private readonly TextRenderOptions? _text;

    /// <summary>Длина строки абзаца — для чтения; сама карточка тянется на всю ширину.</summary>
    private const double ParagraphMaxWidth = 960;

    public TechnologyTextView(DocumentViewModel doc, object target, TextRenderOptions? text = null)
    {
        _doc = doc;
        _target = target;
        _text = text;
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        var card = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = Theme.RadiusPanel,
            Padding = new Thickness(0, 6, 0, 6),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Child = _rows,
        };
        card.SetResourceReference(Border.BackgroundProperty, "Zs.Panel");
        card.SetResourceReference(Border.BorderBrushProperty, "Zs.Border");
        Content = card;
        AutomationPropertiesName("Текст технологии");
        _doc.Changed += OnChanged;
        Fill();
    }

    /// <summary>Строки, которые сейчас показаны (для проверок).</summary>
    public IReadOnlyList<TechLine> Lines { get; private set; } = [];

    private void AutomationPropertiesName(string name) => System.Windows.Automation.AutomationProperties.SetName(this, name);

    private void OnChanged(object? sender, EventArgs e) => Fill();

    private void Fill()
    {
        _rows.Children.Clear();
        Lines = TechnologyText.Build(_doc.Process, _target, _text);
        var highlight = HighlightIds();
        if (Lines.Count == 0)
        {
            var empty = new TextBlock { Text = "Текста пока нет: добавьте операцию, оборудование и переходы.", Margin = new Thickness(16, 8, 16, 8) };
            empty.SetResourceReference(TextBlock.ForegroundProperty, "Zs.Muted");
            _rows.Children.Add(empty);
            return;
        }
        foreach (var line in Lines)
        {
            var row = new Grid { Margin = new Thickness(0, line.IsHeader && _rows.Children.Count > 0 ? 8 : 0, 0, 0) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var sym = new TextBlock { Text = line.Symbol, Margin = new Thickness(16, 3, 0, 3) };
            sym.SetResourceReference(TextBlock.ForegroundProperty, "Zs.Muted");
            var text = new TextBlock
            {
                Text = line.Text,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = ParagraphMaxWidth,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(line.Symbol is "О" or "А" or "Б" ? 0 : 24, 3, 16, 3),
                FontWeight = line.IsHeader ? FontWeights.Bold : FontWeights.Normal,
            };
            text.SetResourceReference(TextBlock.ForegroundProperty, line.Symbol is "Т" or "Р" ? "Zs.TextSecondary" : "Zs.Text");
            Grid.SetColumn(text, 1);
            row.Children.Add(sym);
            row.Children.Add(text);
            if (line.SourceId is { } id && highlight.Contains(id)) row.SetResourceReference(Panel.BackgroundProperty, "Zs.Selection");
            else row.Background = Brushes.Transparent;
            _rows.Children.Add(row);
        }
    }

    /// <summary>Подсветка: выбранный переход (и строки, что от него), у ресурса — его переход.</summary>
    private HashSet<Guid> HighlightIds() => _target switch
    {
        Step s => [s.Id, .. s.Children.Select(c => c.Id)],
        Tooling t when ObjectPath.OwnerOf(_doc.Process, t) is Step owner => [owner.Id],
        Equipment e => [e.Id],
        Worker w => [w.Id],
        _ => [],
    };

    public void Dispose() => _doc.Changed -= OnChanged;
}

/// <summary>Подключение: <c>services.AddTechnologyText()</c>.</summary>
public static class TechnologyModule
{
    public static IServiceCollection AddTechnologyText(this IServiceCollection services)
    {
        services.AddSingleton<IEditorTabProvider, TechnologyTextTabProvider>();
        return services;
    }
}
