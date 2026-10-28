# Разведка перед переделкой интерфейса (факты, не план)

Пути от корня репозитория; `App/` = `src/ZiTech.App/`. Снимки — `.autopilot/2026-10-29-ui-workflow--wip/audit/*.png`
(1800×1125 px = окно 1440×900 DIP при масштабе 125 %; «тёмная» — основная, «светлая» — файлы `5x-light-*`).
Прошлые заметки (`.autopilot/2026-10-26-ui-hints-standards/notes.md`, `interfaces.md`) остаются верными: после той сборки
код не менялся (проверено сборкой `dotnet build ZiTech.sln -c Debug` — 0 ошибок, 6 предупреждений nullable/CS9124).

Как снимали: `ZI-technologist.exe --settings <tmp>\settings.json <tmp>\val.zit` (копия `dist-preview/Вал.zit`), окно 1440×900,
управление через UI Automation (Invoke/SelectionItem), снимки — `PrintWindow` (CopyFromScreen брал чужое окно сверху).
При запуске всплыло окно «Восстановление» (автосохранения из `%LocalAppData%\ZI-technologist\Recovery`, не из `--settings`) —
выбрано «Да», поэтому в снимках есть вкладка «11.11.11 •». Не снято: окно «Сформировать», окна подбора из справочника, Проверка ТП
отдельной вкладкой (она — нижняя панель, видна на всех снимках), состояние с пустым ТП.

---

## 1. Аудит экранов

### 1.1 Сквозные дефекты (повторяются на всех экранах)

**Д1. Вкладка-«таблетка» режется по краю, внешний «пилюльный» контейнер.** `01-main`, `21-op-resources` (крупный план: у выделенной
«Ресурсы» и «Оборудование-Профессия» правый край плоский, левый круглый; у «Оборудование-Профессия» левый край вплотную к рамке).
Где задаётся: `App/UI/Shell.xaml` стили `ZsPanelTab` (стр. ~157: `Padding 12,5`, `Margin 0,0,4,0`, `Surface` = `Border fx:Pill.IsPill=True`, выбранная — `Zs.Raised`)
и `ZsPanelTabs` (стр. ~184: `Border Style=ZsSegmentBar` с `TabPanel` внутри); `ZsSegmentBar` — `App/UI/Effects/Effects.xaml:180` (`Padding 3`, `fx:Pill.IsPill=True`, фон `Zs.Input`, рамка `Zs.Border`).
Причина (по коду, не проверено в отладчике): оба слоя — «таблетки» с радиусом = высота/2, пересчитываются только по `SizeChanged` высоты (`App/UI/Effects/Pill.cs`:
`if (e.HeightChanged) Apply`), при смене ширины/числа строк радиус не пересчитывается; у `TabItem` внешний `Margin 0,0,4,0` остаётся справа от «пилюли» и
выбранный сегмент упирается в край `TabPanel`; нет зазора, согласованного с радиусом внешней рамки (`Padding=3` при радиусе h/2).
Используют `ZsPanelTabs`: `Views/Document/DocumentView.cs:85` (вкладки редактора) и `:177` (`BuildPanel` нижней/правой панелей), `Views/Documents/DocumentsController.cs:118` (Карты/Применяемость/Лист согласования),
`Views/Editors/OperationResources.cs:30` («Оборудование-Профессия/Оснащение»), `Views/Navigator/NumberingDialog.xaml:26`, `Views/SourceData/SourceDataView.xaml:176` (ДСЕ/Чертёж/3D модель).

**Д2. Строка вкладок переносится на вторую строку и вкладки «прыгают».** `30-node-step`, `31-step-Режимы`, `31-step-Оснащение`: у перехода 10 вкладок
(`Атрибуты, Текст перехода, Оснащение, Режимы, Исходные данные, Параметры, Трудовое нормирование, Эскизы операции, Текст технологии, Предпросмотр карт`),
стандартный `TabPanel` WPF режет их на две строки равной ширины колонок и при выборе вкладки из верхней строки переставляет строки местами (порядок на соседних снимках разный).
Задаётся: `ZsPanelTabs` → `<TabPanel IsItemsHost="True"/>` в `Shell.xaml`. Порядок вкладок — `Order` провайдеров (см. п. 2.4).

**Д3. Поля ввода сливаются с фоном.**
- Тёмная: `Zs.Input` = `#1E1F20` = `Zs.Panel` (`App/UI/Effects/Palette.cs`, `Palette.Dark.Input`, комментарий «как панель: поля отличаются границей»). В `AttributeGrid` значение — `TextBox` с `Background=Transparent`, рамка только сверху (`BorderThickness(0,1,0,0)`, `AttributeGrid.cs` ~стр. 205) → поля как поля не видны (`02-after-restore`, `20-op-attributes`, `13-node-worker`: пустые строки «Номер ИОТ», «Литера 1», «Условия труда»
неотличимы от подписи). В других местах поля — обводка WPF-UI на `Zs.Panel` (`04-tp-sourcedata` нижний блок ДСЕ, `31-step-Режимы`, `42-settings`): видны слабо, и выглядят иначе, чем в `AttributeGrid` — два разных вида поля.
- Светлая: `Palette.Light.Input` = `#FFFFFF` = `Panel`; панели белые → поле белое на белом, различает только рамка `#D6D9DE` (`51-light-settings`, `55-light-op-attributes`, `56-light-sourcedata`).
- На `Zs.Window` (`#131314`/`#EEF0F3`) поля сидят в `SettingsView`, `CatalogsView` (правая карточка) и `ApprovalPage`.

**Д4. Круглые кнопки справочника в строках атрибутов налезают на соседние строки.** `20-op-attributes`, `13-node-worker`, `55-light-op-attributes`: кнопка `BookDatabase24` — круг диаметром ≈ высота строки
(кнопка `Stretch`, радиус h/2), торчит над/под своей строкой и заходит в соседние ячейки. Где: `Views/Attributes/AttributeGrid.cs` `BuildRow` (`pick = new Button { Padding 0, Background Transparent, BorderThickness = top, VerticalAlignment Stretch }`),
кнопке по умолчанию применяется неявный «таблеточный» стиль из `Theme.Apply` → `PillStyle(r, typeof(Button))` (`App/UI/Effects/Theme.cs` ~стр. 181, 330); колонка кнопки `GridLength(32)`; карточка группы — `ClipToBounds=true`, `CornerRadius 8`.
Также у конца каждой строки значения видна короткая «засечка» нижней линии (артефакт шаблона WPF-UI `TextBox` в ячейке без правого поля).

**Д5. Блоки фиксированной ширины прижаты влево, справа пусто.** Рабочая область (1230 DIP) используется на 40–50 %:
- `AttributeGrid`: карточка группы `MinWidth=480, MaxWidth=760, HorizontalAlignment=Left` (`AttributeGrid.cs` стр. ~187), панель поиска `MaxWidth=760` (стр. 124); столбцы тела `220 | * | 32`. Снимки `02`, `20`, `13`, `32` — справа 55 % пусто.
- `Views/Technology/TechnologyText.cs:108` — `MaxWidth=860`, `Left` (`06-tp-techtext`).
- `Views/Documents/CardsPage.xaml:60` — `StackPanel MaxWidth=760` справа; `ApprovalPage.xaml:23` `MaxWidth=820`; `Views/Settings/SettingsView.xaml:7` `MaxWidth=720` (`42-settings` справа пусто).
- `HomeView.xaml`: две колонки, левая карточка ТП 250 px, остальное пусто (`43-home`).
- `ZsPanelTabs` — `HorizontalAlignment=Left` у `ZsSegmentBar`, поэтому полоса вкладок не тянется.
- Правая панель по умолчанию скрыта; при открытии (`40-right-panel-on`) делит область с атрибутами, а сами атрибуты остаются 480–760 px.

**Д6. Тесно/обрезано.**
- `SourceDataView.xaml` (`04-tp-sourcedata`, `56-light-sourcedata`): DataGrid «Материалы и заготовка» — 18 колонок суммарно >1500 px (стр. 135–164), горизонтальная прокрутка, колонка «Стандарт сортамента» обрезана, поле «Подобрать размер» и пр. в одну строку тулбара; под таблицей абзац-пояснение на 3 строки; блок ДСЕ — 2×3 полей с `Width=110` для высоты/ширины (стр. 214–216).
- Нижняя панель «Проверка ТП»: высота `BottomPanelHeight=180`; второй совет с кнопками «Добавить / Не советовать» обрезан нижним краем (`02`, `20`, любой снимок документа).
- Строка пути (`DocumentView._path` — `WrapPanel`) переносится на вторую строку при открытой правой панели (`40-right-panel-on`: «ТП › 010 › 1. Точить… › Резец…»).
- Заголовок окна показывает полный путь к файлу (`WindowTitle`), в строке состояния — тоже полный путь.

**Д7. Таблица «Трудовое нормирование» — белые строки в тёмной теме.** `05-tp-norm`, `24-op-norm`, `30-node-step`: тело `DataGrid` белое, текста не видно (светлый текст на белом) — тема не покрывает `DataGridRow`/`DataGridCell` (`Views/Calc/NormView.cs:18` — `new DataGrid` без стиля; `RowStyle()` стр. ~101 наследует только `typeof(DataGridRow)`).
`SourceDataView`/`ModesView` свои DataGrid красят локально — в светлой теме `NormView` тоже не проверен.

**Д8. Заголовки размера 14 не следуют настройке шрифта** (см. п. 2.9) — на `Home`, `Справочники`.

### 1.2 По экранам

| Экран | Снимок | Что видно |
|---|---|---|
| Главная (Home) | `43-home`, `50-light-home`, `01-main` | Д5 (пусто), заголовки «Последние…» размер 14 фикс. Кнопка «Создать» — акцент, «Открыть» — таблетка. |
| ТП → «Атрибуты» | `02-after-restore`, `53-light-doc` | Д3, Д4, Д5. Группы: «Технологический процесс» (5 строк), «Стадия проектирования» (литеры 1–3), «ДСЕ» (внизу, обрезан). Значения-литеры пусты и не видны. |
| ТП → «Комплект карт» | `03-tp-cards` | Три сегмента (Карты/Применяемость/Лист согласования) в двух вложенных пилюлях (Д1); слева список карт, справа карточки параметров `MaxWidth 760`; внизу карточка ниже края (прокрутка). Выбранная карта — сплошной акцент `#A8C7FA`, остальные без рамок. |
| ТП → «Исходные данные» | `04-tp-sourcedata`, `56-light-sourcedata` | Д6 (широкая таблица), три разных вида поля (ячейки DataGrid, ComboBox «Заготовка», обводные TextBox). Масса детали «2» стоит без единиц. |
| ТП → «Трудовое нормирование» | `05-tp-norm` | Д7. |
| ТП → «Текст технологии» | `06-tp-techtext` | Д5 (карточка 860). Строки А/Б/Т/О/Р; **операция 005 «Заготовительная» и все не исключённые** показаны — исключённых из МК нет в файле-примере (см. п. 2.10). |
| ТП → «Предпросмотр карт» | `07-tp-preview` | Лист 1/9 масштаб 83 %, панель инструментов в одну строку; лист на белом, тень. |
| Узел «Исходные данные», материал | `10-node-sourcedata`, `15-node-material` | Вкладки: у материала только «Атрибуты, Предпросмотр карт» (+ «Текст технологии» у ресурсов). |
| Операция 010 | `11-node-operation`, `20`, `21`, `22`, `23`, `24`, `54-light-op-resources`, `55` | Вкладки: Атрибуты, Ресурсы, Исходные данные, Трудовое нормирование, Эскизы, Текст технологии, Предпросмотр карт. При выборе операции открывается ранее выбранная вкладка («Исходные данные» вместо «Атрибутов» — запоминание по заголовку, `RebuildEditor`). «Ресурсы»: два вложенных сегмента (Д1), внутри — панель «Добавить▾ / Удалить / ↑ / ↓ / Из справочника» и строки-карточки (значок, подпись «Оборудование»/«Профессия», название); поля ресурса вынесены на «Атрибуты» (группы «Оборудование», «Профессия» ниже по прокрутке). Добавление профессии — на «Ресурсы», заполнение разряда/КР/КОИД — на «Атрибуты» (в группе «Размещение» КОИД, в группе «Профессия» КР) — это и есть «в разных блоках». |
| Оборудование / Профессия / Оснастка (узлы дерева) | `12`, `13`, `14`, `32-node-tooling-step`, `57-light-equipment` | Одна группа атрибутов `MaxWidth 760`; Д3, Д4. |
| Переход | `30`, `31-step-*`, `58-light-step-modes` | Д2. «Текст перехода»: `RichTextEditor` на всю ширину, номер перехода слева-сверху в отдельной строке; «Режимы»: блок «Режим/То/Тв» и таблица параметров (поля `Width≈180`, единицы справа, столбец подписей 350) — свободной ширины много. «Оснащение»: те же карточки, что у «Ресурсов» операции. |
| Правая панель «Предпросмотр» | `40-right-panel-on` | Масштаб 28 %, вторая копия вкладки «Предпросмотр карт» (п. 2.8). |
| Нижняя панель «Проверка ТП» | на каждом снимке документа | Заголовок «Проверка ТП (10)» + «Замечаний: 10», группа «Советы (2)» с кнопками; список замечаний ниже за краем (панель 180 px, прокрутка). |
| Справочники | `41-catalogs`, `52-light-catalogs` | Три панели (разделы+группы / таблица / карточка); правая — пустая «Выберите запись…» 380 px. Тут поле поиска — `Zs.Window`-на-`Zs.Panel`, контраст виден. Заголовок «Оборудование» размер 14 фикс. |
| Настройки | `42-settings`, `51-light-settings` | Д3 (поля на фоне окна, в светлой — белые на `#EEF0F3`), Д5 (`MaxWidth 720`). После переключения темы через ленту комбобокс «Тема» в уже открытой вкладке всё ещё показывает «Тёмная». |
| Лента, вкладка «Сервис» | `44-service-tab`, `50-light-home` | Контекстная вкладка «Операция»/«Переход»/«Ресурс» — акцентная в правом конце ленты (`ribbon.tab.context.*`). |
| Светлая тема | `50`–`58` | Все дефекты Д1–Д5 сохраняются; текст/иконки читаются, статусы дерева различимы. |

---

## 2. Где что лежит

### 2.1 Стили вкладок и контейнеров (`App/UI/Shell.xaml`, `App/UI/Effects/Effects.xaml`)
- `Shell.xaml`: `ZsRibbonTab, ZsRibbonButton, ZsTile, ZsRibbonGroupLabel, ZsDocTab, ZsIconButton (24×24), ZsPanelTab, ZsPanelTabs, ZsMessageTemplate, ZsStatusText, ZsStatusToggle, ZsSplitter` (`Background=Transparent`, при наведении `Zs.AccentSelection`).
- `Effects.xaml`: `ZsPanel, ZsGroup (Border: прозрачный, рамка Zs.Border 1, CornerRadius Zs.RadiusGroup=12, Padding 10,8), ZsDivider, ZsSectionLabel (TextBlock FontSize=12 SemiBold), MutedText (12), ZsPrimaryButton, ZsKeyHint, ZsActivityTab, ZsSegment (RadioButton), ZsSegmentBar (Border pill, Padding 3, фон Zs.Input), StatusPanel, StatusDivider, StatusValue, StatusTag`; ключи `Zs.Font, Zs.RadiusControl (8), Zs.RadiusPanel (16), Zs.RadiusGroup (12)`.
- `App/UI/Effects/Pill.cs` — присоединённое `Pill.IsPill`: `CornerRadius = ActualHeight/2` по `SizeChanged` (только при смене высоты); работает на `Border`, `Wpf.Ui.Controls.Button`, обычных кнопках.
- `Theme.Apply` ставит неявные «таблеточные» стили на `Wpf.Ui.Controls.Button`, `System.Windows.Controls.Button`, `ToggleButton` (`PillStyle`), `CheckBox` — квадрат радиус 4; радиус полей `ControlCornerRadius = RadiusControl (8)`, `OverlayCornerRadius = DialogOverlayCornerRadius = RadiusPanel (16)`.
- Отдельного неявного стиля `TextBox`/`ComboBox`/`DataGrid` в проекте нет: поля берут WPF-UI (`ui:ThemesDictionary`/`ControlsDictionary` в `App/App.xaml`) и ключи `ControlFill*`, `TextControlElevationBorderBrush` (`Theme.Apply`).

### 2.2 Палитра (`App/UI/Effects/Palette.cs`, `PaletteColors`, `Palette.Dark / Light / Current / For(UiTheme)`, `WithAlpha`, `Mix`, `Frozen`)
| Токен (`Zs.*`) | Тёмная | Светлая |
|---|---|---|
| Window | `#131314` (самый тёмный) | `#EEF0F3` |
| Panel | `#1E1F20` | `#FFFFFF` |
| Raised | `#282A2C` | `#F3F5F8` |
| RaisedHover | `#333537` | Mix(Raised, Border, 0.5) |
| Input | `#1E1F20` (= Panel) | `#FFFFFF` (= Panel) |
| Border | `#444746` | `#D6D9DE` |
| Text / TextSecondary | `#E3E3E3` / `#C4C7C5` | `#1B1C1D` / `#3C4043` |
| TextDisabled / Muted | `#8E918F` / `#A0A3A1` | Mix(Muted, Border, 0.5) / `#5F6368` |
| Accent / Hover / Pressed | `#A8C7FA` / `#BAD3FB` / `#93B7F3` | `#0B57D0` / Mix(Accent,Text,0.15) / (0.3) |
| AccentSelection / Selection / ChipBg | `#A8C7FA` α0.16 / α0.18 / α0.16 | `#D3E3FD` / `#D3E3FD` / `#E8F0FE` |
| OnAccent (+`OnAccentSubtle` α0.12) | `#062E6F` | `#FFFFFF` |
| Success / Warning / Error | `#6DD58C` / `#FDD663` / `#F2B8B5` | `#188038` / `#9A5B00` / `#C5221F` |
| Scrim / GridLine | Window α0.85 / Text α0.08 | Window α0.85 / Text α0.08 |
Более тёмные, чем Panel: в тёмной — только `Window` (`#131314`); в светлой «темнее панели» — `Window`, `Raised`, `Border`. Окно настроек и правая карточка справочников уже стоят на `Zs.Window`.
`Theme` (`UI/Effects/Theme.cs`): `Font` (Segoe UI Variable Text), `FontSize=13`, `FontSizeKey="ControlContentThemeFontSize"`, `RadiusControl`, `RadiusPanel`, `Current`, `Changed`, `Brush(key)` (снимок), `Themed(DP,key)` (живая привязка), `Apply(Application, UiTheme)` — пишет `Zs.*` (`Palette.Frozen`), ключи WPF-UI (`TextFillColor*`, `ApplicationBackground*`, `SolidBackgroundFillColor{Base=Window,Secondary=Panel,Tertiary/Quarternary=Raised}`, `LayerFillColorDefault`, `CardBackgroundFillColor{Default=Panel,Secondary=Raised}`, `ControlFillColor{Default=Raised,Secondary=RaisedHover,Tertiary=Panel,Disabled=Panel,InputActive=Input}`, `ControlAltFillColorSecondary=Input`, `ControlStrokeColor*=Border`, `SubtleFillColor*`, акцентные `SystemAccent*`, `ToggleSwitch*`), радиусы, `PillStyle`, `ApplyFontSize`, `FollowFontSizeInStyles`, `HookWindows`, `FollowForegroundInIcons`.
Смена темы: `SettingsApplier.SetTheme/ApplyAppearance`, `AppSettings.UiTheme` ("dark"|"light"), кнопка ленты `service.theme` (меню `service.theme.dark|light`).

### 2.3 Рабочая область документа
- `App/Views/Document/DocumentView.cs` (код, `Grid`): строка 0 — плашка «Только чтение»; строка 1 — `middle` = колонки `навигатор (Layout.NavigatorWidth=300, фон Zs.Panel, Padding 8,0,8,6, рамка справа 1) | сплиттер 4 | редактор (*, MinWidth 300, фон Zs.Window, Padding 14,2,14,8) | сплиттер | правая панель (Layout.RightPanelWidth=380, Zs.Panel, Padding 10)`; строка 2 — сплиттер; строка 3 — нижняя панель (`BottomPanelHeight=180`, Padding 10,2,10,4).
- Редактор: `DockPanel` = `pathBar` (`WrapPanel _path`, Padding 2,6,2,4; кнопки-звенья `ZsRibbonButton`, `FontSize=12`, `MaxWidth=320`, ключи `path.segment`/`path.current`) + `_editorTabs` (`TabControl`, стиль `ZsPanelTabs`) / `_noEditor`. `RebuildEditor()` по `SelectedObject`: берёт `ProviderSet.EditorTabs(parts.EditorTabs, SelectedObject)` (сортировка по `Order`), пересоздаёт `TabItem{Header=Title, Content=Create(EditorContext)}`; `IPersistentEditorTab` (одна вкладка на документ: `documents.preview.tab`) хранится в `_persistent`; выбранную вкладку помнит по тексту заголовка (`selectedHeader`). Старые `Content` освобождаются `DisposeView`.
- `BuildPanel(tabs, collapse)` — вкладки правой/нижней панели + кнопка `ZsIconButton` «Свернуть». `ApplyPanels()` — видимость по `MainViewModel.RightPanelVisible/BottomPanelVisible`, `LayoutPreset`.
- `Shell/EditorTabSelector.cs` — `Select(root, header)`/`SelectInMainWindow(header)`: ищет видимый `TabControl` с вкладкой по заголовку (так работают «Расчёты → Режимы/Нормирование», F5).
- Вкладки редактора (`Id`, Order, AppliesTo) — п. 2.4. Главное окно: `App/MainWindow.xaml(.cs)` (`ui:FluentWindow`, строка вкладок документов `ListBox DocTabs`, лента `RibbonBar`, строка состояния). Модули — `App.ConfigureServices` (`App/App.xaml.cs`).

### 2.4 Вкладки редактора по объектам (`IEditorTabProvider`: `Id`, `Title`, `Order`, `AppliesTo`)
| Id | Title | Order | Применяется к | Класс |
|---|---|---|---|---|
| `attributes` | Атрибуты | 0 | всё, где есть `IAttributeSource` | `Views/Attributes/AttributesTab.cs` `AttributesTabProvider` (+`AttributesViewModel`, `RetiredTab("process.info")`) |
| `operation.resources` | Ресурсы | 10 | `Operation` | `Views/Editors/OperationResources.cs` `OperationResourcesTabProvider` |
| `step.text` / `comment.text` / `instruction.text` | Текст перехода/комментария/ТИ | 0 | Step/Comment/TechInstruction | `Views/Editors/StepEditor.xaml.cs` `NodeTextTabProvider` → `Views/StepText/NodeTextView.cs` |
| `step.tooling` | Оснащение | 20 | `Step` | `StepToolingTabProvider` (`ResourceListView`) |
| `step.modes` | Режимы | 30 | `Step` | `Views/Calc/ModesView.xaml.cs` `ModesTabProvider` |
| `process.cards` | Комплект карт | 30 | `TechProcess` | `Views/Documents/DocumentsController.cs` `CardSetTabProvider` |
| `source.data` | Исходные данные | 35 | `TechProcess`, `Operation`, `Step` | `Views/SourceData/SourceDataView.xaml.cs` `SourceDataTabProvider` |
| `step.params` | Параметры | 35 | `Step` | `StepParametersTabProvider` (`NodeTextView.cs`) |
| `norm` | Трудовое нормирование | 40 | `TechProcess`, `Operation`, `Step` | `Views/Calc/NormView.cs` `NormTabProvider` |
| `operation.sketches` / `step.sketches` | Эскизы / Эскизы операции | 40 | Operation / Step | `Views/Sketches/SketchesModule.cs` |
| `technology.text` | Текст технологии | 42 | ТП, Operation, Step, Equipment, Worker, Tooling | `Views/Technology/TechnologyText.cs` |
| `documents.preview.tab` | Предпросмотр карт | 1000 | всё (persistent) | `Views/Documents/PreviewView.cs` `PreviewTabProvider` |
Правая панель: `documents.preview` («Предпросмотр», `PreviewPanelProvider`). Нижние: `check.panel`, `messages`, `kompas.link`.

### 2.5 Атрибуты (`App/Views/Attributes`)
- `AttributeModel.cs`: `record AttributeRow(Key, Label, Get, Set?, Unit=null, HasCatalog=false, Target=null)`, `record AttributeGroup(Title, Rows)`, `interface IAttributeSource { AppliesTo(object?); Build(EditorContext) → IReadOnlyList<AttributeGroup> }`.
- `AttributeSources.cs`: `AttributeRows` (`Text`, `Number` (double?), `Int`, `Number(doc,nodeId,…)` для номеров, `Write`, `EquipmentGroup`, `WorkerGroup`, `ToolingGroup`, `ToolingTitle`, `ResourceGroups`); источники `ProcessAttributeSource` (TechProcess: «Технологический процесс» 5 строк, «Стадия проектирования» 3), `OperationAttributeSource` («Операция»: operation.number/code/name/iotNumber; «Размещение»: workshop/section/workplace/koid; затем `ResourceGroups` — группы всех ресурсов операции), `StepAttributeSource` («Переход»: step.number + оснащение перехода), `EquipmentAttributeSource`, `WorkerAttributeSource`, `ToolingAttributeSource`. Ещё два — `Views/SourceData/SourceDataAttributes.cs`: `MaterialAttributeSource`, `SourceDataAttributeSource`.
- Группа `Профессия` (`WorkerGroup`): `FieldKeys.WorkerProfessionCode/WorkerProfession/WorkerGrade/WorkerSm/WorkerUt`, `worker.kr`, `worker.kpc`. Группа `Оборудование`: `FieldKeys.EquipmentCode/Name/Model/CncDevice/InventoryNo`, `equipment.maxSpindleRpm/maxPowerKw/serviceAllowancePct`. Оснастка: `tooling.kind`, `FieldKeys.ToolingName`, (материал: `ToolingStandard`, `tooling.unit`, `tooling.consumptionRate`, `ToolingConsumptionUnit`; иначе: `ToolingDesignation`, `ToolingStandard`, `tooling.quantity`).
- `AttributeGrid : Control` (`AttributeGrid.cs`): `SetGroups`, `Refresh`, `SearchText`, `IsReadOnly`, `CanFill`, `FillButton`, `Editor(key)`, `CatalogButton(key)`, `Editors`; события `CatalogRequested/FillRequested/RowCommitted`; строит `DockPanel` {панель поиска `MaxWidth 760` + кнопка «Заполнить из справочника»; `ScrollViewer` с `StackPanel` карточек}. Карточка группы: `Border` (фон `Zs.Panel`, рамка `Zs.Border`, `CornerRadius 8`, `MinWidth 480`, `MaxWidth 760`, `Left`, `ClipToBounds`), заголовок «▾ <Title>» (фон `Zs.Raised`), тело — `Grid` колонки `220 | * | 32`; подпись — `TextBlock` `Zs.TextSecondary`; значение — `TextBox` (прозрачный, Padding 10,6, MinHeight 32, `Hint.Key`=`Autocomplete.Field`=`Row.Key`, `AutomationProperties.Name`=Label; заметка `*.note` — многострочная); кнопка справочника — `Button` + `SymbolIcon BookDatabase24`. Commit по `LostKeyboardFocus`/Enter, Esc откатывает.
- `AttributesTab.cs` `AttributesViewModel(EditorContext, sources, ICatalogPicker?, IResourceCatalogPicker?)`: `PickRow`, `Fill`; `ResourceFill.Apply(doc, model, picked)` — одна команда.

### 2.6 Вкладка «Ресурсы» операции
- `Views/Editors/OperationResources.cs`: `OperationResourcesTabProvider` (`Id operation.resources`, Order 10) создаёт `TabControl(ZsPanelTabs)` из двух `ResourceListView` — «Оборудование‑Профессия» (`ResourceListViewModel.ForEquipment(doc, op, picker, shell)`: списки `op.Equipment` + `op.Workers`) и «Оснащение» (`ForTooling(doc, () => op.Tooling, …)`); `OperationResourcesViewModel : IDisposable`.
- `Views/Editors/ResourceCards.cs`: `IResourceCatalogPicker.Pick(card, shell)` (реализует `Views/Calc/ResourceCatalogPicker.cs`); `CardViewModel` (`Model`, `Caption`, `Title`, `ApplyFrom` → `ResourceFill.Apply`) → `EquipmentCardViewModel` («Оборудование», `Name — Model`), `WorkerCardViewModel` («Профессия», `Profession — разряд Grade`), `ToolingCardViewModel` (`AttributeRows.ToolingTitle`, `Name — Designation`); `ResourceListKind {EquipmentAndWorkers, Tooling}`; `AddMenuEntry`; `ResourceListViewModel`: `Cards`, `Selected`, `AddMenu()` («Оборудование», «Профессию»; или «Приспособление», «Инструмент», «Материал»; последний пункт «Объекты из ТП ▸» из `ProcessObjects.Collect`), `AddCopy`, команды `RemoveCommand/MoveUpCommand/MoveDownCommand/PickCommand` (F2). Синхронизация карточек с моделью — `Sync()` по `Document.Changed`.
- Команды правки (`Core/Ops/ResourceOps.cs`): `Add<T>(list, item, index?)`, `Remove<T>(list, item)`, `Move<T>(list, item, delta)`, `Copy<T>(item)`; запись через `DocumentViewModel.Execute`. Поля ресурса правит вкладка «Атрибуты» (`SetProperty`).
- `Views/Editors/ResourceListView.xaml(.cs)` — панель кнопок `resources.add|remove|up|down|fill` (`Hint.Key`), `ResourceRow` (значок 24, подпись `FontSize 11`).
- Оснащение перехода — тот же `ResourceListView`, провайдер `step.tooling`. Соседние: `Views/Editors/StepEditor.xaml` (остался), `EditorViewModelBase.cs`.
- Профессия по совету: `AdviceOps.NewOperation` кладёт `Worker{ProfessionCode, Profession}` (первый из `ProfessionCodes` типовой операции).
- Тесты, знающие про вкладку: п. 3.

### 2.7 Модель (`src/ZiTech.Core/Model`)
- `TechProcess` (`TechProcess.cs`): `Id`, `Info: ProcessInfo`, `Source: SourceData`, `Children: List<ProcessNode>`, `Cards: CardSet`, `Approvals`, `Numbering`, `DismissedAdvice: List<string>`; `Operations()`, `AllNodes()`, `Locate/Find`, `CreateNew()`, `NewDesignation="Новая технология"`.
- `Operation` (`Nodes.cs`): `Number, Code, Name, IotNumber, Workshop, Section, Workplace, Koid(=1), Equipment: List<Equipment>, Workers: List<Worker>, Tooling: List<Tooling>, Sketches, Children, Norm: TimeNorm, ManualNumber, ApprovalOverride`.
- `Step`: `Number, Text: RichText, Tooling, Mode: CuttingMode, Norm, ManualNumber, Children`. `Comment{Text}`, `TechInstruction{Text}`.
- `Worker` (`Resources.cs`): `Id, ProfessionCode, Profession, Grade, Sm, Ut, Kr(=1), Kpc(=1)`. `Equipment`: `Code, Name, Model, CncDevice, InventoryNo, MaxSpindleRpm, MaxPowerKw, ServiceAllowancePct`. `Tooling`: `Kind (ToolingKind), Name, Designation, Standard, Quantity, Unit, ConsumptionRate, ConsumptionUnit`.
- `SourceData`: `Materials: List<MaterialRow>`, `Part: PartInfo`, `Drawings`, `Models`. `CardDef` (`Cards.cs`): `FormId, Designations, Designation, Options, ExcludedOperations: HashSet<Guid>`; `FormIds.RouteCard`, `FormIds.SketchCard`.
- `ProcessInfo`: `ProductDesignation, ProductName, DocumentDesignation, Organization, Note, Letters[3]`.

### 2.8 Предпросмотр карт — где строится дважды
- `Views/Documents/PreviewView.cs`: `PreviewView : Grid` + `PreviewViewModel` (`new PreviewViewModel(doc, settings)` + `hub.Register(vm)`). Два провайдера создают по экземпляру: `PreviewPanelProvider` (правая панель `documents.preview`) и `PreviewTabProvider` (вкладка `documents.preview.tab`, `IPersistentEditorTab`).
- `DocumentView` в конструкторе вызывает `BuildPanel(...)` для правых панелей независимо от `RightPanelVisible` (`provider.Create(PanelContext)` → `create(...)`), поэтому `PreviewViewModel` панели живёт и пересобирает страницы после каждой правки, даже когда панель скрыта (`ApplyPanels` только прячет `_rightPanel`). Вкладка создаётся при первом показе любой карточки документа (`RebuildEditor`). Итог: два `PreviewViewModel` на документ → `PagesChanged`/`DocumentSetBuilder.Build` дважды на правку.
- `PreviewHub` (`For(doc)` берёт `LastOrDefault`), `DocumentsController.ShowPreview()` (F5): выбирает вкладку «Предпросмотр карт» или, если окна нет, открывает правую панель.

### 2.9 Размеры шрифта (все места с фиксированным 14 и связанные)
- Размер 14 у заголовков: `App/Views/Catalogs/CatalogsView.xaml:72` (`{Binding Title}`) и `:136` («Карточка»); `App/Views/Home/HomeView.xaml:31` («Последние технологические процессы») и `:73` («Последние папки»); `App/Shell/BuiltIn/ProcessInfoView.xaml:32` («Информация о ТП», вкладка погашена `RetiredTab("process.info")`). Все — `Style=ZsSectionLabel` (его базовый `FontSize=12` в `Effects.xaml:51`) с локальным `FontSize="14"`.
- Редактор текста перехода: `Views/StepText/RichTextEditor.xaml:64` `Box FontSize="14"`, `:53` «Ω ▾» 13; меню символов `RichTextEditor.xaml.cs:287` 15.
- Иконки 12/14/16/18/24 — размеры значков, не текста.
- Остальные жёсткие 11–12 (подписи): `ZsSectionLabel`, `MutedText`, `ZsPanelTab`, `ZsRibbon*`, лента `RibbonBar.cs:194`, `ProcessNavigator.cs:185,304`, `DocumentView.cs:262,267` (путь), `GlobalSearchBox`, `HomeView` (11), `SuggestionList` (метка источника 11), `ResourceListView.xaml.cs:73` (11).
- Механизм настройки: `AppSettings.UiFontSize` (13; `SettingsViewModel.MinFontSize=9`, `MaxFontSize=24`), `Theme.ApplyFontSize(app, size)` → `Application.Resources["ControlContentThemeFontSize"]`; окна (`Theme.HookWindows`/`FollowFontSize`) получают `FontSize` через `SetResourceReference`, если у окна нет локального значения; `FollowFontSizeInStyles` добавляет ссылку на тот же ключ в неявные стили. Элемент с локальным `FontSize=…` (в т.ч. стиль `ZsSectionLabel` с `Setter FontSize=12`) настройку не слушает. Тест окон: `ThemeTests.Sources_take_colors_only_through_dynamic_resources` (регэксп `<ui:FluentWindow … FontSize="N">`) и `Font_size_reaches_open_catalog_picker_and_new_message_dialog`.

### 2.10 «Текст технологии» и флаг исключения из МК
- `Views/Technology/TechnologyText.cs`: `TechnologyText.Build(process, target, text)` берёт карту `process.Cards.Cards.FirstOrDefault(c => c.FormId == FormIds.RouteCard)`, `CardSettings.From(card?.Options)`, `settings.PrintSteps = true`, вызывает `RouteText.Lines(process, settings, options)` — **без четвёртого параметра**. Сигнатура: `ZiTech.Documents/Layout/RouteText.cs:41` `Lines(TechProcess p, CardSettings s, TextRenderOptions text, IReadOnlySet<Guid>? excluded = null)`; `RouteCardForm.cs:69` передаёт `card.ExcludedOperations` — это и есть флаг: `CardDef.ExcludedOperations : HashSet<Guid>` (`Core/Model/Cards.cs:50`, «операции, снятые с этой карты (применяемость)»), правится на вкладке «Комплект карт → Применяемость» (`Views/Documents/ApplicabilityPage.cs`, `CardSetOps`). `GostForm.cs:16` фильтрует операции по тому же полю. Вывод: `Build` исключённые операции не отфильтровывает.
- Вид: `TechnologyTextView : ScrollViewer` (карточка `MaxWidth 860`, строки «символ | текст», колонки 40 | *), `TechLine(Symbol, Text, SourceId, IsHeader)`; провайдер `TechnologyTextTabProvider` (`technology.text`, Order 42).
- Тест на совпадение с МК: `tests/ZiTech.App.Tests/Shell/TechnologyTextTests.cs` (`Process_text_has_the_same_lines_as_route_card`).

### 2.11 Автодополнение: почему полосу прокрутки списка нельзя тянуть мышью
- `App/UI/Autocomplete/SuggestionList.cs`: `Popup (StaysOpen=false, AllowsTransparency, Focusable=false, Placement=Bottom)` → `Border frame` → `ScrollViewer (MaxHeight 260, VerticalScrollBarVisibility=Auto, Focusable=false)` → `StackPanel _rows` из `Border`-строк. Строка: `MouseEnter` → `Select(index)`, `MouseLeftButtonUp` → `Chosen`.
- Причина: в конструкторе `frame.PreviewMouseLeftButtonDown += (_, e) => e.Handled = true;` («клик по списку не должен отнимать фокус у поля») — тоннельное событие гасится на внешней рамке до того, как `ScrollBar`/`Thumb` внутри `ScrollViewer` получат `MouseLeftButtonDown`, захват мыши и перетаскивание не начинаются; клик по строке обрабатывается на `MouseLeftButtonUp`, поэтому выбор работает. Колесо мыши и стрелки работают (`Move`, `BringIntoView`).
- Контроллер: `AutocompleteController.cs` (подписка `LostKeyboardFocus` → закрытие, `_list.IsOpen`), `Autocomplete.cs` (`Field`, `Scope`, `AcceptedEvent`, `CatalogRequestedEvent`), `SuggestionAppliers.cs`, `FieldHistory.cs`, `AutocompleteModule.cs` (`services.AddAutocomplete()`). Метки источника: `SourceLabel` (ТП / Мои / Стандарт).

### 2.12 Проверка и «неполно»
- `Core/Validation/ProcessValidator.cs`: `Validate(TechProcess) → IReadOnlyList<Issue>`; `Issue(IssueSeverity {Info, Warning, Error}, Message, TargetId)`. Правила: предупреждения — нет операций (TargetId = ТП), не заполнены `ProductDesignation` и `DocumentDesignation` (или равна «Новая технология») (ТП), у операции нет `Equipment`, нет `Workers`, нет переходов, у перехода пустой `Text`, нарушен порядок номеров (если автонумерация включена); информация — не заданы нормы (`NormCalculator.Compute(p, op).Tsht <= 0`), нет эскиза при включённой карте эскизов, не заполнены подписи. Ошибок (Error) валидатор не создаёт. Не проверяются: разряд/КР профессии, режимы резания, оснащение, заготовка/материал, `Koid`, цех/участок.
- `App/Views/Navigator/NavigatorTree.cs`: `enum NodeStatus {None, Ok, Incomplete, Error}`; `NodeStatuses.From(p, issues)`: Error → Error, Warning → Incomplete, Info → Ok; операция берёт худшее из своего и переходов; узлов ТП/ресурсов/материалов в словаре нет (их статус None). `NavigatorMarks(Status, IsNew)`, `SessionMarks.For(doc)` («добавлено в сеансе»). Статус считается в `ProcessNavigator.cs:341`.
- `Views/Check/CheckViewModel.cs` (`Refresh` по `Changed`, `Navigate` по `TargetId`, заголовок «Проверка ТП (N)», `Advice`, `AddAdvice`, `DismissAdvice`), `CheckPanel.cs` (`CheckPanelProvider`, `check.panel`), `Views/Check/AdviceOps.cs` (`NewOperation(hint, standard)`, `Insert(doc, afterOperationId, hint, standard)`, `Dismiss(doc, advice)`), совет — `NextOperationAdvisor.After/Review` (`Catalogs/Suggest`), данные `Catalogs/StandardData/NextOperation.json`, `TechProcess.DismissedAdvice`.

### 2.13 Прочее по аудиту
- `Views/SourceData/SourceDataView.xaml` — `DataGrid x:Name=Grid` (18 колонок, `Cell.*` стили `EditingElementStyle`), блок `ZsGroup` «ДСЕ» с `TabControl ZsPanelTabs` (ДСЕ/Чертёж/3D модель), тулбар `sourceData.add|remove|calc|suggestSize|pick` (`ZsIconButton Width=Auto Height=28`).
- `Views/Calc/NormView.cs` — вкладка `norm` целиком кодом (`DataGrid`, колонки «Наименование» *, MinWidth 220, остальные 96).
- Дерево: `Views/Navigator/ProcessNavigator.cs` (`NavTreeItem`, легенда «добавлено/готово/неполно/ошибка», кнопки `tree.*`).

---

## 3. Тесты, которые заденет переделка (`tests/ZiTech.App.Tests`, все — `[Collection(WpfCollection.Name)]`, `WpfFixture.cs`)
- `ThemeTests.cs`: `Sources_take_colors_only_through_dynamic_resources` (по исходникам: `StaticResource Zs.*` кроме `Zs.Font`/`Zs.Radius*`, `x:Static …Palette.`, `Palette.*Brush` в `.cs` кроме `Palette.cs`, `FontSize="N"` у `ui:FluentWindow`) — любые новые стили/XAML; `Apply_light_then_dark_repaints_zs_and_wpfui_resources` (значения ключей `Zs.*`/WPF-UI в обеих темах — заденет смена `Palette.*.Input` и др.); `Switching_theme_repaints_open_main_window_ribbon_tabs_and_suggestions` (открытое окно, ленты, список подсказок перекрашиваются); `Font_size_reaches_open_catalog_picker_and_new_message_dialog`; тесты настроек темы (`Settings_ui_theme_*`, `Service_theme_ribbon_button_*`).
- `ThemeRepaintTests.cs`: иконка ошибки панели проверки и подсветка предпросмотра перекрашиваются при смене темы.
- `IconContrastTests.cs` (`Every_icon_of_main_window_with_open_process_has_contrast_3_to_1`, theory по двум темам): контраст ≥3:1 каждой иконки главного окна с открытым ТП против фактического фона — зависит от фонов, на которые встанут иконки.
- `Hints/HintCoverageTests.cs` (`Main_window_tabs_panels_and_every_selected_object_have_hints_on_all_buttons_and_fields`): обходит вкладки всех выбранных объектов; каждая кнопка/поле — `Hint.Key` и запись в `UI/Hints/hints.ru.json` (424 ключа). Новые кнопки («Дальше», шаги сценария, кнопки карточки операции) и удаление ключей `resources.*` — сюда. Рядом: `HintTests.cs`, `HintSourceTests.cs`, `RibbonHintTests.cs`, `HintAudit.cs`.
- Вкладка «Ресурсы»: `Attributes/AttributesTests.cs:402` (`Assert.Contains("operation.resources", …)` и `Attributes_is_the_first_tab_for_process_operation_step_and_resources_and_old_tabs_are_gone`), `CompositionTests.cs:37` и `EditorsTests.cs:95` (`Assert.Equal(["attributes","operation.resources"], tabs…)` — точный список вкладок операции), `EditorsTests.cs` (`Cards_are_added_from_menu_and_from_process_objects_moved_and_removed`, `Catalog_pick_fills_card_in_one_undoable_edit_and_keeps_id`, `Modules_replace_process_info_with_attributes_and_add_editor_tabs` — `ResourceListViewModel`, `CardViewModel`), `Shell/MainWindowLayoutTests.cs` (`Path_bar_is_clickable_and_object_tabs_include_technology_text_and_persistent_preview`, `Tree_resource_node_selects_resource_and_status_icon_follows_edits`, `Ribbon_starts_with_file_and_shows_context_tab_of_selected_object`), `RibbonCommandsTests.cs:91` (группа ленты «Ресурсы» — не вкладка), `RibbonAndProvidersTests.cs` (состав Id провайдеров), `NavigatorTests.cs`.
- Атрибуты: `Attributes/AttributesTests.cs` (тексты полей, ключи, `AttributeGrid.Editor/CatalogButton/Editors`, F2, `Fill`, undo) — класс `AttributeGrid` и ключи строк; `Shell/AutomationTreeTests.cs` (`Attribute_fields_material_cells_and_advice_buttons_are_in_the_automation_tree` — `AutomationProperties.Name`/`AutomationId` полей, ячеек материала, кнопок `check.advice.add|dismiss`); `SourceDataBlankTests.cs` (ключи автодополнения, `Every_text_field_of_source_data_has_an_autocomplete_key`).
- Автодополнение: `Autocomplete/AutocompleteTests.cs`, `KeyboardAcceptTests.cs`, `StandardBranchTests.cs` (список, Enter/Tab, `SuggestionList`); для правки прокрутки — они же.
- Советы/проверка: `Advice/AdviceTests.cs` (`Panel_shows_group_with_add_and_dismiss_buttons_that_work`).
- Текст технологии: `Shell/TechnologyTextTests.cs`; предпросмотр (дублирование): `DocumentsUiTests.cs` (`Pages_follow_the_model_within_one_second_after_an_edit`, `Burst_of_edits_makes_a_single_build`, `Selected_operation_and_step_light_up_their_rows_and_open_their_page`, `Highlight_rectangles_*`, `Card_set_tab_and_preview_load_render_and_draw_the_page`) — используют `PreviewHub.For(doc)` и/или панель.
- Оболочка/вкладки: `Shell/ShellPartsTests.cs`, `ShellFlowTests.cs`, `StepTextTests.cs`, `CalcUiTests.cs` (вкладки `step.modes`, `norm`, `source.data`), `SketchesUiTests.cs`.

## 4. Команды
- Сборка: `dotnet build ZiTech.sln -c Debug` (закрыть запущенное приложение — блокирует `bin/`).
- Проверка: `dotnet build ZiTech.sln -warnaserror:nullable && dotnet test ZiTech.sln`; набор: `dotnet test ZiTech.sln --filter FullyQualifiedName~ThemeTests` (или `~Attributes`, `~Hint`, `~IconContrast`, `~Documents`, `~Autocomplete`).
- Запуск: `dotnet run --project src/ZiTech.App`; со своими настройками: `src/ZiTech.App/bin/x64/Debug/net8.0-windows/ZI-technologist.exe --settings <путь>\settings.json [<файл.zit>]` (путь к `.zit` — позиционный аргумент, `App.xaml.cs:91`; рядом с `--settings` создаётся `catalogs.db`; восстановление автосохранений всё равно читает `%LocalAppData%\ZI-technologist\Recovery`).
- Образец ТП: `dist-preview/Вал.zit` (3 операции: 005 Заготовительная, 010 Токарная — станок 16К20, Токарь 4 р., патрон, 2 перехода; 015 Контрольная; материал «Круг Сталь 45 ГОСТ 1050-2013»).
- Снимки: PowerShell, `SetProcessDPIAware`, `PrintWindow(hwnd, hdc, 2)`, `System.Windows.Automation` (Invoke/SelectionItem по `AutomationId`: `DocTabs`, `sidebar.tree|catalogs|settings`, `status.rightPanel`, `ribbon.more`, `ribbon.tab.service`, `tree.*`, `path.*`).
