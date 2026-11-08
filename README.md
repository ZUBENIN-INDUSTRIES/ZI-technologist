# ZI-технолог

САПР ТП для Windows 11: разработка технологических процессов механообработки и комплект технологической
документации по ЕСТД (ГОСТ 3.1xxx). Офлайн, весь интерфейс по-русски, тёмная тема в стиле ZI-scope.
Формат проекта — `.zit` (ZIP: `process.json` + эскизы и вложения).

## Что нужно

- Windows 10/11 x64.
- [.NET SDK 8](https://dotnet.microsoft.com/download/dotnet/8.0) (версия закреплена в `global.json`: 8.0.4xx и новее в линейке 8.0).
- Интернет — только при первой сборке, чтобы NuGet скачал пакеты. Программе сеть не нужна.

## Сборка, проверка, запуск

```powershell
# сборка
dotnet build ZiTech.sln -c Debug

# проверка — одна команда: сборка без предупреждений nullable и все тесты
dotnet build ZiTech.sln -warnaserror:nullable && dotnet test ZiTech.sln

# тесты одной области
dotnet test ZiTech.sln --filter FullyQualifiedName~ZiTech.Tests.Core

# запуск
dotnet run --project src/ZiTech.App
```

Запущенная программа блокирует папку `bin/` — закройте её перед сборкой.
Готовый exe после `dotnet build ZiTech.sln -c Debug`: `src/ZiTech.App/bin/x64/Debug/net8.0-windows/ZI-technologist.exe`
(`dotnet run --project src/ZiTech.App` собирает свою копию в `src/ZiTech.App/bin/Debug/net8.0-windows/`).

Параметры командной строки: пути к файлам `.zit` — открыть их; `--settings <путь>` — взять настройки
из своего файла вместо `%AppData%\ZI-technologist\settings.json`; справочники (`catalogs.db`) тогда тоже лежат
рядом с этим файлом (удобно для проверок — настоящие настройки и справочники не трогаются).

## Где что хранится

| Что | Где |
|---|---|
| настройки, последние файлы | `%AppData%\ZI-technologist\settings.json` |
| автосохранение (восстановление после сбоя) | `%LocalAppData%\ZI-technologist\Recovery` |
| блокировки открытых документов | `%LocalAppData%\ZI-technologist\Locks` |

## Устройство

```
src/ZiTech.Core            модель ТП, правила, расчёты, команды правки (отмена) — без WPF
src/ZiTech.Storage         .zit, настройки, последние файлы, автосохранение, IProcessImporter (шов для чужих форматов; готовых читателей нет)
src/ZiTech.Catalogs        справочники (SQLite), импорт/экспорт XLSX
src/ZiTech.Documents       карты ГОСТ → модель страниц → PDF / XLSX
src/ZiTech.Kompas          связь с КОМПАС-3D (COM)
src/ZiTech.App             WPF-оболочка: лента, вкладки, панели, тема
tests/ZiTech.Tests         xUnit: Core, Storage, Documents
tests/ZiTech.App.Tests     xUnit: сборка ленты, провайдеры, сценарии оболочки
```

Модуль подключается одной строкой `services.AddXxx()` в `App.ConfigureServices` (`src/ZiTech.App/App.xaml.cs`).
Функции добавляются через точки расширения в `src/ZiTech.App/Shell/`, не правя оболочку:

| Точка | Что даёт |
|---|---|
| `IRibbonContributor` | кнопки ленты (вкладка, группа, иконка Fluent, подсказка, горячая клавиша, меню ▾) |
| `IEditorTabProvider` | вкладки редактора для выбранного объекта (корень ТП, операция, переход…) |
| `INavigatorProvider` | дерево ТП слева (последний зарегистрированный заменяет встроенное) |
| `IBottomPanelProvider`, `IRightPanelProvider` | вкладки нижней и правой панелей |
| `IStatusBarItemProvider` | элементы строки состояния |
| `IProcessImporter` (Storage) | чтение чужих форматов в «Открыть» |
| `IShell` | активный документ, открытие/сохранение, сообщения, служебные вкладки |

Все изменения модели — только через `DocumentViewModel.Execute(IEditCommand)` (готовые команды — `ProcessOps`),
тогда работают «Отменить/Повторить» и пометка «•» у изменённой вкладки.

## Выпуск: переносная папка и установщик

```powershell
# переносная папка: dist\ZI-technologist\ZI-technologist.exe (self-contained, win-x64, один файл, .NET внутри) + README.txt
.\publish.ps1

# то же и установщик dist\ZI-technologist-Setup-<версия>.exe
.\publish.ps1 -Installer
```

Переносной exe запускается на компьютере без .NET: двойной щелчок, установка не нужна.

Установщик — Inno Setup 6 (`installer\ZI-technologist.iss`): установка в Program Files, ярлыки в меню «Пуск» и (по желанию) на рабочем столе,
ассоциация `.zit` с иконкой приложения, деинсталляция (настройки и справочники в `%AppData%\ZI-technologist` не удаляются).
Inno Setup ставится один раз: `winget install JRSoftware.InnoSetup`. `publish.ps1 -Installer` сам находит `ISCC.exe`
(в `%LOCALAPPDATA%\Programs\Inno Setup 6`, `Program Files` или в PATH). Вручную: `ISCC.exe /DSourceDir=<папка с exe> installer\ZI-technologist.iss`.

Иконка (`installer\ZI-technologist.ico`) нарисована для проекта; пересоздаётся `python installer/make_icon.py` (нужен Pillow).

## КОМПАС-3D

Связь по COM, позднее связывание: программа собирается и работает без КОМПАС и без его SDK. Вкладка ленты «КОМПАС»:
подключиться к запущенному КОМПАС (или запустить), взять обозначение, наименование, материал и массу из открытой детали или чертежа,
вставить лист чертежа эскизом, открыть файл в КОМПАС. Если КОМПАС не установлен, вкладка показывает «КОМПАС-3D не найден».
Поддерживается и учебная версия (процесс `kStudy.exe`). Шрифт карт «GOST type A» ставится вместе с КОМПАС; без него берётся «GOST type B», а без шрифтов ГОСТ карты печатаются Arial курсивом со сжатием.

## Соответствие Timeline и промышленным САПР

- `docs/parity.md` — каждая функция описи Timeline: где в ZI-технологе или «вне рамок».
- `docs/ui-mapping.md` — элементы интерфейса ↔ ВЕРТИКАЛЬ, Teamcenter/NX, Fusion.

## Зависимости (лицензии)

WPF-UI (MIT), CommunityToolkit.Mvvm (MIT), Microsoft.Extensions.DependencyInjection (MIT),
Microsoft.Data.Sqlite (MIT), PDFsharp (MIT), ClosedXML (MIT), xUnit (Apache-2.0).
