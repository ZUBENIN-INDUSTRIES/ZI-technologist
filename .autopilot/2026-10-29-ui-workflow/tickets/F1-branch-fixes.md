# F1 — Ремонт ветки по общему ревью

**Требования:** R05, R09, R10, R12, G10, R15i
**Зависит от:** —
**Зона:** `src/ZiTech.App/Views/Calc/NormView.cs` · `src/ZiTech.App/Views/Sketches/SketchesModule.cs` · `src/ZiTech.App/Views/Workflow/` · `src/ZiTech.App/Shell/EditorTabSelector.cs` · `src/ZiTech.App/Views/Navigator/ProcessNavigator.cs` · `src/ZiTech.App/Views/Attributes/` · `src/ZiTech.App/Views/SourceData/SourceDataView.xaml` · `src/ZiTech.App/UI/Hints/hints.ru.json` · `tests/ZiTech.App.Tests/`
**Волна:** 4
**Ревью:** да — ремонт ветки
**Модель:** сильная

## Что должно заработать

Находки общего ревью, которые дешевле закрыть сейчас. Первые две — «fix now» ревьюера; остальные три оркестратор
взял сверх правила (дёшево, а риск — потеря данных или неверный тип ресурса), сказав пользователю.

## Из брифа, дословно

> «нужна некоторая унификация блоков интерфейса»
> «сейчас добление профессии в одном блоке, нащначение вы другом. Это бесит.»

## Разделы спецификации

Истории 2, 7, 10, 17; `interfaces.md` → «Экраны», разделы «T03/T04/T05 — выставлено».

## Критерии приёмки

- [ ] Spec · `NormView.cs:124`, `SketchesModule.cs:40`: у перехода в строке вкладок видны «Нормирование» и «Эскизы» (не «Трудовое нормирование» / «Эскизы операции»); навигация по заголовку (`EditorTabSelector`, маршрут, «Расчёты»), подсказки ленты и маршрута, тесты — обновлены
- [ ] Craft · `WorkflowNavigator.cs:82`: обход визуального дерева — один общий (например, `EditorTabSelector`, сделанный internal), своей копии `Descendants` в `WorkflowNavigator` нет
- [ ] `ProcessNavigator.cs:541`: на узле-группе «Ресурсы» Ctrl+X, Ctrl+C, Ctrl+↑/↓ не действуют на операцию (как Del) — тест
- [ ] `AttributeSources.cs:335`: «Оснастка → + Добавить ▾ → Из ТП» перечисляет только `Tooling` других операций — тест
- [ ] `SourceDataView.xaml:14` (`AcCell`): редактор ячейки таблицы материалов не меняет высоту строки (`MinHeight 0`, свой Padding — как в `NormView`)
- [ ] полная проверка зелёная
