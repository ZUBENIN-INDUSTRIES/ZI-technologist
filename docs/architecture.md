# Архитектура ZI-technologist

Справочник для исполнителя: что из чего состоит и какие правила нельзя нарушать. Причины решений — `docs/adr/`, термины — `CONTEXT.md`.

## Проекты и зависимости

```
Core        модель ТП, правка (undo), расчёты, текст перехода, проверка, поиск   — без WPF
Storage     .zit, AppSettings, RecentFiles, автосохранение, DocumentLock         → Core
Catalogs    справочники SQLite, импорт/экспорт XLSX                              → Core
Documents   карты ГОСТ → Page (мм) → PDF / XLSX                                  → Core, Storage
Kompas      COM-мост КОМПАС-3D (net8.0-windows)                                  → Core
App         WPF, MVVM, лента, вкладки документов, модули UI                      → все
tests/ZiTech.Tests      xUnit, net8.0, на App не ссылается
tests/ZiTech.App.Tests  UI-тесты, net8.0-windows
```

Общие настройки (nullable, x64, net8.0) — `Directory.Build.props`. Чтения `.tdoc` (Timeline) в коде нет: формат только свой `.zit` (ADR 0002).

## Поток данных

1. `ZitFile.Load` → `TechProcess` + `ZitAssets` (эскизы, вложения; `sketches/<guid>.png`); `process.json` внутри архива, полиморфизм узлов через `$type`.
2. `DocumentViewModel` (`App/ViewModels`) владеет `Process`, `Assets`, `History` (`EditHistory`), путём, флагами `IsDirty`/`IsReadOnly`; `SelectedObject` — текущий выбранный узел.
3. Редакторы (вкладки) читают модель и правят её командами; по `EditHistory.Changed` все ViewModel перечитывают модель.
4. Выпуск: `DocumentSetBuilder.Build` → `Page` (единая модель страницы: `PLine`/`PText`/`PImage`, мм) → `PdfRenderer` / `XlsxRenderer` / предпросмотр (`PreviewViewModel`). Раскладка форм — `Documents/Forms` + `Layout`, сетки — `docs/forms/*.json`.
5. `Save` — через временный файл с подменой; автосохранение — `AutosaveService` (`%LocalAppData%\ZI-technologist\Recovery`).

## Правило: все правки только через EditHistory

Любое изменение `TechProcess` — `DocumentViewModel.Execute(IEditCommand)` / `EditHistory.Execute`; прямая запись в модель ломает undo/redo и флаг «изменён» (ADR 0005).

- Фабрики команд — `Core/Editing/ProcessOps` (`AddOperation`, `AddStep`, `Remove`, `Move`, `Paste`, `SetProperty`, `Composite`); доменные — `Core/Ops` (`NumberingOps`, `ResourceOps`, `NodePlacement`), `Core/Calc/CalcOps`, `Core/Editing/SketchOps`, `CardSetOps` (App/Documents).
- `SetProperty(target, prop, newValue)` — трёхаргументная форма сама читает старое значение.
- Структурные команды восстанавливают номера из снимка при Undo; новая структурная команда — на базе `StructuralCommand` (`ProcessOps.cs`).
- Команды-снимки (`CardSetOps`): ссылки на `CardDef`/`Signature` после отмены не держать.
- Байты в `ZitAssets` меняются командой или с `History.MarkDirty()`.
- Исключение — только чтение; расчёты (`NormCalculator`, `CuttingCalculator`) результат возвращают, модель сами не пишут.

## Оболочка и точки расширения (`src/ZiTech.App/Shell/`)

- Интерфейсы — `Providers.cs`, `Ribbon.cs`, `IShell.cs`; регистрация — `ShellModule.AddShell()`.
- `IRibbonContributor` → `RibbonItem(Tab, Group, Label, Icon, Command)`; `Id` кнопки вида `file.*`, `process.*`, `kompas.*`, `search.*`, `service.*`, `view.*`.
- Лента — 4 вкладки `RibbonTabs.Order`: Файл, Техпроцесс, КОМПАС, Сервис (ADR 0020, 0026; «Сформировать» — последняя группа «Карты» на «Техпроцессе»). Флаги `RibbonItem`: `QuickAccess` (не null — кнопка только в панели быстрого доступа в заголовке окна, порядок = значение; `RibbonModel.QuickAccess`, `RibbonBar.BuildQuickAccess`, AutomationId `qat.<Id>`), `KeyOnly` (только горячая клавиша, кнопки нет), `IsToggle`/`IsChecked` (тумблер), `MenuOnly`. Одна команда — одно место; `RibbonLayoutTests.Duplicates` ловит повторы. Поиск (Ctrl+K) — справа в строке вкладок (`RibbonBar.TrailingContent`).
- `IEditorTabProvider` (`Id`, `Order`, `AppliesTo(target)`, `Create(EditorContext)`) — вкладки редактора выбранного узла. Id: `process.info`, `operation.info`, `step.text`, `step.tooling`, `step.modes`, `step.params`, `step.sketches`, `operation.sketches`, `comment.text`, `instruction.text`, `source.data`, `norm`, `process.cards`.
- `IBottomPanelProvider` / `IRightPanelProvider` (`PanelContext`): `check.panel`, `documents.preview`; `INavigatorProvider` — побеждает последний зарегистрированный; `IStatusBarItemProvider` (`kompas.status`, `norm.total`).
- Замена встроенного: провайдер с тем же `Id`, зарегистрированный позже, заменяет прежний (IDisposable освобождается).
- `IShell`: `ActiveDocument`, `Documents`, `Dialogs`, `OpenFile`/`OpenProcess`/`Save`/`CloseDocument`, `ShowToolTab`, `Log`.
- Контекстные вкладки ленты: `IRibbonContributor` не нужен — `IRibbonContextContributor.GetContextTabs()` отдаёт `RibbonContextTab(Id, Title, AppliesTo, Order)`; `RibbonItem.Tab` = его `Id` (`context.operation|step|resource|material`).
- Боковой полосы значков нет (Справочники — окно на «Сервисе»). Окна настроек нет: каждая настройка — тумблер (`RibbonItem.IsToggle`), поле или список (`RibbonItem.Field`/`RibbonField`) или кнопка пути на «Сервисе» (`SettingsRibbon`), применяется сразу через `SettingsApplier.Change`; группа, которой не хватает места, сворачивается в кнопку «Имя ▾» со всплывающей панелью; `IGlobalSearch` — Ctrl+K. Компоновок (`LayoutPreset`) и режимов дерева (`NavigatorMode`) нет (ADR 0025); `ShellLayout` — только видимость навигатора.
- `IAttributeSource` (`Views/Attributes`) — `AppliesTo(target)` + `Build(EditorContext)` → `AttributeGroup` (разделы: `Key`, `Summary`, `IsComplete`, `Actions`, `Table`) из `AttributeRow` (`Key` = `Hint.Key` = ключ автодополнения, `Required`); вкладка `attributes` собирает все подходящие источники. У операции она называется «Карточка» (ADR 0022): разделы `operation`, `equipment`, `worker`, `tooling`, `placement`; `AttributeGrid` — две колонки при ширине ≥ 1000, свёрнутый раздел — строка-сводка.
- Эскиз операции — вкладка правой панели `IRightPanelProvider` «Эскиз» (`SketchPanelProvider`, `SketchPanelView`, Id `sketch.panel`), рядом «Документация» (`documents.preview`); выбранная вкладка — `AppSettings.Layout.RightPanelTab`, открыть — `IShell.ShowRightPanel(id)`.
- `ResourceNavigator` (`Views/Attributes`): `OpenCard`/`AddAndOpen` открывают карточку ресурса через `WorkflowNavigator.Open` (общий механизм фокуса). `AttributeRow.Choices` — строка-выпадающий список (`ComboBox`, стиль `ZsChoice`; `ToolingKinds.Allowed`).
- Геометрия: один радиус карточек `Zs.RadiusCard` (= `Theme.RadiusCard`, 12), заполненные блоки без рамки (проверяет `ThemeTests`).
- `PendingResources` — пустой станок/исполнитель/оснастка создаётся вместе с первой правкой поля одной командой (один шаг отмены). Вкладки «Ресурсы» у операции нет (`RetiredTab`); в дереве ресурсы операции лежат в узле-группе «Ресурсы · N» (`NavigatorTree.ResourcesKey`).
- Подсказочный маршрут (ADR 0021): `Core/Workflow/WorkflowGuide.Evaluate(TechProcess)` → `WorkflowState` (шаги Part…Cards, статус, `Now`); UI — `Views/Workflow` (`WorkflowBar` над строкой состояния, `WorkflowNavigator` выбирает узел, вкладку и поле); показ — `AppSettings.ShowWorkflowGuide` / `MainViewModel.ShowWorkflowGuide` (Сервис → Вид). Это подсказка, не мастер.
- Общие контролы — `UI/Controls`: `Required` (рамка и метка «обязательно»), `PanelTabStrip` (вкладки в одну строку + «Ещё ▾»), `ColumnsPanel`; стили `ZsInput`, `ZsCard` (ADR 0023).
- Подключение модуля: одна строка `services.AddXxx()` в `App.ConfigureServices` после `AddShell()` (в блоке «Модули UI»); модуль живёт в `Views/<Имя>/` и своей `*Module.cs`.
- Настройки модуля без правки `AppSettings` — `AppSettings.Extra["модуль.ключ"]` (например `documents.formats`, `text.symbolFavorites`).

## Соглашения

- Имена в коде английские, тексты UI — русские; весь UI офлайн, без сетевых вызовов.
- Цвета в XAML только через ресурсы `Zs.*` (`src/ZiTech.App/UI/Effects/`), своих не заводить.
- Core — изменяемые классы с `Guid Id`, коллекции `List<T>`, порядок в списке = порядок в ТП и в картах; `null` в `TimeNorm` = не задано.
- Текст перехода — `RichText` из сегментов (`TextRun` и `InlineObject`: размер, шероховатость, резьба...); в текст — `ToPlain(TextRenderOptions)`.
- Справочники: «Мои» при поставке пустые, «Стандартные» встроены (только чтение, `Catalogs/StandardData/*.json`); результат импорта справочника — `CatalogImportReport` (имя `ImportResult` занято Storage).
- КОМПАС необязателен: `IKompasBridge` → `NullKompasBridge`, ошибки — `null` + сообщение, а не исключения в UI.
- Размеры чертежа КОМПАС (ADR 0032): `DimensionObj.Link` (`DrawingLink`) указывает на `IDrawingObject1.Id` размера; `Sketch.Source` хранит Id и прямоугольники надписей на PNG листа. `Core/Drawings/DimensionSync.Plan` сверяет ссылки со снимком чертежа (мост `KompasDrawings`) и даёт одну команду правки; интерфейс — `Views/Kompas/DrawingLinks` (щелчок по эскизу, «Размер из КОМПАС», «Обновить из КОМПАС»), таймер `KompasSyncMinutes`.
- Зависимости — только MIT/BSD/Apache/MS-PL/MPL; QuestPDF и EPPlus нельзя. Из Timeline ничего не брать — только поведение по `docs/functions.md`.
- Тесты: `Core`, `Storage`, `Documents` — `tests/ZiTech.Tests/<область>`; всё, где есть WPF, — `tests/ZiTech.App.Tests` с общей коллекцией `WpfCollection` (`WpfFixture.cs`).

## Подсказки, автодополнение, стандарты

- Тема: `Theme.Apply/Brush/Themed`, `Palette.Dark|Light`; кисти `Zs.*` подменяются на лету (`UI/Effects`, ADR 0013).
- Подсказки при наведении: `Hint.Key` → `UiHints.Get(key)` из `UI/Hints/hints.ru.json`; один ключ на поле/кнопку (ADR 0014). Тест полноты обходит дерево всех вкладок и окон.
- Поток подсказок значений: поле `Autocomplete.Field=<ключ>` → `AutocompleteController` → `ISuggestionService.Suggest(key, text, SuggestContext)` → источники в порядке ТП (значения из текущего ТП) → Мои (`ICatalogStore` + `IFieldHistory`) → Стандарт (`IStandardCatalog`); дубли по нормализованному тексту убирает более ранний источник, порядок внутри — `CatalogText.Rank`. Для `operation.name` после предыдущей операции первыми идут советы `INextOperationAdvisor.After` (ADR 0015).
- Выбор подсказки применяет `ISuggestionApplier` (Operation/Equipment/Worker/Tooling/Material) одной командой через `DocumentViewModel.Execute`: название, код и связанные поля.
- `INextOperationAdvisor.Review(process)` → `ProcessAdvice`; панель «Проверка» показывает их отдельно, «Не советовать» пишет ключ в `TechProcess.DismissedAdvice` (ADR 0019).
- Заготовка: `BlankAdvisor` (припуски, размер из ряда `Blank.json`, длина) + `CalcOps.EditMaterial` пересчитывает массу/КИМ; ручная длина — `BlankLengthManual`.
