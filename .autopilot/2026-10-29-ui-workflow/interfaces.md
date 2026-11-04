# Границы и правила проекта

Читает каждый исполнитель первым, затем `notes.md` (код как он есть, аудит экранов) и принятый макет `mockup/Main.html`
(открывай в браузере: `#A-dark`, `#B-light`, `#C-dark-wide` и т.п.). Имена — английские; тексты UI — русские.

## Правила проекта

1. Ничего не брать из Timeline: ни код, ни ресурсы, ни иконки, ни справочники.
2. **Стиль не меняется** (G05): палитра `Zs.*`, шрифт, радиусы, тёмная тема по умолчанию. Цвета в XAML — только `{DynamicResource Zs.*}`; в коде — `SetResourceReference` / `Theme.Themed`; `Theme.Brush` — снимок (в Popup не годится). Свои цвета не изобретать.
3. **Отделка — по `impeccable/README.md`** (G06): refinement в режиме Operate; перед правкой XAML — `impeccable/craft-floor.md` «Verify»; компоновка — `impeccable/layout.md`; шкала отступов 4/8/12/16/24; карточка в карточке и цветная полоса слева толще 1px — нельзя.
4. Весь UI по-русски, офлайн. Стек — .NET 8 WPF + WPF-UI 4.3, без новых зависимостей.
5. Команды: сборка `dotnet build ZiTech.sln -c Debug`; **проверка** `dotnet build ZiTech.sln -warnaserror:nullable && dotnet test ZiTech.sln`; набор тестов — `--filter FullyQualifiedName~<Имя>`. Запущенное приложение блокирует `bin/`. **Не завершай чужие процессы `ZI-technologist.exe`** — запускай свою копию с `--settings <файл во временной папке>`; при окне «Восстановление» отвечай «Нет», не трогай `%LocalAppData%\ZI-technologist\Recovery`.
6. Модуль подключается одной строкой в `App.ConfigureServices`; провайдер с тем же `Id` заменяет прежний.
7. Каждая правка модели — команда через `DocumentViewModel.Execute` (один шаг отмены). Структурная — наследник `StructuralCommand`.
8. Старые `.zit` и `settings.json` открываются: новые поля — необязательные, с умолчаниями; удалённые из UI настройки остаются читаемыми и игнорируются.
9. Новый UI-тест-класс — `[Collection(WpfCollection.Name)]`.
10. Каждая новая или перенесённая кнопка/поле — `Hint.Key` + текст в `UI/Hints/hints.ru.json` (ключ поля `<объект>.<свойство>`, кнопки ленты `ribbon.<Id>`); удалённые кнопки — удалить их ключи. Тест `HintCoverageTests` должен быть зелёным.
11. **Не плодить дублирующих кнопок** (G18): одна команда показывается в одном месте ленты/панели быстрого доступа; в контекстном меню и горячей клавише — можно.
12. Проверка «ничего не налезает»: после правки экрана — снимок своей копии приложения (`PrintWindow`, не `CopyFromScreen`) при 1440×900 в обеих темах; смотри края вкладок, полей, кнопок.
13. `UI/Hints/hints.ru.json` — общий файл, не входит ни в одну зону: в одной волне его правят несколько тасков. Добавляй и удаляй только свои ключи точечной правкой (Edit), не переписывай файл целиком и не переупорядочивай.

### Договорились с пользователем — не пересматривать (из `carried.md`, дословно)

- Свой формат `.zit`: «формат файлов - создай свой, не надо копировать как у таймлайн»; «формат наших файлов будект .zit»
- Импорт `.tdoc` не делаем: «Импорт файлов Timeline .tdoc не надо делать»
- Справочники «Мои» поставляются пустыми («Справочники потом сам наполним»); встроенный слой «Стандартные» только для чтения — «3 ок» (ADR 0011)
- КОМПАС — основная CAD-интеграция, но «не главный приоритет … не упирацся в эту цель сейчас»
- Сборочные ТП с «Комплектованием» — в следующую очередь
- Стек .NET 8 WPF + WPF-UI; на Rust не переходим; можно переструктурировать функции Timeline и добавлять свои
- Ничего из Timeline не копировать (код, ресурсы, справочники) — только поведение
- Тема по умолчанию тёмная: «1 по умолчанию темную»; только лента, без «Меню и панель»: «2 ок»

### Решения этой сборки (слова пользователя)

- Маршрут — подсказка, не мастер: «1 ок»; «покажи что это не важная часть дерева, а просто подсказки. Спусти её вниз и явно пометь что это подсказочный маршрут»; «сделай эту полосу опциональной».
- Профессия назначается в карточке операции, вкладки «Ресурсы» нет: «2 ок».
- Убрать «Компоновка» и «Вид: порядок операций»: «убери функцию».
- Частые команды — в заголовке окна «как у инвентора»; вкладки можно объединять; «Не плоди бесполезные копирующие кнопки».
- «Разряд сделай не обазательно заполняемой».

## Границы, решённые в спецификации

### Тема и общие контролы (`src/ZiTech.App/UI/Effects`, `UI/Shell.xaml`, `UI/Controls`, T01)

- `PaletteColors.Input` = `Window` в обеих палитрах (тёмная `#131314`, светлая `#EEF0F3`). Новый ресурс не нужен: поля берут `Zs.Input`.
- Стиль поля: неявные стили `TextBox`, `ComboBox`, `ui:TextBox`, `ui:AutoSuggestBox` и поле `AttributeGrid` — фон `Zs.Input`, рамка 1px `Zs.Border`, `CornerRadius` = `Theme.RadiusControl`, фокус — рамка `Zs.Accent`, `MinHeight 32`, `Padding 10,6`. Ключ стиля для явного применения — `ZsInput`.
- Обязательность: attached-свойства `ZiTech.App.UI.Controls.Required.IsRequired` (bool) и вычисляемое `Required.IsMissing` (true, если `IsRequired` и текст пуст) → стиль рисует рамку `Zs.Warning` и метку «обязательно» внутри поля справа (не сдвигает раскладку). Метка — `TextBlock` в шаблоне, `Zs.Warning`, шрифт −1.
- Вкладки `ZsPanelTabs`: всегда одна строка; не влезшие — в кнопку «Ещё ▾» (меню с остальными вкладками) в конце строки; порядок вкладок не меняется при выборе. Внешняя «пилюля» `Padding 3`, радиус внешней = радиус вкладки + 3 + 1; `Pill.cs` пересчитывает радиус при любом `SizeChanged`. Применяется ко всем местам из `notes.md` Д1.
- Кнопка справочника внутри поля: `AttributeGrid` кладёт её в шаблон поля справа (иконка 16, кнопка 24×24), а не в отдельную колонку; не круглая (`PillStyle` не применять).
- Шрифт: заголовки — `{DynamicResource ZsHeadingFontSize}` (= `ControlContentThemeFontSize` + 1), `ZsTitleFontSize` (+3); `Theme.ApplyFontSize` обновляет оба.

### Оболочка, лента, панель быстрого доступа (`src/ZiTech.App/Shell`, `UI/Ribbon`, `MainWindow`, T02)

```csharp
public static class RibbonTabs {
    public const string File = "Файл", Process = "Техпроцесс", Cards = "Карты", Kompas = "КОМПАС", Service = "Сервис";
    public static readonly IReadOnlyList<string> Order = [File, Process, Cards, Kompas, Service];
    // ContextOperation/ContextStep/ContextResource/ContextMaterial/ContextPrefix — как были
}
public sealed record RibbonItem(...) {
    public int? QuickAccess { get; init; }   // не null — кнопка показывается ТОЛЬКО в панели быстрого доступа (порядок = значение), на вкладке её нет
}
```
- Панель быстрого доступа — в `TitleBar` `MainWindow` слева от заголовка: иконки 16 без подписей, `Hint.Key` = `ribbon.<Id>`, AutomationId = `qat.<Id>`. Состав: Создать, Открыть, Сохранить | Отменить, Вернуть | Сформировать карты (PDF).
- Заголовок окна — имя файла (`Вал.zit — ZI-технолог`), полный путь — в подсказке.
- Поиск по справочникам (Ctrl+K) — поле справа в строке вкладок ленты (`RibbonBar`), не в строке вкладок документов.
- Раскладка вкладок — как в макете (экраны А/Б/В); полный список — `tickets/02`. «Главная», «Вставка», «Справочники», «Расчёты», «Документы», «Справка» удаляются как вкладки; их кнопки переезжают или удаляются как дубли.
- Сервис → группа «Вид»: тумблеры «Подсказочный маршрут» (`ribbon.view.workflowGuide`, привязан к `AppSettings.ShowWorkflowGuide`), «Правая панель», «Нижняя панель». `RibbonItem` с флажком: `IsToggle`/`IsChecked` (`Func<bool>`), если такого ещё нет.
- «Компоновка» (`LayoutPreset`, `ShellLayout`, выбор в строке вкладок документов) — удалить из UI; `AppSettings.Extra["layout.preset"]` игнорируется.
- «Пересчитать всё» (`ribbon.process.recalcAll`, вкладка «Техпроцесс», группа «Расчёт»): `CalcOps.RecalculateAll(TechProcess) → (IEditCommand Command, IReadOnlyList<string> Skipped)` в `Core/Calc` — пересчёт режима и нормы каждого перехода/операции теми же функциями, что вкладки «Режимы» и «Нормирование»; один шаг отмены; пропущенные — в «Сообщения».

### Дерево (`src/ZiTech.App/Views/Navigator`, T03)

- Под операцией: сначала узел `NavItemKind.Group` с `Id = "resources:" + op.Id`, подпись «Ресурсы · N» (N — станки + исполнители + оснастка операции), дети — прежние узлы ресурсов; затем переходы. Группа не показывается при N = 0. Ресурсы перехода (оснастка) — как были, без группы.
- Раскрытие: по умолчанию группа свёрнута; состояние раскрытия по `Id` хранится в навигаторе документа до закрытия документа. Выбор узла-группы → `SelectedObject` = операция.
- `NavigatorMode` и выбор «Вид: …» удаляются; дерево всегда в порядке операций. Пустой ТП — пустое состояние: «Операций пока нет» + кнопка «+ Операция» (`navigator.empty.addOperation`).

### Карточка операции и эскиз (`src/ZiTech.App/Views/Attributes`, `Views/Editors`, `Views/Sketches`, T04)

```csharp
public sealed record AttributeRow(...) { public bool Required { get; init; } }
public sealed record AttributeGroup(string Title, IReadOnlyList<AttributeRow> Rows) {
    public string? Summary { get; init; }                 // строка-сводка свёрнутого раздела; null — сводки нет
    public bool IsComplete { get; init; }                 // ✓ в заголовке; свёрнут по умолчанию на узкой карточке
    public IReadOnlyList<GroupAction> Actions { get; init; } = [];   // «+ ещё станок», «+ Добавить ▾» …
    public string Key { get; init; } = "";                // ключ раздела (operation, equipment, worker, tooling, placement)
}
public sealed record GroupAction(string Key, string Label, ICommand Command, IReadOnlyList<GroupAction>? Menu = null); // Key = Hint.Key
```
- `AttributeGrid`: разделы растягиваются по ширине; две колонки разделов при ширине сетки ≥ 1000; свёрнутый раздел — одна строка «▸ ✓ Title  Summary»; клик по заголовку — свернуть/развернуть. Убрать `MinWidth 480 / MaxWidth 760`.
- `OperationAttributeSource` строит разделы: Операция (number, code, name, iotNumber) → Оборудование (по станку на подраздел + «+ ещё станок») → Исполнитель (профессия с кодом, разряд, КР, КОИД, УТ; «+ ещё исполнитель») → Оснастка (таблица-раздел: строки «вид-значок · наименование · обозначение · кол-во · ✕», «+ Добавить ▾» Приспособление/Инструмент/Материал/Из ТП) → Размещение (workshop, section, workplace). Добавление/удаление — `ResourceOps`. Если у операции нет исполнителя — раздел «Исполнитель» всё равно показан с пустым полем «Профессия»; ввод/выбор из подсказки в пустое поле **создаёт** `Worker` одной командой (то же для станка).
- Вкладка `operation.resources` удаляется (`RetiredTab`); `ResourceListView` остаётся только для оснащения перехода (`step.tooling`).
- Вкладка «Атрибуты» операции называется «Карточка» (Id `attributes` прежний).
- Обязательные строки: см. spec, история 4; `worker.grade` — нет.
- Панель «Эскиз операции» — справа от карточки операции в той же вкладке: `OperationSketchPanel(EditorContext)` в `Views/Sketches`; ширина 340 (≥1800 окна — 420); листание эскизов `op.Sketches`; «Открыть» — существующий просмотр эскиза; «+ Эскиз» — существующая команда добавления; пусто — «Эскиза нет · + Добавить эскиз / Из КОМПАС» (КОМПАС — существующая команда, неактивна без КОМПАС). Ключи `operation.sketch.prev/next/open/add/kompas`.

### Маршрут (`src/ZiTech.Core/Workflow`, `src/ZiTech.App/Views/Workflow`, T05)

```csharp
namespace ZiTech.Core.Workflow;
public enum WorkflowStepKind { Part, Blank, Route, Operation, Steps, Modes, Norm, Cards }
public enum WorkflowStatus { NotStarted, Incomplete, Done }
public sealed record WorkflowTarget(Guid? NodeId, string? EditorTabId, string? FieldKey);  // NodeId null — корень ТП
public sealed record WorkflowStepState(WorkflowStepKind Kind, string Title, WorkflowStatus Status, string? Why, WorkflowTarget Target);
public sealed record WorkflowState(IReadOnlyList<WorkflowStepState> Steps, int Current, string Now);  // Current — индекс первого неготового, -1 если всё готово
public static class WorkflowGuide { public static WorkflowState Evaluate(TechProcess p); }
```
- Правила шагов — таблица в spec. Тексты «Now» — короткие, с номером операции: «Выберите исполнителя для 010 Токарная».
- UI: `WorkflowBar` — полоса над строкой состояния `MainWindow` (под нижней панелью документа), видна при открытом документе и `AppSettings.ShowWorkflowGuide`; пересчёт по `Document.Changed` (с задержкой ~200 мс). Клик по шагу / «Дальше» → `IShell`-навигация: выбрать узел, вкладку `EditorTabSelector`, фокус в `AttributeGrid.Editor(FieldKey)`. Крестик — `ShowWorkflowGuide = false`.
- `AppSettings.ShowWorkflowGuide` (bool, по умолчанию true) — T05 добавляет, T02 привязывает тумблер.
- Пустой ТП (экран В): карточка ТП показывает приглашение «Начните с детали» + поля обозначения/наименования/материала (фокус в обозначение), кнопки «Взять из чертежа КОМПАС» (существующая команда), «Выбрать файл…».

### Экраны (T06)

- Убрать фиксированные ширины: `TechnologyText` (860), `CardsPage` (760), `SettingsView` (720) — тянутся, текст с разумной длиной строки (`MaxWidth` только у абзацев текста, не у контейнера).
- Вкладки перехода: Текст перехода · Оснащение · Режимы · Нормирование · Эскизы · Ещё ▾ (порядок `Order`, остальное — в «Ещё»). Режимы (`ModesView`): параметры в две колонки с единицами (экран Б).
- Нижняя панель: строка совета по высоте кнопок (кнопки компактные), советы первыми; высота по умолчанию вмещает 2 совета.
- G03: правая панель не строит `PreviewViewModel`, пока скрыта; G04: `TechnologyText.Build` передаёт `CardDef.ExcludedOperations` МК.
- `NormView` — DataGrid в стиле темы.

## Тестовые швы

- Core: `WorkflowGuide.Evaluate`, `CalcOps.RecalculateAll` — xUnit в `tests/ZiTech.Tests/Workflow`, `tests/ZiTech.Tests/Calc`.
- App: `ThemeTests` (цвета только через ресурсы), `HintCoverageTests`, `IconContrastTests`, обход визуального дерева вкладок; новые: панель быстрого доступа без дублей с вкладками (`RibbonModel`), ни одна команда ленты не встречается дважды, группа «Ресурсы» в дереве, создание исполнителя из пустого поля, `ZsPanelTabs` одна строка + «Ещё».

## Что построили тикеты
<!-- дописывается после каждого таска: что выставлено наружу -->

### T01 — контролы (выставлено)
- Стиль `ZsInput` (TextBox) — он же неявный для `TextBox` и `ui:TextBox`: фон `Zs.Input` (= Window), рамка `Zs.Border`, фокус — кольцо 2px `Zs.Accent`; read-only — прозрачное без рамки. ComboBox/AutoSuggestBox — те же цвета стилем из `Theme.Apply`, фокус по шаблону WPF-UI.
- `ZiTech.App.UI.Controls.Required.IsRequired` (attached bool), `Required.IsMissing` (read-only attached; работает для TextBox/ui:TextBox/ComboBox, НЕ для AutoSuggestBox), `Required.MarkText`, `Required.SmallerFont`. Метка «обязательно» — в своей колонке справа внутри TextBox; у ComboBox — только жёлтая рамка.
- `PanelTabStrip : Panel` (`Spacing`, `MoreButtonStyle`, `MoreButton`; attached read-only `IsOverflow`, `HoldsSelection`) — внутри `ZsPanelTabs`: одна строка + «Ещё ▾» (`Hint.Key`/AutomationId `tabs.more`). Стили `ZsPanelTabMore`, `ZsDataGridRow`, `ZsDataGridCell`; ресурс `Zs.TabSelected`.
- Шрифт: ресурсы `ZsHeadingFontSize` (+1), `ZsTitleFontSize` (+3); `Theme.HeadingFontSizeKey/TitleFontSizeKey`; обновляются `Theme.ApplyFontSize`.
- Неявный стиль TextBox задаёт MinHeight 32 / Padding 10,6 всем TextBox — в редакторах ячеек и плотных местах переопределяй (`MinHeight 0`, свой Padding).

### T03 — дерево (выставлено)
- `NavigatorTree.Build(TechProcess p, string rootTitle, NavigatorMarks? marks = null)` — без `NavigatorMode` (enum, `ViewMode`, кнопка «Вид» удалены); `NavigatorTree.ResourcesKey(Operation)` = `"resources:" + op.Id`; узел `NavItemKind.Group` «Ресурсы · N», `Target` = операция, `ExpandedByDefault = false`; раскрытие помнит навигатор документа. Del на группе игнорируется, перетаскивание группы выключено.
- Пустой ТП: «Операций пока нет.» + кнопка `navigator.empty.addOperation` (Hint.Key = AutomationId).
- `Core/Ops/ProcessGrouping` больше не используется навигатором.

### T06 — экраны (выставлено)
- `UI.Controls.ColumnsPanel` (`MinColumnWidth`, `Gap`, `Balanced`; `Columns`) — колонки по ширине; `PanelTabStrip.VisibleLimit` (attached int на TabControl, 0 = по ширине); стиль `ZsCard` (раздел-карточка); read-only поле — фон `Zs.Raised`, рамка `Zs.Border`, текст `TextSecondary`.
- `DocumentView.StepTabOrder` / `OrderFor(target, tabs)` (internal) — пять главных вкладок перехода + «Ещё»; заголовки вкладок «Трудовое нормирование», «Эскизы операции» пока не переименованы.
- Правая панель предпросмотра ленивая: `PreviewHub.CountFor(doc)` (internal); `TechnologyText.Build` учитывает `CardDef.ExcludedOperations`.

### T04 — карточка операции (выставлено)
- `AttributeRow.Required` (init); `AttributeGroup {Summary, IsComplete, Actions, Key, Table: IReadOnlyList<AttributeTableRow>?}`; `GroupAction(Key, Label, ICommand Command, IReadOnlyList<GroupAction>? Menu)`; `AttributeTableRow(KindGlyph, KindTitle, Cells, GroupAction? Remove)`; `IAttributeSidePanel {AppliesTo(object), Create(EditorContext)}`.
- `AttributeGrid {SidePanel, ColumnCount, IsCollapsed(g), Toggle(g), UpdateGroups(groups), WideWidth = 1000}`; фокус в поле свёрнутого раздела раскрывает его; `Editor(key)` — поле для фокуса (маршрут T05).
- Ключи разделов: `operation`, `equipment`, `worker`, `tooling`, `placement`; вкладка «Карточка» (Id `attributes`).
- `PendingResources {Register<T>(item, attach), AttachCommand(target), Execute(doc, target, edit)}` — пустая заготовка ресурса, создаётся вместе с первой правкой (один шаг отмены).
- `OperationSketchPanel` + `OperationSketchPanelProvider` (регистрирует `AddSketches`); ключи `operation.sketch.prev/next/open/add/kompas`.
- `ProcessValidator.NeedsEquipment(Operation)` — «Контрол…»/«Слесарн…» без станка; разряд не проверяется.

### T02 — лента (выставлено)
- `RibbonTabs {File, Process, Cards, Kompas, Service}`, `Order` = эти 5. `RibbonItem`: `int? QuickAccess`, `bool IsToggle`, `Func<bool>? IsChecked`, `bool MenuOnly`. `RibbonModel.QuickAccess(contributors)`; `Build/BuildContext` исключают QuickAccess-кнопки. `RibbonBar.TrailingContent`, `RibbonBar.BuildQuickAccess(items)`.
- Панель быстрого доступа: `file.new`, `file.open`, `file.save` | `edit.undo`, `edit.redo` | `documents.generate.pdf` (AutomationId `qat.<Id>`, Hint.Key `ribbon.<Id>`).
- `AppSettings.ShowWorkflowGuide` (bool, true); **`MainViewModel.ShowWorkflowGuide`** — сохраняет настройки сразу, `PropertyChanged` (подписывайся здесь); тумблер `view.workflowGuide` в «Сервис → Вид». `MainViewModel.WindowTitleToolTip`.
- `ShellLayout` — только `NavigatorVisible` + `Changed`; `LayoutPreset` удалён, умолчания — в `WindowLayout`.
- `CalcOps.RecalculateAll(TechProcess) → (IEditCommand? Command, IReadOnlyList<string> Skipped, IReadOnlyList<string> Warnings)`; `CalcOps.RecalculateStep(TechProcess, Step)`. Кнопка `process.recalcAll`.
- Боковая панель: Дерево, Исходные данные, Комплект карт (Shell) + Справочники, Настройки (модули). Тест дублей `RibbonLayoutTests.Duplicates` — подпись+значок, команда, клавиша, подпись значка боковой панели.
- `operation.resources` погашена `RetiredTab`.

### T05 — маршрут (выставлено)
- `Core.Workflow`: типы как в «Маршрут»; `WorkflowGuide.Evaluate(TechProcess)`, `WorkflowGuide.Title(kind)`, константы вкладок `CardTab/SourceTab/StepTextTab/ModesTab/NormTab/CardSetTab`, `AddOperationButton`. Механообработка — переход с режимом или операция «Токарн/Фрезерн/Сверлильн/Шлифовальн/…».
- App: `WorkflowBar(MainViewModel, WorkflowNavigator)` (`Next()`, задержка 200 мс; ступени сокращения подписей по ширине), `WorkflowNavigator(tabs, root)` (`Resolve`, `Navigate(doc, target)`), `MainWindow.Workflow` (internal).
- `ProcessAttributeSource(RibbonRegistry? ribbon = null)`: раздел «Начните с детали» (`StartGroupKey = "start"`, `IsNew(p)` — нет операций и материала); кнопки `process.start.kompas/file` → `kompas.takeActive/takeFile`.
- `MaterialRecalcApplier` идёт через `PendingResources.Execute` (выбор материала в пустом поле создаёт строку).
