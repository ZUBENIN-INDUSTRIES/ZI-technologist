# Границы и правила проекта

Каждый исполнитель читает этот файл первым, затем `notes.md` (код как он есть сейчас, с номерами строк) и свой таск.
Имена — английские; тексты UI — русские. Корень репозитория — `C:\my files\github\ZI-technologist`; `App/` = `src/ZiTech.App/`.

## Правила проекта

1. Ничего не брать из Timeline: ни код, ни ресурсы, ни иконки, ни справочники.
2. **Стиль не меняется**: палитра `Zs.*`, шрифт, тёмная тема по умолчанию. Цвета в XAML — только `{DynamicResource Zs.*}`; в коде — `SetResourceReference` / `Theme.Themed`; `Theme.Brush` — снимок (в Popup не годится). Свои цвета не изобретать. Радиусы и толщины рамок можно менять только в таске рамок (T05), через токены и стили.
3. **Отделка — по правилам Impeccable**: `.autopilot/2026-10-29-ui-workflow/impeccable/README.md` (refinement, режим Operate); перед правкой XAML — `craft-floor.md` «Verify»; компоновка — `layout.md`; шкала отступов 4/8/12/16/24; карточка в карточке и цветная полоса слева толще 1px — нельзя.
4. Весь UI по-русски, офлайн. Стек — .NET 8 WPF + WPF-UI 4.3, без новых NuGet-зависимостей. Python + Pillow — только для скрипта иконки (не в сборке).
5. Команды: сборка `dotnet build ZiTech.sln -c Debug`; **проверка** `dotnet build ZiTech.sln -warnaserror:nullable && dotnet test ZiTech.sln`; набор тестов — `--filter FullyQualifiedName~<Имя>`. Запущенное приложение блокирует `bin/`. **Не завершай чужие процессы `ZI-technologist.exe`** — запускай свою копию с `--settings <файл во временной папке>` и закрывай только её по PID; при окне «Восстановление» отвечай «Нет», не трогай `%LocalAppData%\ZI-technologist\Recovery`.
6. Модуль подключается одной строкой в `App.ConfigureServices`; провайдер с тем же `Id` заменяет прежний.
7. Каждая правка модели — команда через `DocumentViewModel.Execute` (один шаг отмены). Структурная — наследник `StructuralCommand`. Новый ресурс из пустого поля — через `PendingResources`.
8. Старые `.zit` и `settings.json` открываются: новые поля — необязательные, с умолчаниями; удалённые из UI настройки остаются читаемыми и игнорируются.
9. Новый UI-тест-класс — `[Collection(WpfCollection.Name)]`.
10. Каждая новая или перенесённая кнопка/поле/пункт меню — `Hint.Key` + текст в `UI/Hints/hints.ru.json` (ключ поля `<объект>.<свойство>`, кнопки ленты `ribbon.<Id>`); удалённые кнопки — удалить их ключи. `HintCoverageTests` зелёный.
11. **Не плодить дублирующих кнопок**: одна команда показывается в одном месте ленты/панели быстрого доступа; в контекстном меню и горячей клавише — можно. `RibbonLayoutTests.Duplicates` зелёный.
12. Проверка «ничего не налезает»: после правки экрана — снимок своей копии приложения (`PrintWindow`, не `CopyFromScreen`) при 1440×900 и 1152×720 в обеих темах; смотри края вкладок, полей, кнопок.
13. `UI/Hints/hints.ru.json` — общий файл, не входит ни в одну зону: добавляй и удаляй только свои ключи точечной правкой (Edit), не переписывай файл целиком и не переупорядочивай.
14. Документация: изменил то, что описано в `AGENTS.md`, `docs/architecture.md`, `docs/ui-mapping.md`, `CONTEXT.md` — поправь строку там же (точечно).

### Договорились с пользователем — не пересматривать (из `carried.md`, дословно)

- Свой формат `.zit`: «формат файлов - создай свой, не надо копировать как у таймлайн»; импорт `.tdoc` не делаем
- Справочники «Мои» пустые, «Стандартные» только для чтения — «3 ок» (ADR 0011)
- КОМПАС — основная CAD-интеграция, «не главный приоритет»; сборочные ТП с «Комплектованием» — позже
- Стек .NET 8 WPF + WPF-UI; ничего из Timeline не копировать — только поведение
- Тема по умолчанию тёмная; только лента — «1 по умолчанию темную», «2 ок»
- «стиль оставь такойже» — переделки интерфейса без смены палитры и шрифта; отделка по правилам Impeccable (ADR 0023)
- Маршрут — подсказка, не мастер: «покажи что это не важная часть дерева, а просто подсказки» (ADR 0021)
- Профессия назначается в карточке операции, вкладки «Ресурсы» нет — «2 ок» (ADR 0022)
- «Компоновка» и «Вид: порядок операций» убраны — «убери функцию» (ADR 0025)
- «Не плоди бесполезные копирующие кнопки (это касается и приложения в целом)» — одна функция, одно место (ADR 0020, 0024)
- «Разряд сделай не обазательно заполняемой»

### Решения этой сборки (слова пользователя)

- Оснащение: новое выделяется и открывается его «Карточка» с фокусом на «Наименование», двойной щелчок — та же карточка; отдельного диалога нет — «2 ок».
- Рамки и скругления — без макета: «3 не показывай макет».
- Хвосты прошлой сборки — «4 да, но эти правки выполни в конце».
- Скилл: подробно механообработка, кратко сварка/покрытия/литьё/штамповка — «1 ок»; нормативка — выжимки своими словами с номерами и ссылками, «плюс пусть ищет в интернеге госты».

## Границы, решённые в спецификации

### Иконка (`installer/`, `src/ZiTech.App/ZiTech.App.csproj`, `MainWindow.xaml`, T01)

- `installer/make_icon.py` — генератор (Python + Pillow; запуск `python installer/make_icon.py`), пишет `installer/ZI-technologist.ico` (кадры 16, 20, 24, 32, 40, 48, 64, 96, 128, 256) и `installer/ZI-technologist-256.png`. Параметры стиля — как в `C:\my files\github\zi-scope\tools\make_icon.py`, текст «ZIT». `installer/make-icon.ps1` удаляется.
- Приложение: `ApplicationIcon` = тот же .ico (путь не меняется); .ico подключён в `ZiTech.App` как `<Resource>` и задан `Window.Icon` у `MainWindow` (pack URI `pack://application:,,,/ZI-technologist.ico` или эквивалент); в `ui:TitleBar.Header` вместо акцентного `Border` 16×16 — `Image` 16×16 с тем же источником (`AutomationProperties.Name="ZI-технолог"`). Других логотипов не появляется.
- Установщик `.iss` уже указывает на `installer/ZI-technologist.ico` — проверить, что путь и `DefaultIcon` `.zit` остаются верными.

### Вкладки редактора и правая панель (`Views/Document/DocumentView.cs`, `Views/Sketches/*`, `Views/Attributes/*` (только удаление боковой панели), `Views/Documents/PreviewView.cs`, `Views/Documents/DocumentsController.cs` (только `ShowPreview`), `Storage/AppSettings.cs`, T02)

- `DocumentView.RebuildEditor`: вкладка сохраняется только если прежний и новый `Target` одного типа (`GetType()`); иначе — первая вкладка по `OrderFor` (у `Step` — `step.text`).
- Удаляется: `IAttributeSidePanel`, `OperationSketchPanelProvider`, `AttributesViewModel.SidePanel`, `AttributeGrid.SidePanel`/`PlaceSide` и регистрация в `SketchesModule`.
- Новое: `SketchPanelProvider : IRightPanelProvider` — `Id = "sketch.panel"`, `Title = "Эскиз"`, `Order = 5`; тело — `SketchPanelView` (бывший `OperationSketchPanel` без внешней рамки и фиксированной ширины). Объект берётся из `Document.SelectedObject`: `Operation` → её эскизы; `Step` → свои, если есть, иначе эскизы её операции с подписью «эскиз операции»; прочее → «Выберите операцию или переход». Кнопки и ключи подсказок прежние: `operation.sketch.prev|next|add|open|kompas`, счётчик `operation.sketch.counter`; «Добавить» и «Из КОМПАС» добавляют к показанному объекту (у перехода без своих эскизов — к переходу).
- `PreviewPanelProvider.Title` = «Документация» (`Id = "documents.preview"` без изменений).
- `AppSettings.Layout.RightPanelTab : string?` (умолчание `null` → `"documents.preview"`); `DocumentView.BuildPanel` выбирает вкладку по нему и пишет при смене.
- `IShell.ShowRightPanel(string panelId)` — включить правую панель и выбрать вкладку по Id провайдера; F5 (`DocumentsController.ShowPreview`) при отсутствии вкладки «Предпросмотр карт» зовёт `ShowRightPanel("documents.preview")`.

### Оснащение: открыть карточку, двойной щелчок, выпадающий вид (`Views/Attributes/*`, `Views/Editors/ResourceListView*`, `Views/Editors/ResourceCards.cs`, `Views/Editors/StepEditor.xaml.cs`, `Core/Ops/ProcessObjects.cs`, T03)

- `ResourceNavigator.OpenCard(DocumentViewModel doc, object resource)` (новый статический класс в `Views/Attributes` или рядом с `WorkflowNavigator`) — выбрать объект, вкладку «Карточка» (`attributes`), фокус на первое поле карточки (`tooling.name`, у станка `equipment.name`, у исполнителя `worker.profession`). Реализация — через `WorkflowNavigator.Navigate(doc, new WorkflowTarget(id, "attributes", fieldKey))` или его общий код; второго механизма фокуса не делать.
- Зовут его: каждый путь добавления оснащения (меню «Добавить ▾» вкладки «Оснащение», «+ Добавить ▾» таблицы операции, «Из ТП ▸», кнопка ленты `process.addTooling`) — после команды добавления; двойной щелчок по карточке в `ResourceListView`, по заголовку раздела «Оснастка N» в «Карточке» перехода и по строке таблицы оснастки операции.
- `AttributeChoice(string Value, string Label, string ToolTip)` — record в `Views/Attributes/AttributeModel.cs`; `AttributeRow.Choices : IReadOnlyList<AttributeChoice>?` (`init`, по умолчанию `null` = текстовое поле). `AttributeGrid` при `Choices != null` строит `ComboBox` (стиль поля, `Hint.Key` = ключ строки, у каждого пункта `ToolTip` = `AttributeChoice.ToolTip`, у самого списка `ToolTip` — расшифровка выбранного); выбор вызывает `Set(value)` строки.
- `ToolingKinds.Allowed(Tooling t) : IReadOnlyList<ToolingKind>` в `Core/Ops/ProcessObjects.cs` — правило из нынешнего `SetKind` (материал: ВМ, СОЖ; инструмент: шесть остальных). Строка `tooling.kind` и выпадающий значок в таблице оснастки операции строят варианты из него: `Value`/`Label` = `ToolingKinds.Code`, `ToolTip` = `ToolingKinds.Title`.

### Лента (`App/Shell/Ribbon.cs`, `Views/Documents/DocumentsController.cs` (`DocumentsRibbon`), тесты ленты, T04)

- `RibbonTabs.Order = [File, Process, Kompas, Service]`; константа `Cards` удаляется; `ribbon.tab.cards` из hints удаляется.
- `documents.generate` (с меню `.xlsx`, `.both`, Ctrl+P), `documents.preview` (KeyOnly, F5), `documents.generate.pdf` (QuickAccess 20) — `Tab = RibbonTabs.Process`, группа «Карты», порядок группы — после «Поиск» (последняя на вкладке).
- `RibbonLayoutTests`: тест состава вкладок — `["Файл","Техпроцесс","КОМПАС","Сервис"]`; `Every_old_button_has_a_new_place…` — `documents.generate` на `(Process, "Карты")`.

### Рамки и скругления (`App/UI/Effects/Effects.xaml`, `UI/Shell.xaml`, `Views/**/*.xaml`, `AttributeGrid.cs`, `DocumentView.cs` (`Area`), `Views/Sketches/SketchPanelView`, T05)

- Правка — токенами и стилями (`Zs.RadiusPanel`, `Zs.RadiusGroup`, `ZsPanel`, `ZsGroup`, `ZsCard`) и в местах из `notes.md` §6, где геометрия задана в коде. Контролы (поля, кнопки, вкладки-пилюли, таблицы, подсказки) не трогать.
- Результат — `.autopilot/2026-11-06-ui-polish-skill--wip/audit/borders.md` + `audit/before/*.png`, `audit/after/*.png`.

### Скилл (`.claude/skills/zi-technologist/**`, T06)

- `SKILL.md` ≤ 500 строк, frontmatter `name: zi-technologist` + `description` (что и когда, ≤ 1024 символа, без `<` `>`); разделы: порядок работы технолога (шаги со ссылками на `reference/…`), правила (коды из `find`, не выдумывать, нормативы — из `reference/` или найденного в сети с источником), поиск ГОСТ в сети, помощник `zitagent`, открыть в программе.
- `reference/` — по файлу на тему (имена английские, текст русский): `standards.md` (ЕСТД, ЕСТПП и прочие нормативы — номер, редакция, суть, ссылка), `drawing-analysis.md`, `production-type.md`, `blanks-allowances.md`, `basing.md`, `routes.md` (типовые маршруты по классам деталей), `turning.md`, `milling.md`, `holes.md`, `grinding.md`, `threads.md`, `gears.md`, `cutting-modes.md`, `time-norms.md`, `tolerances-roughness.md`, `inspection.md`, `locksmith-assembly.md`, `heat-treatment.md`, `other-processes.md` (сварка, покрытия, литьё, штамповка — кратко), `step-texts.md` (формулировки переходов по ГОСТ 3.1702/3.1703), `internet-search.md` (где и как искать ГОСТ). Файл > 100 строк — с оглавлением. Ссылки — на один уровень от `SKILL.md`.
- `format.md` и `example-process.json` остаются; `tools/ZitAgent` не меняется.
- Ни одной цифры без источника: в таблицах колонка или сноска «источник»; не подтверждённое в сети — «проверить».

### Хвосты (`Views/SourceData/SourceDataAttributes.cs`, `Views/StepText/*`, `UI/Controls/Required.cs`, `Views/Workflow/*`, `AttributeGrid.cs`, `Hints/HintCoverageTests.cs`, T07)

- G01: строка марки — `Required = true`; `Required` умеет `RichTextEditor` (пустой документ → рамка `Zs.Warning` и метка «обязательно», как у `TextBox`).
- G02: `WorkflowBar.Next()` на шаге `Steps`, когда цель — операция без переходов: выполнить команду «+ Переход» (та же, что `process.addStep`) и открыть «Текст перехода» нового перехода.
- G03: `AttributeGrid.MenuItemOf` ставит `Hint.Key` пункту; ключи `operation.tooling.add.item`, `operation.tooling.add.process` в hints; `HintCoverageTests` обходит пункты меню `GroupAction`.
- G04: `AttributeGrid.UpdateGroups` обновляет `Required` построенных полей по новым строкам.

### Швы для тестов

Существующие: `MainWindowLayoutTests.WithWindow`, `DocumentView.EditorTabs`, `AttributeGrid.Editor(key)/Groups`, `RibbonLayoutTests.Compose`, AutomationId = `Hint.Key`. Новые: `DocumentView.RightPanelTabs` (internal) — вкладки правой панели; `ResourceNavigator.OpenCard` — проверяется через `SelectedObject` и `EditorTabs.SelectedItem`.

## Что построили таски

<!-- исполнитель дописывает «выставлено» своего таска сюда -->

- T02: `SketchPanelProvider : IRightPanelProvider` (`sketch.panel`, «Эскиз», Order 5) → `SketchPanelView(doc, shell, platform, kompas, open?, post?)` (`ShownOperation`, `Caption`, `IsNoTarget`, `IsEmptyState`, `Counter`, `Step(int)`, `ViewModel`); `PreviewPanelProvider.Title` = «Документация»; `WindowLayout.RightPanelTab : string?`; `MainViewModel.RightPanelTab` (умолчание `DefaultRightPanelTab` = `documents.preview`); `IShell.ShowRightPanel(string panelId)` (у заглушек — только `RightPanelVisible = true`); `DocumentView.RightPanelTabs` (internal, `TabItem.Tag` = Id). `OperationSketchPanel`, `IAttributeSidePanel`, `AttributeGrid.SidePanel` удалены.
