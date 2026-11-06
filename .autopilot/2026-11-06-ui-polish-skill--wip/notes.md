# Разведка перед сборкой «иконка, переход, оснащение, лента, рамки, скилл» (факты по коду на 2026-11-06)

Пути от корня репозитория; `App/` = `src/ZiTech.App/`. Основа — `.autopilot/2026-10-29-ui-workflow/notes.md`; с тех пор код менялся
(отмечено «изменилось»). Приложение не запускалось, снимков нет — всё по исходникам.

Что изменилось относительно прошлых заметок (чтобы не опереться на устаревшее):
- Вкладка `attributes` теперь называется «**Карточка**» (`AttributesTabProvider.Title`, `Views/Attributes/AttributesTab.cs:~47`), а не «Атрибуты».
- Вкладка нормирования: Title «**Нормирование**» (`NormTabProvider`, `Views/Calc/NormView.cs:124`), не «Трудовое нормирование».
- Эскизы перехода и операции — обе вкладки с Title «**Эскизы**» (`Views/Sketches/SketchesModule.cs:29,40`).
- Вкладки «Ресурсы» операции нет: `RetiredTab("operation.resources")` (`Views/Navigator/NavigatorModule.cs:19`), `RetiredTab("process.info")` (`Views/Attributes/AttributesModule.cs:24`). `ResourceListView` остался только как вкладка «Оснащение» перехода.
- Правая панель строится лениво при первом показе (`DocumentView._buildRight`, `Views/Document/DocumentView.cs:113`, `ApplyPanels` ~стр. 243-250), а не в конструкторе.
- В `hints.ru.json` сейчас 418 строк-ключей (было 424).

---

## 1. Иконка приложения

**Где задаётся сейчас**
- `src/ZiTech.App/ZiTech.App.csproj:12` — `<ApplicationIcon>..\..\installer\ZI-technologist.ico</ApplicationIcon>` (иконка exe / панели задач / ярлыков на exe).
- `installer/ZI-technologist.ico` — 8443 байт, 7 кадров PNG-в-ICO: 16, 24, 32, 48, 64, 128, 256 (список `$sizes` в `installer/make-icon.ps1:8`).
- `Window.Icon` не задан нигде: ни в `App/MainWindow.xaml` (`ui:FluentWindow`, стр. 1-16), ни в `UI/Dialogs/MessageDialog.xaml`. `ui:TitleBar` (`MainWindow.xaml:28`) без `Icon`. Ресурсов-картинок (`pack://`, `BitmapImage`, `.png`) в `App/` нет. Иконка окна берётся из exe (Win32 по умолчанию).
- `installer/ZI-technologist.iss`: `SetupIconFile=ZI-technologist.ico` (стр. 24); `UninstallDisplayIcon={app}\{#AppExe}` (стр. 22, значок из exe); `[Files]` стр. 47 копирует `ZI-technologist.ico` в `{app}`; ассоциация `.zit` (`[Registry]`, стр. 55-58, задача `assoc`, `ChangesAssociations=yes`): `.zit` → `ZITechnologist.Process`, `...\DefaultIcon` = `{app}\ZI-technologist.ico` (стр. 57), `shell\open\command` = `"{app}\ZI-technologist.exe" "%1"`. Ярлыки `[Icons]` стр. 50-52 — на exe.
- `publish.ps1`: иконку не трогает (одиночный exe `dotnet publish ... PublishSingleFile`, README копируется как `README.txt`; стр. 58-71 — запуск `ISCC.exe` с `/DAppVersion /DSourceDir /O`). `.ico` попадает в установщик напрямую из `installer\`, а не из `dist`. В портативной сборке (`dist\ZI-technologist\`) отдельного `.ico` нет — только встроенный в exe.
- `installer/make-icon.ps1` — PowerShell + `System.Drawing`: тёмный скруглённый квадрат (радиус 0.18·s, цвет RGB 24,28,36), рамка листа ЕСТД цвета RGB 0,188,212 (циан) с полем 0.16·s и линией «штампа» на 0.70·s, надпись «ZI» Segoe UI Bold 0.30·s белая по центру области `[0.20·s .. 0.66·s]`. Толщина линии `max(1, s/20)`. Пишет ICO вручную через `BinaryWriter` (PNG внутри).
- Тесты: `tests/ZiTech.App.Tests` про `.ico` ничего не проверяют (поиск по `.ico` пуст). `PublishScriptTests.cs` — только про безопасность папки вывода.

**Логотип «ZI» в UI**
- Единственный — заглушка в заголовке окна: `App/MainWindow.xaml:32` `<Border Width="16" Height="16" CornerRadius="4" Background="{DynamicResource Zs.Accent}" Margin="0,0,8,0"/>` — просто акцентный квадрат без букв, внутри `ui:TitleBar.Header` (StackPanel: квадрат → `QuickAccessHost` (стр. 33) → `TitleText` (стр. 34, 12 пт)).
- Сплэша нет. «О программе» (`Views/Help/HelpModule.cs:26 AboutInfo`, `:62` «ZI-технолог {Version}…», кнопка ленты `help.about` на вкладке «Сервис», группа «Справка») — текстовое окно `shell.Dialogs.Info(...)` без картинки. Стартовая страница `Views/Home/HomeView.xaml` — без логотипа.

**Образец стиля: `C:\my files\github\zi-scope\tools\make_icon.py`** (Python + Pillow, шрифт `%WINDIR%\Fonts\segoeuib.ttf`)
- Холст `S=1024`, плитка с отступом `pad=40`, радиус `210`; вертикальный градиент сине-серый: верх `#5B6F8A` → низ `#263140`; тонкая светлая кромка сверху (контур альфа 90, ширина 6).
- Текст «ZIS» Segoe UI Bold 380 px, цвет `#EEF2F7`, центр по горизонтали, вертикаль на 0.46·S; тень: смещение +10, размытие Gaussian 12, цвет (10,16,24,150).
- «Линейка» масштаба под буквами: полоса y=0.74·S от x=0.27·S до 0.73·S, толщина 18, закруглённая; на концах две засечки шириной 16 и высотой ±52 от оси; цвет `#9FC0E8`.
- Выход: `src/LumeneraViewer/Assets/ZI-scope.ico` (кадры 16, 20, 24, 32, 40, 48, 64, 96, 128, 256; кадры <64 — уменьшение большой картинкой LANCZOS, ≥64 — перерисовка `build(size)`) и превью `ZI-scope-256.png`. Файлы в zi-scope существуют (`Assets/ZI-scope.ico`, `ZI-scope-256.png`).

---

## 2. Переход (Step): вкладки редактора

Где решается: `App/Views/Document/DocumentView.cs` — `RebuildEditor()` (стр. 310-335), `OrderFor` (стр. 303-308), `StepTabOrder` (стр. 301-ish, `["step.text","step.tooling","step.modes","norm","step.sketches"]`); набор провайдеров — `ProviderSet.EditorTabs` (`App/Shell/Providers.cs:111`: сортировка по `Order`, затем порядок регистрации; повтор `Id` заменяет прежний, сохраняя прежнее место).

Порядок вкладок у `Step` (после `OrderFor`: пять «главных» первыми, остальные — как у провайдеров):
| № | Id | Title | Order | Класс |
|---|---|---|---|---|
| 1 | `step.text` | Текст перехода | 0 | `RichTextTabProvider("step.text","Текст перехода",…)` (`Views/StepText/NodeTextView.cs:98`, регистрация `StepTextModule.cs:23`); заменяет простой `NodeTextTabProvider.ForStep()` (`Views/Editors/StepEditor.xaml.cs:24`, регистрация `NavigatorModule.cs:20`) |
| 2 | `step.tooling` | Оснащение | 20 | `StepToolingTabProvider` (`StepEditor.xaml.cs:38`) → `ResourceListView` |
| 3 | `step.modes` | Режимы | 30 | `ModesTabProvider` (`Views/Calc/ModesView.xaml.cs:15`) |
| 4 | `norm` | Нормирование | 40 | `NormTabProvider` |
| 5 | `step.sketches` | Эскизы | 40 | `StepSketchesTabProvider` |
| 6 | `attributes` | Карточка | 0 | `AttributesTabProvider` (источник `StepAttributeSource`: «Переход» + группы оснащения) |
| 7 | `source.data` | Исходные данные | 35 | `SourceDataTabProvider` |
| 8 | `step.params` | Параметры | 35 | `StepParametersTabProvider` (`NodeTextView.cs:111`) |
| 9 | `technology.text` | Текст технологии | 42 | `TechnologyTextTabProvider` |
| 10 | `documents.preview.tab` | Предпросмотр карт | 1000 | `PreviewTabProvider` (`IPersistentEditorTab`, один экземпляр на документ) |
`PanelTabStrip.SetVisibleLimit(_editorTabs, isStep ? StepTabOrder.Count : 0)` (`DocumentView.cs:320`) — у перехода на полосе видны первые 5 вкладок, остальные под «Ещё ▾» (`App/UI/Controls/PanelTabStrip.cs:31-36,109`).

**Какая вкладка открывается при выборе перехода**: `RebuildEditor` запоминает **заголовок** выбранной вкладки (`selectedHeader = (_editorTabs.SelectedItem as TabItem)?.Header`, стр. 313) и после пересборки выбирает вкладку с тем же заголовком, иначе первую (`SelectedItem = keep ?? Items[0]`, стр. 333-334). То есть «по умолчанию» первая — «Текст перехода», но если до этого была выбрана «Карточка» (она есть и у перехода, она же у операции/ТП) — останется «Карточка». Памяти «последняя вкладка на тип объекта» нет; память только внутри одного `DocumentView` и только по тексту заголовка. Корень ТП открывается с «Карточка» (первая у него: Order 0). Для операции первая — «Карточка».
- `WorkflowNavigator.Navigate` (`Views/Workflow/WorkflowNavigator.cs:47`) и `EditorTabSelector.Select/SelectInMainWindow` (`Shell/EditorTabSelector.cs`) выбирают вкладку по Title через провайдера с нужным Id.
- `RetiredTab` (`AttributesTab.cs:15`): `AppliesTo=>false`, Title "" — используется, чтобы убрать вкладку по Id (`process.info`, `operation.resources`).
- Тесты, знающие порядок: `tests/ZiTech.App.Tests/Shell/MainWindowLayoutTests.cs:~137-152` (заголовки вкладок, предпросмотр последний и не пересоздаётся), `Attributes/AttributesTests.cs` (`Attributes_is_the_first_tab_...`), `Controls/ControlsTests.cs:276` (`Карточка, Текст перехода, Оснащение` в полосе), `StepTextTests.cs:264`, `CompositionTests.cs`, `EditorsTests.cs`.

---

## 3. Эскиз операции и правая панель

**`OperationSketchPanel`** (`App/Views/Sketches/OperationSketchPanel.cs`, 214 строк)
- Регистрация: `SketchesModule` (`Views/Sketches/SketchesModule.cs:20`) `services.AddSingleton<IAttributeSidePanel, OperationSketchPanelProvider>()`; `OperationSketchPanelProvider.AppliesTo(target)` = `target is Operation` (стр. 23-27), `Create` → `new OperationSketchPanel(ctx, platform, kompas)`.
- Кто создаёт: `AttributesTabProvider.Create` (`Views/Attributes/AttributesTab.cs:50-56`): `if (_panels.LastOrDefault(p => p.AppliesTo(context.Target)) is { } panel) vm.SidePanel = panel.Create(context);` → `AttributesViewModel.SidePanel` → `AttributeGrid.SidePanel` (`AttributeGrid.cs:81-85`, `PlaceSide()`). Интерфейс: `IAttributeSidePanel { AppliesTo(object); Create(EditorContext) }` (`Views/Attributes/AttributeModel.cs:60-64`). Панель живёт только во вкладке «Карточка» операции, справа от разделов.
- Устройство: `Border` ширина 340, `BorderThickness 1`, `CornerRadius 12` (стр. 59-60), фон `Zs.Panel`, рамка `Zs.Border`, имя `Эскиз операции`; заголовок «Эскиз операции» + «КЭ · {номер}»; лист светлый (`Brushes.White`, радиус 4); кнопки с `Hint.Key`/AutomationId: `operation.sketch.prev`, `.next`, `.add`, `.open` («Открыть» → `EditorTabSelector.SelectInMainWindow("Эскизы")`, константа `SketchesTabTitle`), `.kompas`; счётчик `operation.sketch.counter` (только AutomationId). Пусто: «Эскиза нет» + «Добавить эскиз», «Из КОМПАС». Данные — `SketchesViewModel` (`Views/Sketches`, команды `AddFileCommand`, `AddKompasCommand`, `Preview`, `KompasToolTip`).
- Тесты: `SketchesUiTests.cs:~300-345` (`grid.SidePanel` — `OperationSketchPanel`, ключи кнопок `["operation.sketch.add","operation.sketch.kompas"]` в пустом виде и `["prev","next","add","open"]` в заполненном).

**Правая панель главного окна (сейчас — только «Предпросмотр» карт)**
- Состояние: `AppSettings.Layout.RightPanelVisible` (по умолчанию `false`, `src/ZiTech.Storage/AppSettings.cs:105-108`), ширина `RightPanelWidth=380`; `MainViewModel.RightPanelVisible` (`ViewModels/MainViewModel.cs:57-60`) → `IShell.RightPanelVisible`.
- Включается: (а) тумблер в строке состояния `status.rightPanel` (`MainWindow.xaml:126`, `ToggleButton x:Name="RightToggle"`, видим, если есть правые панели: `MainWindow.xaml.cs:76`); (б) кнопка ленты «Правая панель» `view.rightPanel` (вкладка «Сервис», группа «Вид», `Shell/BuiltIn/ViewRibbon.cs:20-26`, Order 21, тумблер); (в) F5 «Предпросмотр» (`documents.preview`, `KeyOnly`) — выбирает вкладку редактора «Предпросмотр карт», а если окна нет — включает правую панель (`DocumentsController.ShowPreview`, `Views/Documents/DocumentsController.cs:~104-112`). Тултип кнопки: «Предпросмотр карт справа от редактора».
- Что в ней: `IRightPanelProvider` (`Shell/Providers.cs:62`); зарегистрирован один — `PreviewPanelProvider` (`Id documents.preview`, Title «Предпросмотр», Order 10; `Views/Documents/PreviewView.cs:184-195`; `DocumentsUiModule.cs:16`) → `PreviewView` + `PreviewViewModel` (регистрируется в `PreviewHub`). Другой документации в панели нет.
- Устройство вкладок: `DocumentView.BuildPanel(providers, collapse)` (`DocumentView.cs:~172-197`) — `TabControl` со стилем `ZsPanelTabs` (даже при одном провайдере есть полоса из одной вкладки «Предпросмотр») + кнопка `ZsIconButton` «Свернуть» (`Hint panel.collapse`, `AutomationProperties.Name "Свернуть панель"`) в правом верхнем углу. Хост панели: `Area(null, 4, "Zs.Panel", Thickness(1,0,0,0), Thickness(10))` (`DocumentView.cs:114`, без скругления); сплиттер `_rightSplitter` (колонка 3); ширина — `Math.Max(120, RightPanelWidth)`, пишется при `DragCompleted`. Новый провайдер вкладки панели — `services.AddSingleton<IRightPanelProvider, …>()`; `Create(PanelContext)` получает `Document`, `Shell`, `setTitle`.
- Предпросмотр строится в двух местах: правая панель (`PreviewPanelProvider`, лениво) и вкладка `documents.preview.tab` (`PreviewTabProvider`); `PreviewHub.For(doc)` берёт последний зарегистрированный.

---

## 4. Оснащение (tooling)

**Модель** (`src/ZiTech.Core/Model/Resources.cs`)
- `Tooling` (стр. 51-63): `Id, Kind (ToolingKind), Name, Designation, Standard, Quantity=1, Unit (ЕН, double?), ConsumptionRate (double?), ConsumptionUnit`.
- `ToolingKind` (стр. 32-47) — 8 значений в порядке enum: `Fixture` (ПР, «Приспособление»), `CuttingTool` (РИ, «Режущий инструмент»), `AuxTool` (ВИ, «Вспомогательный инструмент»), `MeasuringTool` (СИ, «Средство измерения»), `Special` (СП, «Специальный инструмент»), `Locksmith` (СЛ, «Слесарный инструмент»), `Material` (ВМ, «Материал»), `Coolant` (СОЖ, «СОЖ»). Подписи и коды — `ToolingKinds.Code/Title/IsMaterial` (`src/ZiTech.Core/Ops/ProcessObjects.cs:14-43`; `Code` для `Coolant` — ветка `_ => "СОЖ"`). Расшифровок «при наведении» для кодов в UI сейчас нет, кроме `ToolTip = line.KindTitle` на значке вида в таблице оснастки операции (`AttributeGrid.cs:448`).
- Каталог по виду: `FieldKeys.ToolingCatalog(kind)` (`ZiTech.Catalogs/Suggest/FieldKeys.cs:151-159`: Fixture→Fixture, AuxTool→AuxTool, MeasuringTool→MeasuringTool, Material→Material, Coolant→Coolant, остальные (CuttingTool, Special, Locksmith) → `CuttingTool`); для выбора из справочника отдельная карта `ResourceCatalogPicker.cs:94-99` (Fixture, CuttingTool, AuxTool, MeasuringTool, Material, Coolant; Special/Locksmith — в ветке по умолчанию).

**Оснастка операции** — таблица в карточке: `OperationAttributeSource.ToolingGroup` (`Views/Attributes/AttributeSources.cs:~318-356`)
- Раздел «Оснастка» (`Key="tooling"`, `Table` — `AttributeTableRow`-ы, `Actions=[add]`); строка таблицы (`TableRow`, стр. ~362-372): значок вида = **TextBlock-код** (`KindGlyph = ToolingKinds.Code`, ПР/РИ/…, `KindTitle` — всплывающая подсказка и `AutomationProperties.Name`), ячейки: «Наименование» (`tooling.name`, с каталогом), «Обозначение» (`tooling.designation`, с каталогом), «Кол.» (`tooling.quantity`, обязательное), кнопка «✕» (`operation.tooling.remove`). Вид в таблице **не редактируется** (ни поля, ни выпадающего списка). Рисует `AttributeGrid.BuildTable` (`AttributeGrid.cs:416-490`): колонки `44 | 2* (MinWidth 120) | 1* | 72 | 40`.
- Пустая операция: добавляется одна пустая строка-«заготовка» `Pending(op.Tooling, new Tooling{Kind=Fixture})` (стр. ~335) — первая правка поля добавляет её в список через `PendingResources` (`PendingResources.Register/Execute`, один шаг отмены).
- «+ Добавить ▾» (`GroupAction("operation.tooling.add", "Добавить", …, Menu)`, стр. ~345-352): пункты меню — «Приспособление» (`Fixture`), «Инструмент» (`CuttingTool`), «Материал» (`Material`), «Из ТП ▸» (подменю: оснастка других операций, `DistinctBy(label)`, `ResourceOps.Copy`; пусто → «В ТП пока нечего взять»). Пункты — `GroupAction` с ключами `operation.tooling.add.item` и `operation.tooling.add.process`; в UI это `System.Windows.Controls.MenuItem` (`AttributeGrid.MenuItemOf`, стр. 623-634) — **`Hint.Key` на пунктах не ставится** (ставится только на кнопку-владельца `operation.tooling.add`, `ActionButton` стр. 606). Подсказки `operation.tooling.add`/`.remove` есть в `hints.ru.json:142-143`; `operation.tooling.add.item/.process` в json нет. Меню — `ContextMenu` кнопки (`Placement=Bottom`), создаётся при каждом клике (стр. 608-618). Добавление новой строки **не выбирает её и не фокусирует** (`Run(doc, () => ResourceOps.Add(...))` — просто команда).
- Кнопка ленты «Оснастка» (`process.addTooling`, `ProcessRibbonContributor.cs:103`, группа «Ресурс», `Large=false`): `AddResource(op => op.Tooling, () => new Tooling{Kind=CuttingTool})` — добавляет в операцию и **выбирает новый объект** (`doc.SelectedObject = item`, стр. ~76) → открывается его «Карточка» (`ToolingAttributeSource`).

**Оснащение перехода** — два места:
1. Вкладка «Оснащение» (`step.tooling`) — `ResourceListView` (`Views/Editors/ResourceListView.xaml`) + `ResourceListViewModel.ForTooling(...)` (`Views/Editors/ResourceCards.cs:~114`): панель кнопок `resources.add` («Добавить ▾» — `AddMenu()` стр. ~160-180: «Приспособление», «Инструмент», «Материал», «Объекты из ТП ▸»), `resources.remove|up|down|fill`, список карточек (`ListBox` `Cards`/`Selected`; карточка `ToolingCardViewModel`: `AttributeRows.ToolingTitle`, `Name — Designation`); F2 → `PickCommand`. Добавление выделяет новую карточку в списке (`Add<T>`: `Selected = Cards.FirstOrDefault(...)`), но **не открывает форму**; выбор карточки не меняет `doc.SelectedObject`. `MouseDoubleClick` в `ResourceListView` нет.
2. Вкладка «Карточка» перехода (`StepAttributeSource`, `AttributeSources.cs:~395-410`): «Переход» (`step.number`) + `AttributeRows.ResourceGroups(doc, [], [], step.Tooling)` → по группе на каждую оснастку: `AttributeRows.ToolingGroup(doc, t, Numbered(...))` (стр. 109-132): заголовок «Оснастка N: Инструмент/Приспособление/Материал…» (`ToolingTitle`: Fixture→Приспособление, Material→Материал, Coolant→«Материал (СОЖ)», прочие→Инструмент). Строки: `tooling.kind` («Вид оснастки», обычное текстовое поле: `Get = ToolingKinds.Code`, `Set = SetKind` — принимает **код (РИ…) или название**, регистр не важен; у материала допустимы только ВМ/СОЖ/Материал, у инструмента — шесть остальных, стр. 134-148), `tooling.name`, затем материал: `tooling.standard`, `tooling.unit`, `tooling.consumptionRate`, `tooling.consumptionUnit`; иначе `tooling.designation`, `tooling.standard`, `tooling.quantity`. `tooling.kind` имеет подсказку (`hints.ru.json:108`: «приспособление, режущий инструмент, измерительный инструмент или другое»), `Autocomplete.Field = "tooling.kind"` ставится как у всех строк, но спец-подсказок значений для этого ключа нет. Кнопки «+ Добавить» в карточке перехода нет — добавление только на вкладке «Оснащение» или (для операции) в таблице.

**«Карточка оснащения» и переход в неё**
- Отдельный узел: в дереве (`Views/Navigator/NavigatorTree.cs:126-150`) оснастка операции лежит в свёрнутой по умолчанию группе «**Ресурсы · N**» (`NavItemKind.Group`, `ResourcesKey(op)="resources:"+op.Id`, `ExpandedByDefault=false`) вместе с `Equipment` и `Worker`; оснастка перехода — прямые дочерние узлы перехода (`NavItemKind.Tooling`). Выбор такого узла: `ProcessNavigator.OnTreeSelectionChanged` (стр. ~395) → `doc.SelectedObject = tooling` → вкладки Tooling: «Карточка» (`ToolingAttributeSource` → `AttributeRows.ToolingGroup`, т. е. те же строки, что выше), «Текст технологии», «Предпросмотр карт».
- Другие входы: кнопка ленты `process.addTooling` (выбирает нового); `WorkflowNavigator.Resolve` умеет найти `Tooling` по Id (в т. ч. у перехода).
- Двойной щелчок: в приложении `MouseDoubleClick` есть только у окна подбора (`CatalogPickerWindow`), `CheckPanel` (`Views/Check/CheckPanel.cs:40`), `GlobalSearchBox`, `SearchWindow`, `ParametersView`, `SymbolTableWindow`, `TemplatePickerWindow`. На строках таблицы оснастки (`BuildTable`), на карточках `ResourceListView` и на узлах дерева двойного щелчка **нет** — ничего не происходит (в дереве у `PreviewMouseLeftButtonDown` только запоминание точки для drag-n-drop, `ProcessNavigator.cs:222`).

---

## 5. Лента

- `RibbonTabs` (`App/Shell/Ribbon.cs:42-60`): `File="Файл"`, `Process="Техпроцесс"`, `Cards="Карты"`, `Kompas="КОМПАС"`, `Service="Сервис"`; `Order = [File, Process, Cards, Kompas, Service]` (стр. 50); контекстные: `ContextOperation/ContextStep/ContextResource/ContextMaterial` (`"context.*"`). Сборка: `RibbonModel` (Ribbon.cs ~150-235: группы по наименьшему `Order`, «Файл» первой; контекстные по `RibbonContextTab.Order`).
- **Вкладка «Карты»** — **все** обычные кнопки: единственная группа «Карты» в `DocumentsRibbon` (`Views/Documents/DocumentsController.cs:63-110`):
  - `documents.generate` «Сформировать» (Order 0, иконка `DocumentPdf24`, `Gesture Ctrl+P`, меню ▾: `documents.generate.xlsx` «XLSX (Excel)», `documents.generate.both` «PDF и XLSX»);
  - `documents.preview` «Предпросмотр» (Order 1, `Eye24`, `Gesture F5`, **`KeyOnly=true`** — кнопки нет);
  - `documents.generate.pdf` «Сформировать карты (PDF)» — `QuickAccess=20` (только в панели быстрого доступа; через локальную `Item(...)`, стр. 71-72);
  - (в тестах `RibbonLayoutTests` стр. 116 есть ещё тестовая «Предпросмотр» в группе «Карты» для проверки дублей). Вкладка «Карты» без `documents.generate` останется пустой (кроме меню).
  Хинты: `ribbon.documents.generate`, `.generate.pdf`, `.generate.xlsx`, `.generate.both` (`hints.ru.json:37-40`); `ribbon.documents.preview` нет (KeyOnly). Вкладка: `ribbon.tab.cards` (стр. 61).
- **Вкладка «Техпроцесс»** (`RibbonTabs.Process`): группы / кнопки (Id → подпись → Order → Large):
  - «Добавить» (`ProcessRibbonContributor.cs:~82-95`): `process.addOperation` «Операция» (0, крупная, `DynamicMenu=AddOperationMenu`: пункты `process.addSuggested` «{название} — обычно после «{текущая}»» и `process.addBlankOperation` «Новая операция»), `process.addStep` «Переход» (1, крупная), `process.addComment` «Комментарий» (2, мелкая), `process.addInstruction` «Тех. инструкция» (3, мелкая);
  - «Ресурс»: `process.addEquipment` «Оборудование» (10), `process.addWorker` «Исполнитель» (11), `process.addTooling` «Оснастка» (12), все `Large=false`;
  - «Порядок»: `process.up` «Выше» (20), `process.down` «Ниже» (21), `process.insertAbove` «Вставить перед» (22), `process.renumber` «Перенумеровать» (23), мелкие;
  - «Буфер»: `process.paste` «Вставить» (30, крупная), `process.cut` «Вырезать» (31), `process.copy` «Копировать» (32), `process.delete` «Удалить» (33), остальные мелкие;
  - «Расчёт» (`Views/Calc/CalcRibbon.cs:19-25`): `calc.blank` «Заготовка» (иконка `Cube24`), `process.recalcAll` «Пересчитать всё» (`ArrowSync24`);
  - «Поиск» (`Views/Search/SearchController.cs:47-52`): `search.find` «Найти» (Ctrl+F), `search.replace` «Заменить» (Ctrl+H).
- Вкладка «Файл» (`Shell/BuiltIn/FileRibbon.cs`): группа «Документ» — `file.new` (QA 0, Ctrl+N), `file.open` (QA 1, Ctrl+O), `file.save` (QA 2, Ctrl+S), `file.saveAs` (Ctrl+Shift+S, Order 0), `file.recent` «Последние» (1); «Правка» — `edit.undo` (QA 10), `edit.redo` (QA 11); «Программа» — `file.exit` «Выход» (20). «КОМПАС»: `kompas.connect` (группа «Связь»), `kompas.takeActive`/`kompas.takeFile` («Данные»), `kompas.open` («Файл»), `kompas.notFound` (если КОМПАС нет) — `Views/Kompas/KompasController.cs:102-129`. «Сервис»: `service.numbering` «Автонумерация» (группа «Программа», Order 1), `service.theme` «Тема» (+ меню `service.theme.dark|light`, Order 3), группа «Вид» — `view.workflowGuide` (20), `view.rightPanel` (21), `view.bottomPanel` (22) (`Shell/BuiltIn/ViewRibbon.cs`), «Справка» — `help.manual` (40), `help.about` (41) (`Views/Help/HelpModule.cs:70-85`). Контекстные: `context.step.calcMode`, `context.step.templates`, `context.step.symbols` (меню из 8 пунктов `ribbon.insert.*`), `context.resource.owner`, `context.material.source`.
- Панель быстрого доступа (6 команд): `file.new, file.open, file.save, edit.undo, edit.redo, documents.generate.pdf` (порядок QuickAccess 0,1,2,10,11,20).
- `tests/ZiTech.App.Tests/Shell/RibbonLayoutTests.cs` (351 стр.): `Tabs_are_file_process_cards_kompas_service_and_quick_access_has_six_commands` (стр. 63-71: `Assert.Equal(["Файл","Техпроцесс","Карты","КОМПАС","Сервис"], RibbonTabs.Order)` и список QA из шести Id; контекстные `["Переход","Ресурс","Материал"]`); `No_command_is_shown_twice_...` (стр. 121); `Duplicate_check_catches_...` (стр. 130); `Every_old_button_has_a_new_place_or_is_retired_as_a_duplicate` (стр. 193-225: таблица `Moved` — старые Id → новые, проверки вкладок/групп конкретных кнопок: `search.find` на `Process`, `calc.blank`/`process.recalcAll` в `(Process,"Расчёт")`, `help.about` на `Service`, `documents.generate` меню `["documents.generate.xlsx","documents.generate.both"]`, группа «Вид» сервиса — `ribbon.view.*`); `Quick_access_bar_sits_in_the_title_bar...` (стр. 273); `View_toggles_switch_...` (стр. 325). Там же `Compose()` (стр. ~40-60) собирает вкладки из контрибьюторов и заголовки вкладок редактора; «Карты» упомянуты на стр. 64, 67, 116. Другие тесты ленты: `RibbonCommandsTests.cs`, `RibbonAndProvidersTests.cs`, `RibbonFitTests.cs`, `RibbonHintTests.cs`, `Hints/HintCoverageTests.cs`.
- `hints.ru.json` `ribbon.*`: `ribbon.tab.file|process|cards|kompas|service|context`, `ribbon.more`, `ribbon.tab`, кнопки по Id (`ribbon.file.*`, `ribbon.edit.*`, `ribbon.search.*`, `ribbon.process.*` (в т. ч. `addSuggested`, `addBlankOperation`, `recalcAll`), `ribbon.calc.blank`, `ribbon.documents.generate[.pdf|.xlsx|.both]`, `ribbon.kompas.*`, `ribbon.service.*`, `ribbon.help.*`, `ribbon.view.*`, `ribbon.insert.*`, `ribbon.context.*`). Подсказка кнопки = `HintKey` = `ribbon.{Id}` (`Ribbon.cs:73-82`).
- `docs/ui-mapping.md` (72 стр.): стр. 27 — «Лента из пяти вкладок: Файл, Техпроцесс, Карты («Сформировать» Ctrl+P), КОМПАС, Сервис (вид, справка «О программе»/«Руководство»); панель быстрого доступа в заголовке окна»; стр. 19 — «Правая панель «Предпросмотр карт» (`documents.preview`)… F5 открывает вкладку «Предпросмотр карт»»; стр. 13 — устаревшее описание вкладок редактора («Информация…», «Текст перехода», «Оснащение», «Режимы», «Параметры»). Ещё упоминания вкладок ленты — `AGENTS.md` («Лента — 5 вкладок»), `docs/adr/0020-quick-access-bar-and-five-ribbon-tabs.md`, `0017`, `0024` (Комплект карт — значок боковой панели).

---

## 6. Рамки и скругления больших блоков

Токены: `Zs.RadiusControl`=8 (`Theme.RadiusControl`), `Zs.RadiusPanel`=16 (`Theme.RadiusPanel`), `Zs.RadiusGroup`=12 (`Effects.xaml:17`); WPF-UI: `ControlCornerRadius`=8, `OverlayCornerRadius`/`DialogOverlayCornerRadius`=16 (`Theme.cs:191-193`).

Стили (`App/UI/Effects/Effects.xaml`):
| стр. | Стиль | CornerRadius | BorderThickness | Фон / рамка |
|---|---|---|---|---|
| 22 | `ZsPanel` (Border) | `Zs.RadiusPanel` 16 | 0 | `Zs.Panel` / `Zs.Border` |
| 31 | `ZsGroup` | `Zs.RadiusGroup` 12 | 1 | прозрачный / `Zs.Border`, Padding 10,8 |
| 42 | `ZsCard` (на `ZsGroup`) | 12 (наследует) | 1 | `Zs.Panel`, Padding 16,12, Margin 0,0,0,12 |
| 188 | `ZsSegmentBar` | пилюля (`Pill.IsPill`, h/2) | 1 | `Zs.Input` / `Zs.Border`, Padding 3 |
| 415 | `StatusPanel` (на `ZsPanel`) | 16 | 0 | |
| 441 | `StatusTag` | пилюля | 1 | |

Использование (файл:строка, элемент, CornerRadius, BorderThickness):
| Место | Элемент | CornerRadius | BorderThickness |
|---|---|---|---|
| `Views/Attributes/AttributeGrid.cs:355-361` | карточка раздела (общая «рамка раздела») | 12 | 1 (`Zs.Panel`/`Zs.Border`) |
| `AttributeGrid.cs:331` | заголовок раздела (кнопка) | 11,11,0,0 | — |
| `AttributeGrid.cs:296` | граница под заголовком раскрытого раздела | — | 0,0,0,1 (или 0) |
| `AttributeGrid.cs:489` | таблица оснастки | 8 | 1; разделители строк 443: 0,1,0,0 |
| `AttributeGrid.cs:601` | кнопка раздела «+ Добавить» | 14 (пилюля) | — |
| `Views/Sketches/OperationSketchPanel.cs:59-60` | панель «Эскиз операции» | 12 | 1; заголовок 76: 0,0,0,1; лист 83: радиус 4, рамка 1 |
| `Views/Technology/TechnologyText.cs:107-109` | карточка «Текст технологии» | `Theme.RadiusPanel` 16 | 1 |
| `Views/Document/DocumentView.cs:156` (`Area`) | навигатор (стр. 70), редактор (стр. 98), правая панель (стр. 114) | нет | навигатор 0,0,1,0; редактор 0; правая панель 1,0,0,0 |
| `DocumentView.cs:129` | нижняя панель | нет | 0,1,0,0 (фон `Zs.Panel`) |
| `DocumentView.cs:219` | плашка «Только чтение» | нет | 0,0,0,1 |
| `Views/Workflow/WorkflowBar.cs:53,74,99,237` | подсказочный маршрут: полоса / подпись / кнопка «Дальше» / кнопка | нет / нет / 6 / 6 | 0,1,0,0 / 0,0,1,0 / 1 / 1 |
| `MainWindow.xaml:102,105,115` | боковая панель / область содержимого / строка состояния | нет | 0,1,1,0 / 0,1,0,0 / 0,1,0,0 |
| `MainWindow.xaml:32` | «логотип» в заголовке | 4 | — |
| `Views/Home/HomeView.xaml:15,63` | карточки «Последние ТП» / «папки» | 16 (ZsPanel) | 0; Padding 24,20 / 20,20 |
| `Views/Catalogs/CatalogsView.xaml:19,63,126` | три панели справочников | 16 (ZsPanel) | 0; Padding 10 / 10 / 14,12 |
| `Views/Settings/SettingsView.xaml:13,45,58,76` | четыре карточки настроек | 12 (ZsCard) | 1 |
| `Views/Documents/CardsPage.xaml:61,85,107,133`; `ApprovalPage.xaml:24,31` | карточки «Комплект карт», «Лист согласования» | 12 (ZsCard) | 1 |
| `Views/Calc/ModesView.xaml:13,64,100` | карточки «Режимы» | 12 (ZsCard) | 1 |
| `Views/SourceData/SourceDataView.xaml:83` / `:192` | «Материалы и заготовка» / «ДСЕ» | 16 (ZsPanel) / 12 (ZsCard) | 0 / 1 |
| `Views/SourceData/AttachmentsView.xaml:38`; `Dialogs/SymbolTableWindow.xaml:68`; `InlineObjectWindow.xaml:385` | ZsGroup | 12 | 1 |
| `Shell/BuiltIn/ProcessInfoView.xaml:6` | (вкладка снята) ZsPanel | 16 | 0 |
| `Views/Editors/ResourceListView.xaml:61` | карточка ресурса в списке | `Zs.RadiusControl` 8 | 1 |
| `Views/StepText/RichTextEditor.xaml:63` | поле текста перехода | — | 1 (`Zs.Border`) |
| `UI/Ribbon/RibbonBar.cs:142` | ярлык контекстной вкладки | 6,6,0,0 | — |
| `UI/Shell.xaml:130` | `ZsDocTab` (вкладка документа) | 8,8,0,0 | — |
| `UI/Shell.xaml:92` | `ZsTile` | `Zs.RadiusGroup` 12 | — |
| `UI/Shell.xaml:171,203` и `Effects.xaml:112,192,417,445` | `ZsPanelTab(s)`/`ZsSegment(Bar)`/кнопки | пилюля (`Pill.IsPill`) | — |
| `UI/Autocomplete/SuggestionList.cs:33`; `Views/GlobalSearch/GlobalSearchBox.cs:57` | списки подсказок/поиска | 6 / 8 | 1 |
| `UI/Hints/Hint.xaml:17` | всплывающая подсказка | 8 | по шаблону |
`ZsInput` (`Effects.xaml:201`, шаблон 229): рамка по шаблону, `CornerRadius="{StaticResource Zs.RadiusControl}"` (8).
Фоны больших блоков: окно/редактор/боковая панель `Zs.Window`; навигатор, правая и нижняя панели, карточки `Zs.Panel`. Тест на цвета — `ThemeTests.Sources_take_colors_only_through_dynamic_resources`.

---

## 7. Хвосты

**G01 «обязательно»**
- Марка материала: в разделе «Исходные данные» / узле «Материал» (`Views/SourceData/SourceDataAttributes.cs`, `SourceRows.MaterialGroup`, строка `Text(FieldKeys.MaterialGrade, "Марка", …)`) локальная функция `Text(...)` собирает `new AttributeRow(...)` **без** `Required` (свойство `AttributeRow.Required { init; }` по умолчанию false) → пометки нет. Единственное место, где у материала `Required=true` — раздел «Начните с детали» нового ТП: `ProcessAttributeSource.StartGroup` (`AttributeSources.cs:224`, строка «Материал» = `FieldKeys.MaterialGrade`). Подсказочный маршрут при этом считает пустую марку незаполненной (`WorkflowGuide.Blank`, `Core/Workflow/WorkflowGuide.cs:116`: «У материала не указана марка», цель `(row.Id, "attributes", "material.grade")`).
- Текст перехода: поле — `RichTextEditor` (`Views/StepText/RichTextEditor.xaml:63`, `Box`) во вкладке «Текст перехода» (`NodeTextView`), а не строка `AttributeRow`; `Required.SetIsRequired` там не вызывается (поиск `Required` в `Views/StepText` пуст). `Required` поддерживает только `TextBox`/`ComboBox` (`UI/Controls/Required.cs:44-60`); `Box` — `RichTextBox`-подобный контрол, не `TextBox`. Правило проверки: `ProcessValidator` — «пустой текст» (`st.Text.IsEmpty`, `Core/Validation/ProcessValidator.cs:44-46`, Warning).
- Где ещё `required: true`: обозначение/наименование изделия и обозначение ТД (`AttributeSources.cs:192-197`), «Операция» (266), «Профессия» (95), `worker.kpc` (100), `tooling.quantity` (129, 371), станок `required` (EquipmentGroup; значение `ProcessValidator.NeedsEquipment(op)`).

**G02 кнопка «Дальше» на шаге «Переходы»**
- Кнопка: `WorkflowBar.cs:92-101` (`Hint.Key="workflow.next"`, AutomationId `workflow.next`, Name «Дальше»), обработчик `Next()` (стр. 141-148): `Refresh()`, берёт текущий (первый неготовый) шаг `State.Steps[State.Current]` (если все готовы — последний, «Карты») и вызывает `WorkflowNavigator.Navigate(doc, step.Target)`. Ничего не добавляет.
- Шаг «Переходы» (`WorkflowGuide.Steps`, стр. 175-190): нет переходов у операции → цель `(op.Id, "attributes", null)` («Добавьте переходы в {операция}»), т. е. выбрать операцию и открыть «Карточку»; пустой текст перехода → цель `(step.Id, "step.text", null)`; всё заполнено → `(null,null,null)`. `Navigate` (`WorkflowNavigator.cs:47-52`): выбирает объект, выбирает вкладку по Id через `EditorTabSelector`, `FocusLater(FieldKey, 10)`; `TryFocus` ищет поле по ключу, иначе первое пустое обязательное поле `AttributeGrid`; если ключ `null` и такого нет — фокус не ставится (`return key is null`). Для текста перехода фокуса нет (редактор не `AttributeGrid`).
- Шаги маршрута: `WorkflowStepKind {Part, Blank, Route, Operation, Steps, Modes, Norm, Cards}`; ключи кнопок `workflow.step.part|blank|route|operation|steps|modes|norm|cards`, `workflow.close`; `AppSettings.ShowWorkflowGuide` (стр. 49, true); `Шаг Route` с пустым ТП ведёт на `AddOperationButton="navigator.empty.addOperation"`.

**G03 меню «+ Добавить ▾» оснастки без Hint.Key** — см. п. 4: `AttributeGrid.MenuItemOf` (`AttributeGrid.cs:623-634`) создаёт `MenuItem{Header=Label}` и привязывает `Command`; `Hint.SetKey` вызывается только в `ActionButton` (606) для самой кнопки. Подсказки значений у пунктов нет, `Hint` по смыслу рассчитан на `FrameworkElement`-ы; `MenuItem` тоже `FrameworkElement`, но механизм (`UI/Hints/Hint.cs`) цепляет всплывающую подсказку к кнопкам/полям; тест полноты `HintCoverageTests` пункты меню не обходит. Пункты `GroupAction` имеют ключи `operation.tooling.add.item`/`.process`, которых нет в `hints.ru.json`.

**G04 `AttributeGrid.UpdateGroups` и «обязательно» у станка**
- `AttributeGrid.UpdateGroups` (`AttributeGrid.cs:147-157`): если число групп изменилось — `SetGroups`; иначе только `_cards[i].Group = groups[i]; UpdateHeader(...)` (галочка ✓, сводка, имя автоматизации). `RowView.Row` и `Required.IsRequired` полей **не обновляются** — `Required.SetIsRequired(box, row.Required)` вызывается один раз в `BuildField` (стр. 510).
- Вызов: `AttributesViewModel.OnChanged` (`AttributesTab.cs:~108-123`): строит группы заново, сравнивает «структуру» (`Structure(groups)`: заголовки, ключи строк, Id ресурсов); совпала → `Grid.Refresh(); Grid.UpdateGroups(groups)`. Переименование операции структуру не меняет → `UpdateGroups`, поле «Наименование» станка остаётся с прежним `Required`.
- Источник флага: `OperationAttributeSource.EquipmentGroups` (`AttributeSources.cs:~279-295`): `required = ProcessValidator.NeedsEquipment(op)` (`Core/Validation/ProcessValidator.cs:79-84`: false, если имя операции начинается с «Контрол» или «Слесарн», регистронезависимо) → `AttributeRows.EquipmentGroup(doc, e, title, required)` → `Text(..., FieldKeys.EquipmentName, "Наименование", …, true, required)` (`AttributeSources.cs:67`).

---

## 8. Скилл `zi-technologist` и `tools/ZitAgent`

Коммиты: `4fe5fd5` (скилл + помощник, 2026-11-04), `d3f52f2` (эскизы и чертежи). Файлы:
- `.claude/skills/zi-technologist/SKILL.md` (76 строк): frontmatter `name: zi-technologist`, `description` (разработка/проверка ТП, .zit, коды из справочников). Разделы: «ZI-технолог: техпроцесс агентом» (путь по умолчанию — файлом: JSON → `zitagent pack` → `.zit` → проверка; UI Automation только по просьбе), «Файлы скилла» (`format.md`, `example-process.json`, `${CLAUDE_SKILL_DIR}`), «Помощник zitagent» (пример команд, примечания: PowerShell 5.1 → `[Console]::OutputEncoding=UTF8`; `find` — одно слово/начало слова; коды возврата `check/pack` 0 — ошибок нет, 1 — ошибки/JSON не читается, `find` 1 — не найдено; `Fixture` в стандартных справочниках пуст, «пруток» = `find Blank Круг`), «Порядок работы» (чек-лист из 6 пунктов; порядок как у «Подсказочного маршрута»), «Правила» (коды только из `find`; не выдумывать; маршрут согласовать до сборки; режимы + `--recalc`; эскизы/чертежи только при наличии файлов; подписи — технолог; не перезаписывать существующий .zit), «Открыть результат в программе» (запуск exe, `--settings`, AutomationId = ключ подсказки).
- `.claude/skills/zi-technologist/format.md` (145 строк): оглавление; корень (обёртка `{"format":"zit","version":1,"process":{…}}` или сам `process`; camelCase; `id`, `cards`, `approvals` не писать); шапка `info` и `source` (`materials[]`, `shape`: `none|round|hexagon|sheet|forging|casting|square|strip|pipe`, `part.mass`); узлы (`$type`: `operation|step|comment|instruction`); ресурсы (`equipment`, `workers`, `tooling` — `kind`: `fixture|cuttingTool|auxTool|measuringTool|special|locksmith|material|coolant`); сегменты текста (таблица: `run`, `dimension`, `roughness`, `thread`, `angle`, `formTolerance`, `quantity`); режимы (`mode.kind` + `values`) и нормы (`norm.tv|tpz|batchSize|tshtManual`); эскизы/чертежи/3D (ссылка в JSON `sketches[]`, `source.drawings[]`, `source.models[]`, файл дописывается в zip скриптом на Python); «Чего не делать».
- `.claude/skills/zi-technologist/example-process.json` (69 строк): втулка АБВГ.715311.002, 3 операции (005 «Отрезная» код 4280, 010 «Токарная» код 4110, третья), материал Круг Сталь 45 ГОСТ 1050-2013, `shape: round`, `blankSize: "Ø55×85"`.
- `tools/ZitAgent/Program.cs` (167 строк, top-level, net8.0, `AssemblyName=zitagent`, ссылки на Core/Storage/Catalogs; в `ZiTech.sln`): команды `pack <тп.json> <out.zit> [--recalc] [--renumber]` (читает JSON, добавляет комплект карт `CardSet.CreateDefault()` и `ApprovalSheet.CreateDefault()`, `NumberingOps.Renumber`, `CalcOps.RecalculateAll` с выводом «паспорт станка», `ZitFile.Save(out, p, new ZitAssets())`, затем `Report`), `check <файл.zit|тп.json>` (`ProcessValidator.Validate` + `WorkflowGuide.Evaluate`, вывод «Проверка ТП: N», «Подсказочный маршрут», «Сейчас: …»; код 1 при `IssueSeverity.Error`), `unpack <файл.zit>` (stdout: `process.json`), `find <вид> <текст> [--limit N]` (`EmbeddedStandardCatalog.Search(CatalogKind, text, limit)`; вывод: код, название, `| поле=значение; …`), `modes` (`ModeKinds.All`, параметры). Без аргументов — `Usage()`, код 2. Сборка: `dotnet build tools/ZitAgent` → `tools/ZitAgent/bin/Debug/net8.0/zitagent.exe`.
- Подключение: `AGENTS.md` «Где что» последняя строка про скилл; запись в `.autopilot/PROGRESS.md`.

---

## 9. Стандартные справочники (`src/ZiTech.Catalogs/StandardData/*.json`, EmbeddedResource)

Формат: `{ "kind": "<CatalogKind>", "source": "...", "groups": [ { title, items/… } ] }`. Записей (по группам, сумма):
| Файл | Записей | Группы (число) | `source` (кратко) |
|---|---|---|---|
| `Operation.json` | 176 | Заготовительные 18, Токарные 10, Сверлильные и расточные 13, Фрезерные 12, Шлифовальные и отделочные 16, Зубо- и резьбообрабатывающие 13, Строгальные/долбёжные/протяжные 7, Электрофизические 2, Слесарные и сборочные 11, Термические 10, Сварочные 6, Покрытия 16, Контроль 14, Перемещение 8, Маркировка… (16 групп) | КТО 1 85 151; «Кодирование технологической информации» (НГУ, 2003); приложение Д2 «Коды операций» (studref.com); профессии — ОК 016-94 |
| `Profession.json` | 95 | Станочники 23, Наладчики 8, Слесари и сборщики 11, Сварка и резка 9, Термообработка 6, Покрытия и окраска 8, Контроль 10, Заготовка и обработка давлением 8, Мойка/очистка/упаковка/склад 12 | ОК 016-94 (профессии рабочих); разряды — типичный диапазон по ЕТКС, ориентир |
| `Equipment.json` | 101 | Токарные 20, Сверлильные и расточные 13, Шлифовальные и заточные 12, Зубо- и резьбообрабатывающие 6, Фрезерные 13, Строгальные/долбёжные/протяжные 6, Разрезные 3, ОЦ и ЧПУ (импорт) 15, Сварочные… (11 групп) | паспорта станков — stanki-katalog.ru; код — группа и тип ЭНИМС; импортные — открытые спецификации (verify) |
| `CuttingTool.json` | 66 | Резцы токарные 12, строгальные/долбёжные 2, Сверла/зенкеры/зенковки/развёртки 15, Резьбообразующий 4, Фрезы 17, Зуборезный и протяжной 5, Абразивный 5, Слесарный режущий 6 | ГОСТ на резцы (18871…18885-73), сверла, фрезы и др.; сверено с НСИ «ПОЛИНОМ:MDM» (АСКОН, 2026) |
| `MeasuringTool.json` | 48 | Штангенинструмент 10, Микрометрический 9, Индикаторные и нутромеры 8, Калибры 6, Меры/плиты/угольники/линейки 10, Прочие 5 | ГОСТ и ТУ; НСИ «ПОЛИНОМ:MDM» |
| `AuxTool.json` | 13 | Патроны и цанги 5, Оправки/втулки/центры 5, Тиски и столы 3 | ГОСТ; НСИ «ПОЛИНОМ:MDM» |
| `Coolant.json` | 12 | СОЖ и технологические жидкости 12 | ГОСТ 20799-88; сульфофрезол ГОСТ 122-94; сода ГОСТ 5100-85; эмульсолы по ТУ |
| `Material.json` | 32 | Стали 13, Чугуны 2, Алюминий 1, Медь 5, Титан 1, Пластмассы 10 | ГОСТ 380, 1050, 4543, 19281, 14959, 1435, 5950, 19265, 801, 5632, 1412, 7293, 478x…; плотность/HB — «Марочник сталей и сплавов» |
| `Blank.json` | 13 | Сортовой прокат 5, Калиброванный 1, Листовой 2, Трубы 2, Поковки и отливки 3 | ГОСТ 2590, 2879, 2591, 103, 7417, 19903, 19904, 8732, 8734; поковки 7505, 7829; отливки ГОСТ Р 53464 |
| `StepTemplate.json` | 115 | Установка и снятие 9, Токарная 18, Сверлильная и расточная 11, Фрезерная 9, Шлифовальная и отделочная 11, Зубо-/резьбообработка/строгание/протягивание 13, Слесарные и сборочные 17, Термические/сварочные… (9 групп) | ГОСТ 3.1702-79, 3.1703-79; приложение Д3 (studref.com) |
| `NextOperation.json` | 14 (правила «что дальше») | Типовые последовательности операций 14 | типовые маршруты обработки; коды — КТО |
Файла для приспособлений (`Fixture`) нет. Код: `Catalogs/Standard/` (`IStandardCatalog`, `EmbeddedStandardCatalog`, `CatalogText`), подсказки — `Catalogs/Suggest/` (`FieldKeys`, `NextOperationAdvisor`). Стандартные записи — отрицательные `long` Id, `IsStandard`.

---

## 10. Проверка и тесты

- Сборка: `dotnet build ZiTech.sln -c Debug`; проверка: `dotnet build ZiTech.sln -warnaserror:nullable && dotnet test ZiTech.sln`; один набор: `dotnet test ZiTech.sln --filter FullyQualifiedName~<часть>` (например `~Attributes`, `~Ribbon`, `~Hint`, `~Theme`, `~Workflow`, `~Sketches`).
- Запуск: `dotnet run --project src/ZiTech.App`; со своими настройками `--settings <путь>`; exe `src/ZiTech.App/bin/x64/Debug/net8.0-windows/ZI-technologist.exe --settings <путь> <файл.zit>`. Запущенное приложение блокирует `bin/`.
- UI-тесты: `tests/ZiTech.App.Tests`, фикстура `WpfFixture.cs`: `WpfCollection` (`[CollectionDefinition("WPF", DisableParallelization=true)]`, `ICollectionFixture<WpfApp>`) + `WpfApp` — одна STA-нить с `Dispatcher`, `new App{ShutdownMode=OnExplicitShutdown}`, `InitializeComponent()`, `Theme.Apply(app)`; код — через `WpfApp.Run(...)`, ожидание — `WpfApp.PumpUntil(cond, timeout)`. Каждый класс — `[Collection(WpfCollection.Name)]`.
- Как находят окна/контролы: `MainWindowLayoutTests.WithWindow(...)` создаёт `MainWindow` через DI (`App.ConfigureServices`), ждёт `Descendants(window).OfType<DocumentView>().Any()`; `Descendants(root)` — рекурсивный обход `VisualTreeHelper`; типы: `DocumentView.EditorTabs` (internal, `InternalsVisibleTo ZiTech.App.Tests`), `ProcessNavigator.Items()`, `AttributeGrid.Editor(key)/CatalogButton(key)/Editors/Groups/SidePanel`, `ProcessNavigator`, кнопки по `AutomationProperties.GetAutomationId` (AutomationId = `Hint.Key` — `UI/Hints/Hint.cs:82`). `Shell/AutomationTreeTests.cs` проверяет Name/AutomationId; полнота подсказок — `Hints/HintCoverageTests.cs`; цвета — `ThemeTests`; контраст иконок — `IconContrastTests`; лента — `Shell/RibbonLayoutTests`; эскизы — `SketchesUiTests`; маршрут — `Workflow/WorkflowBarTests.cs`; карточка операции — `Attributes/OperationCardTests.cs`, `AttributesTests.cs`.

---

## Имена, которые нельзя перепутать

- Вкладки редактора (Id → Title): `attributes` → «**Карточка**»; `step.text` → «Текст перехода»; `step.tooling` → «Оснащение»; `step.modes` → «Режимы»; `norm` → «**Нормирование**»; `step.sketches` и `operation.sketches` → «Эскизы» (обе); `source.data` → «Исходные данные»; `step.params` → «Параметры»; `technology.text` → «Текст технологии»; `documents.preview.tab` → «Предпросмотр карт» (вкладка редактора); `process.cards` → «Комплект карт»; правая панель `documents.preview` → «Предпросмотр» (не «Предпросмотр карт»).
- Погашенные Id: `process.info`, `operation.resources` (`RetiredTab`).
- Классы: `AttributesTabProvider`/`AttributesViewModel`/`AttributeGrid`/`AttributeGroup`/`AttributeRow`/`AttributeTableRow`/`GroupAction`/`IAttributeSource`/`IAttributeSidePanel`; `OperationSketchPanel` + `OperationSketchPanelProvider` (не `SketchesView`, это полная вкладка «Эскизы»); `ResourceListView`/`ResourceListViewModel`/`CardViewModel`/`ToolingCardViewModel`/`AddMenuEntry`; `PendingResources`; `StepToolingTabProvider`; `RichTextTabProvider` (реальный `step.text`) vs `NodeTextTabProvider` (простой, заменяется); `DocumentView` (`RebuildEditor`, `OrderFor`, `StepTabOrder`, `BuildPanel`, `ApplyPanels`, `Area`); `PanelTabStrip`; `EditorTabSelector`; `WorkflowGuide`/`WorkflowBar`/`WorkflowNavigator`/`WorkflowTarget`/`WorkflowStepKind`; `ToolingKind`/`ToolingKinds` (Core/Ops) / `ToolingKind` (Core/Model); `ProcessObjects`; `NavigatorTree`/`NavItem`/`NavItemKind`; `ProcessRibbonContributor`; `DocumentsRibbon` (вкладка «Карты»), `DocumentsController`, `HelpRibbon`, `ViewRibbon`, `FileRibbon`, `CalcRibbon`.
- Ключи подсказок/AutomationId: `operation.tooling.add`, `operation.tooling.remove`, `operation.tooling.add.item`/`.process` (только GroupAction.Key, в hints.ru.json нет), `tooling.kind|name|designation|standard|quantity|unit|consumptionRate|consumptionUnit`, `resources.add|remove|up|down|fill`, `operation.sketch.prev|next|add|open|kompas|counter`, `attributes.search|fill|catalog|section`, `status.rightPanel`, `status.bottomPanel`, `panel.collapse`, `view.rightPanel`/`ribbon.view.rightPanel`, `workflow.bar|next|close|step.part|blank|route|operation|steps|modes|norm|cards`, `process.start.kompas|file`, `ribbon.tab.cards`.
- Кнопки ленты: `documents.generate` (Ctrl+P, «Сформировать», меню `.xlsx`, `.both`), `documents.generate.pdf` (QuickAccess 20, «Сформировать карты (PDF)»), `documents.preview` (KeyOnly, F5); `process.addTooling` («Оснастка», группа «Ресурс»); `view.rightPanel` (группа «Вид» вкладки «Сервис»).
- Иконка: `installer/ZI-technologist.ico` (файл), `installer/make-icon.ps1` (генератор), `ZiTech.App.csproj:12 ApplicationIcon`; образец `zi-scope/tools/make_icon.py` (аббревиатура там «ZIS», надо «ZIT»); заглушка логотипа — `MainWindow.xaml:32`.
- Вид оснастки: `tooling.kind` (строка карточки, текст «РИ»/название) — не путать с `KindGlyph`/`KindTitle` (таблица оснастки операции, только чтение) и `ToolingKind` (enum); коды: ПР, РИ, ВИ, СИ, СП, СЛ, ВМ, СОЖ.
- Тест состава ленты: `RibbonLayoutTests.Tabs_are_file_process_cards_kompas_service_and_quick_access_has_six_commands` (стр. 63) и `Every_old_button_has_a_new_place_or_is_retired_as_a_duplicate` (стр. 193) — оба знают вкладку «Карты»; `RibbonTabs.Order` в `App/Shell/Ribbon.cs:50`.
- Стили рамок: `ZsPanel` (16, без рамки), `ZsGroup` (12, рамка 1), `ZsCard` (на `ZsGroup`, 12, рамка 1, фон `Zs.Panel`); токены `Zs.RadiusControl` 8 / `Zs.RadiusGroup` 12 / `Zs.RadiusPanel` 16.
