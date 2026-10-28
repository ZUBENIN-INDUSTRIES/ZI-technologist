window.STATE =
{
  "version": 2,
  "slug": "ui-hints-standards",
  "dir": "2026-10-26-ui-hints-standards",
  "title": "Новый интерфейс, подсказки и справочники стандартов",
  "mode": "semi",
  "depth": "normal",
  "tier": "T3",
  "briefFile": "2026-10-26-brief.md",
  "memoryFile": "AGENTS.md",
  "memoryOwner": "autopilot",
  "skillDir": "C:/Users/user/.claude/skills/autopilot",
  "baseCommit": "bee46f3",
  "startedAt": "2026-10-26T02:48:48+05:00",
  "updatedAt": "2026-10-28T23:11:40+05:00",
  "finishedAt": "2026-10-28T23:11:40+05:00",
  "stages": [
    {
      "id": "preflight",
      "status": "done",
      "startedAt": "2026-10-26T02:48:48+05:00",
      "finishedAt": "2026-10-26T02:48:56+05:00"
    },
    {
      "id": "manifest",
      "status": "done",
      "startedAt": "2026-10-26T02:48:56+05:00",
      "finishedAt": "2026-10-26T02:49:26+05:00"
    },
    {
      "id": "briefing",
      "status": "done",
      "startedAt": "2026-10-26T02:49:26+05:00",
      "finishedAt": "2026-10-26T02:54:46+05:00"
    },
    {
      "id": "spec",
      "status": "done",
      "startedAt": "2026-10-26T02:54:46+05:00",
      "finishedAt": "2026-10-26T03:05:17+05:00"
    },
    {
      "id": "plan",
      "status": "done",
      "startedAt": "2026-10-26T03:05:17+05:00",
      "finishedAt": "2026-10-26T03:09:28+05:00"
    },
    {
      "id": "build",
      "status": "done",
      "startedAt": "2026-10-26T03:09:28+05:00",
      "finishedAt": "2026-10-28T20:39:58+05:00"
    },
    {
      "id": "review",
      "status": "done",
      "startedAt": "2026-10-28T20:39:58+05:00",
      "finishedAt": "2026-10-28T22:29:38+05:00"
    },
    {
      "id": "final",
      "status": "done",
      "startedAt": "2026-10-28T22:29:38+05:00",
      "finishedAt": "2026-10-28T23:11:40+05:00"
    }
  ],
  "requirements": {
    "total": 20,
    "done": 20,
    "inTicket": 0,
    "inSpec": 0,
    "placeholder": 0,
    "deferred": 0,
    "dropped": 0
  },
  "tickets": [
    {
      "id": "01",
      "title": "Тёмная и светлая тема, шрифт везде",
      "requirements": [
        "R01.1",
        "G02",
        "R17i"
      ],
      "blockedBy": [],
      "wave": 1,
      "zone": [
        "src/ZiTech.App/UI/",
        "src/ZiTech.App/App.xaml",
        "*.xaml",
        "src/ZiTech.Storage/AppSettings.cs",
        "src/ZiTech.App/Views/Settings/",
        "tests/ZiTech.App.Tests/"
      ],
      "review": "да — фундамент",
      "model": "сильная",
      "status": "done",
      "startedAt": "2026-10-26T03:09:29+05:00",
      "finishedAt": "2026-10-26T03:32:56+05:00",
      "retries": 0,
      "repairs": 1,
      "repairFindings": [
        "общий способ темизировать Popup в UI/Effects; тест без рефлексии к SuggestPopup"
      ],
      "tests": {
        "passed": 369,
        "failed": 0
      },
      "commit": "09cae84"
    },
    {
      "id": "02",
      "title": "Данные стандартных справочников",
      "requirements": [
        "R05",
        "R06",
        "R07",
        "R08",
        "R09",
        "R12",
        "R13",
        "R15"
      ],
      "blockedBy": [],
      "wave": 1,
      "zone": [
        "src/ZiTech.Catalogs/StandardData/",
        "docs/standards.md"
      ],
      "review": "нет",
      "model": "сильная",
      "status": "done",
      "startedAt": "2026-10-26T03:09:29+05:00",
      "finishedAt": "2026-10-26T14:12:26+05:00",
      "retries": 0,
      "repairs": 0,
      "tests": {
        "passed": 225,
        "failed": 0
      },
      "commit": "639b6e9"
    },
    {
      "id": "03",
      "title": "Стандартный слой справочников, поиск подсказок, советник",
      "requirements": [
        "R10",
        "R04",
        "R15",
        "G01"
      ],
      "blockedBy": [],
      "wave": 1,
      "zone": [
        "src/ZiTech.Catalogs/Standard/",
        "src/ZiTech.Catalogs/Suggest/",
        "src/ZiTech.Catalogs/SqliteCatalogStore.cs",
        "src/ZiTech.Catalogs/CatalogModels.cs",
        "src/ZiTech.Catalogs/CatalogsModule.cs",
        "src/ZiTech.Catalogs/CatalogSuggestions.cs",
        "src/ZiTech.Catalogs/ZiTech.Catalogs.csproj",
        "src/ZiTech.Core/Model/TechProcess.cs",
        "DismissedAdvice",
        "tests/ZiTech.Tests/Catalogs/",
        "docs/adr/"
      ],
      "review": "да — фундамент",
      "model": "сильная",
      "status": "done",
      "startedAt": "2026-10-26T03:09:29+05:00",
      "finishedAt": "2026-10-26T03:31:37+05:00",
      "retries": 0,
      "repairs": 1,
      "repairFindings": [
        "правило советов с альтернативами через ;"
      ],
      "tests": {
        "passed": 369,
        "failed": 0
      },
      "commit": "5e4e822"
    },
    {
      "id": "04",
      "title": "Окно по макету",
      "requirements": [
        "R01",
        "R01.2",
        "R01.3"
      ],
      "blockedBy": [
        "01",
        "03"
      ],
      "wave": 2,
      "zone": [
        "src/ZiTech.App/MainWindow.*",
        "src/ZiTech.App/Shell/",
        "src/ZiTech.App/UI/Ribbon/",
        "src/ZiTech.App/Views/Document/",
        "src/ZiTech.App/Views/Navigator/",
        "src/ZiTech.App/Views/Documents/",
        "src/ZiTech.App/Views/Kompas/",
        "src/ZiTech.App/Views/Technology/",
        "src/ZiTech.App/Views/GlobalSearch/",
        "src/ZiTech.App/App.xaml.cs",
        "tests/ZiTech.App.Tests/ShellFlowTests.cs",
        "tests/ZiTech.App.Tests/NavigatorTests.cs",
        "tests/ZiTech.App.Tests/RibbonAndProvidersTests.cs",
        "tests/ZiTech.App.Tests/CompositionTests.cs",
        "tests/ZiTech.App.Tests/Shell/"
      ],
      "review": "да — фундамент",
      "model": "сильная",
      "status": "done",
      "startedAt": "2026-10-26T03:32:57+05:00",
      "finishedAt": "2026-10-26T14:35:48+05:00",
      "retries": 0,
      "repairs": 1,
      "repairFindings": [
        "Текст технологии — из того же источника, что маршрутная карта"
      ],
      "tests": {
        "passed": 388,
        "failed": 0
      },
      "commit": "9b5061c"
    },
    {
      "id": "05",
      "title": "Вкладка «Атрибуты»",
      "requirements": [
        "R01.3",
        "R01"
      ],
      "blockedBy": [
        "04"
      ],
      "wave": 3,
      "zone": [
        "src/ZiTech.App/Views/Attributes/",
        "src/ZiTech.App/Views/Editors/",
        "src/ZiTech.App/Views/Calc/OperationInfo*",
        "App.xaml.cs",
        "src/ZiTech.App/UI/Hints/Hint.cs",
        "src/ZiTech.App/UI/Autocomplete/Autocomplete.cs",
        "tests/ZiTech.App.Tests/EditorsTests.cs",
        "tests/ZiTech.App.Tests/Attributes/"
      ],
      "review": "нет",
      "model": "обычная",
      "status": "done",
      "startedAt": "2026-10-26T14:35:50+05:00",
      "finishedAt": "2026-10-26T14:47:28+05:00",
      "retries": 0,
      "repairs": 0,
      "tests": {
        "passed": 406,
        "failed": 0
      },
      "commit": "6c7940f"
    },
    {
      "id": "06",
      "title": "Подсказки при вводе везде",
      "requirements": [
        "R04",
        "R10",
        "R11",
        "R06"
      ],
      "blockedBy": [
        "03",
        "05"
      ],
      "wave": 4,
      "zone": [
        "src/ZiTech.App/UI/Autocomplete/",
        "src/ZiTech.App/Views/Catalogs/",
        "src/ZiTech.App/Views/StepText/",
        "src/ZiTech.App/Views/Calc/",
        "Suggest.Field",
        "ISuggestionSource",
        "Views/Editors/",
        "Views/Attributes/",
        "tests/ZiTech.App.Tests/",
        "Views/SourceData/"
      ],
      "review": "нет",
      "model": "обычная",
      "status": "done",
      "startedAt": "2026-10-26T14:47:48+05:00",
      "finishedAt": "2026-10-26T15:07:29+05:00",
      "retries": 0,
      "repairs": 0,
      "tests": {
        "passed": 422,
        "failed": 0
      },
      "commit": "d6963a6"
    },
    {
      "id": "07",
      "title": "Выбор заготовки и материала с автоматическим расчётом",
      "requirements": [
        "R12",
        "R13",
        "R14"
      ],
      "blockedBy": [
        "03",
        "05",
        "06"
      ],
      "wave": 5,
      "zone": [
        "src/ZiTech.Core/Calc/",
        "src/ZiTech.Core/Model/",
        "MaterialRow",
        "BlankShape",
        "src/ZiTech.App/Views/SourceData/",
        "IAttributeSource",
        "src/ZiTech.Documents/",
        "tests/ZiTech.Tests/Calc/",
        "tests/ZiTech.App.Tests/",
        "src/ZiTech.App/Views/Catalogs/",
        "src/ZiTech.Catalogs/CatalogSuggestions.cs",
        "tests/ZiTech.Tests/Catalogs/"
      ],
      "review": "нет",
      "model": "обычная",
      "status": "done",
      "startedAt": "2026-10-28T20:00:00+05:00",
      "finishedAt": "2026-10-28T20:14:26+05:00",
      "retries": 0,
      "repairs": 0,
      "tests": {
        "passed": 452,
        "failed": 0
      },
      "commit": "239a534"
    },
    {
      "id": "08",
      "title": "Советы «после этой операции обычно следует…»",
      "requirements": [
        "R15",
        "R11"
      ],
      "blockedBy": [
        "03",
        "04"
      ],
      "wave": 3,
      "zone": [
        "src/ZiTech.App/Views/Check/",
        "src/ZiTech.App/Views/Navigator/ProcessActions.cs",
        "ProcessRibbonContributor",
        "tests/ZiTech.App.Tests/Advice/"
      ],
      "review": "нет",
      "model": "обычная",
      "status": "done",
      "startedAt": "2026-10-26T14:35:50+05:00",
      "finishedAt": "2026-10-26T14:47:29+05:00",
      "retries": 0,
      "repairs": 0,
      "tests": {
        "passed": 406,
        "failed": 0
      },
      "commit": "2d20ff3"
    },
    {
      "id": "09",
      "title": "Подсказки при наведении на всё",
      "requirements": [
        "R02",
        "R03",
        "G03",
        "R15"
      ],
      "blockedBy": [
        "04",
        "05",
        "06",
        "07",
        "08"
      ],
      "wave": 6,
      "zone": [
        "src/ZiTech.App/UI/Hints/",
        "hints.ru.json",
        "Hint.Key",
        "src/ZiTech.App/Shell/Ribbon.cs",
        "src/ZiTech.App/UI/Ribbon/",
        "HintKey",
        "tests/ZiTech.App.Tests/"
      ],
      "review": "нет",
      "model": "обычная",
      "status": "done",
      "startedAt": "2026-10-28T20:14:18+05:00",
      "finishedAt": "2026-10-28T20:39:56+05:00",
      "retries": 0,
      "repairs": 0,
      "tests": {
        "passed": 466,
        "failed": 0
      },
      "commit": "d40978a"
    },
    {
      "id": "F1",
      "title": "Ремонт ветки по общему ревью",
      "requirements": [
        "R06",
        "R12",
        "G01",
        "R01.3",
        "R01.1"
      ],
      "blockedBy": [],
      "wave": 7,
      "zone": [
        "src/ZiTech.Catalogs/Suggest/SuggestionService.cs",
        "src/ZiTech.Documents/Forms/RouteCardForm.cs",
        "src/ZiTech.App/UI/Ribbon/RibbonBar.cs",
        "src/ZiTech.App/Views/Check/CheckPanel.cs",
        "src/ZiTech.App/Views/Documents/PageVisual.cs",
        "tests/ZiTech.Tests/",
        "tests/ZiTech.App.Tests/"
      ],
      "review": "да — ремонт ветки",
      "model": "сильная",
      "status": "done",
      "startedAt": "2026-10-28T20:45:54+05:00",
      "finishedAt": "2026-10-28T22:29:15+05:00",
      "retries": 0,
      "repairs": 0,
      "tests": {
        "passed": 472,
        "failed": 0
      },
      "commit": "925f6bc"
    },
    {
      "id": "F2",
      "title": "Расхождения приёмки вслепую",
      "requirements": [
        "R04",
        "R14",
        "R10",
        "G03",
        "R01"
      ],
      "blockedBy": [],
      "wave": 8,
      "zone": [
        "src/ZiTech.App/UI/Autocomplete/",
        "src/ZiTech.App/Views/SourceData/",
        "src/ZiTech.Core/Calc/",
        "src/ZiTech.App/Views/Catalogs/",
        "src/ZiTech.App/Views/Attributes/",
        "src/ZiTech.App/Views/Check/",
        "src/ZiTech.App/UI/Hints/",
        "src/ZiTech.App/Views/Calc/",
        "src/ZiTech.App/Views/Navigator/ProcessRibbonContributor.cs",
        "tests/ZiTech.Tests/",
        "tests/ZiTech.App.Tests/"
      ],
      "review": "да — ремонт ветки",
      "model": "сильная",
      "status": "done",
      "retries": 0,
      "repairs": 0,
      "startedAt": "2026-10-28T22:46:02+05:00",
      "finishedAt": "2026-10-28T23:10:30+05:00",
      "tests": {
        "passed": 482,
        "failed": 0
      },
      "commit": "c2d8a28"
    }
  ],
  "tests": {
    "passed": 482,
    "failed": 0
  },
  "debt": {
    "placeholders": [],
    "assumptions": [],
    "emptyEnv": []
  },
  "additions": [],
  "coverage": {
    "found": 6,
    "fixed": 6,
    "deferred": 0,
    "items": []
  },
  "concerns": [
    "Palette.cs:66-75 — 4 цвета светлой темы получены смешением, в макете их нет",
    "CheckPanel.cs:99 — SeverityConverter не обновляет цвет при смене темы",
    "GenerateWindow.xaml.cs:17, PageVisual.cs:171 — снимок кисти не обновляется при смене темы",
    "MainWindow.xaml:31, RichTextEditor.xaml:52,63, заголовки FontSize=14 — не следуют настройке шрифта",
    "ThemeTests.cs:280 — проверка шрифта .Take(8) неполная",
    "SettingsViewModel.cs:8-13 — summary не над своим типом",
    "ToolsUiModule.cs:37 — тема/шрифт применяются в конструкторе SettingsRibbon, а не в OnStartup",
    "Theme.cs:229-240 — без ApplicationThemeManager рамка окна в светлой теме может остаться тёмной",
    "SqliteCatalogStore.cs:55 — нет теста миграции старой catalogs.db",
    "SuggestionService.cs:76, EmbeddedStandardCatalog.cs:173 — нормализация на каждое нажатие, нет кэша",
    "SuggestionService.cs:70 — окно 300 своих записей до ранжирования может потерять совпадения",
    "EmbeddedStandardCatalogTests.cs:91 — нет проверки связей между наборами (SuggestCode, ProfessionCodes)",
    "EmbeddedStandardCatalog.cs:295 — флаг verify теряется при загрузке",
    "NextOperationAdvisor.cs — пустые элементы в Suggest/SuggestCode сдвигают коды",
    "NextOperationAdvisor.cs — «Не советовать» скрывает одну альтернативу, остальные остаются",
    "Layout.cs:569 — компоновка в AppSettings.Extra, а не Layout.Preset (отступление без D##)",
    "RibbonBar.cs:1098 — выбор узла переключает ленту на контекстную вкладку, уводя с текущей",
    "ShellModule.cs:917 — регистрация 6 пунктов боковой панели жёстким циклом",
    "RibbonBar.cs:1201 — HintKey хранится в Button.Tag (Tag занят в строке пути)",
    "MainWindow.xaml.cs:324, ProcessNavigator.cs, KompasLinkPanel.cs, GlobalSearchBox.cs — новые кнопки без ключа подсказки",
    "GlobalSearchModel.cs, App.xaml.cs:9 — модули подключены не в стиле services.AddX()",
    "DocumentsUiModule.cs:1569 — предпросмотр строится дважды (вкладка + скрытая панель)",
    "StatusItems.cs:516 — «Добавлено объектов» вместо «Изменено объектов» из макета",
    "нет теста подсветки строк выбранного перехода в «Предпросмотре карт»",
    "TechnologyText.Build не учитывает ExcludedOperations карты МК",
    "TechnologyText HighlightIds — строка Б не подсвечивается при выборе профессии",
    "T08: тесты советов написаны после кода, красными не проверены",
    "T05: process.info снята провайдером-пустышкой RetiredTab",
    "T06: шаблоны переходов со StepKind «all» скрыты при известном виде операции (фильтр SuggestionService)",
    "T06: Ctrl+Space не покрыт автотестом",
    "T07: тесты SourceDataBlankTests написаны после кода",
    "T07: MaterialApplier (T06) перекрыт MaterialRecalcApplier и не используется",
    "T07: подсказка blank.size не учитывает стандарт; строка заготовки только в ОК, в МК — BlankCode",
    "T09: модальные диалоги проверены тестом по XAML, а не живым обходом",
    "T09: поля карточки справочника делят ключ catalogs.field"
  ],
  "blind": {
    "checked": 10,
    "matched": 5,
    "mismatches": [
      "R04 — Enter по подсвеченной первой строке записывает введённый текст «Ток», а не «Токарь», код не меняется",
      "R14 — размер заготовки ставится только кнопкой «Подобрать размер», без неё масса и норма пустые",
      "R10 — в окне «Справочники» «Все записи» показывает «Справочник пуст», хотя стандартные записи есть",
      "G03 — поля атрибутов, ячейки материалов и панель советов не видны в UI Automation",
      "R01 — в ленте нет «Заготовка и КИМ» (Расчёты) и группы «Ресурсы» (Техпроцесс)"
    ]
  },
  "beats": [
    "2026-10-26T02:48:48+05:00",
    "2026-10-26T02:48:56+05:00",
    "2026-10-26T02:49:10+05:00",
    "2026-10-26T02:49:26+05:00",
    "2026-10-26T02:49:38+05:00",
    "2026-10-26T02:54:44+05:00",
    "2026-10-26T02:54:46+05:00",
    "2026-10-26T03:05:16+05:00",
    "2026-10-26T03:05:17+05:00",
    "2026-10-26T03:08:35+05:00",
    "2026-10-26T03:08:36+05:00",
    "2026-10-26T03:08:37+05:00",
    "2026-10-26T03:09:02+05:00",
    "2026-10-26T03:09:03+05:00",
    "2026-10-26T03:09:13+05:00",
    "2026-10-26T03:09:28+05:00",
    "2026-10-26T03:09:29+05:00",
    "2026-10-26T03:26:22+05:00",
    "2026-10-26T03:26:23+05:00",
    "2026-10-26T03:29:07+05:00",
    "2026-10-26T03:29:08+05:00",
    "2026-10-26T03:29:31+05:00",
    "2026-10-26T03:29:32+05:00",
    "2026-10-26T03:31:37+05:00",
    "2026-10-26T03:31:38+05:00",
    "2026-10-26T03:32:56+05:00",
    "2026-10-26T03:32:57+05:00",
    "2026-10-26T14:12:26+05:00",
    "2026-10-26T14:12:30+05:00",
    "2026-10-26T14:27:10+05:00",
    "2026-10-26T14:29:58+05:00",
    "2026-10-26T14:29:59+05:00",
    "2026-10-26T14:35:48+05:00",
    "2026-10-26T14:35:49+05:00",
    "2026-10-26T14:35:50+05:00",
    "2026-10-26T14:47:28+05:00",
    "2026-10-26T14:47:29+05:00",
    "2026-10-26T14:47:30+05:00",
    "2026-10-26T14:47:46+05:00",
    "2026-10-26T14:47:47+05:00",
    "2026-10-26T14:47:48+05:00",
    "2026-10-26T15:07:29+05:00",
    "2026-10-26T15:07:30+05:00",
    "2026-10-28T20:00:00+05:00",
    "2026-10-28T20:14:16+05:00",
    "2026-10-28T20:14:17+05:00",
    "2026-10-28T20:14:18+05:00",
    "2026-10-28T20:14:26+05:00",
    "2026-10-28T20:39:56+05:00",
    "2026-10-28T20:39:57+05:00",
    "2026-10-28T20:39:58+05:00",
    "2026-10-28T20:45:52+05:00",
    "2026-10-28T20:45:53+05:00",
    "2026-10-28T20:45:54+05:00",
    "2026-10-28T20:53:02+05:00",
    "2026-10-28T22:29:15+05:00",
    "2026-10-28T22:29:38+05:00",
    "2026-10-28T22:42:08+05:00",
    "2026-10-28T22:46:00+05:00",
    "2026-10-28T22:46:01+05:00",
    "2026-10-28T22:46:02+05:00",
    "2026-10-28T23:08:28+05:00",
    "2026-10-28T23:10:30+05:00",
    "2026-10-28T23:10:31+05:00",
    "2026-10-28T23:11:40+05:00"
  ],
  "rev": 70,
  "waiting": null,
  "waits": [
    {
      "kind": "briefing",
      "from": "2026-10-26T02:49:38+05:00",
      "to": "2026-10-26T02:54:44+05:00"
    }
  ],
  "log": [
    {
      "t": "2026-10-26T02:48:48+05:00",
      "k": "init"
    },
    {
      "t": "2026-10-26T02:48:56+05:00",
      "k": "stage",
      "id": "manifest",
      "act": "start"
    },
    {
      "t": "2026-10-26T02:49:26+05:00",
      "k": "stage",
      "id": "briefing",
      "act": "start"
    },
    {
      "t": "2026-10-26T02:49:38+05:00",
      "k": "ask",
      "kind": "briefing",
      "note": "четыре вопроса — тема, верх окна, стандартные справочники, хвосты прошлой сборки"
    },
    {
      "t": "2026-10-26T02:54:44+05:00",
      "k": "answered",
      "kind": "briefing"
    },
    {
      "t": "2026-10-26T02:54:46+05:00",
      "k": "gate",
      "g": "G1",
      "ok": false,
      "open": 19,
      "total": 20
    },
    {
      "t": "2026-10-26T02:54:46+05:00",
      "k": "stage",
      "id": "spec",
      "act": "start"
    },
    {
      "t": "2026-10-26T03:05:16+05:00",
      "k": "gate",
      "g": "G2",
      "ok": true,
      "found": 6,
      "fixed": 6,
      "deferred": 0
    },
    {
      "t": "2026-10-26T03:05:17+05:00",
      "k": "stage",
      "id": "plan",
      "act": "start"
    },
    {
      "t": "2026-10-26T03:08:35+05:00",
      "k": "tier",
      "v": "T3"
    },
    {
      "t": "2026-10-26T03:08:36+05:00",
      "k": "tickets",
      "n": 9
    },
    {
      "t": "2026-10-26T03:08:37+05:00",
      "k": "gate",
      "g": "G3",
      "ok": false,
      "problems": 3
    },
    {
      "t": "2026-10-26T03:09:02+05:00",
      "k": "tickets",
      "n": 9
    },
    {
      "t": "2026-10-26T03:09:03+05:00",
      "k": "gate",
      "g": "G3",
      "ok": true,
      "problems": 0
    },
    {
      "t": "2026-10-26T03:09:28+05:00",
      "k": "stage",
      "id": "build",
      "act": "start"
    },
    {
      "t": "2026-10-26T03:09:29+05:00",
      "k": "ticket",
      "ids": [
        "01",
        "02",
        "03"
      ],
      "act": "start"
    },
    {
      "t": "2026-10-26T03:26:22+05:00",
      "k": "ticket",
      "ids": [
        "01"
      ],
      "act": "review"
    },
    {
      "t": "2026-10-26T03:26:23+05:00",
      "k": "ticket",
      "ids": [
        "03"
      ],
      "act": "review"
    },
    {
      "t": "2026-10-26T03:29:07+05:00",
      "k": "ticket",
      "ids": [
        "01"
      ],
      "act": "repair",
      "note": "общий способ темизировать Popup в UI/Effects; тест без рефлексии к SuggestPopup"
    },
    {
      "t": "2026-10-26T03:29:08+05:00",
      "k": "add",
      "key": "concerns",
      "n": 8
    },
    {
      "t": "2026-10-26T03:29:31+05:00",
      "k": "ticket",
      "ids": [
        "03"
      ],
      "act": "repair",
      "note": "правило советов с альтернативами через ;"
    },
    {
      "t": "2026-10-26T03:29:32+05:00",
      "k": "add",
      "key": "concerns",
      "n": 5
    },
    {
      "t": "2026-10-26T03:31:37+05:00",
      "k": "ticket",
      "ids": [
        "03"
      ],
      "act": "done",
      "tests": {
        "passed": 369,
        "failed": 0
      }
    },
    {
      "t": "2026-10-26T03:31:38+05:00",
      "k": "add",
      "key": "concerns",
      "n": 2
    },
    {
      "t": "2026-10-26T03:32:56+05:00",
      "k": "ticket",
      "ids": [
        "01"
      ],
      "act": "done",
      "tests": {
        "passed": 369,
        "failed": 0
      }
    },
    {
      "t": "2026-10-26T03:32:57+05:00",
      "k": "ticket",
      "ids": [
        "04"
      ],
      "act": "start"
    },
    {
      "t": "2026-10-26T14:12:26+05:00",
      "k": "ticket",
      "ids": [
        "02"
      ],
      "act": "done",
      "tests": {
        "passed": 225,
        "failed": 0
      }
    },
    {
      "t": "2026-10-26T14:12:30+05:00",
      "k": "add",
      "key": "report",
      "n": 2
    },
    {
      "t": "2026-10-26T14:27:10+05:00",
      "k": "ticket",
      "ids": [
        "04"
      ],
      "act": "review"
    },
    {
      "t": "2026-10-26T14:29:58+05:00",
      "k": "ticket",
      "ids": [
        "04"
      ],
      "act": "repair",
      "note": "Текст технологии — из того же источника, что маршрутная карта"
    },
    {
      "t": "2026-10-26T14:29:59+05:00",
      "k": "add",
      "key": "concerns",
      "n": 9
    },
    {
      "t": "2026-10-26T14:35:48+05:00",
      "k": "ticket",
      "ids": [
        "04"
      ],
      "act": "done",
      "tests": {
        "passed": 388,
        "failed": 0
      }
    },
    {
      "t": "2026-10-26T14:35:49+05:00",
      "k": "add",
      "key": "concerns",
      "n": 2
    },
    {
      "t": "2026-10-26T14:35:50+05:00",
      "k": "ticket",
      "ids": [
        "05",
        "08"
      ],
      "act": "start"
    },
    {
      "t": "2026-10-26T14:47:28+05:00",
      "k": "ticket",
      "ids": [
        "05"
      ],
      "act": "done",
      "tests": {
        "passed": 406,
        "failed": 0
      }
    },
    {
      "t": "2026-10-26T14:47:29+05:00",
      "k": "ticket",
      "ids": [
        "08"
      ],
      "act": "done",
      "tests": {
        "passed": 406,
        "failed": 0
      }
    },
    {
      "t": "2026-10-26T14:47:30+05:00",
      "k": "add",
      "key": "concerns",
      "n": 2
    },
    {
      "t": "2026-10-26T14:47:46+05:00",
      "k": "tickets",
      "n": 9
    },
    {
      "t": "2026-10-26T14:47:47+05:00",
      "k": "gate",
      "g": "G3",
      "ok": true,
      "problems": 0
    },
    {
      "t": "2026-10-26T14:47:48+05:00",
      "k": "ticket",
      "ids": [
        "06"
      ],
      "act": "start"
    },
    {
      "t": "2026-10-26T15:07:29+05:00",
      "k": "ticket",
      "ids": [
        "06"
      ],
      "act": "done",
      "tests": {
        "passed": 422,
        "failed": 0
      }
    },
    {
      "t": "2026-10-26T15:07:30+05:00",
      "k": "add",
      "key": "concerns",
      "n": 2
    },
    {
      "t": "2026-10-28T20:00:00+05:00",
      "k": "ticket",
      "ids": [
        "07"
      ],
      "act": "start"
    },
    {
      "t": "2026-10-28T20:14:16+05:00",
      "k": "add",
      "key": "report",
      "n": 1
    },
    {
      "t": "2026-10-28T20:14:17+05:00",
      "k": "add",
      "key": "concerns",
      "n": 3
    },
    {
      "t": "2026-10-28T20:14:18+05:00",
      "k": "ticket",
      "ids": [
        "09"
      ],
      "act": "start"
    },
    {
      "t": "2026-10-28T20:14:26+05:00",
      "k": "ticket",
      "ids": [
        "07"
      ],
      "act": "done",
      "tests": {
        "passed": 452,
        "failed": 0
      }
    },
    {
      "t": "2026-10-28T20:39:56+05:00",
      "k": "ticket",
      "ids": [
        "09"
      ],
      "act": "done",
      "tests": {
        "passed": 466,
        "failed": 0
      }
    },
    {
      "t": "2026-10-28T20:39:56+05:00",
      "k": "add",
      "key": "concerns",
      "n": 2
    },
    {
      "t": "2026-10-28T20:39:57+05:00",
      "k": "add",
      "key": "report",
      "n": 1
    },
    {
      "t": "2026-10-28T20:39:58+05:00",
      "k": "stage",
      "id": "review",
      "act": "start"
    },
    {
      "t": "2026-10-28T20:45:52+05:00",
      "k": "tickets",
      "n": 10
    },
    {
      "t": "2026-10-28T20:45:52+05:00",
      "k": "gate",
      "g": "G3",
      "ok": true,
      "problems": 0
    },
    {
      "t": "2026-10-28T20:45:53+05:00",
      "k": "add",
      "key": "report",
      "n": 11
    },
    {
      "t": "2026-10-28T20:45:54+05:00",
      "k": "ticket",
      "ids": [
        "F1"
      ],
      "act": "start"
    },
    {
      "t": "2026-10-28T20:53:02+05:00",
      "k": "ticket",
      "ids": [
        "F1"
      ],
      "act": "review"
    },
    {
      "t": "2026-10-28T22:29:15+05:00",
      "k": "ticket",
      "ids": [
        "F1"
      ],
      "act": "done",
      "tests": {
        "passed": 472,
        "failed": 0
      }
    },
    {
      "t": "2026-10-28T22:29:38+05:00",
      "k": "stage",
      "id": "final",
      "act": "start"
    },
    {
      "t": "2026-10-28T22:42:08+05:00",
      "k": "gate",
      "g": "G4",
      "ok": false,
      "checked": 10,
      "matched": 5
    },
    {
      "t": "2026-10-28T22:46:00+05:00",
      "k": "tickets",
      "n": 11
    },
    {
      "t": "2026-10-28T22:46:01+05:00",
      "k": "gate",
      "g": "G3",
      "ok": true,
      "problems": 0
    },
    {
      "t": "2026-10-28T22:46:02+05:00",
      "k": "ticket",
      "ids": [
        "F2"
      ],
      "act": "start"
    },
    {
      "t": "2026-10-28T23:08:28+05:00",
      "k": "ticket",
      "ids": [
        "F2"
      ],
      "act": "review"
    },
    {
      "t": "2026-10-28T23:10:30+05:00",
      "k": "ticket",
      "ids": [
        "F2"
      ],
      "act": "done",
      "tests": {
        "passed": 482,
        "failed": 0
      }
    },
    {
      "t": "2026-10-28T23:10:30+05:00",
      "k": "tests",
      "passed": 482,
      "failed": 0
    },
    {
      "t": "2026-10-28T23:10:31+05:00",
      "k": "add",
      "key": "report",
      "n": 2
    },
    {
      "t": "2026-10-28T23:11:40+05:00",
      "k": "finish",
      "result": "Окно по макету, две темы, подсказки при наведении и вводе, стандартные справочники, авторасчёт заготовки, советы следующей операции — 482 теста"
    }
  ],
  "reqList": [
    {
      "id": "R01",
      "text": "«Мне понравился макет, приступай» — окно переделано по макету (компоновка ВЕРТИКАЛЬ + Easy Plan + Fusion)",
      "status": "done"
    },
    {
      "id": "R02",
      "text": "«при наведении на любую кнопк - выходила подсказка с очень простым понятным описанием функции»",
      "status": "done"
    },
    {
      "id": "R03",
      "text": "«или значение поля для ввода» — подсказка при наведении на поле ввода",
      "status": "done"
    },
    {
      "id": "R04",
      "text": "«при вводе всегда выходили подстаказки по типу пишешь \"Ток\" а там уже внизу в списке выходит \"Токарь\"»",
      "status": "done"
    },
    {
      "id": "R05",
      "text": "«найди список стандартных операций … и интегрируй»",
      "status": "done"
    },
    {
      "id": "R06",
      "text": "«и переходов»",
      "status": "done"
    },
    {
      "id": "R07",
      "text": "«а также коды профессий»",
      "status": "done"
    },
    {
      "id": "R08",
      "text": "«и станков»",
      "status": "done"
    },
    {
      "id": "R09",
      "text": "«и подобное»",
      "status": "done"
    },
    {
      "id": "R10",
      "text": "«чтобы эта инфа была не просто справочной, а выходила в подсказках и можно было делать выбор»",
      "status": "done"
    },
    {
      "id": "R11",
      "text": "«Придумай как это сделать удобно»",
      "status": "done"
    },
    {
      "id": "R12",
      "text": "«сделай выбор стандартных заготовок»",
      "status": "done"
    },
    {
      "id": "R13",
      "text": "«сталей и тд»",
      "status": "done"
    },
    {
      "id": "R14",
      "text": "«и расчёт производи автоматически»",
      "status": "done"
    },
    {
      "id": "R15",
      "text": "«после некоторых операций … намёк, мол \"после этой операции возможно следует эта\"» — не обязательная операция",
      "status": "done"
    },
    {
      "id": "R16",
      "text": "«Выполни с автопилотом»",
      "status": "done"
    },
    {
      "id": "R17i",
      "text": "(подразумевается) всё, что было, продолжает работать: 319 тестов, .zit, карты ГОСТ, КОМПАС, установщик",
      "status": "done"
    },
    {
      "id": "G01",
      "text": "«4 ок» — справочники: сортировка и группы различают регистр кириллицы (SqliteCatalogStore)",
      "status": "done"
    },
    {
      "id": "G02",
      "text": "«4 ок» — размер шрифта из настроек не применяется к диалогам и окну справочников",
      "status": "done"
    },
    {
      "id": "G03",
      "text": "«4 ок» — поля редакторов недоступны UI Automation",
      "status": "done"
    }
  ],
  "gates": {
    "G1": {
      "ok": false,
      "at": "2026-10-26T02:54:46+05:00",
      "open": 19,
      "total": 20
    },
    "G2": {
      "ok": true,
      "at": "2026-10-26T03:05:16+05:00",
      "found": 6,
      "fixed": 6,
      "deferred": 0
    },
    "G3": {
      "ok": true,
      "at": "2026-10-28T22:46:01+05:00",
      "problems": 0
    },
    "G4": {
      "ok": false,
      "at": "2026-10-28T22:42:08+05:00",
      "checked": 10,
      "matched": 5
    }
  },
  "result": "Окно по макету, две темы, подсказки при наведении и вводе, стандартные справочники, авторасчёт заготовки, советы следующей операции — 482 теста",
  "report": [
    "Стандартные справочники: 84 записи из 838 не удалось сверить с источником — помечены «проверить» (импортные станки, часть марок материалов, коды операций термообработки и сварки); список — docs/standards.md",
    "Классификатор операций КТО 1 85 151 целиком в открытом доступе не найден — коды взяты из учебных выписок",
    "Припуски на заготовку (ADR 0012) — ориентировочные, их стоит сверить с цеховыми нормами",
    "Тексты 435 подсказок написаны автоматически — стоит прочитать их на тон и точность (src/ZiTech.App/UI/Hints/hints.ru.json)",
    "«Не советовать» скрывает только один вариант совета: у правила «после отрезной — токарная или фрезерная» вторая строка остаётся",
    "Список размеров заготовки показывает размеры всех ГОСТ этого вида, а не только выбранного",
    "В старом файле при выборе вида заготовки вписанная вручную длина заменяется расчётной (отменяется Ctrl+Z)",
    "Предпросмотр карт строится дважды (вкладка и скрытая правая панель) — на большом ТП лишние тормоза",
    "«Текст технологии» показывает операции, исключённые из МК; строка оборудования не подсвечивается при выборе профессии",
    "Ctrl+K «Вставить» заполняет операцию и станок короче, чем подсказка в поле (без типовой профессии, ЧПУ, инв. №)",
    "У полей карточки в «Справочниках» одна общая подсказка с примером «16К20»",
    "Заголовки разделов (размер 14) не следуют настройке шрифта",
    "Список шаблонов перехода может открыться сам после Ctrl+Z при фокусе в тексте; полосу прокрутки списка подсказок нельзя тянуть мышью",
    "Рамка окна в светлой теме не проверена живым запуском",
    "В docs/architecture.md не описаны новые точки расширения (стандартный слой, подсказки, автодополнение)",
    "Если в ТП уже есть «Токарь» с кодом и набрать «Токарь» целиком, список закрывается и код может не подставиться — выбирать из подсказки по первым буквам",
    "Подсказка «Впишите массу детали» под таблицей материалов не называет, к какому материалу она относится"
  ]
}
