# 06 — Ровные экраны: переход, тексты, карты, настройки, панели

**Требования:** R05, R06, R07, R08, G03, G04, G15, R15i
**Зависит от:** 01
**Зона:** `src/ZiTech.App/Views/Document/` · `src/ZiTech.App/Views/Technology/` · `src/ZiTech.App/Views/Documents/` (кроме `DocumentsController.cs`) · `src/ZiTech.App/Views/Settings/SettingsView.xaml` · `src/ZiTech.App/Views/Settings/SettingsView.xaml.cs` · `src/ZiTech.App/Views/Calc/ModesView.xaml` · `src/ZiTech.App/Views/Calc/ModesView.xaml.cs` · `src/ZiTech.App/Views/Check/` · `src/ZiTech.App/Views/SourceData/` · `src/ZiTech.App/Views/StepText/NodeTextView.cs` · `src/ZiTech.App/Views/StepText/ParametersView.xaml` · `src/ZiTech.App/Views/Editors/ResourceListView.xaml` · `src/ZiTech.App/Views/Editors/ResourceListView.xaml.cs` · `src/ZiTech.App/Views/Home/HomeView.xaml` · `src/ZiTech.App/Views/Catalogs/` (кроме `CatalogsUiModule.cs`) · `tests/ZiTech.App.Tests/DocumentsUiTests.cs` · `tests/ZiTech.App.Tests/ToolsUiTests.cs` · `tests/ZiTech.App.Tests/Advice/` · `tests/ZiTech.App.Tests/Screens/`
**Волна:** 3
**Ревью:** нет
**Модель:** обычная

## Что должно заработать

Каждый экран из `audit/` заполняет ширину и не налезает: у перехода вкладки «Текст перехода · Оснащение · Режимы ·
Нормирование · Эскизы · Ещё ▾»; «Режимы» — параметры в две колонки с единицами (как в макете, экран Б); «Текст
технологии», «Комплект карт», «Настройки», «Исходные данные», «Справочники», «Домой» тянутся по ширине; таблица
материалов без обрезанных заголовков; нижняя панель: советы первыми, строка совета по высоте компактных кнопок,
обе строки видны при высоте по умолчанию. Одинаковые блоки (раздел-карточка, «подпись — поле», панель кнопок над
списком, пустое состояние) — одного вида везде. Предпросмотр карт строится один раз; «Текст технологии» не показывает
операции, исключённые из МК.

## Из брифа, дословно

> «надо переработать интерфейс. Тоесть сейчас много где просто пол экрана не занято, гдето наоборот - нужна некоторая унификация блоков интерфейса.»
> «4 ок» — предпросмотр строится дважды; «Текст технологии» без исключённых из МК операций

## Разделы спецификации

Истории 1 (снимки), 2 (вкладки перехода), 5, 5a, 6, 24, 25. `interfaces.md` → «Экраны». `notes.md` §1.2, §2.3, §2.8, §2.10, §2.13.
Макет `#B-dark`, `#B-light-wide`, нижняя панель на всех экранах.

## Критерии приёмки

- [ ] у перехода видимые вкладки — Текст перехода, Оснащение, Режимы, Нормирование, Эскизы + «Ещё ▾» (остальные — внутри)
- [ ] «Режимы»: две колонки при ширине ≥1000, одна — уже; единицы справа от поля
- [ ] нет `MaxWidth` контейнеров 720–860 в `TechnologyText`, `CardsPage`, `SettingsView`; ограничение длины строки — только у абзацев текста
- [ ] нижняя панель: две строки советов с кнопками целиком при высоте по умолчанию (снимок)
- [ ] G03: при скрытой правой панели создаётся один `PreviewViewModel` на документ (тест)
- [ ] G04: `TechnologyText.Build` не выводит операции из `CardDef.ExcludedOperations` МК (тест)
- [ ] повторные снимки всех экранов из `audit/` (1440×900, обе темы) в `.autopilot/2026-10-29-ui-workflow--wip/audit-after/`: без пустой половины, наложений и обрезаний; полная проверка зелёная
