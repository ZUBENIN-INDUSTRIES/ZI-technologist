using System.IO;
using ZiTech.App.ViewModels;
using ZiTech.Core.Drawings;
using ZiTech.Core.Model;
using ZiTech.Core.Text;

namespace ZiTech.App.Views.StepText;

/// <summary>
/// Действия с размерами-ссылками на чертёж КОМПАС из редактора текста (контекстное меню размера).
/// Реализация — <c>Views/Kompas/DrawingLinks</c>; без неё (тесты, модуль не подключён) меню ссылки нет.
/// </summary>
public interface IDimensionLinkActions
{
    /// <summary>«было → стало» после последнего обновления в этом сеансе; null — не запомнено.</summary>
    string? ChangeNote(Guid dimensionId);

    /// <summary>Перепривязать: включить режим «Размеры чертежа», следующий щелчок по размеру на эскизе — новая цель ссылки.</summary>
    void BeginRelink(DocumentViewModel doc, ProcessNode node, Guid dimensionId);

    /// <summary>«Принять изменения»: снять пометки «изменён» во всём ТП (один шаг отмены). false — пометок нет.</summary>
    bool Acknowledge(DocumentViewModel doc);
}

/// <summary>Как размер-ссылка выглядит в редакторе: цвет, толщина черты под ним и подсказка.</summary>
public static class DimensionLinkMarks
{
    public const string RelinkHeader = "Перепривязать";
    public const string AcceptHeader = "Принять изменения";

    /// <summary>Ресурс цвета текста и черты: обычная — акцент, изменён — предупреждение, потерян — ошибка.</summary>
    public static string BrushKey(DrawingLink link) => link.Status switch
    {
        DrawingLinkStatus.Changed => "Zs.Warning",
        DrawingLinkStatus.Lost => "Zs.Error",
        _ => "Zs.Accent",
    };

    /// <summary>Толщина черты под размером: тонкая у обычной ссылки, заметная у пометок.</summary>
    public static double LineThickness(DrawingLink link) => link.Status == DrawingLinkStatus.Ok ? 1 : 2;

    /// <summary>Подсказка при наведении.</summary>
    public static string ToolTip(DimensionObj d, string? changeNote)
    {
        var link = d.Link!;
        var file = string.IsNullOrEmpty(link.CdwPath) ? "КОМПАС" : Path.GetFileName(link.CdwPath);
        return link.Status switch
        {
            DrawingLinkStatus.Changed => (changeNote is null
                    ? $"Размер изменён в чертеже «{file}» при последнем обновлении."
                    : $"Размер изменён в чертеже «{file}»: {changeNote}.")
                + "\nПравая кнопка — «Принять изменения».",
            DrawingLinkStatus.Lost =>
                $"Ссылка потеряна: размера нет в чертеже «{file}», осталось последнее значение.\n"
                + "Правая кнопка — «Перепривязать», затем щёлкните размер на эскизе.",
            _ => $"Размер из чертежа «{file}» — обновляется кнопкой «Обновить из КОМПАС».\nДвойной щелчок — правка.",
        };
    }

    /// <summary>Отпечаток показанных ссылок: сверка меняет размеры на месте, и редактор по нему видит, что пора перерисовать.</summary>
    public static string Signature(RichText text) =>
        string.Join("|", text.Objects.OfType<DimensionObj>().Where(d => d.Link is not null)
            .Select(d => $"{d.Id}:{d.Before}{d.ValueText()}{d.After}:{d.Link!.Status}"));
}
