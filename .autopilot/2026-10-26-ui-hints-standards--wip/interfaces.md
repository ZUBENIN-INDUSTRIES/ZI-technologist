# Границы и правила проекта

Читает каждый исполнитель первым, затем `notes.md` (код как он есть). Имена — английские; тексты UI — русские.

## Правила проекта

1. Ничего не брать из Timeline: ни код, ни ресурсы, ни иконки, ни справочники. Стандартные данные — только из открытых источников (тексты ГОСТ/ОК, паспорта станков), у каждого набора поле `source`.
2. Дизайн — ZI-scope + макет `mockup/Main.dc.html`. Цвета в XAML только через ресурсы `Zs.*` и только `{DynamicResource …}`; в коде — `SetResourceReference` / `Theme.Brush(key)`. Свои цвета не изобретать; светлая палитра — из макета (`notes.md`, «Палитры макета»).
3. Весь UI по-русски, офлайн, никаких сетевых вызовов.
4. Стек — .NET 8 WPF + WPF-UI 4.3, без новых зависимостей. Лицензии — только MIT/BSD/Apache/MS-PL.
5. Команды: сборка `dotnet build ZiTech.sln -c Debug`; **проверка** `dotnet build ZiTech.sln -warnaserror:nullable && dotnet test ZiTech.sln`; набор тестов — `--filter FullyQualifiedName~<Имя>`. Запущенное приложение блокирует `bin/`.
6. Модуль подключается одной строкой в `App.ConfigureServices`; провайдер с тем же `Id` заменяет прежний.
7. Каждая правка модели — команда через `DocumentViewModel.Execute` (undo). Новая структурная команда — наследник `StructuralCommand`.
8. Старые `.zit` открываются: новые поля модели — необязательные, с умолчаниями.
9. Новый UI-тест-класс — `[Collection(WpfCollection.Name)]`.
10. Каждая новая кнопка и поле получает `Hint.Key` (см. ниже) и текст в `hints.ru.json` — с T05 это проверяет тест; до T05 ставь ключи сразу, тексты можно черновые.

### Договорились с пользователем — не пересматривать (из прошлой сборки, дословно)

- Свой формат файлов `.zit`: «формат файлов - создай свой, не надо копировать как у таймлайн»; «формат наших файлов будект .zit»
- Импорт `.tdoc` не делаем: «Импорт файлов Timeline .tdoc не надо делать»
- Справочники поставляются пустыми: «Справочники потом сам наполним» — **уточнено в этой сборке**: «3 ок» на «два слоя: Стандартные встроенные только для чтения + Мои пустые». Свой слой («Мои») по-прежнему пустой.
- КОМПАС — основная CAD-интеграция, но «не главный приоритет … не упирацся в эту цель сейчас»
- Сборочные ТП с «Комплектованием» — в следующую очередь
- Стек .NET 8 WPF + WPF-UI, дизайн как у ZI-scope; можно переструктурировать функции Timeline и добавлять свои («ты можещь сам добавлять или перерабатывать функционал»)
- Ничего из Timeline не копировать (код, ресурсы, справочники) — только поведение

### Решения этой сборки

- Тема по умолчанию — тёмная, есть светлая: «1 по умолчанию темную».
- Только лента, без режима «Меню и панель»: «2 ок».

## Границы, решённые в спецификации

### Тема (`src/ZiTech.App/UI/Effects`, T01)

```csharp
public enum UiTheme { Dark, Light }
public sealed record PaletteColors(Color Window, Color Panel, Color Raised, Color RaisedHover, Color Input, Color Border,
    Color Text, Color TextSecondary, Color TextDisabled, Color Muted, Color Accent, Color AccentHover, Color AccentPressed,
    Color AccentSelection, Color OnAccent, Color Selection, Color ChipBg, Color Success, Color Warning, Color Error, Color Scrim, Color GridLine);
public static class Palette { public static PaletteColors Dark { get; } public static PaletteColors Light { get; } public static PaletteColors Current { get; } }
public static class Theme {
    public static UiTheme Current { get; }
    public static event EventHandler? Changed;
    public static void Apply(Application app, UiTheme theme = UiTheme.Dark);   // можно звать повторно: подменяет кисти Zs.* и ключи WPF-UI
    public static Brush Brush(string key);                                       // текущая кисть ресурса Zs.*
    public static void ApplyFontSize(Application app, double size);              // G02: ControlContentThemeFontSize + все открытые окна
}
```
- Ключи ресурсов — прежние `Zs.*` + новые `Zs.Muted`, `Zs.Selection`, `Zs.ChipBg`. Кисти в `Application.Resources` не замороженные-статические, а заменяемые; `Effects.xaml` больше не ссылается на `x:Static Palette.*Brush`.
- `AppSettings.UiTheme` (string, `"dark"` | `"light"`, по умолчанию `"dark"`). `SettingsApplier` применяет тему и шрифт при старте и после сохранения настроек.
- Лента: «Сервис → Тема» (Тёмная / Светлая), Id `service.theme`.

### Оболочка (`src/ZiTech.App/Shell`, `MainWindow`, `Views/Document`, `Views/Navigator`, `UI/Ribbon`, T04)

```csharp
// контекстная вкладка ленты: видна, когда выбранный объект подходит
public sealed record RibbonContextTab(string Id, string Title, Func<object?, bool> AppliesTo, int Order);
public interface IRibbonContextContributor { IEnumerable<RibbonContextTab> GetContextTabs(); }   // RibbonItem.Tab = Id контекстной вкладки
// RibbonItem: новое необязательное init-свойство string? HintKey — ключ подсказки (по умолчанию $"ribbon.{Id}")
// боковая панель
public interface ISidebarItemProvider { string Id { get; } string Title { get; } SymbolRegular Icon { get; } int Order { get; } void Activate(IShell shell); }
// компоновки
public enum LayoutPreset { Standard, WideEditor, Review }   // AppSettings.Layout.Preset (string), по умолчанию Standard
// Ctrl+K
public interface IGlobalSearch { void Open(IShell shell); }
```
- Вкладка «Файл» — первая вкладка ленты (Создать, Открыть, Сохранить, Сохранить как, Последние, Печать/Экспорт, Настройки, Выход).
- Контекстные вкладки: `context.operation` «Операция», `context.step` «Переход», `context.resource` «Ресурс», `context.material` «Материал» — подсвечены акцентом, справа от обычных.
- Предпросмотр карт — вкладка редактора `documents.preview.tab` (Order последний); правая панель остаётся точкой расширения, в «Стандартной» компоновке скрыта.
- Нижняя панель — вкладки `check.panel`, `messages`, `kompas.link` («Связь с КОМПАС»: статус подключения, последние действия).
- Строка пути над вкладками редактора: `ТП › 010 Токарная › 1 Переход` — кликабельно.
- Дерево: узлы ресурсов `NavItemKind.Equipment | Worker | Tooling | Material` под операцией/переходом/«Исходные данные»; выбор ставит `DocumentViewModel.SelectedObject` = сам объект ресурса (`Equipment`, `Worker`, `Tooling`, `MaterialRow`). Статус узла — `NodeStatus { None, Ok, Incomplete, Error }` из проверки ТП (`Issue.TargetId`); «добавлено» — узлы, созданные в текущем сеансе. Режим «Вид»: `ByOrder` | `ByResources`.

### Атрибуты (`src/ZiTech.App/Views/Attributes`, T07)

```csharp
public sealed record AttributeRow(string Key /* = ключ поля, он же Hint.Key и ключ автодополнения */, string Label,
    Func<string?> Get, Action<string?>? Set /* null = только чтение */, string? Unit = null, bool HasCatalog = false);
public sealed record AttributeGroup(string Title, IReadOnlyList<AttributeRow> Rows);
public interface IAttributeSource { bool AppliesTo(object? target); IReadOnlyList<AttributeGroup> Build(EditorContext ctx); }
public sealed class AttributeGrid : Control { /* группы-таблицы, поиск атрибута, F2 = справочник, «Заполнить из справочника» */ }
```
- Вкладка редактора `attributes` («Атрибуты», Order 0) для ТП, операции, перехода, ресурса, материала. Прежние `operation.info`, `process.info`, карточки ресурсов и таблица материалов становятся источниками атрибутов; их поля и команды сохраняются.

### Подсказки (`src/ZiTech.App/UI/Hints`, T05; ключи ставят все)

```csharp
public sealed record HintText(string Title, string Body, string? Example = null, string? Unit = null);
public static class UiHints { public static HintText? Get(string key); }   // из встроенного hints.ru.json: { "key": { "title", "body", "example", "unit" } }
public static class Hint {                                                // attached
    public static readonly DependencyProperty KeyProperty;                 // Hint.Key="operation.code" — строит ToolTip
    public static string? GetKey(DependencyObject o); public static void SetKey(DependencyObject o, string? v);
}
```
- ToolTip: заголовок жирным, текст, «Пример: …», единицы, горячая клавиша (для ленты), у поля — полное значение, если оно обрезано. Задержка показа 400 мс, общий стиль `ZsHint`, цвета темы.
- Ключи: поле — `<объект>.<свойство>` (`operation.name`, `worker.professionCode`, `material.grade`, `blank.size`); кнопка ленты — `ribbon.<RibbonItem.Id>`; прочие кнопки — `<модуль>.<действие>`.
- G03: `Hint` при установке ключа ещё ставит `AutomationProperties.AutomationId = key` и `AutomationProperties.Name = Title`, если имя не задано.

### Стандартные справочники и поиск (`src/ZiTech.Catalogs`, T02 данные, T03 код)

```csharp
// CatalogKind: новые Blank (сортамент), NextOperation (правила советов, в UI не показывается)
// CatalogItem: новое init-свойство bool IsStandard { get; init; }   // false для «Мои»
public interface IStandardCatalog {
    IReadOnlyList<CatalogGroup> Groups(CatalogKind kind);
    IReadOnlyList<CatalogItem> Search(CatalogKind kind, string text, int limit = 200, Guid? groupId = null);
    int Count(CatalogKind kind);
    string? SourceOf(CatalogKind kind);                // «КТО 1 85 151», «ОК 016-94», …
}
public sealed class EmbeddedStandardCatalog : IStandardCatalog { }  // встроенные StandardData/*.json; Id групп и записей — детерминированные Guid от kind+code+name
public static class CatalogText {
    public static string Normalize(string s);           // нижний регистр (инвариант), ё→е, лишние пробелы
    public static int Rank(string query, string? code, string name);   // <0 — не подходит; 0 начало названия, 1 начало слова, 2 начало кода, 3 вхождение
    public static readonly StringComparer Comparer;     // для сортировки (G01), учитывает кириллицу без регистра
}
public enum SuggestionSource { Process, Mine, Standard }
public sealed record Suggestion(string Text, string? Code, string? Detail, SuggestionSource Source, CatalogItem? Item, string? Badge = null /* «обычно после Токарной» */);
public sealed record SuggestContext(TechProcess? Process, object? Target, Operation? PreviousOperation = null);
public interface ISuggestionService { IReadOnlyList<Suggestion> Suggest(string fieldKey, string text, SuggestContext ctx, int limit = 12); }
public static class FieldKeys {                         // константы ключей полей + CatalogKind? KindOf(string key) + string? CatalogField(string key)
    public const string OperationName = "operation.name", OperationCode = "operation.code", OperationWorkshop = "operation.workshop", …;
}
public sealed record NextOperationHint(string Name, string? Code, string Why);
public sealed record ProcessAdvice(Guid AfterOperationId, string Key /* стабильный: "<afterId>:<name>" */, NextOperationHint Hint);
public interface INextOperationAdvisor {
    IReadOnlyList<NextOperationHint> After(Operation op);          // по правилам из NextOperation
    IReadOnlyList<ProcessAdvice> Review(TechProcess process);      // советы, кроме уже выполненных и TechProcess.DismissedAdvice
}
public static class CatalogsModule { /* AddCatalogs(dbPath) регистрирует ещё IStandardCatalog, ISuggestionService, INextOperationAdvisor */ }
```
- Порядок подсказок: `Process` → `Mine` → `Standard`, внутри — по `Rank`, дубли (по нормализованному тексту) убираются, побеждает более ранний источник. Если задан `PreviousOperation`, для `operation.name` советы `After(prev)` идут первыми с `Badge`.
- `SqliteCatalogStore` (G01): `ORDER BY`/сравнение имён через свою collation на `CatalogText.Comparer`.

**Формат данных стандартов** (`src/ZiTech.Catalogs/StandardData/<kind>.json`, EmbeddedResource):
```json
{ "kind": "Operation", "source": "Классификатор технологических операций машиностроения и приборостроения 1 85 151",
  "groups": [ { "name": "Обработка резанием", "items": [
     { "code": "4110", "name": "Токарная", "fields": { "ProfessionCodes": "19149", "EquipmentType": "Токарный", "StepKind": "turning" } , "verify": false } ] } ] }
```
Поля по видам (`fields`, строки):
| kind | поля |
|---|---|
| Operation | `ProfessionCodes` (через `;`), `EquipmentType`, `StepKind` (вид режимов: turning/drilling/milling/grinding/manual/control/…) |
| StepTemplate | `Text` (шаблон, `{…}` — места для размеров), `StepKind`, `Keyword` (ключевое слово ГОСТ 3.1702: «Точить», «Сверлить»…) |
| Profession | `Grade` (типичные разряды, «2–6») |
| Equipment | `Model`, `Type`, `MaxRpm`, `MaxPowerKw`, `Maker` |
| Material | `Grade`, `Standard`, `Density` (г/см³), `Hardness`, `Group` |
| Blank | `Shape` (Round/Hexagon/Square/Sheet/Strip/Pipe/Forging/Casting), `Standard`, `Sizes` (ряд через `;`, мм; для трубы «D×s»), `SizeLabel` |
| MeasuringTool / CuttingTool / Coolant | `Designation`, `Standard` (+ `Unit` у СОЖ) |
| NextOperation | `After` (названия/корни через `;`), `Suggest` (название), `SuggestCode`, `Why` |

### Автодополнение в App (`src/ZiTech.App/UI/Autocomplete`, T06)

```csharp
public static class Autocomplete {                     // attached для TextBox (и ComboBox IsEditable — через его TextBox)
    public static readonly DependencyProperty FieldProperty;   // Autocomplete.Field="operation.name"
}
public interface ISuggestionApplier { bool CanApply(string fieldKey); void Apply(string fieldKey, object target, Suggestion s, DocumentViewModel doc); } // одна команда: название + код + связанные поля
```
- Список открывается с первой буквы (и по Ctrl+Space на пустом поле), ↑↓, Enter/Tab — выбрать, Esc — закрыть, F2 — окно справочника; цвета и шрифт — темы. У строки: текст, код, деталь (ГОСТ/плотность/пределы), метка источника.
- Текст перехода: `StepTextAutocomplete` для `RichTextEditor` — шаблоны `StepTemplate` по виду операции (`StepKind`), вставка `RichTextOps` одной командой.
- `Suggest.Field`, `ISuggestionSource`, `SuggestPopup`, `ICatalogSuggest` заменяются этим механизмом (старые удалить, вызовы перевести).

### Заготовка и материал (`src/ZiTech.Core/Calc`, T08)

```csharp
// BlankShape: + Square, Strip, Pipe (в конец перечисления — старые .zit читаются)
// MaterialRow: + string? BlankStandard; + bool BlankLengthManual; + double? PipeWall (мм)
public sealed record BlankAllowance(double Diameter /* на диаметр, мм */, double Face /* на торец, мм */, double Cut /* ширина реза, мм */);
public static class BlankAdvisor {
    public static BlankAllowance AllowanceFor(BlankShape shape, PartInfo part);                     // встроенная таблица, см. ADR
    public static double? SuggestSize(BlankShape shape, PartInfo part, IReadOnlyList<double> sizes); // ближайший из ряда ≥ размер + припуск
    public static double? SuggestLength(PartInfo part, BlankAllowance a);                             // L детали + 2·торец + рез
    public static string BlankLine(MaterialRow row);                                                  // «Круг 50 ГОСТ 2590-2006»
}
```
- `CalcOps.EditMaterial` после изменения: если `!BlankLengthManual` — `BlankLength = SuggestLength`; затем `BlankCalculator.Compute` (масса, норма, КИМ — D01 без изменений). Ручной ввод длины ставит `BlankLengthManual = true`, очистка — снимает.

### Советы (T09)
- `TechProcess.DismissedAdvice` (`List<string>`, ключи `ProcessAdvice.Key`, по умолчанию пустой).
- Панель «Проверка ТП» показывает советы отдельной группой «Советы» (значок лампочки, не считаются в «ошибках»), у строки «Добавить» (вставка операции после `AfterOperationId` одной командой, название+код+типовая профессия) и «Не советовать».
- Команда «Добавить операцию» (лента/дерево): выпадающее меню начинается с `After(текущая)`.

## Тестовые швы
- Core: `BlankAdvisor`, `CalcOps.EditMaterial` — чистые функции, xUnit в `tests/ZiTech.Tests/Calc`.
- Catalogs: `CatalogText`, `EmbeddedStandardCatalog`, `ISuggestionService`, `INextOperationAdvisor` — xUnit в `tests/ZiTech.Tests/Catalogs` (данные встроены — тесты на реальных наборах + валидация формата всех JSON).
- App: `Theme.Apply` (обе темы), обход визуального дерева всех вкладок/окон (подсказки, AutomationId), автодополнение на TextBox — `tests/ZiTech.App.Tests`.

## Что построили тикеты
<!-- дописывается после каждого таска: что выставлено наружу -->
