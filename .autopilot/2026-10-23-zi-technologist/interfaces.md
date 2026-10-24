# Границы и правила проекта

Читает каждый исполнитель первым. Имена — английские; тексты UI — русские.

## Правила проекта

1. Ничего не брать из Timeline: ни код, ни ресурсы, ни иконки, ни справочники (R04). Только поведение по `docs/functions.md`.
2. Дизайн — как ZI-scope: перенести `Palette.cs`, `Theme.cs`, `Effects.xaml`, `Pill.cs` из `C:\my files\github\viewer-lumenera-infinity-4\src\LumeneraViewer\UI\Effects\` в `src/ZiTech.App/UI/Effects/` (поменять namespace), цвета в XAML только через ресурсы `Zs.*`. Свои цвета не изобретать.
3. Весь UI по-русски, офлайн, никаких сетевых вызовов.
4. Справочники при поставке пустые (пользователь: «Справочники потом сам наполним»).
5. Формат проекта `.zit` — свой (пользователь: «формат файлов - создай свой, не надо копировать как у таймлайн»; «формат наших файлов будект .zit»).
6. КОМПАС — основная CAD-интеграция, но «не упирацся в эту цель сейчас»: без КОМПАС всё остальное работает.
7. Образцы пользователя (`vm-exchange/`) в git не коммитятся; тесты на них пропускаются (`Skip`), если файлов нет.
8. Лицензии зависимостей — только MIT/BSD/Apache/MS-PL/MPL(без правки исходников). QuestPDF и EPPlus — нельзя.
10. Команды: сборка `dotnet build ZiTech.sln -c Debug`; **проверка (одна команда)** `dotnet build ZiTech.sln -warnaserror:nullable && dotnet test ZiTech.sln`; один файл тестов — `dotnet test ZiTech.sln --filter FullyQualifiedName~ZiTech.Tests.Calc`; запуск `dotnet run --project src/ZiTech.App`. Запущенное приложение блокирует `bin/` — закрой его перед сборкой.
11. Новые зависимости ставит только таск 01; модуль подключается одной строкой `services.AddXxx()` в App — при параллельной работе это единственная общая строка.
9. Решение: `ZiTech.sln`, TargetFramework `net8.0` (Core, Storage, Documents, Import.Timeline, Catalogs) и `net8.0-windows` (App, Kompas), Nullable enable, ImplicitUsings enable, x64.

## Границы, решённые в спецификации

### Проекты

```
src/ZiTech.Core            модель ТП, правила, расчёты, команды правки (undo)   — без WPF
src/ZiTech.Storage         .zit, настройки, последние файлы, автосохранение     → Core
src/ZiTech.Catalogs        справочники SQLite, импорт/экспорт XLSX               → Core
src/ZiTech.Documents       раскладка карт ГОСТ → PageModel → PDF / XLSX         → Core
src/ZiTech.Import.Timeline чтение .tdoc → TechProcess                            → Core
src/ZiTech.Kompas          COM-адаптер КОМПАС-3D (net8.0-windows)                → Core
src/ZiTech.App             WPF, MVVM, тема, лента, окна                          → все
tests/ZiTech.Tests         xUnit                                                 → все, кроме App
```

### Core — модель (`ZiTech.Core.Model`)

Все сущности — классы с `Guid Id`, изменяемые, `INotifyPropertyChanged` не нужен в Core (App оборачивает во ViewModel). Коллекции — `List<T>`; порядок в списке = порядок в ТП и в картах.

```csharp
TechProcess { Guid Id; ProcessInfo Info; SourceData Source; List<ProcessNode> Children /* TechInstruction | Operation | Comment */;
              CardSet Cards; ApprovalSheet Approvals; NumberingSettings Numbering; }
ProcessInfo { string ProductDesignation, ProductName, DocumentDesignation, Organization, Note; string[] Letters /*3*/; }
abstract ProcessNode { Guid Id; }
Operation : ProcessNode { string Number, Code, Name, IotNumber, Workshop, Section, Workplace; int Koid = 1;
              List<Equipment> Equipment; List<Worker> Workers; List<Tooling> Tooling; List<Sketch> Sketches;
              List<ProcessNode> Children /* Step | Comment */; TimeNorm Norm; bool ManualNumber; Guid? ApprovalOverride; }
Step : ProcessNode { string Number; RichText Text; List<Tooling> Tooling; CuttingMode Mode; TimeNorm Norm; bool ManualNumber;
              List<ProcessNode> Children /* Comment */; }
Comment : ProcessNode { RichText Text; }      TechInstruction : ProcessNode { RichText Text; }
Equipment { Guid Id; string Code, Name, Model, CncDevice, InventoryNo; double? MaxSpindleRpm, MaxPowerKw, ServiceAllowancePct; }
Worker { Guid Id; string ProfessionCode, Profession, Grade, Sm, Ut; int Kr = 1; double Kpc = 1; }
enum ToolingKind { Fixture /*ПР*/, CuttingTool /*РИ*/, AuxTool /*ВИ*/, MeasuringTool /*СИ*/, Special /*СП*/, Locksmith /*СЛ*/, Material, Coolant }
Tooling { Guid Id; ToolingKind Kind; string Name, Designation, Standard; double Quantity = 1; double? Unit /*ЕН*/, ConsumptionRate; string ConsumptionUnit; }
Sketch { Guid Id; string Title; string FileName /* в архиве sketches/ */; }
TimeNorm { double? To, Tv, Ktv, ServicePct, RestPct, Tpz, BatchSize, TshtManual, TshtkManual; }   // null = не задано
CuttingMode { string Kind /* "turning"|"drilling"|"milling"|"grinding"|"manual"|"none"+custom */; Dictionary<string, ModeValue> Values; string ModeLine; bool ModeLineManual; }
ModeValue { double? Value; string Unit; }
SourceData { List<MaterialRow> Materials; PartInfo Part; List<Attachment> Drawings, Models; }
MaterialRow { Guid Id; string Name, Grade, Standard, Hardness, Kd, Unit, BlankCode, BlankSize; double? BlankLength, BlankMass, Rate, Kim, Density; BlankShape Shape; }
PartInfo { string Name, Designation; double? Volume, Mass, Length, Height, Width; }
Attachment { Guid Id; string Title, FileName, OriginalPath; }
CardSet { bool MergeOperationCards; bool ContinuousNumbering = true; int FirstPage = 1; List<CardDef> Cards; }
CardDef { Guid Id; string FormId /* "TL_3.1105-84_f2", "MK_3.1118-82_f1", "OK_3.1404-86_f3", "KE_3.1105-84_f7", "OKK_3.1502-85_f2" ... */;
          Dictionary<Guid,string> Designations /* по операциям */; string Designation; CardOptions Options; HashSet<Guid> ExcludedOperations; }
ApprovalSheet { List<Signature> Default; Dictionary<Guid /*opId*/, List<Signature>> PerOperation; }
Signature { string Role, Name; DateOnly? Date; }
```

### Core — текст перехода (`ZiTech.Core.Text`)

```csharp
RichText { List<TextSegment> Segments; string ToPlain(TextRenderOptions o); }
abstract TextSegment;  TextRun : TextSegment { string Text; bool Bold; Script Script /*Normal|Super|Sub*/; }
abstract InlineObject : TextSegment { Guid Id; string? ParamName; bool ShowParamName; abstract string Render(TextRenderOptions o); }
DimensionObj, AngleObj, RoughnessObj, ThreadObj, FormToleranceObj, QuantityObj, MarkerObj, SymbolObj : InlineObject
TextRenderOptions { DimensionPrint Mode /*MarkerOnly|ValueOnly|MarkerAndValue|AsInProcess*/; bool AlwaysInBrackets; bool AsOnDrawing; }
static class Tolerances  { (double upper, double lower) Get(double nominal, string deviation, int grade, bool hole); IReadOnlyList<int> Grades; }  // ГОСТ 25346/25347
static class ThreadTables { IReadOnlyList<(double d, double[] pitches)> Metric; }   static class PreferredNumbers { Ra5, Ra10, Ra20, Ra40 }
```

### Core — правка и правила

```csharp
interface IEditCommand { string Title; void Do(TechProcess p); void Undo(TechProcess p); }
class EditHistory { void Execute(IEditCommand c); bool CanUndo, CanRedo; void Undo(); void Redo(); event Changed; bool IsDirty; void MarkSaved(); }
static class ProcessOps  // фабрики команд: AddOperation, InsertBefore, AddStep, AddComment, Remove, Move(up/down/to parent+index), Paste(nodes), SetProperty(obj, name, old, new), Composite
static class Numbering { void Apply(TechProcess p); }  // NumberingSettings { Op: Enabled, Start=5, Step=5, Pad=true, Digits=3; Step: Enabled, Start=1, Step=1 }
static class NormCalculator { NormResult Compute(TechProcess p, Operation op); NormResult Compute(Step s); }  // формулы спецификации §17
static class CuttingCalculator { void Compute(CuttingMode m, Equipment? eq, List<string> warnings); string BuildModeLine(CuttingMode m); }
static class BlankCalculator { void Compute(MaterialRow r, PartInfo part); }
static class ProcessValidator { IReadOnlyList<Issue> Validate(TechProcess p); }   Issue { Severity; string Message; Guid? TargetId; }
static class ProcessSearch { IEnumerable<Match> Find(TechProcess p, string text, SearchScope s); IEditCommand ReplaceAll(...); }
static class NodeClipboardFormat { string Serialize(IEnumerable<ProcessNode>); IReadOnlyList<ProcessNode> Deserialize(string) /* новые Id */; }
```

### Storage

```csharp
static class ZitFile { const string Extension = ".zit"; TechProcess Load(string path, out ZitAssets assets); void Save(string path, TechProcess p, ZitAssets assets) /* temp + replace */; }
class ZitAssets { byte[] Get(string fileName); string Add(byte[] data, string ext); void Remove(string fileName); IEnumerable<string> Names; }  // эскизы и вложения
// process.json: { "format": "zit", "version": 1, "process": {...} } — System.Text.Json, полиморфизм ProcessNode/InlineObject через "$type"
class AppSettings { ... ; static AppSettings Load(); void Save(); }   // %AppData%\ZI-technologist\settings.json
class RecentFiles { IReadOnlyList<RecentItem> Items; void Touch(string path); void Remove(string path); }
class AutosaveService { void Start(Func<IEnumerable<OpenDocument>> docs, TimeSpan every); IReadOnlyList<RecoveryItem> FindRecoverable(); }  // %LocalAppData%\ZI-technologist\Recovery
```

### Catalogs

```csharp
enum CatalogKind { Equipment, Profession, Operation, Fixture, CuttingTool, AuxTool, MeasuringTool, Material, Coolant, StepTemplate, Signer }
record CatalogItem(long Id, CatalogKind Kind, long? GroupId, string Code, string Name, Dictionary<string,string> Fields);
interface ICatalogStore { IReadOnlyList<CatalogGroup> Groups(CatalogKind k); IReadOnlyList<CatalogItem> Search(CatalogKind k, string text, int limit = 200);
                          CatalogItem Save(CatalogItem i); void Delete(long id); }
class SqliteCatalogStore : ICatalogStore   // %AppData%\ZI-technologist\catalogs.db
static class CatalogExcel { ImportResult Import(ICatalogStore s, CatalogKind k, string xlsx); void Export(ICatalogStore s, CatalogKind k, string xlsx); }
// Поля по видам (Fields): Equipment: Model, CncDevice, MaxRpm, MaxPowerKw, ServicePct; Material: Grade, Standard, Density; Profession: Grade...
```

### Documents

```csharp
// Модель страницы — единственный источник для PDF, XLSX и предпросмотра. Координаты в мм от левого верхнего угла.
record Page(double WidthMm, double HeightMm, IReadOnlyList<PagePrimitive> Items, string FormId, Guid? OperationId);
abstract record PagePrimitive; record PLine(x1,y1,x2,y2, double WidthMm); record PText(x, y, w, h, string Text, double SizePt, HAlign, bool Italic, double Condense); record PImage(x,y,w,h, byte[] Png);
interface ICardForm { string FormId; string Title; IEnumerable<Page> Layout(TechProcess p, CardDef card, DocContext ctx); }
class DocContext { TextRenderOptions Text; string Organization; Func<string, byte[]> Asset; int StartPage; string FontFamily; }
class DocumentSetBuilder { IReadOnlyList<Page> Build(TechProcess p, ZitAssets a, AppSettings s, IProgress<string>? log); }  // порядок, применяемость, объединение ОК, сквозная нумерация, Лист/Листов
static class PdfRenderer  { void Save(IReadOnlyList<Page> pages, string path, string fontFamily); }   // PDFsharp 6
static class XlsxRenderer { void Save(IReadOnlyList<Page> pages, string path); }                       // ClosedXML
static class FormCatalog { IReadOnlyList<ICardForm> All; ICardForm Get(string formId); CardDef[] DefaultSet(); }
// Сетки — из docs/forms/*.json, вшитых как EmbeddedResource в Documents/Forms/.
```

### Import.Timeline

```csharp
static class TdocImporter { ImportResult Import(string path); }   record ImportResult(TechProcess Process, ZitAssets Assets, IReadOnlyList<string> Warnings);
```

### Kompas

```csharp
interface IKompasBridge { bool IsAvailable { get; } Task<bool> ConnectAsync(bool startIfNotRunning); Task<KompasDocInfo?> ReadActiveAsync(); Task<KompasDocInfo?> ReadFileAsync(string path);
                          Task<byte[]?> ExportSheetPngAsync(string cdwPath, int dpi = 200); Task OpenInKompasAsync(string path); }
record KompasDocInfo(string Path, string Designation, string Name, string Material, double? MassKg);
class KompasBridge : IKompasBridge   // позднее связывание COM, собственный STA-поток; ошибки → null + сообщение, не исключения в UI
class NullKompasBridge : IKompasBridge
```

### App

MVVM (CommunityToolkit.Mvvm). `MainWindow` — лента (`UI/Ribbon/`), вкладки документов, `DocumentView` (навигатор | редактор | предпросмотр, низ — проверка/сообщения), строка состояния. `DocumentViewModel` владеет `TechProcess`, `ZitAssets`, `EditHistory`, путём файла, флагом только чтения. **Все изменения модели — только через `EditHistory.Execute`**, ViewModel-и редакторов перечитывают модель по `EditHistory.Changed`. Сервисы через простой DI (`Microsoft.Extensions.DependencyInjection`). Редакторы узлов — `Views/Editors/{ProcessEditor,OperationEditor,StepEditor,CommentEditor}.xaml`. Диалоги вставки — `Views/Dialogs/`.

## Тестовые швы

- `Core`: Numbering, NormCalculator, CuttingCalculator, BlankCalculator, Tolerances, RichText.ToPlain, ProcessOps + EditHistory (do/undo), ProcessValidator.
- `Storage`: ZitFile round-trip (с эскизами).
- `Documents`: `ICardForm.Layout` — число страниц, строки, переносы; PDF/XLSX создаются.
- `Import.Timeline`: на образцах `vm-exchange/tdoc` (Skip без файлов) — число операций/переходов и ключевые значения.
- Сборка и тесты: `dotnet build ZiTech.sln` и `dotnet test ZiTech.sln`.

## Что построили тикеты

(дополняется по мере сборки)

### T01 — каркас (выставлено)

- `IRibbonContributor { IEnumerable<RibbonItem> GetItems(); }`; `record RibbonItem(string Tab, string Group, string Label, SymbolRegular Icon, ICommand Command) { Id; ToolTip; KeyGesture? Gesture; int Order; bool Large=true; IReadOnlyList<RibbonItem>? MenuItems }`; имена вкладок — `RibbonTabs.*`.
- `IEditorTabProvider { string Id; string Title; int Order; bool AppliesTo(object target); FrameworkElement Create(EditorContext c); }`; `record EditorContext(DocumentViewModel Document, object Target, IShell Shell)`.
- `IBottomPanelProvider` / `IRightPanelProvider { string Id; string Title; int Order; FrameworkElement Create(PanelContext c); }`; `record PanelContext(DocumentViewModel Document, IShell Shell, Action<string> SetTitle)`.
- `INavigatorProvider { FrameworkElement Create(DocumentViewModel d, IShell s); }` — побеждает последний зарегистрированный. `IStatusBarItemProvider { string Id; int Order; FrameworkElement Create(IShell s); }`. Провайдер с тем же Id, зарегистрированный позже, заменяет прежний; View/DataContext с IDisposable освобождается при замене.
- `IShell { DocumentViewModel? ActiveDocument; event ActiveDocumentChanged; IReadOnlyList<DocumentViewModel> Documents; IDialogService Dialogs; NewDocument(); OpenFile(path); OpenProcess(TechProcess, ZitAssets, string? path, bool markDirty); Save/SaveAs/CloseDocument(doc); ShowHome(); ShowToolTab(id, title, Func<FrameworkElement>); Log(text, MessageSeverity) }`.
- `DocumentViewModel { Process; Assets; History; FilePath; IsReadOnly; IsDirty; Title; object SelectedObject; event Changed; bool Execute(IEditCommand) }`; `ShellCommand(Action, Func<bool>?)`.
- Storage: `IProcessImporter { string Name; IReadOnlyList<string> Extensions; ImportResult Import(string path); }`, `record ImportResult(TechProcess, ZitAssets, IReadOnlyList<string> Warnings)` (Import.Timeline и Documents ссылаются на Storage); `ZitFile.Load/Save/Write`; `ZitAssets.Add(byte[], ext, folder="sketches")` → `"sketches/<guid>.png"`; `AppSettings` (+`Extra` для модулей), `RecentFiles`, `AutosaveService`, `DocumentLock`.
- Модули: `AddStorage(settingsPath?)`, `AddCatalogs()`, `AddDocuments()`, `AddTimelineImport()`, `AddKompas()`, `AddShell()` уже вызываются в `App.ConfigureServices`; UI-модули добавляют свою строку после комментария «Модули UI».
- Тесты UI-уровня — `tests/ZiTech.App.Tests` (net8.0-windows); `tests/ZiTech.Tests` не ссылается на App.
- **Готово в T01, не переделывать:** `AutosaveService` и `DocumentLock` (Storage) — таск 11 только подключает их к настройкам и окну.
- Результат импорта справочника называется **`CatalogImportReport`** (не `ImportResult` — имя занято Storage).
- Замена байтов в `ZitAssets` обязана идти командой через `DocumentViewModel.Execute` или вызывать `History.MarkDirty()` — иначе «•» и Ctrl+S не сработают.

### T04 — справочники (выставлено)

- `ZiTech.Catalogs`: `enum CatalogKind`; `record CatalogGroup(long Id, CatalogKind Kind, long? ParentId, string Name)`; `record CatalogItem(long Id, CatalogKind Kind, long? GroupId, string Code, string Name, Dictionary<string,string> Fields)`; `CatalogSchema { Kinds; Title(k); CodeLabel(k); NameLabel(k); Fields(k) }`; `ICatalogStore { Groups; Search(k, text, limit=200, groupId?); Count; Save; SaveMany; Delete; SaveGroup; DeleteGroup; EnsureGroupPath }`; `SqliteCatalogStore.DefaultPath`; `CatalogExcel { Import → CatalogImportReport; Export; ExportTemplate }`; `CatalogSuggestions.Suggest(store, kind, text, extra?, limit=10)`.
- App (`ZiTech.App.Views.Catalogs`, DI singleton): `ICatalogPicker { CatalogItem? Pick(CatalogKind, string? initialSearch=null); CatalogItem? AddFrom(CatalogKind, IReadOnlyDictionary<string,string> fields) }` — fields: "Code","Name" + ключи схемы; `ICatalogSuggest { Suggest(kind, text, fromProcess?, limit=10); IDisposable Attach(TextBox box, CatalogKind kind, Func<IEnumerable<string>>? fromProcess=null, Action<CatalogItem>? picked=null) }` — подсказки + F2.
- Ключи Fields: Equipment: Model, CncDevice, InventoryNo, MaxRpm, MaxPowerKw, ServicePct; Profession: Grade, Sm, Ut; Fixture/CuttingTool/AuxTool/MeasuringTool: Designation, Standard; Material: Grade, Standard, Density, Hardness; Coolant: Standard, Unit; StepTemplate: Text; Signer: Role, Organization.

### T09 — КОМПАС (выставлено)

- `IKompasBridge { IsAvailable; IsConnected; StatusText; LastError; event StateChanged; ConnectAsync(bool); ReadActiveAsync(); ReadFileAsync(path); ExportSheetPngAsync(cdwPath, dpi=200) → byte[]? (PNG первого листа); OpenInKompasAsync(path) }`; `record KompasDocInfo(Path, Designation, Name, Material, double? MassKg)`; `NullKompasBridge` («КОМПАС-3D не найден»).
- `KompasText { Clean; ParseMaterial → KompasMaterial(Profile, Name, Grade, Standard); ParseMass; SamePath }`; `KompasImport.Plan(TechProcess, KompasDocInfo) → KompasImportPlan(Source, Changes, Command, HasChanges)`.
- App: `KompasController` (DI) `{ TakeDataAsync(path?); ConnectAsync; OpenInKompasAsync; static Preview(plan) }`; статус Id `kompas.status`; кнопки ленты `kompas.*`. Тесты Kompas — в `tests/ZiTech.App.Tests` (net8.0-windows). Процесс КОМПАС Study — `kStudy.exe`.

### T02 — навигатор и редакторы (выставлено)

- Id вкладок редактора: `process.info`, `operation.info`, `step.text`, `step.tooling` (Order 20), `comment.text`, `instruction.text`. Заменить вкладку — зарегистрировать провайдер с тем же Id.
- **Правило:** вкладка, заменяющая `step.text` (таск 03), обязана сохранить поле «Номер перехода» с правкой через `NumberingOps.SetNumber` (ручной номер «1а», история 10).
- `EditorViewModelBase`, `CardViewModel.ApplyFrom` (одна отменяемая правка); `IResourceCatalogPicker { object? Pick(object card, IShell shell) }` — необязательный сервис DI, регистрирует таск 05 (через ICatalogPicker таска 04).
- Core.Editing: `IInsertCommand : IEditCommand { Inserted }` (AddOperation/AddStep/AddComment/AddInstruction/InsertBefore/Paste); `SetProperty(target, prop, newValue)` — **только трёхаргументная форма** (сама читает старое значение; 4-аргументная игнорирует old — не использовать); Undo структурных команд восстанавливает номера из снимка — новая команда, меняющая структуру, пишется в `Core.Editing` на базе `StructuralCommand`; `Numbering.Apply(p, settings)`.
- Core.Ops: `NodeCloner.Clone/CloneAll/RenewIds`; `NodeClipboardFormat.Serialize/Deserialize` (новые Id); `ResourceOps.Add/Remove/Move/Copy<T>`; `NumberingOps.SetNumber/Renumber/SetSettings`; `NodePlacement.ForAdd/ForPaste/ForDrop`; `ProcessObjects.Collect/Values<T>/Label`; `ProcessGrouping.ByEquipment/ByTooling`; `ToolingKinds.Code/Title`.
- App: `services.AddNavigator()`; `ProcessActions(doc, dialogs, NodeClipboard)`; переход к объекту — установить `DocumentViewModel.SelectedObject`. Клавиши Ins/Ctrl+Del/Ctrl+C/X/V/Ctrl+↑↓ — при фокусе в навигаторе.

### T06 — движок карт (выставлено)

- `record Page(WidthMm, HeightMm, Items, FormId, OperationId) { DocumentKey; DocCode; Slots; Rows; SheetNo; SheetsTotal; SeqNo; FirstSheetVariant }`; `PLine`, `PText(.., HAlign, Italic, Condense) { Rotation; Baseline; BaselineOffsetMm }`, `PImage`; `SheetSlot(Kind, X, Y, W, H, SizePt)`; `RowInfo(Number, Symbol, Text, SourceId)` — `SourceId` даёт подсветку операции/перехода в предпросмотре.
- `ICardForm { FormId; Title; bool PerOperation; Layout }`; `DocContext { Text; Organization; Asset; FontFamily; Condense; Log; static Create(cardFont) }` (номер первой страницы — только `CardSet.FirstPage`).
- `DocumentSetBuilder.Build(p, ZitAssets, AppSettings, IProgress?)` | `Build(p, DocContext)` | `static DefaultFileName(p, ext)`; правило «КЭ — продолжение ОК» живёт только здесь.
- `FormCatalog { All; Get; TryGet; DefaultSet() → CardSet.CreateDefault() }`; формы: ТЛ, `FormIds.RouteCard = "MK_3.1118-82_f2"`, ОК ф.3/2а, КЭ ф.7/7а, ОКК ф.2/2а. `CardSettings.From(CardOptions)/WriteTo` — ключи `*Key`, `enum ToolingPrint`, `DocColumnContent`.
- `CardFonts.Choose(preferred) → (Family, Condense)`, `IsInstalled`; `CardText.WidthMm/Wrap/Normalize/Num`; `PdfRenderer.Save(pages, path|Stream, fontFamily)`; `XlsxRenderer.Save(pages, path)`; `AddDocuments()` регистрирует `DocumentSetBuilder`. Форма центрирована, поля 3 мм.
- Тшт в картах пока считается в `CardData` — после таска 05 брать из `NormCalculator`.

### T03 — текст перехода (выставлено)

- Core.Text: `Tolerances { Get; TryGet; It; Grades; ShaftDeviations; HoleDeviations; Match }` (IT1–18, до 500 мм); `ThreadTables { MetricSizes; Metric; Find; Types }`; `PreferredNumbers { Ra5/10/20/40; Roughness; BaseLengths }`; `RichTextOps { Clone; Replace; Remove; Append; Normalize; SameContent; NextMarker; KindTitle }`; `MeasureObject` — база DimensionObj/AngleObj; `RichText.ToPlain(TextRenderOptions)` без изменений.
- App: `services.AddStepText()`; `IInlineObjectDialogs { Create(kind, ctx); Edit(obj, ctx); PickSymbols(cb) }`; вкладки `step.text`/`comment.text`/`instruction.text` (Order 0, с полем номера), `step.params` (35); кнопки `insert.*` (Alt+S/A/T/R/P/M); буфер «ZiTech.RichText»; `AppSettings.Extra["text.symbolFavorites"]`.

### T05 — расчёты (выставлено)

- Core.Calc: `CuttingCalculator.Compute/BuildModeLine/CheckLimits`; `NormCalculator.Compute(p, op)/Compute(step)/Total(p) → NormResult`; `BlankCalculator.Compute(MaterialRow, PartInfo)`; `CalcOps.EditMaterial/EditPart/SetMode/SetNorm`; `ModeKinds/ModeKeys`.
- App: `services.AddCalcUi()`; вкладки `step.modes`(30), `source.data`(35), `norm`(40); `operation.info` обёрнут подсказками справочника операций; статус `norm.total`; `IResourceCatalogPicker → ResourceCatalogPicker(ICatalogPicker)`; `AttachmentOps.Add/Remove`.

### T07 — комплект карт (выставлено)

- `CardSetOps.*` (правки комплекта, применяемости, подписей — снимками; ссылки на CardDef/Signature после отмены не держать); `DocumentExporter.Snapshot/BuildPages/Export → ExportResult`; `PreviewViewModel`; `PageVisual.HighlightRects`; вкладка `process.cards` (30), правая панель `documents.preview`, кнопка `documents.generate` (Ctrl+P); `services.AddDocumentsUi()`; `AppSettings.Extra["documents.formats"]`.
- **Известно:** UI-тесты в `tests/ZiTech.App.Tests` конфликтуют в одном процессе (общий `Application` в разных STA-нитях) — нужна общая фикстура/коллекция (ремонтный таск).

### T10 — эскизы (выставлено)

- Core.Editing: `ISketchStorage { Put; Remove; TryGet }`; `SketchOps.Add/Remove/Move/CanMove/ReplaceData/NewFileName`; переименование — `ProcessOps.SetProperty(sketch, "Title", v)`.
- App: `services.AddSketches()`; вкладки `operation.sketches` и `step.sketches` (Order 40); `ISketchPlatform { ClipboardImagePng(); Launch(path) }`; `SketchImages.{Decode,ToPng,IsImage,ExtensionOf}`.

### T11 — проверка, поиск, настройки (выставлено)

- Core: `ProcessValidator.Validate(p) → IReadOnlyList<Issue>`; `record Issue(IssueSeverity, Message, Guid? TargetId)`; `ProcessSearch.Find(p, text, SearchScope, matchCase) → Match(TargetId, Where, Field, Context)`; `ProcessSearch.ReplaceAll(...) → ReplaceAllCommand?`; `[Flags] SearchScope`.
- App: `services.AddToolsUi()`; панель `check.panel`; кнопки `search.find` (Ctrl+F), `search.replace` (Ctrl+H), `service.settings`; `SettingsViewModel`, `SettingsApplier`. `AppSettings.KompasPath` пока не читается мостом КОМПАС.
