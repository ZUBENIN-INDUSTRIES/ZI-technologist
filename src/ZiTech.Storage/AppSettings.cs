using System.Text.Json;
using System.Text.Json.Serialization;

namespace ZiTech.Storage;

/// <summary>
/// Настройки программы — <c>%AppData%\ZI-technologist\settings.json</c>.
/// Модулю нужна своя настройка без правки этого класса — пусть хранит её в <see cref="Extra"/> под ключом «модуль.имя».
/// </summary>
public sealed class AppSettings
{
    /// <summary>Папка данных программы в %AppData%.</summary>
    public static string AppDataFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ZI-technologist");

    /// <summary>Папка локальных данных (восстановление, блокировки) в %LocalAppData%.</summary>
    public static string LocalDataFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZI-technologist");

    public static string DefaultPath => Path.Combine(AppDataFolder, "settings.json");

    // ── Общие ──
    /// <summary>Размер шрифта интерфейса, пт.</summary>
    public double UiFontSize { get; set; } = 13;
    /// <summary>Тема интерфейса: <c>"dark"</c> (по умолчанию) или <c>"light"</c>.</summary>
    public string UiTheme { get; set; } = "dark";
    /// <summary>Папка ТП по умолчанию; пусто — «Документы».</summary>
    public string DefaultFolder { get; set; } = "";
    public bool RestoreOpenDocuments { get; set; }
    public bool AutosaveEnabled { get; set; } = true;
    public int AutosaveMinutes { get; set; } = 10;
    /// <summary>По тому же таймеру сохранять сам файл .zit изменённых документов, у которых есть путь.</summary>
    public bool AutosaveToFile { get; set; } = true;
    /// <summary>Сколько последних файлов показывать на «Домой».</summary>
    public int RecentCount { get; set; } = 20;

    // ── Выходная документация ──
    public bool DimensionsAsOnDrawing { get; set; }
    public bool DimensionsInBrackets { get; set; }
    /// <summary>Наименование предприятия для штампа (пусто, пока пользователь не впишет).</summary>
    public string Organization { get; set; } = "";
    /// <summary>Шрифт карт; пусто — «GOST type A», если установлен, иначе «GOST type B», иначе Arial Italic.</summary>
    public string CardFont { get; set; } = "";

    // ── КОМПАС ──
    public string KompasPath { get; set; } = "";
    /// <summary>
    /// Как часто сверять размеры-ссылки активного ТП с чертежами КОМПАС, мин; 0 — не сверять по таймеру
    /// (только кнопкой «Обновить из КОМПАС»). Нет в старом settings.json — 0.
    /// </summary>
    public int KompasSyncMinutes { get; set; }
    /// <summary>
    /// «КОМПАС → Эскиз → Без рамки»: эскиз из чертежа — только сам чертёж (виды и ТТ), без рамки и основной надписи.
    /// Нет в старом settings.json — false.
    /// </summary>
    public bool KompasNoFrame { get; set; }

    // ── Состояние окна ──
    public WindowLayout Layout { get; set; } = new();
    /// <summary>Показывать «Подсказочный маршрут» внизу окна документа (Сервис → Вид).</summary>
    public bool ShowWorkflowGuide { get; set; } = true;
    public List<RecentItem> RecentFiles { get; set; } = [];
    /// <summary>Документы, открытые при выходе (для «Восстанавливать открытые документы»).</summary>
    public List<string> OpenDocuments { get; set; } = [];

    /// <summary>Настройки модулей: «модуль.имя» → значение.</summary>
    public Dictionary<string, string> Extra { get; set; } = [];

    /// <summary>Файл, из которого настройки загружены и куда сохраняются.</summary>
    [JsonIgnore] public string FilePath { get; private set; } = DefaultPath;

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Загрузить; нет файла или он испорчен — настройки по умолчанию (испорченный файл не падает программу).</summary>
    public static AppSettings Load(string? path = null)
    {
        path ??= DefaultPath;
        AppSettings? s = null;
        try
        {
            if (File.Exists(path))
                s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Json);
        }
        catch (JsonException) { }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        s ??= new AppSettings();
        s.FilePath = path;
        s.Layout ??= new WindowLayout();
        s.RecentFiles ??= [];
        s.OpenDocuments ??= [];
        s.Extra ??= [];
        if (string.IsNullOrWhiteSpace(s.UiTheme)) s.UiTheme = "dark";
        if (s.AutosaveMinutes < 1) s.AutosaveMinutes = 10;
        if (s.RecentCount < 1) s.RecentCount = 20;
        if (s.KompasSyncMinutes < 0) s.KompasSyncMinutes = 0;
        return s;
    }

    /// <summary>Сохранить в <see cref="FilePath"/> (через временный файл).</summary>
    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var temp = FilePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(this, Json));
        File.Move(temp, FilePath, true);
    }
}

/// <summary>Размеры и видимость панелей главного окна. Умолчания — первый запуск (дерево 380, правая панель скрыта).</summary>
public sealed class WindowLayout
{
    public double NavigatorWidth { get; set; } = 380;
    public double RightPanelWidth { get; set; } = 380;
    public double BottomPanelHeight { get; set; } = 180;
    public bool RightPanelVisible { get; set; }
    /// <summary>Id выбранной вкладки правой панели (<c>sketch.panel</c>, <c>documents.preview</c>); null — «Документация».</summary>
    public string? RightPanelTab { get; set; }
    public bool BottomPanelVisible { get; set; } = true;
    public bool Maximized { get; set; }
    public double Width { get; set; } = 1400;
    public double Height { get; set; } = 880;
}

/// <summary>Последний открытый файл.</summary>
public sealed record RecentItem(string Path, string Title, DateTime OpenedAt);
