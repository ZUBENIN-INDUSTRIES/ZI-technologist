# 04 — Лента без вкладки «Карты»: формирование на «Техпроцессе»

**Требования:** R13, R14, R18i
**Зависит от:** 02
**Зона:** `src/ZiTech.App/Shell/Ribbon.cs` · `src/ZiTech.App/Views/Documents/DocumentsController.cs` · `tests/ZiTech.App.Tests/Shell/RibbonLayoutTests.cs` · `tests/ZiTech.App.Tests/Shell/RibbonFitTests.cs` · `tests/ZiTech.App.Tests/Shell/RibbonCommandsTests.cs` · `docs/adr/`
**Волна:** 2
**Ревью:** нет
**Модель:** обычная

## Что должно заработать

- На ленте четыре вкладки: Файл, Техпроцесс, КОМПАС, Сервис.
- «Сформировать ▾» с вариантами PDF, XLSX и «PDF и XLSX» стоит на «Техпроцессе» последней группой «Карты».
- Ctrl+P, F5 и «Сформировать карты (PDF)» в панели быстрого доступа работают как раньше.

## Из брифа, дословно

> «Убери раздел "Карты" и перенеси формирование в раздел "Техпроцесс".»

## Разделы спецификации

Истории 17, 18, 32; Решения — «Лента»; `interfaces.md` — «Лента».

## Критерии приёмки

- [ ] `RibbonTabs.Order` = Файл, Техпроцесс, КОМПАС, Сервис. `RibbonTabs.Cards` и ключ `ribbon.tab.cards` удалены (тест состава вкладок)
- [ ] `documents.generate` с меню XLSX / «PDF и XLSX» стоит на `Техпроцесс` в группе «Карты», последней (тест `Every_old_button_has_a_new_place…`)
- [ ] Ctrl+P, F5 и QAT `documents.generate.pdf` работают; дублей нет (`RibbonLayoutTests.Duplicates`)
- [ ] Вкладка «Техпроцесс» при 1152×720 и 1440×900 открывается без прокрутки и наложений (`RibbonFitTests` и снимки обеих тем)
- [ ] В `AGENTS.md`, `docs/ui-mapping.md` и `docs/architecture.md` «пять вкладок» заменено на «четыре». ADR о переносе — со следующим номером после последнего в `docs/adr/`. Вся проверка зелёная
