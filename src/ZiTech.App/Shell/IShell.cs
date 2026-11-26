using System.Windows;
using ZiTech.App.ViewModels;
using ZiTech.Core.Model;
using ZiTech.Storage;

namespace ZiTech.App.Shell;

/// <summary>
/// Оболочка главного окна для модулей: активный документ, открытие/сохранение, сообщения, служебные вкладки.
/// Получается через DI (<c>IShell</c> в конструкторе вкладчика или провайдера). Все методы — только из UI-потока.
/// </summary>
public interface IShell
{
    /// <summary>Документ активной вкладки; null — активна «Домой» или служебная вкладка.</summary>
    DocumentViewModel? ActiveDocument { get; }

    /// <summary>Сменился активный документ (или активна не-документная вкладка).</summary>
    event EventHandler? ActiveDocumentChanged;

    /// <summary>Все открытые документы в порядке вкладок.</summary>
    IReadOnlyList<DocumentViewModel> Documents { get; }

    /// <summary>Диалоги по-русски: вопросы, сообщения, выбор файлов.</summary>
    IDialogService Dialogs { get; }

    /// <summary>Новый ТП в новой вкладке (Ctrl+N).</summary>
    DocumentViewModel NewDocument();

    /// <summary>
    /// Открыть файл: .zit или формат любого зарегистрированного <see cref="IProcessImporter"/>.
    /// Уже открытый — активируется. Ошибка — сообщение пользователю и null.
    /// </summary>
    DocumentViewModel? OpenFile(string path);

    /// <summary>
    /// Показать готовый ТП новой вкладкой (импорт, восстановление, данные из КОМПАС).
    /// <paramref name="path"/> null — документ ещё не сохранялся; <paramref name="markDirty"/> — пометить «•».
    /// </summary>
    DocumentViewModel OpenProcess(TechProcess process, ZitAssets assets, string? path, bool markDirty);

    /// <summary>Сохранить (без пути или только для чтения — как «Сохранить как»). false — отменено или ошибка (сообщение уже показано).</summary>
    bool Save(DocumentViewModel doc);

    /// <summary>«Сохранить как» в .zit.</summary>
    bool SaveAs(DocumentViewModel doc);

    /// <summary>Закрыть вкладку документа; изменённый — с вопросом Да/Нет/Отмена. false — пользователь отменил.</summary>
    bool CloseDocument(DocumentViewModel doc);

    /// <summary>Показать вкладку «Домой».</summary>
    void ShowHome();

    /// <summary>
    /// Открыть (или активировать, если уже открыта) служебную вкладку — настройки, справочники, просмотр PDF.
    /// <paramref name="id"/> — ключ вкладки; <paramref name="create"/> вызывается только при первом открытии.
    /// </summary>
    void ShowToolTab(string id, string title, Func<FrameworkElement> create);

    /// <summary>Правая панель окна документа («Эскиз», «Документация») развёрнута. У заглушек — всегда свёрнута.</summary>
    bool RightPanelVisible { get => false; set { } }

    /// <summary>Развернуть правую панель и выбрать её вкладку по Id провайдера (<see cref="IRightPanelProvider.Id"/>).</summary>
    void ShowRightPanel(string panelId) => RightPanelVisible = true;

    /// <summary>Запись в нижнюю панель «Сообщения».</summary>
    void Log(string text, MessageSeverity severity = MessageSeverity.Info);
}

/// <summary>Важность сообщения.</summary>
public enum MessageSeverity { Info, Warning, Error }

/// <summary>Ответ на «Сохранить изменения?».</summary>
public enum SaveChoice { Save, Discard, Cancel }

/// <summary>Диалоги оболочки (все тексты и кнопки по-русски).</summary>
public interface IDialogService
{
    /// <summary>«Сохранить изменения в …?» — Да / Нет / Отмена.</summary>
    SaveChoice AskSave(string documentTitle);

    /// <summary>Вопрос Да/Нет.</summary>
    bool Confirm(string text, string title = "ZI-technologist");

    void Info(string text, string title = "ZI-technologist");

    void Error(string text, string title = "ZI-technologist — ошибка");

    /// <summary>Выбор файла для открытия; <paramref name="filter"/> в формате WPF («Описание|*.ext|…»).</summary>
    string? OpenFile(string filter, string? initialFolder = null);

    /// <summary>Выбор файла для сохранения.</summary>
    string? SaveFile(string filter, string defaultName, string? initialFolder = null);
}
