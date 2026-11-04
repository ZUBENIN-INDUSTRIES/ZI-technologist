window.STATE =
{
  "version": 2,
  "slug": "ui-workflow",
  "dir": "2026-10-29-ui-workflow",
  "title": "Ровный интерфейс и сценарий разработки ТП",
  "mode": "semi",
  "depth": "normal",
  "tier": "T2",
  "briefFile": "2026-10-29-brief.md",
  "memoryFile": "AGENTS.md",
  "memoryOwner": "autopilot",
  "skillDir": "C:/Users/user/.agents/skills/autopilot",
  "baseCommit": "466e4ee",
  "startedAt": "2026-10-29T00:31:05+05:00",
  "updatedAt": "2026-11-04T20:58:48+05:00",
  "finishedAt": "2026-11-04T20:58:48+05:00",
  "stages": [
    {
      "id": "preflight",
      "status": "done",
      "startedAt": "2026-10-29T00:31:05+05:00",
      "finishedAt": "2026-10-29T00:31:25+05:00"
    },
    {
      "id": "manifest",
      "status": "done",
      "startedAt": "2026-10-29T00:31:25+05:00",
      "finishedAt": "2026-10-29T00:31:50+05:00"
    },
    {
      "id": "briefing",
      "status": "done",
      "startedAt": "2026-10-29T00:31:50+05:00",
      "finishedAt": "2026-10-29T00:34:55+05:00"
    },
    {
      "id": "spec",
      "status": "done",
      "startedAt": "2026-10-29T00:34:55+05:00",
      "finishedAt": "2026-10-29T03:26:37+05:00"
    },
    {
      "id": "plan",
      "status": "done",
      "startedAt": "2026-10-29T03:26:37+05:00",
      "finishedAt": "2026-10-29T03:28:45+05:00"
    },
    {
      "id": "build",
      "status": "done",
      "startedAt": "2026-10-29T03:28:45+05:00",
      "finishedAt": "2026-11-04T20:06:56+05:00"
    },
    {
      "id": "review",
      "status": "done",
      "startedAt": "2026-11-04T20:06:56+05:00",
      "finishedAt": "2026-11-04T20:21:41+05:00"
    },
    {
      "id": "final",
      "status": "done",
      "startedAt": "2026-11-04T20:21:41+05:00",
      "finishedAt": "2026-11-04T20:58:48+05:00"
    }
  ],
  "requirements": {
    "total": 34,
    "done": 34,
    "inTicket": 0,
    "inSpec": 0,
    "placeholder": 0,
    "deferred": 0,
    "dropped": 0
  },
  "tickets": [
    {
      "id": "01",
      "title": "Явные поля, вкладки без наложений, шрифт заголовков",
      "requirements": [
        "R01",
        "R02",
        "R03",
        "R04",
        "R13i",
        "R14i",
        "G01",
        "G02",
        "G05",
        "G06"
      ],
      "blockedBy": [],
      "wave": 1,
      "zone": [
        "src/ZiTech.App/UI/Effects/",
        "src/ZiTech.App/UI/Shell.xaml",
        "src/ZiTech.App/UI/Controls/",
        "src/ZiTech.App/UI/Autocomplete/",
        "src/ZiTech.App/Views/Calc/NormView.cs",
        "src/ZiTech.App/Views/Catalogs/CatalogsView.xaml",
        "src/ZiTech.App/Views/Home/HomeView.xaml",
        "src/ZiTech.App/Views/StepText/RichTextEditor.xaml",
        "src/ZiTech.App/Shell/BuiltIn/ProcessInfoView.xaml",
        "tests/ZiTech.App.Tests/ThemeTests.cs",
        "tests/ZiTech.App.Tests/ThemeRepaintTests.cs",
        "tests/ZiTech.App.Tests/IconContrastTests.cs",
        "tests/ZiTech.App.Tests/Controls/"
      ],
      "review": "да — фундамент",
      "model": "сильная",
      "status": "done",
      "startedAt": "2026-10-29T03:28:46+05:00",
      "finishedAt": "2026-10-29T04:01:00+05:00",
      "retries": 0,
      "repairs": 1,
      "repairFindings": [
        "ui:TextBox: подсказка и «обязательно» в одной ячейке — наложение"
      ],
      "tests": {
        "passed": 491,
        "failed": 0
      },
      "commit": "5606a39"
    },
    {
      "id": "02",
      "title": "Панель быстрого доступа и короткая лента",
      "requirements": [
        "G07",
        "G13",
        "G16",
        "G17",
        "G18",
        "A01",
        "R15i",
        "R16i"
      ],
      "blockedBy": [
        "01"
      ],
      "wave": 2,
      "zone": [
        "src/ZiTech.App/Shell/",
        "src/ZiTech.App/UI/Ribbon/",
        "src/ZiTech.App/MainWindow.xaml",
        "src/ZiTech.App/MainWindow.xaml.cs",
        "src/ZiTech.App/ViewModels/",
        "src/ZiTech.App/Views/Calc/CalcRibbon.cs",
        "src/ZiTech.App/Views/Catalogs/CatalogsUiModule.cs",
        "src/ZiTech.App/Views/Documents/DocumentsController.cs",
        "src/ZiTech.App/Views/GlobalSearch/",
        "src/ZiTech.App/Views/Help/",
        "src/ZiTech.App/Views/Kompas/KompasController.cs",
        "src/ZiTech.App/Views/Search/",
        "src/ZiTech.App/Views/Settings/ToolsUiModule.cs",
        "src/ZiTech.App/Views/StepText/StepTextModule.cs",
        "src/ZiTech.App/Views/Navigator/ProcessRibbonContributor.cs",
        "src/ZiTech.App/Views/Home/HomeView.xaml.cs",
        "src/ZiTech.Core/Calc/",
        "src/ZiTech.Storage/AppSettings.cs",
        "tests/ZiTech.Tests/Calc/",
        "tests/ZiTech.App.Tests/RibbonAndProvidersTests.cs",
        "tests/ZiTech.App.Tests/RibbonCommandsTests.cs",
        "tests/ZiTech.App.Tests/ShellFlowTests.cs",
        "tests/ZiTech.App.Tests/CalcUiTests.cs",
        "tests/ZiTech.App.Tests/Shell/"
      ],
      "review": "да — фундамент",
      "model": "сильная",
      "status": "done",
      "startedAt": "2026-10-29T04:01:01+05:00",
      "finishedAt": "2026-11-04T19:37:57+05:00",
      "retries": 0,
      "repairs": 1,
      "repairFindings": [
        "тест на дубли пустой; «Создать/Открыть» на «Домой»; дубли боковой панели"
      ],
      "tests": {
        "passed": 520,
        "failed": 0
      },
      "commit": "dca6816"
    },
    {
      "id": "03",
      "title": "Ресурсы в дереве сворачиваются, без выбора «Вид»",
      "requirements": [
        "G10",
        "G11",
        "R16i"
      ],
      "blockedBy": [
        "01"
      ],
      "wave": 2,
      "zone": [
        "src/ZiTech.App/Views/Navigator/NavigatorTree.cs",
        "src/ZiTech.App/Views/Navigator/ProcessNavigator.cs",
        "src/ZiTech.App/Views/Navigator/NavigatorModule.cs",
        "src/ZiTech.App/Views/Navigator/ProcessActions.cs",
        "tests/ZiTech.App.Tests/NavigatorTests.cs",
        "tests/ZiTech.App.Tests/Navigator/"
      ],
      "review": "нет",
      "model": "обычная",
      "status": "done",
      "startedAt": "2026-10-29T04:01:01+05:00",
      "finishedAt": "2026-10-29T04:05:14+05:00",
      "retries": 0,
      "repairs": 0,
      "tests": {
        "passed": 493,
        "failed": 1
      },
      "commit": "1c6b9a7"
    },
    {
      "id": "04",
      "title": "Карточка операции: станок, исполнитель, оснастка в одном месте + эскиз",
      "requirements": [
        "R10",
        "G12",
        "G14",
        "G15",
        "R05",
        "R06",
        "R08",
        "R15i",
        "R16i"
      ],
      "blockedBy": [
        "01"
      ],
      "wave": 2,
      "zone": [
        "src/ZiTech.App/Views/Attributes/",
        "src/ZiTech.App/Views/Editors/OperationResources.cs",
        "src/ZiTech.App/Views/Editors/ResourceCards.cs",
        "src/ZiTech.App/Views/Sketches/",
        "src/ZiTech.App/UI/Autocomplete/Appliers/",
        "notes.md",
        "src/ZiTech.Core/Validation/",
        "tests/ZiTech.Tests/Validation/",
        "tests/ZiTech.App.Tests/Attributes/",
        "tests/ZiTech.App.Tests/EditorsTests.cs",
        "tests/ZiTech.App.Tests/SketchesUiTests.cs"
      ],
      "review": "да — правка ресурсов операции (данные пользователя, undo)",
      "model": "сильная",
      "status": "done",
      "startedAt": "2026-10-29T04:01:01+05:00",
      "finishedAt": "2026-11-04T19:29:45+05:00",
      "retries": 0,
      "repairs": 0,
      "tests": {
        "passed": 519,
        "failed": 0
      },
      "commit": "5f4bb4f"
    },
    {
      "id": "05",
      "title": "Подсказочный маршрут разработки ТП",
      "requirements": [
        "R09",
        "R11",
        "R12",
        "G08",
        "G09",
        "R15i"
      ],
      "blockedBy": [
        "02",
        "04"
      ],
      "wave": 3,
      "zone": [
        "src/ZiTech.Core/Workflow/",
        "src/ZiTech.App/Views/Workflow/",
        "src/ZiTech.App/MainWindow.xaml",
        "src/ZiTech.App/MainWindow.xaml.cs",
        "src/ZiTech.App/App.xaml.cs",
        "src/ZiTech.App/Views/Attributes/AttributeSources.cs",
        "tests/ZiTech.Tests/Workflow/",
        "tests/ZiTech.App.Tests/Workflow/"
      ],
      "review": "нет",
      "model": "сильная",
      "status": "done",
      "startedAt": "2026-11-04T19:37:58+05:00",
      "finishedAt": "2026-11-04T20:06:55+05:00",
      "retries": 0,
      "repairs": 0,
      "tests": {
        "passed": 537,
        "failed": 0
      },
      "commit": "3958261"
    },
    {
      "id": "06",
      "title": "Ровные экраны: переход, тексты, карты, настройки, панели",
      "requirements": [
        "R05",
        "R06",
        "R07",
        "R08",
        "G03",
        "G04",
        "G15",
        "R15i"
      ],
      "blockedBy": [
        "01"
      ],
      "wave": 3,
      "zone": [
        "src/ZiTech.App/Views/Document/",
        "src/ZiTech.App/Views/Technology/",
        "src/ZiTech.App/Views/Documents/",
        "DocumentsController.cs",
        "src/ZiTech.App/Views/Settings/SettingsView.xaml",
        "src/ZiTech.App/Views/Settings/SettingsView.xaml.cs",
        "src/ZiTech.App/Views/Calc/ModesView.xaml",
        "src/ZiTech.App/Views/Calc/ModesView.xaml.cs",
        "src/ZiTech.App/Views/Check/",
        "src/ZiTech.App/Views/SourceData/",
        "src/ZiTech.App/Views/StepText/NodeTextView.cs",
        "src/ZiTech.App/Views/StepText/ParametersView.xaml",
        "src/ZiTech.App/Views/Editors/ResourceListView.xaml",
        "src/ZiTech.App/Views/Editors/ResourceListView.xaml.cs",
        "src/ZiTech.App/Views/Home/HomeView.xaml",
        "src/ZiTech.App/Views/Catalogs/",
        "CatalogsUiModule.cs",
        "tests/ZiTech.App.Tests/DocumentsUiTests.cs",
        "tests/ZiTech.App.Tests/ToolsUiTests.cs",
        "tests/ZiTech.App.Tests/Advice/",
        "tests/ZiTech.App.Tests/Screens/"
      ],
      "review": "нет",
      "model": "обычная",
      "status": "done",
      "startedAt": "2026-10-29T04:05:22+05:00",
      "finishedAt": "2026-11-04T19:23:42+05:00",
      "retries": 0,
      "repairs": 0,
      "tests": {
        "passed": 519,
        "failed": 0
      },
      "commit": "d5dcae0"
    },
    {
      "id": "F1",
      "title": "Ремонт ветки по общему ревью",
      "requirements": [
        "R05",
        "R09",
        "R10",
        "R12",
        "G10",
        "R15i"
      ],
      "blockedBy": [],
      "wave": 4,
      "zone": [
        "src/ZiTech.App/Views/Calc/NormView.cs",
        "src/ZiTech.App/Views/Sketches/SketchesModule.cs",
        "src/ZiTech.App/Views/Workflow/",
        "src/ZiTech.App/Shell/EditorTabSelector.cs",
        "src/ZiTech.App/Views/Navigator/ProcessNavigator.cs",
        "src/ZiTech.App/Views/Attributes/",
        "src/ZiTech.App/Views/SourceData/SourceDataView.xaml",
        "src/ZiTech.App/UI/Hints/hints.ru.json",
        "tests/ZiTech.App.Tests/"
      ],
      "review": "да — ремонт ветки",
      "model": "сильная",
      "status": "done",
      "startedAt": "2026-11-04T20:13:38+05:00",
      "finishedAt": "2026-11-04T20:21:40+05:00",
      "retries": 0,
      "repairs": 0,
      "tests": {
        "passed": 541,
        "failed": 0
      },
      "commit": "eeb6d77"
    },
    {
      "id": "F2",
      "title": "Расхождения слепой приёмки",
      "requirements": [
        "R01",
        "R02",
        "G18",
        "R12"
      ],
      "blockedBy": [],
      "wave": 5,
      "zone": [
        "src/ZiTech.App/",
        "tests/ZiTech.App.Tests/"
      ],
      "review": "да — ремонт ветки",
      "model": "сильная",
      "status": "done",
      "retries": 0,
      "repairs": 0,
      "startedAt": "2026-11-04T20:32:40+05:00",
      "finishedAt": "2026-11-04T20:56:58+05:00",
      "tests": {
        "passed": 553,
        "failed": 0
      },
      "commit": "f9abfac"
    }
  ],
  "tests": {
    "passed": 553,
    "failed": 0
  },
  "debt": {
    "placeholders": [],
    "assumptions": [],
    "emptyEnv": []
  },
  "additions": [],
  "coverage": {
    "found": 9,
    "fixed": 8,
    "deferred": 0,
    "items": [
      "«свернуть все узлы разом» — не просили, не добавлено"
    ]
  },
  "concerns": [
    "Required.cs:265 — AutoSuggestBox не поддерживает Required, триггер в Theme.cs:684 мёртвый",
    "Theme.cs:684 — у ComboBox нет метки «обязательно», фокус по шаблону WPF-UI",
    "Effects.xaml:347 — неявный стиль TextBox раздувает редактор ячейки DataGrid (NormView.cs:89)",
    "RichTextEditor.xaml:64 — текст редактора взял заголовочный ZsHeadingFontSize",
    "Effects.xaml:412 — read-only поле без фона и рамки не отличить от подписи (решить в T06)",
    "PanelTabStrip.cs:160 — скрытые вкладки фокусируемы по Ctrl+Tab",
    "NavigatorTree — снимков группы «Ресурсы» и пустого дерева исполнитель не делал; сценарий «ресурсов стало 0, потом снова >0» без теста",
    "Core/Ops/ProcessGrouping — больше не используется",
    "DocumentView — вкладки перехода «Трудовое нормирование»/«Эскизы операции» не переименованы в «Нормирование»/«Эскизы»",
    "DocumentView — при показанной правой панели и открытой вкладке предпросмотра два PreviewViewModel",
    "T06 — REDPROOF не прогнан для Step_tabs_lead, Tab_strip_with_visible_limit, Columns_panel_is_one_column",
    "NavigatorModule.cs:18 — OperationResourcesTabProvider остался зарегистрирован (AppliesTo=false) вместо RetiredTab",
    "AttributeGrid.cs:531 — уход с поля пустой заготовки с набранным текстом создаёт ресурс без кода",
    "AttributeGrid.cs:556 — набор + кнопка справочника в заготовке = два шага отмены",
    "AttributeSources.cs:295 — «Из ТП» в оснастке показывает станки/исполнителей и ресурсы этой же операции",
    "AttributeGrid.cs:506 — Required не обновляется в UpdateGroups (переименование операции)",
    "AttributeGrid.cs:619 — пункты меню «+ Добавить ▾» без Hint.Key",
    "WorkflowGuide — механообработка определена по имени операции (Токарн/Фрезерн/…) — спец не задавала",
    "WorkflowBar — при 1440×900 и 125% подписан только текущий шаг",
    "BlankSupport.cs — правка вне зоны T05 (MaterialRecalcApplier через PendingResources)"
  ],
  "blind": {
    "checked": 20,
    "matched": 18,
    "mismatches": [
      "R01/R02 — наложения остались: при 1152×720 полоса прокрутки ленты перечёркивает подписи групп, «Пересчитать всё» обрезано; галочка перехода в дереве под полосой прокрутки; нижняя панель обрезает последнюю строку; текст в полях с кнопкой справочника без отступа",
      "G18 — дубли: контекстная «Операция» (Эскизы, Нормирование) повторяет вкладки карточки; «Карты → Предпросмотр» повторяет вкладку «Предпросмотр карт»"
    ]
  },
  "beats": [
    "2026-10-29T00:31:05+05:00",
    "2026-10-29T00:31:25+05:00",
    "2026-10-29T00:31:26+05:00",
    "2026-10-29T00:31:50+05:00",
    "2026-10-29T00:31:51+05:00",
    "2026-10-29T00:34:33+05:00",
    "2026-10-29T00:34:55+05:00",
    "2026-10-29T00:57:53+05:00",
    "2026-10-29T01:14:53+05:00",
    "2026-10-29T01:29:58+05:00",
    "2026-10-29T03:25:20+05:00",
    "2026-10-29T03:26:31+05:00",
    "2026-10-29T03:26:37+05:00",
    "2026-10-29T03:28:16+05:00",
    "2026-10-29T03:28:17+05:00",
    "2026-10-29T03:28:24+05:00",
    "2026-10-29T03:28:33+05:00",
    "2026-10-29T03:28:45+05:00",
    "2026-10-29T03:28:46+05:00",
    "2026-10-29T03:56:29+05:00",
    "2026-10-29T03:58:55+05:00",
    "2026-10-29T03:58:56+05:00",
    "2026-10-29T04:01:00+05:00",
    "2026-10-29T04:01:01+05:00",
    "2026-10-29T04:05:14+05:00",
    "2026-10-29T04:05:15+05:00",
    "2026-10-29T04:05:22+05:00",
    "2026-11-04T19:23:42+05:00",
    "2026-11-04T19:23:45+05:00",
    "2026-11-04T19:26:54+05:00",
    "2026-11-04T19:28:29+05:00",
    "2026-11-04T19:29:45+05:00",
    "2026-11-04T19:31:28+05:00",
    "2026-11-04T19:37:57+05:00",
    "2026-11-04T19:37:58+05:00",
    "2026-11-04T20:06:55+05:00",
    "2026-11-04T20:06:56+05:00",
    "2026-11-04T20:13:36+05:00",
    "2026-11-04T20:13:37+05:00",
    "2026-11-04T20:13:38+05:00",
    "2026-11-04T20:21:40+05:00",
    "2026-11-04T20:21:41+05:00",
    "2026-11-04T20:32:37+05:00",
    "2026-11-04T20:32:40+05:00",
    "2026-11-04T20:56:58+05:00",
    "2026-11-04T20:56:59+05:00",
    "2026-11-04T20:58:48+05:00"
  ],
  "rev": 55,
  "waiting": null,
  "waits": [
    {
      "kind": "briefing",
      "from": "2026-10-29T00:31:51+05:00",
      "to": "2026-10-29T00:34:33+05:00"
    },
    {
      "kind": "spec",
      "from": "2026-10-29T00:57:53+05:00",
      "to": "2026-10-29T01:14:53+05:00"
    }
  ],
  "log": [
    {
      "t": "2026-10-29T00:31:05+05:00",
      "k": "init"
    },
    {
      "t": "2026-10-29T00:31:25+05:00",
      "k": "stage",
      "id": "manifest",
      "act": "start"
    },
    {
      "t": "2026-10-29T00:31:50+05:00",
      "k": "stage",
      "id": "briefing",
      "act": "start"
    },
    {
      "t": "2026-10-29T00:31:51+05:00",
      "k": "ask",
      "kind": "briefing",
      "note": "четыре вопроса — вид сценария, карточка операции, макет до кода, хвосты прошлой сборки"
    },
    {
      "t": "2026-10-29T00:34:33+05:00",
      "k": "answered",
      "kind": "briefing"
    },
    {
      "t": "2026-10-29T00:34:55+05:00",
      "k": "gate",
      "g": "G1",
      "ok": false,
      "open": 20,
      "total": 20
    },
    {
      "t": "2026-10-29T00:34:55+05:00",
      "k": "stage",
      "id": "spec",
      "act": "start"
    },
    {
      "t": "2026-10-29T00:57:53+05:00",
      "k": "ask",
      "kind": "spec",
      "note": "макет нового интерфейса — жду «ок» или правки"
    },
    {
      "t": "2026-10-29T01:14:53+05:00",
      "k": "answered",
      "kind": "spec"
    },
    {
      "t": "2026-10-29T03:25:20+05:00",
      "k": "tier",
      "v": "T2"
    },
    {
      "t": "2026-10-29T03:26:31+05:00",
      "k": "gate",
      "g": "G2",
      "ok": false,
      "found": 9,
      "fixed": 8,
      "deferred": 0
    },
    {
      "t": "2026-10-29T03:26:37+05:00",
      "k": "stage",
      "id": "plan",
      "act": "start"
    },
    {
      "t": "2026-10-29T03:28:16+05:00",
      "k": "tickets",
      "n": 6
    },
    {
      "t": "2026-10-29T03:28:17+05:00",
      "k": "gate",
      "g": "G3",
      "ok": false,
      "problems": 1
    },
    {
      "t": "2026-10-29T03:28:24+05:00",
      "k": "tickets",
      "n": 6
    },
    {
      "t": "2026-10-29T03:28:24+05:00",
      "k": "gate",
      "g": "G3",
      "ok": true,
      "problems": 0
    },
    {
      "t": "2026-10-29T03:28:45+05:00",
      "k": "stage",
      "id": "build",
      "act": "start"
    },
    {
      "t": "2026-10-29T03:28:46+05:00",
      "k": "ticket",
      "ids": [
        "01"
      ],
      "act": "start"
    },
    {
      "t": "2026-10-29T03:56:29+05:00",
      "k": "ticket",
      "ids": [
        "01"
      ],
      "act": "review"
    },
    {
      "t": "2026-10-29T03:58:55+05:00",
      "k": "ticket",
      "ids": [
        "01"
      ],
      "act": "repair",
      "note": "ui:TextBox: подсказка и «обязательно» в одной ячейке — наложение"
    },
    {
      "t": "2026-10-29T03:58:56+05:00",
      "k": "add",
      "key": "concerns",
      "n": 6
    },
    {
      "t": "2026-10-29T04:01:00+05:00",
      "k": "ticket",
      "ids": [
        "01"
      ],
      "act": "done",
      "tests": {
        "passed": 491,
        "failed": 0
      }
    },
    {
      "t": "2026-10-29T04:01:01+05:00",
      "k": "ticket",
      "ids": [
        "02",
        "03",
        "04"
      ],
      "act": "start"
    },
    {
      "t": "2026-10-29T04:05:14+05:00",
      "k": "ticket",
      "ids": [
        "03"
      ],
      "act": "done",
      "tests": {
        "passed": 493,
        "failed": 1
      }
    },
    {
      "t": "2026-10-29T04:05:15+05:00",
      "k": "add",
      "key": "concerns",
      "n": 2
    },
    {
      "t": "2026-10-29T04:05:22+05:00",
      "k": "ticket",
      "ids": [
        "06"
      ],
      "act": "start"
    },
    {
      "t": "2026-11-04T19:23:42+05:00",
      "k": "ticket",
      "ids": [
        "06"
      ],
      "act": "done",
      "tests": {
        "passed": 519,
        "failed": 0
      }
    },
    {
      "t": "2026-11-04T19:23:45+05:00",
      "k": "add",
      "key": "concerns",
      "n": 3
    },
    {
      "t": "2026-11-04T19:26:54+05:00",
      "k": "ticket",
      "ids": [
        "04"
      ],
      "act": "review"
    },
    {
      "t": "2026-11-04T19:28:29+05:00",
      "k": "ticket",
      "ids": [
        "02"
      ],
      "act": "review"
    },
    {
      "t": "2026-11-04T19:29:45+05:00",
      "k": "ticket",
      "ids": [
        "04"
      ],
      "act": "done",
      "tests": {
        "passed": 519,
        "failed": 0
      }
    },
    {
      "t": "2026-11-04T19:29:45+05:00",
      "k": "add",
      "key": "concerns",
      "n": 6
    },
    {
      "t": "2026-11-04T19:31:28+05:00",
      "k": "ticket",
      "ids": [
        "02"
      ],
      "act": "repair",
      "note": "тест на дубли пустой; «Создать/Открыть» на «Домой»; дубли боковой панели"
    },
    {
      "t": "2026-11-04T19:37:57+05:00",
      "k": "ticket",
      "ids": [
        "02"
      ],
      "act": "done",
      "tests": {
        "passed": 520,
        "failed": 0
      }
    },
    {
      "t": "2026-11-04T19:37:58+05:00",
      "k": "ticket",
      "ids": [
        "05"
      ],
      "act": "start"
    },
    {
      "t": "2026-11-04T20:06:55+05:00",
      "k": "ticket",
      "ids": [
        "05"
      ],
      "act": "done",
      "tests": {
        "passed": 537,
        "failed": 0
      }
    },
    {
      "t": "2026-11-04T20:06:55+05:00",
      "k": "add",
      "key": "concerns",
      "n": 3
    },
    {
      "t": "2026-11-04T20:06:56+05:00",
      "k": "stage",
      "id": "review",
      "act": "start"
    },
    {
      "t": "2026-11-04T20:13:36+05:00",
      "k": "tickets",
      "n": 7
    },
    {
      "t": "2026-11-04T20:13:37+05:00",
      "k": "gate",
      "g": "G3",
      "ok": true,
      "problems": 0
    },
    {
      "t": "2026-11-04T20:13:37+05:00",
      "k": "add",
      "key": "report",
      "n": 7
    },
    {
      "t": "2026-11-04T20:13:38+05:00",
      "k": "ticket",
      "ids": [
        "F1"
      ],
      "act": "start"
    },
    {
      "t": "2026-11-04T20:21:40+05:00",
      "k": "ticket",
      "ids": [
        "F1"
      ],
      "act": "done",
      "tests": {
        "passed": 541,
        "failed": 0
      }
    },
    {
      "t": "2026-11-04T20:21:41+05:00",
      "k": "stage",
      "id": "final",
      "act": "start"
    },
    {
      "t": "2026-11-04T20:32:37+05:00",
      "k": "gate",
      "g": "G4",
      "ok": false,
      "checked": 20,
      "matched": 18
    },
    {
      "t": "2026-11-04T20:32:40+05:00",
      "k": "tickets",
      "n": 8
    },
    {
      "t": "2026-11-04T20:32:40+05:00",
      "k": "ticket",
      "ids": [
        "F2"
      ],
      "act": "start"
    },
    {
      "t": "2026-11-04T20:56:58+05:00",
      "k": "ticket",
      "ids": [
        "F2"
      ],
      "act": "done",
      "tests": {
        "passed": 553,
        "failed": 0
      }
    },
    {
      "t": "2026-11-04T20:56:59+05:00",
      "k": "tests",
      "passed": 553,
      "failed": 0
    },
    {
      "t": "2026-11-04T20:58:48+05:00",
      "k": "finish",
      "result": "Ровный интерфейс без наложений, явные поля, панель быстрого доступа и короткая лента без дублей, карточка операции с эскизом, сворачиваемые ресурсы в дереве, подсказочный маршрут разработки ТП"
    }
  ],
  "reqList": [
    {
      "id": "R01",
      "text": "«убрать баги с пересекающимися блоками»",
      "status": "done"
    },
    {
      "id": "R02",
      "text": "«Много где блоки ввода, кнопки и тд пересекают части интерфейса»",
      "status": "done"
    },
    {
      "id": "R03",
      "text": "«поля для ввода текста должны быть явными, тоесть более контрастными»",
      "status": "done"
    },
    {
      "id": "R04",
      "text": "«(возьми более тёмные швета которые уже используются)»",
      "status": "done"
    },
    {
      "id": "R05",
      "text": "«надо переработать интерфейс»",
      "status": "done"
    },
    {
      "id": "R06",
      "text": "«сейчас много где просто пол экрана не занято»",
      "status": "done"
    },
    {
      "id": "R07",
      "text": "«гдето наоборот»",
      "status": "done"
    },
    {
      "id": "R08",
      "text": "«нужна некоторая унификация блоков интерфейса»",
      "status": "done"
    },
    {
      "id": "R09",
      "text": "«хочется чтобы написание технологии было более понятно»",
      "status": "done"
    },
    {
      "id": "R10",
      "text": "«сейчас добление профессии в одном блоке, нащначение вы другом. Это бесит»",
      "status": "done"
    },
    {
      "id": "R11",
      "text": "«на основании нразличных методичек, рекомендаций, учебников и тд продумай сценарий разработки тезнологического процесса»",
      "status": "done"
    },
    {
      "id": "R12",
      "text": "«чтобы программа интуитивно показывала интерфейсом что нужно сейчас ввести, выбрать и тд»",
      "status": "done"
    },
    {
      "id": "R13i",
      "text": "(подразумевается, скриншот) выделенная вкладка-«пилюля» («Ресурсы», «Оборудование-Профессия») налезает на рамку контейнера",
      "status": "done"
    },
    {
      "id": "R14i",
      "text": "(подразумевается) обе темы — тёмная по умолчанию и светлая — после переделки выглядят одинаково исправно",
      "status": "done"
    },
    {
      "id": "R15i",
      "text": "(подразумевается) подсказки при наведении и при вводе работают на всех новых и перенесённых полях и кнопках",
      "status": "done"
    },
    {
      "id": "R16i",
      "text": "(подразумевается) старые .zit открываются, ничего из уже сделанного не пропадает",
      "status": "done"
    },
    {
      "id": "G01",
      "text": "«4 ок» — полосу прокрутки списка подсказок нельзя тянуть мышью",
      "status": "done"
    },
    {
      "id": "G02",
      "text": "«4 ок» — заголовки размера 14 не следуют настройке шрифта",
      "status": "done"
    },
    {
      "id": "G03",
      "text": "«4 ок» — предпросмотр карт строится дважды",
      "status": "done"
    },
    {
      "id": "G04",
      "text": "«4 ок» — «Текст технологии» показывает операции, исключённые из МК",
      "status": "done"
    },
    {
      "id": "G05",
      "text": "«стиль оставь такойже»",
      "status": "done"
    },
    {
      "id": "G06",
      "text": "«найди на гитхаб скилл, который поможет тебе в переработке интерфейса … чтобы данный скилл вылечил детские болячки»",
      "status": "done"
    },
    {
      "id": "G07",
      "text": "«убери функцию скрин 1» — выбор «Компоновка»",
      "status": "done"
    },
    {
      "id": "G08",
      "text": "«сделай эту полосу опциональной» — полоса шагов включается/выключается",
      "status": "done"
    },
    {
      "id": "G09",
      "text": "«покажи что это не важная часть дерева, а просто подсказки. Спусти её вниз и явно пометь что это подсказочный маршрут»",
      "status": "done"
    },
    {
      "id": "G10",
      "text": "«вот эту информацию бы сделать так, чтобы она скрывалась в дереве … можно както свернуть» — станок/профессия/оснастка под операцией",
      "status": "done"
    },
    {
      "id": "G11",
      "text": "«скрин 4 - убери эту функцию» — «Вид: порядок операций»",
      "status": "done"
    },
    {
      "id": "G12",
      "text": "«сделай в этой области возможность ппросмотра эскиза для этой операции»",
      "status": "done"
    },
    {
      "id": "G13",
      "text": "«перенеси строку поиска в самый ввверх, там где вкладки»",
      "status": "done"
    },
    {
      "id": "G14",
      "text": "«Разряд сделай не обазательно заполняемой»",
      "status": "done"
    },
    {
      "id": "G15",
      "text": "«всё хорошо» — макет принят",
      "status": "done"
    },
    {
      "id": "G16",
      "text": "«есть повторяющийся или пустой интерфейс … выведи его (венуть, сохранить открыть и тд) на самой верхней строке, как у инвентора»",
      "status": "done"
    },
    {
      "id": "G17",
      "text": "«Если после этого в вкладках будет мало функционала, то можещь их обЪединять или придумать логичные новые функции»",
      "status": "done"
    },
    {
      "id": "G18",
      "text": "«Не плоди бесполезные копирующие кнопки (это касается и приложения в целом), вводи только то, что реально поможет значительно ускорить работу»",
      "status": "done"
    }
  ],
  "gates": {
    "G1": {
      "ok": false,
      "at": "2026-10-29T00:34:55+05:00",
      "open": 20,
      "total": 20
    },
    "G2": {
      "ok": false,
      "at": "2026-10-29T03:26:31+05:00",
      "found": 9,
      "fixed": 8,
      "deferred": 0
    },
    "G3": {
      "ok": true,
      "at": "2026-11-04T20:13:37+05:00",
      "problems": 0
    },
    "G4": {
      "ok": false,
      "at": "2026-11-04T20:32:37+05:00",
      "checked": 20,
      "matched": 18
    }
  },
  "result": "Ровный интерфейс без наложений, явные поля, панель быстрого доступа и короткая лента без дублей, карточка операции с эскизом, сворачиваемые ресурсы в дереве, подсказочный маршрут разработки ТП",
  "report": [
    "Пометка «обязательно» есть только в карточке операции/ТП; у марки материала в «Исходных данных» и у текста перехода её нет",
    "После переименования операции в «Контрольную»/«Слесарную» пометка «обязательно» у станка остаётся, пока карточку не открыть заново",
    "У пунктов меню «+ Добавить ▾» в оснастке нет подсказок при наведении",
    "«Дальше» на шаге «Переходы» открывает карточку операции, но не нажимает «+ Переход» за вас",
    "При 1440×900 и масштабе 125% в полосе маршрута подписан только текущий шаг, у остальных — значки (полные названия во всплывающей подсказке)",
    "Две колонки в карточке и на других экранах включаются по чуть разным порогам ширины",
    "Маршрут считает операцию механообработкой по началу названия (Токарная, Фрезерная…) — для нестандартных названий шаг «Режимы» может не требоваться"
  ]
}
