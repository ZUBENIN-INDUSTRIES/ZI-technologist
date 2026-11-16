<!-- autopilot:start -->
# ZI-технолог

САПР ТП для Windows 11: разработка технологических процессов и комплект технологической документации по ЕСТД (ГОСТ 3.1xxx) — аналог Timeline 2013 со своим кодом и дизайном в стиле ZI-scope.

## Как здесь работает Autopilot

Сборка ведётся навыком `/autopilot`. Требования, спецификация и таски — в `.autopilot/`.
Прогресс — `.autopilot/dashboard.html`. Требование из `manifest.md` может снять
только пользователь. Прерванную сборку продолжает «продолжи автопилот».

### Правка без автопилота

Мелкий баг или доводка после сборки — обычная сессия, без прогона.

Сначала прочитай:
1. `.autopilot/PROGRESS.md` — что не доделано, известные баги, о чём договорились с пользователем.
2. Что правили после последней сборки — первая строка таблицы в «История git».
3. Только если правка их касается: почему сделано так — `docs/adr/`; что значат слова — `CONTEXT.md`;
   что именно просили — `manifest.md` в папке сборки (указана в начале `PROGRESS.md`).

После правки:
- коммит — по правилам из «История git»;
- строка в «Правки без автопилота» в `PROGRESS.md`: дата — что — почему;
- починенный пункт из «Не доделано» или «Известные баги» — удали;
- договорились с пользователем о том, что следующая сборка не должна пересматривать, —
  строка в «Договорились», его словами.

### История git

Целиком не читай — бери срез под вопрос:

| Вопрос | Команда |
|---|---|
| что правили после последней сборки | `git log --oneline "$(git log -1 --format=%h --grep='^Autopilot: сборка сдана')"..HEAD -- . ':(exclude).autopilot'` |
| всё, что делали ради требования | `git log --oneline --grep="R02"` |
| история файла | `git log --oneline -10 -- <файл>` |
| когда появился или исчез код | `git log --oneline -S "<фрагмент>"` |
| почему строка такая | `git blame -L <с>,<по> <файл>`, затем `git show <sha>` |
| что внутри коммита | `git show --stat <sha>` |

Срез длиннее ~30 коммитов — отдай его субагенту и возьми выжимку в десять строк.

Коммит: заголовок — что (`fix: даты в одном формате`), тело — почему, трейлер
`--trailer "Requirements: R02"`, если правка касается требования из `manifest.md`.
Заголовок `Autopilot: сборка сдана` пишет только автопилот — по нему находят последнюю сборку.

## Команды

| Что | Команда |
|---|---|
| сборка | `dotnet build ZiTech.sln -c Debug` |
| проверка (сборка без nullable-предупреждений + все тесты) | `dotnet build ZiTech.sln -warnaserror:nullable && dotnet test ZiTech.sln` |
| один набор тестов | `dotnet test ZiTech.sln --filter FullyQualifiedName~Calc` |
| запуск | `dotnet run --project src/ZiTech.App` |
| запуск со своими настройками (не трогает `%AppData%`) | `dotnet run --project src/ZiTech.App -- --settings <путь>` |
| открыть файл при запуске | `src/ZiTech.App/bin/x64/Debug/net8.0-windows/ZI-technologist.exe --settings <путь> <файл.zit>` |
| то же из exe | `src/ZiTech.App/bin/x64/Debug/net8.0-windows/ZI-technologist.exe --settings <путь>` |
| переносная сборка + установщик (нужен Inno Setup 6) | `powershell -File .\publish.ps1 -Installer` → `dist\ZI-technologist\ZI-technologist.exe`, `dist\ZI-technologist-Setup-<версия>.exe` (версия — `<Version>` в `Directory.Build.props`) |

## Где что

- Архитектура, поток данных, точки расширения оболочки, соглашения: `docs/architecture.md`.
- `src/ZiTech.Core` — модель ТП (`Model`), правка (`Editing`: `EditHistory`, `ProcessOps`), `Calc`, `Text`, `Validation`, `Search`; без WPF. Тесты — `tests/ZiTech.Tests/<та же папка>`.
- `src/ZiTech.Storage` — `.zit` (`ZitFile`, `ZitAssets`), `AppSettings`, автосохранение (копии восстановления — `AutosaveService`; сам файл — `MainViewModel.AutosaveTick`/`AutosaveToFiles`, настройка `AutosaveToFile`); `src/ZiTech.Catalogs` — справочники SQLite/XLSX («Мои», пустые) + встроенный слой «Стандартные».
- Стандартные справочники: данные — `Catalogs/StandardData/<вид>.json` (EmbeddedResource, у набора `source`), код — `Catalogs/Standard/` (`IStandardCatalog`, `CatalogText`), подсказки значений — `Catalogs/Suggest/` (`ISuggestionService`, `FieldKeys`, `NextOperationAdvisor`). Порядок: ТП → Мои → Стандарт.
- Тема — `App/UI/Effects` (`Theme`, `Palette`, ресурсы `Zs.*`); подсказки при наведении — `App/UI/Hints` (`Hint.Key`, `hints.ru.json`); автодополнение — `App/UI/Autocomplete` (`Autocomplete.Field`, `ISuggestionApplier`).
- Лента — 4 вкладки (`RibbonTabs.Order`: Файл, Техпроцесс, КОМПАС, Сервис; «Сформировать» — группа «Карты» на «Техпроцессе»), панель быстрого доступа в заголовке окна (`RibbonItem.QuickAccess/KeyOnly/IsToggle`); `App/Shell/Ribbon.cs`, `Shell/BuiltIn/FileRibbon.cs`; тест `tests/ZiTech.App.Tests/Shell/RibbonLayoutTests.cs`.
- Левой боковой полосы значков нет (`ISidebarItemProvider` удалён — не возвращать). «Сервис → Программа»: «Справочники» — отдельное окно `Views/Catalogs/CatalogsWindow` (`CatalogsRibbon.Open`, один экземпляр; «Переход → Шаблоны перехода» открывает его же); «Сервис → Вид → Дерево ТП» — тумблер `ShellLayout.NavigatorVisible`. «Исходные данные» и «Комплект карт» — вкладки корня ТП (и узел дерева).
- Окна/вкладки «Настройки» нет: каждая настройка — свой элемент «Сервиса» (`Views/Settings/ToolsUiModule.cs` → `SettingsRibbon`): «Программа → Тема», «Вид → Шрифт, пт», группы «Файлы», «Автосохранение», «Карты», «КОМПАС-3D»; правка сразу пишется и применяется `SettingsApplier.Change` (ограничения — `SettingsApplier.Normalize`). Элементы ленты: тумблер `RibbonItem.IsToggle`, поле/список `RibbonItem.Field` (`RibbonField`: `Get`/`Set`/`Options`/`IsEditable`), путь — кнопка с окном выбора и `DynamicMenu` «Сейчас: …»/«По умолчанию». Не помещается — группа сворачивается в кнопку «Имя ▾» со всплывающей панелью (`RibbonBar.GroupView`, уровень 3; подсказка `ribbon.group`).
- Общие контролы — `App/UI/Controls` (`Required`, `PanelTabStrip`, `ColumnsPanel`), стили `ZsInput`/`ZsCard`.
- Карточка (вкладка `attributes`) — `App/Views/Attributes` (`IAttributeSource`, `AttributeGroup` с разделами, `AttributeGrid`, `PendingResources`); эскиз — вкладка «Эскиз» правой панели (`Views/Sketches/SketchPanelView`, `sketch.panel`; рядом «Документация» `documents.preview`, выбор — `AppSettings.Layout.RightPanelTab`, `IShell.ShowRightPanel`); ресурсы операции в дереве — группа «Ресурсы · N» (`Views/Navigator`, `NavigatorTree`). Открыть карточку ресурса — `Attributes/ResourceNavigator` (`OpenCard`/`AddAndOpen`) поверх `WorkflowNavigator.Open`. Вариант строки «выпадающий список» — `AttributeRow.Choices` (стиль `ZsChoice`, пример — `ToolingKinds.Allowed` в `AttributeSources.cs`). Заготовка и материал — `Core/Calc/BlankAdvisor`; советы «что дальше» — `App/Views/Check` (`AdviceOps`) + `StandardData/NextOperation.json`.
- Подсказочный маршрут: логика `Core/Workflow` (`WorkflowGuide.Evaluate`), UI `App/Views/Workflow` (`WorkflowBar`, `WorkflowNavigator`), настройка `AppSettings.ShowWorkflowGuide`.
- `src/ZiTech.Documents` — карты ГОСТ → `Page` → PDF/XLSX; сетки форм — `docs/forms/*.json` (вшиты в сборку). Шрифт карт: GOST type A → GOST type B → Arial (`Documents/Fonts/FontCatalog.cs`, `CardFonts.Choose`); в PDF курсив GOST имитируется наклоном, как в предпросмотре (`CardFonts.PdfSimulatesItalic`). Отклонения размера в картах и редакторе — столбиком (`Core/Text/StackedText`, `TextRenderOptions.StackedDeviations`; в XLSX — верхний/нижний индекс), эскизы в PDF — ЧБ (`App/Views/Documents/MonochromeImage`, параметр `image` у `PdfRenderer.Save`). Плашка «*в разработке» — `UI/Controls/InDevelopmentBadge` (Режимы, Нормирование).
- Иконка приложения — `installer/make_icon.py` (Python + Pillow, не в сборке) → `installer/ZI-technologist.ico` (+ `-256.png`); подключена как `ApplicationIcon` и `Resource` в `ZiTech.App.csproj`, `Icon` в `MainWindow.xaml`.
- `src/ZiTech.Kompas` — мост КОМПАС-3D; `src/ZiTech.App` — WPF: `Shell/` (точки расширения), `Views/<модуль>/`, `ViewModels/`, `UI/` (тема ZI-scope).
- `tests/ZiTech.App.Tests` — UI-тесты (`WpfFixture.cs`); почему так решено — `docs/adr/`, термины — `CONTEXT.md`.
- Агенту написать или проверить ТП — скилл `.claude/skills/zi-technologist/SKILL.md` + помощник `tools/ZitAgent` (`zitagent pack|check|find|unpack|modes`: JSON → `.zit`, проверка правилами программы, коды из стандартных справочников). Меняешь модель или проверку — сверь `format.md` скилла. Скилл: `SKILL.md` + `reference/` (21 тема) + `examples/val.json`.  Промт для человека → агенту — `Views/Help/agent-prompt.ru.md` (кнопка «Сервис → Справка → Промт для ИИ-агента», `AgentPromptWindow`).
- Размер чертежа КОМПАС ссылкой в тексте перехода (ADR 0032): ядро — `Core/Drawings` (`DrawingLink`, `DimensionSync`, `LinkedDimensionFactory`; `DimensionObj.Link`, `Sketch.Source`), мост — `Kompas/KompasDrawings.cs`, интерфейс — `App/Views/Kompas/DrawingLinks.cs` + `KompasSyncTimer.cs` (`AppSettings.KompasSyncMinutes`, 0 — выкл.), `Views/Sketches/DimensionPickLayer.cs`, `Views/StepText/DimensionLinkMarks.cs`. Тесты — `tests/ZiTech.Tests/Drawings`, `tests/ZiTech.App.Tests/Kompas` (живые пропускаются без КОМПАС; фикстура `tests/fixtures/kompas/shaft-dims.cdw`). План — `docs/research/kompas-dimensions-plan.md`.

## Подводные камни

- Цвета в XAML — только `{DynamicResource Zs.*}`, в коде — `SetResourceReference` / `Theme.Themed`; `Theme.Brush` — снимок (в Popup не годится). Тест `ThemeTests` ищет нарушения по исходникам. Шрифт окон — `{DynamicResource ControlContentThemeFontSize}`.
- Новая кнопка/поле обязана получить `Hint.Key` и запись в `UI/Hints/hints.ru.json` (ключ поля `<объект>.<свойство>`, кнопки ленты `ribbon.<Id>`), иначе падает тест полноты (`tests/ZiTech.App.Tests/Hints/HintCoverageTests.cs`).
- Поле с подсказками значений — `Autocomplete.Field="<ключ из FieldKeys>"`; свой попап не делать. Стандартные записи имеют отрицательные `long` Id, `IsStandard`; править их нельзя — только «Копировать в Мои».
- Поля карточек — строки `IAttributeSource` (`AttributeRow.Key` = `Hint.Key` = ключ автодополнения), а не отдельные редакторы; старые `OperationEditor`/`ProcessEditor`/`SuggestPopup` удалены. Вкладки «Ресурсы» у операции нет (`RetiredTab`), `LayoutPreset`/«Компоновка» и `NavigatorMode` удалены — не возвращать.
- Новая кнопка ленты не должна повторять другую: `RibbonLayoutTests.Duplicates` ловит совпадение подписи+значка, подписи на одной вкладке, команды, клавиши и вкладки редактора. Частая команда — `QuickAccess` (только в панели быстрого доступа), клавиша без кнопки — `KeyOnly`.
- Неявный стиль `TextBox` (`ZsInput`) даёт `MinHeight 32` / `Padding 10,6`: в ячейках таблиц и плотных местах переопределяй. Фон полей — `Zs.Input` (= фон окна). Обязательное поле — `Required.IsRequired`; `IsMissing` не работает для `AutoSuggestBox`.
- Новый ресурс (станок, исполнитель, оснастка) из пустого поля создавай через `PendingResources`, иначе два шага отмены.
- Вкладки панелей — только `ZsPanelTabs` (`PanelTabStrip`: одна строка + «Ещё ▾»); фиксированные ширины/`MaxWidth` у контейнеров экранов не ставить — тянутся, `MaxWidth` только у абзацев.
- Геометрия: один радиус отдельных карточек — `Zs.RadiusCard` (`Theme.RadiusCard`), заполненные блоки без рамки; `ThemeTests` это проверяет.
- Вкладка редактора по умолчанию — первая по `OrderFor`; `DocumentView.RebuildEditor` помнит выбор только между объектами одного типа, постоянные вкладки (`IPersistentEditorTab`) сохраняются всегда.
- Открытие карточки ресурса — только через `ResourceNavigator`/`WorkflowNavigator.Open`; второй механизм фокуса не делать.
- `Required.IsRequired` работает и на `RichTextEditor`. Пункты меню групп и «Добавить» тоже обязаны иметь `Hint.Key` — `HintCoverageTests` обходит меню.
- Подсказочный маршрут — подсказка, не мастер и не часть дерева; не делать его обязательным.
- Снимки окна: свою копию с `--settings <файл во временной папке>`, не завершать чужие `ZI-technologist.exe`; в окне «Восстановление» отвечать «Нет». Снимок — `PrintWindow`, не `CopyFromScreen`.
- `UI/Hints/hints.ru.json` — общий файл: правь точечно (Edit), удалённые кнопки — удаляй их ключи.
- Новое поле модели — необязательное, с умолчанием (старые `.zit` должны открываться); новый вид справочника — в конец `CatalogKind`/`BlankShape`.
- Запущенное приложение блокирует `bin/` — закрой его перед сборкой.
- Каждый класс UI-тестов в `tests/ZiTech.App.Tests` — `[Collection(WpfCollection.Name)]`: `Application` один на процесс.
- `ProcessOps.SetProperty` — только форма `(target, property, newValue)`; четырёхаргументная игнорирует `old`.
- Правка `ZitAssets` — командой через `DocumentViewModel.Execute` или `History.MarkDirty()`, иначе не загорится «•» и не сработает Ctrl+S.
- Модуль подключается одной строкой в `App.ConfigureServices` (`src/ZiTech.App/App.xaml.cs`); провайдер с тем же `Id` заменяет прежний.
- Вкладка, заменяющая `step.text`, обязана сохранить поле номера перехода (`NumberingOps.SetNumber`).
- КОМПАС Study — процесс `kStudy.exe`; мост — позднее связывание COM (`src/ZiTech.Kompas/ComLate.cs`), без КОМПАС приложение работает.
- Новая структурная команда правки — наследник `StructuralCommand` в `Core/Editing`, иначе undo не вернёт номера.
- `vm-exchange/` — локальные образцы, в git не коммитятся; тесты на них пропускаются без файлов.
- Ссылки на размеры КОМПАС: `ReadSelectedDimensionAsync` отвечает «КОМПАС занят», пока открыт скрытый документ — не звать параллельно (флаг `DrawingLinks.IsBusy`); перед `DimensionSync.Plan` — `TextInsertService.FlushActive()`; сверка меняет `DimensionObj` на месте — редактор перерисовывается по `DimensionLinkMarks.Signature`; угловые размеры ссылкой не делаются; PNG листа покрывает `GetDocumentGabarit` — картинку и прямоугольники переснимать вместе.
<!-- autopilot:end -->
