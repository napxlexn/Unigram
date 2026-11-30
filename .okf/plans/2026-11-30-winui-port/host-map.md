---
type: Analysis
title: "Перенесення Win32-хоста форку на WinUI 3: карта"
description: "Що форк змінив у Win32-хості й куди кожна функція лягає у WinUI-хості upstream 13.3."
timestamp: "2026-11-30T00:00:00+00:00"
---

# Перенесення Win32-хост змін форку на WinUI 3 (upstream 13.3)

Це результат аналізу: код не змінювався. Порівнювалися наш форк `local-build` (c01ca4e55, 92 коміти від c4c8c71ca) і upstream `develop` (a82e016fa, 800 комітів від c4c8c71ca).

Шляхи `wt-leak/...` вказують на наш форк, `wt-up/...` на upstream. Посилання `файл:рядок` взяті з цих дерев.

---

## 0. Що станеться при злитті

**Конфлікти «ми змінили, upstream видалив»** (upstream прибрав їх у f717e396a):
- `Build.Win32.ps1`
- `Telegram/Telegram.Win32.csproj`
- `Telegram/Host/IslandWindow.cs`
- `Telegram/Host/Program.cs`
- `Telegram/Host/WindowBackdrop.cs`
- `Telegram/Navigation/WindowContext.Win32.cs`

**Змінені з обох боків:**
- `Telegram/Host/Interop.cs`
- `Telegram/Navigation/WindowContext.cs`
- `Telegram/Navigation/WindowContext.Uwp.cs`
- `Telegram/Package.Win32.Final.xslt`
- `Telegram/App.xaml`
- `Telegram/Telegram.csproj`
- `Telegram/Views/Host/RootWindow.xaml.cs`
- `Libraries/tdjson/build.ps1`

**Наші нові файли** (`Host/GlassHub.cs`, `GlassHubSync.cs`, `HandleCollector.cs`, `E2eDriver*.cs`) злиються без конфлікту. `Telegram.WinUI.csproj` — SDK-проєкт з глобом, тому вони одразу потраплять у збірку WinUI. Виняток з глобу лише `**\*.Uwp.cs` і кілька файлів (`wt-up/Telegram/Telegram.WinUI.csproj:114-125`).

Відразу після злиття збірка впаде з трьох причин:
- `E2eDriver.cs` і `IslandWindow.cs` посилаються на `IslandWindow.NoActivate` та `IslandWindow.All`, а `IslandWindow` видалено.
- `ApplicationData.Current` у `GlassHub.cs:182`, `E2eDriver.cs:52` і `E2eDriver.Settings.cs` заборонений: це RS0030, і за замовчуванням він працює як помилка (`Telegram.WinUI.csproj:95-103`, `BannedSymbols.WinUI.txt:41`). Тимчасово можна послабити через `-p:WinUIBannedApisAsErrors=false`.
- `WindowBackdrop.Refresh` викликається з WndProc, якого більше немає.

**Суміжне, не хост.** У 4deef1391 «Remove hamburger menu» upstream прибрав меню-гамбургер: `RootWindow.xaml:17` тепер `<Border x:Name="Navigation" />`, тож `PaneBackground` і `IsPaneOpen` більше немає. Через це наш `PaneMaterial` (`RootWindow.xaml.cs`, +51 рядок) і e2e-команда `pane` втрачають ціль.

**Правило Rewriter.** `Telegram.WinUI.Rewriter` (`Program.cs:33-40`) вимагає в `App.xaml` рівно 6 входжень `BackgroundSource="Backdrop"`, а в `Generic.xaml` рівно 1 блок `EdgeWebPresenter`. Інакше збірка падає. Зараз у нас 4 (стільки було на c4c8c71ca), в upstream 6. Після злиття їх має бути 6; додавати нові `AcrylicBrush BackgroundSource="Backdrop"` в `App.xaml` не можна.

---

## 1. Що наш форк змінив у Win32-хості

### F1. Матеріали вікна і шар тінту
- **Файли:** `Host/WindowBackdrop.cs` (+138), `Host/Interop.cs:93-110, 243-340`, `WindowContext.Win32.cs:562`.
- **Що робить.** Матеріали «Немає / Акрил / Розмиття». Збережені Mica і Mica Alt тепер читаються як BlurBehind (`AppearanceSettings.cs:883`). Над матеріалом лежить один `SolidColorBrush` на `WindowPresenter.Background`, його альфа дорівнює `BackgroundOpacity`. Поверхні сторінок тим часом прозорі (`Theme.GetSurfaceOpacity()`, `Theme.cs:312`). Це модель з AI Limits.
- **Залежності:**
  - HWND.
  - `DWMWA_SYSTEMBACKDROP_TYPE`=38 з типами 2/3/4, а до 22621 — `DWMWA_MICA_EFFECT`=1029.
  - Недокументований `SetWindowCompositionAttribute(WCA_ACCENT_POLICY=19)` з `ACCENT_ENABLE_BLURBEHIND`=3 і `AccentFlags=0`; тінт задається як AABBGGRR.
  - `WS_EX_NOREDIRECTIONBITMAP` (upstream-код IslandWindow) і `WindowPrivate.TrySetTransparentBackground`. Останній — це `IWindowPrivate`, прибирає «backstop» системного XAML і діє на весь потік.
  - `UISettings.AdvancedEffectsEnabled`, `AccessibilitySettings.HighContrast`, `ActualTheme`.
  - Події `AppearanceSettings.MaterialChanged`, `AppearanceSettings.BackgroundOpacityChanged`, `GlassHub.WindowChanged`.
  - `DispatcherQueue` потоку вікна.

### F2. Перезапуск розмиття
- **Файли:** `WindowBackdrop.Refresh` (`WindowBackdrop.cs:116`). Його викликає WndProc `IslandWindow.cs:340` на `WM_DPICHANGED` і `:413` на `WM_EXITSIZEMOVE`.
- **Що робить.** DWM губить accent-blur після перетягування між моніторами або зміни DPI. Тоді вимикаємо його й вмикаємо знову (`SetBlurBehind`: спершу DISABLED, потім BLURBEHIND).
- **Залежності:** власний WndProc, словник HWND → WindowBackdrop.

### F3. Кути й рамка DWM
- **Файли:** `Interop.cs:250-266` (`SetCornerPreference`, атрибут 33; `SetBorderColor`, атрибут 34), виклик у `WindowBackdrop.cs:206-207`.
- **Що робить.** Значення беруться з GlassHub, за замовчуванням 0 (як у системи) і `0xFFFFFFFF` (системна рамка). `0xFFFFFFFE` прибирає рамку.
- **Залежності:** HWND, Windows 11.

### F4. `WindowContext.SupportsWindowMaterials`
- **Файли:** `WindowContext.Win32.cs:569` повертає `true`. `WindowContext.Uwp.cs` повертає `false`, а `SetBackdropMaterial` там зважає на `WindowMaterial` (None вимикає Mica).
- **Хто читає:** `Theme.cs:312`, `AppearanceSettings.cs:883-891`, `SettingsAppearanceViewModel.cs:543`.
- **Залежності:** контракт partial-класу.

### F5. Resize без смикання
- **Файли:** `IslandWindow.cs:349-357, 392-413, 476-525`.
- **Що робить.** Поки тягнуть край (`WM_ENTERSIZEMOVE`), `WM_SIZE SIZE_RESTORED` не передається у CoreWindow і layout не запускається. Таймер `SetTimer` (id `0x5A17`, 150 мс) або `WM_EXITSIZEMOVE` викликає `FlushSizing`: `CoreWindowBridge.Forward(WM_SIZE)`, потім `Layout`, `LayoutDragBar` і `Owner.SizeChanged`.
- **Залежності:** власний WndProc, заглушка CoreWindow системного XAML (там layout синхронний із WM_SIZE), розміри дочірнього HWND острова.

### F6. Режим `--no-activate`
- **Файли:** `IslandWindow.cs:113-116, 172, 184, 213-218, 302-312`.
- **Що робить.** Вікно ніколи не забирає передній план:
  - `WS_EX_NOACTIVATE`, `SW_SHOWNOACTIVATE`, без `SetForegroundWindow`;
  - `WM_MOUSEACTIVATE` повертає `MA_NOACTIVATE`;
  - якщо `WM_ACTIVATE` все ж прийшов (UIA видала право на активацію), передній план одразу повертається вікну з `lParam`.
- **Залежності:** ex-style при `CreateWindowExW`, власний WndProc.

### F7. E2E-драйвер
- **Файли:** `Host/E2eDriver.cs` (670), `Host/E2eDriver.Settings.cs` (345). Запускається з `Host/Program.cs:72`.
- **Що робить.**
  - Потік опитує `LocalState\e2e\cmd.txt` кожні 200 мс і виконує команди через `WindowContext.Main.Dispatcher`. Результати пише в `out.txt`.
  - Watchdog кожні 15 мс повертає передній план (`GetForegroundWindow`/`SetForegroundWindow`).
  - Близько 35 команд: `nav`, `chat`, `slider`, `combo`, `check`, `probe`, `hover`, `tuner`, `glasshub` тощо. Сирі DWM-експерименти: `accent`, `sbt`, `extend`.
  - Знімок, порівняння й відновлення всього LocalSettings з типами значень.
- **Залежності:**
  - `IslandWindow.NoActivate` / `IslandWindow.All` (`E2eDriver.cs:44, 464`).
  - `ApplicationData.Current.LocalFolder` і `.LocalSettings` (рекурсія по `ApplicationDataContainer`).
  - `VisualTreeHelper`, `AutomationProperties`.
  - Режим без активації.

### F8. GlassHub-міст
- **Файли:** `Host/GlassHub.cs` (983), `Host/GlassHubSync.cs` (317), `Telegram.GlassHub.Tests` (net10.0, поза рішенням).
- **Що робить.**
  - Кожні 1,5 с (`DispatcherQueueTimer` на потоці головного вікна) читає `%APPDATA%\GlassHub\resolved.json`.
  - Монітор вікна визначає за центром `GetWindowRect` у фізичних пікселях (`GlassHub.cs:749`).
  - `HubSync` і `HubPresence` порівнюють стан (спільні тест-вектори з DiscordGlass).
  - `AppearanceSettings.SetGlassHubLayer` вмикає шар поверх налаштувань.
  - Кожне вікно отримує `WindowGlass`: матеріал, opacity, тінти, кут, рамку (C-024).
  - Зміни відправляються назад у `LocalState\GlassHub\edits.json` і `pulse.json`. Саме LocalState, бо MSIX віртуалізує нові файли в `%APPDATA%`.
  - Агент визначається за `Mutex Local\GlassHub.Single` і наявністю `%LOCALAPPDATA%\Programs\GlassHub\glasshub.exe`.
- **Залежності:** HWND, `DispatcherQueue`+Timer, `ApplicationData.Current.LocalFolder` (`:182`), `GetWindowRect`, PMv2.

### F9. HandleCollector
- **Файли:** `Host/HandleCollector.cs` (82), запускається з `Host/Program.cs:65`.
- **Що робить.** `System.Threading.Timer` кожні 30 с порівнює `GetProcessHandleCount` з базою. Якщо приріст ≥300, викликає `GC.Collect(non-blocking)` і `WaitForPendingFinalizers`, потім оновлює базу.
- **Залежності:** лише kernel32 і .NET; ні UI, ні HWND.

### F10. ReleaseNative після закриття острова
- **Файли:** `WindowContext.Win32.cs:184-188` (`Dispatch(ReleaseNative, Low)`), `WindowContext.cs:739-748` (захист від повторного виклику через `_nativeReleased`).
- **Що робить.** `Unloaded` для розібраного дерева може не прийти, тому нативні кеші звільняються явно.
- **Залежності:** поведінка `DesktopWindowXamlSource.Close`.

### F11. Identity Primary
- **Файли:** `Telegram.Win32.csproj:259-327`, `Build.Win32.ps1` (`-Identity Primary`), `Import-UnigramData.ps1`.
- **Що робить.** Пакет `38833FF26BA1D.UnigramPrimary` під назвою «Unigram» залишає за собою `tg:`/`tonsite:`, `Telegram.exe` і `.unigram-theme` (XmlPoke-перейменування з умовою на `Win32ClaimsShell`). Маніфест генерується окремо для кожної identity. Імпорт копіює `LocalState` і `Settings\settings.dat` з пакета Unigram.
- **Залежності:** MSIX, `PackageFamilyName`.

### F12. `Package.Win32.Final.xslt`
- **Що робить.** Не дублює `PackageDependency` VCLibs, якщо пакувальник уже додав її сам. Інакше VS 18.11+ дає помилку 0x80073CF3.
- **Залежності:** MSIX packaging.

### F13. Точка входу
- **Файли:** `Host/Program.cs:65, 72`.
- **Що робить.** Запускає `HandleCollector.Start()` і `E2eDriver.Start()`.

**Без змін у форку:** `IslandWindow.NonClient.cs` (наш власний non-client не змінювався), `BootStrapper.Win32.cs`, `InputListener.Win32.cs`, `WindowLayout.cs`, `CoreWindowBridge.cs`, `IslandNative.cs`, `WindowPrivate.cs`. Їх переносити не треба: upstream уже замінив їх WinUI-еквівалентами.

---

## 2. WinUI 3 хост в upstream 13.3

**Точка входу.** `Telegram/Program.WinUI.cs` (`DISABLE_XAML_GENERATED_MAIN`, `csproj:31`). Порядок у `Main`:
- `[STAThread] Main` → `AppInstance.FindOrRegisterForKey("Telegram")` (single-instance, переспрямування активацій, `:78-99`);
- `UnpackagedUpdates.TryStartUpdater`;
- `Toast.RegisterApplication`;
- `XamlOptionalChanges` (`:419-470`; файл `LocalState\xaml-optional-changes.off` їх вимикає);
- за бажанням системний composition engine (`AppSettings.Diagnostics.UseSystemCompositor`);
- `Application.Start` → `DispatcherQueueSynchronizationContext` → `new App()`;
- після виходу `BeginExit` і `LifetimeService.CloseAll`.

Модульний ініціалізатор `BootStrapper.WinUI.cs:39-52` задає CurrentDirectory і PMv2 DPI-awareness.

**Активація.** `BootStrapper.WinUI.OnLaunched` (`:59`). Packaged бере аргументи з `AppInstance.GetActivatedEventArgs`. Unpackaged іде через `StartUnpackaged` (`:107`) з `PlainActivatedEventArgs`.

**Вікно.** `BootStrapper.WinUI.CreateWindow` (`:278-303`): `new Microsoft.UI.Xaml.Window { Title }`, потім `AppWindow.Resize(1024×720 × DPI)`, `WindowLayout.Restore(hwnd, persistedId)` і `new WindowContext(window)`. HWND отримується як `(IntPtr)window.AppWindow.Id.Value` (`WindowContext.WinUI.cs:1010`). Додаткові вікна відкриває `ViewService.WinUI.cs`.

**`WindowContext.WinUI.cs`** (1116 рядків):
- Конструктор (`:72-150`) задає `ExtendsContentIntoTitleBar = true`, `UpdateTitleBar`, `SetIcon`. Підписується на `Window.Activated`, `VisibilityChanged`, `SizeChanged`, `AppWindow.Closing`, `AppWindow.Changed` і на `InputNonClientPointerSource`.
- `Activate` (`:181`): `SW_SHOWMAXIMIZED` або `AppWindow.Show(true)`, `Restore`, `Window.Activate`, `SetForegroundWindow`.
- `ConsolidateAsync` (`:286`) відписується, а потім викликає `_window.Close()`.
- `OnAppWindowChanged` (`:593`) веде TitleBarChanged, IsMaximized і `UpdateMinSize`, а також відкладене `WindowLayout.Save` (замість `WM_EXITSIZEMOVE`).

**Backdrop.** `SetBackdropMaterial` → `_window.SystemBackdrop ??= new MicaBackdrop()` (`:990-993`), один рядок, жодного DWM. `Win32.SetBackdrop` і `SetDarkMode` в `Host/Interop.cs` залишилися, але ніде не викликаються.

**Title bar і non-client** (70d1cee45). Застосунок сам малює кнопки в `WindowPresenter` і повідомляє їхні прямокутники як `NonClientRegionKind.Minimize/Maximize/Close` через `InputNonClientPointerSource.SetRegionRects` (`:766-790, 1043-1114`). Від цього працюють snap layouts і системні команди. Стани кнопок передаються через NonClientPointer-події (`:805-827`). `SetHostCaptionButtons` викликає `OverlappedPresenter.SetBorderAndTitleBar(true, buttons == All)` (`:742`). Ні власного `WM_NCCALCSIZE`, ні `WM_NCHITTEST` немає.

**`Host/Interop.cs`** (550): ті самі P/Invoke-оголошення, без WndProc вікна.

**`Host/WindowLayout.cs`** (220): збереження й відновлення `WINDOWPLACEMENT` за `PersistedId`.

**Прецедент сабкласингу.** `Common/TaskbarButton.cs:122` викликає `SetWindowSubclass` на HWND головного WinUI-вікна (`[UnmanagedCallersOnly]`), а знімає його на `WM_NCDESTROY`. Через цей механізм можна повернути наші `WM_*` хуки.

**`GlobalUsings.WinUI.cs`** генерується командою `Telegram.WinUI.Rewriter --usings` з WinAppSDK 2.6.5. Принцип:
- `Microsoft.UI.Xaml.*` підключено як global using.
- Кожен тип з `Windows.UI.Composition` має глобальний аліас на `Microsoft.UI.Composition`. Аліас перемагає `using Windows.UI.Composition;` у файлі.
- Неіснуючі `Windows.UI.Xaml.*` оголошено порожніми просторами імен, тож старі `using` у файлах компілюються.
- `DispatcherQueue` перемапляється на `Microsoft.UI.Dispatching` (`CsWinRT.cs:19`), `Colors` на `Microsoft.UI.Colors`.
- `Windows.UI.Color`, `UISettings` і `AccessibilitySettings` лишаються з Windows SDK.

Наслідок: `Windows.UI.Composition.Compositor` (системний компоновник) доступний лише за повним іменем.

**`Telegram.WinUI.Rewriter --markup`** патчить два XAML-файли в obj (див. §0).

**`Telegram.WinUI.Projection`** генерує CsWinRT 3 (preview) reference-проєкцію для WinAppSDK, WebView2 і Win2D. `-p:TelegramCsWinRT=2` перемикає на CsWinRT 2.3.1, і тоді проєкції порожні. TFM: `net11.0-windows10.0.26100.1` для CsWinRT 3 і `.0` для CsWinRT 2. `Telegram.Native.Projection` робить те саме для `Telegram.Native.winmd`.

**Unpackaged** (`UNPACKAGED` визначено завжди: `csproj:93`). Вмикається через `-p:Unpackaged=true` або профіль «Telegram.WinUI (Unpackaged)» (`Telegram.WinUI.Unpackaged.targets`). Тоді `WindowsPackageType=None` і WinAppSDK self-contained. Дані лежать у `%LOCALAPPDATA%\TelegramFZ-LLC.Windows[.Debug]\LocalState|LocalCache|TempState` (`AppPaths.cs:28-60, 105-111`). Налаштування — у реєстрі `HKCU\Software\Classes\Local Settings\Software\TelegramFZ-LLC\Windows[.Debug]` (`SettingsStore.cs:150-180`).

**Packaged.** Identity `Layout` (`38833FF26BA1D.UnigramWinUI`, суфікс заявок `-winui`) або `Bundle` (`csproj:246-269, 310-313`).

**Win2D.** `Microsoft.Graphics.Win2D` 1.4.0, той самий API `Microsoft.Graphics.Canvas`. `Common/Direct2D.cs` є в обох деревах, тож SmoothGlass і подібні в принципі переносяться.

---

## 3. Таблиця відповідності

Складність: S — до дня, M — 1–3 дні, L — понад 3 дні або дослідження з невідомим результатом.

| # | Наша функція | Куди у WinUI-хості | Перенесення | Склад. | Чому / ризики |
|---|---|---|---|---|---|
| F1a | Матеріал «Немає» + тінт-шар на `WindowPresenter` | Новий `Host/WindowBackdrop.cs` (WinUI-версія); `WindowContext.WinUI.SetBackdropMaterial` → `_backdrop ??= new WindowBackdrop(_window, _handle, content)`; Dispose у `ConsolidateAsync` | 1:1 (логіка `Update`, `Fallback`, `_background`) | S | «Немає» означає `SystemBackdrop = null` і непрозорий `_background`. `WindowPrivate` не потрібен: будь-який `SystemBackdrop` сам прибирає backstop XAML |
| F1b | «Акрил» (DWMSBT_TRANSIENTWINDOW) | Власний `SystemBackdrop` з `DesktopAcrylicController` і власною `SystemBackdropConfiguration { IsInputActive = true }` | Переробка | M | Вбудований `DesktopAcrylicBackdrop` на неактивному вікні стає суцільним; власна конфігурація тримає скло живим. TintOpacity і LuminosityOpacity можна задати, тінт лишається на `_background` |
| F1c | «Розмиття» (accent BLURBEHIND, без шуму й люмінозності) | **Варіант B:** той самий контролер з `TintOpacity=0`, `LuminosityOpacity=0` (наближення). **Варіант C:** власний `SystemBackdrop` → `Windows.UI.Composition.Compositor.CreateHostBackdropBrush()` (+ тінт/сатурація через effect) → `ICompositionSupportsSystemBackdrop.SystemBackdrop`. **Варіант D:** прозорий `SystemBackdrop` (`CreateColorBrush(Transparent)`) і без змін наш `Win32.SetBlurBehind` на HWND | B — переробка; C — переробка 1:1 за суттю; D — 1:1 коду, але потрібен spike | B: M; C: M–L; D: S–M (spike) | У `Microsoft.UI.Composition` немає `CreateHostBackdropBrush`. Він є лише в системному `Windows.UI.Composition`, якому потрібна `Windows.System.DispatcherQueue` на потоці (`CreateDispatcherQueueController` уже є в `Interop.cs`; `DispatcherQueue.GetForCurrentThread` на WinUI повертає null). Саме так усередині працюють MicaController і DesktopAcrylicController. Зразок у WinUIEx: `CompositionBrushBackdrop`, `BlurredBackdrop`, `TransparentTintBackdrop` (MIT; за пам'яттю, звірити з актуальною версією). Для D треба перевірити, що accent-blur видно крізь прозорий корінь WinUI і що вікно не має непрозорої redirection-поверхні |
| F1d | Mica / Mica Alt (у форку зведені до BlurBehind) | `MicaBackdrop { Kind = Base/BaseAlt }` за потреби | 1:1 | S | Логіку в `AppearanceSettings.cs:883` залишити: на WinUI `SupportsWindowMaterials` теж `true` |
| F1e | `IsSupported` (версія ОС, High Contrast, AdvancedEffects) | Той самий метод у WinUI `WindowBackdrop` | 1:1 | S | Контролери мають `IsSupported()`. High Contrast передається через `SystemBackdropConfiguration.IsHighContrast` або веде до «Немає», як зараз |
| F2 | `Refresh` blur після drag і DPI | `SetWindowSubclass` на `_handle` (як у `TaskbarButton.cs:122`): `WM_DPICHANGED` і `WM_EXITSIZEMOVE` → `WindowBackdrop.Refresh` | 1:1 лише для варіанта D | S | Для B і C не потрібен: контролер сам переживає зміну монітора |
| F3 | DWM кути і рамка | `Win32.SetCornerPreference` / `SetBorderColor` на `_handle` з `WindowBackdrop.Update`; константи 33/34 додати в upstream `Interop.cs` | 1:1 | S | HWND той самий топ-рівневий. Перевірити, що `OverlappedPresenter.SetBorderAndTitleBar(true, …)` і зміна стилю не скидають атрибути (за потреби застосовувати повторно після `SetHostCaptionButtons`) |
| F4 | `SupportsWindowMaterials` | `WindowContext.WinUI.cs`: `public static bool SupportsWindowMaterials => true;`. Наш `WindowContext.Uwp.cs` (+12) злити | 1:1 | S | Без цього не скомпілюються `Theme.cs`, `AppearanceSettings.cs` і ViewModel |
| F5 | Відкладений layout під час resize | `SetWindowSubclass`: `WM_ENTERSIZEMOVE`/`WM_EXITSIZEMOVE`. На старті перетягування зафіксувати `Width`/`Height` кореня (`WindowPresenter`) поточним розміром, а після 150 мс спокою або на `EXITSIZEMOVE` зняти (`DispatcherQueueTimer`) | Переробка або неможливо 1:1 | M | У WinUI `WM_SIZE` обробляє сам фреймворк (bridge острова), і притримати його не можна. Layout тут асинхронний (на тіку рендера), тому «рамка відстає» може й не повторитися. **Спершу виміряти**, можливо функція не потрібна. Ризик заморожування: під час збільшення буде видно смугу backdrop (зі склом це прийнятно) |
| F6 | `--no-activate` | Прапорець перенести в `E2eDriver` або `WindowContext` (`IslandWindow` зник). `BootStrapper.WinUI.CreateWindow`: до показу `SetWindowLongPtrW(GWL_EXSTYLE, \|WS_EX_NOACTIVATE)`. `WindowContext.Activate`: `AppWindow.Show(false)` без `_window.Activate()` і `SetForegroundWindow`; також `ShowWindow(SW_SHOWMAXIMIZED)` замінити на `SW_SHOWNOACTIVATE`. Субклас: `WM_MOUSEACTIVATE` → `MA_NOACTIVATE`, а на `WM_ACTIVATE` повертати передній план `lParam` | Переробка | M | Перевірити, що без `Window.Activate()` контент рендериться і `Loaded` приходить (`AppWindow.Show(false)` = `SW_SHOWNOACTIVATE`). `OnActivated` не спрацює, тож онлайн-статус і `WindowContext.Active` будуть іншими. Single-instance: `FindOrRegisterForKey("Telegram")` переспрямує другий запуск у вже запущений екземпляр. Debug-unpackaged має окремий профіль, але чи окремий ключ AppInstance, треба перевірити |
| F7a | E2E-драйвер, команди | `Host/E2eDriver.cs` майже без змін: `IslandWindow.All` → `WindowContext.All` + `(IntPtr)Handle`; `ApplicationData.Current.LocalFolder` → `AppPaths.LocalPath`; запуск із `Program.WinUI.cs` після `new App()` або з `OnLaunched` | 1:1 з дрібними правками | S | `VisualTreeHelper.FindElementsInHostCoordinates`, `XamlRoot.RasterizationScale`, `AutomationProperties` є у WinUI 3. Команду `pane` прибрати (гамбургера немає). `accent`/`sbt`/`extend` мають сенс лише для варіанта D |
| F7b | Знімок і відновлення LocalSettings | `E2eDriver.Settings.cs` переписати на `ISettingsStore` (`SettingsStore.Local`: `Keys`, `ContainerNames`, `GetContainer`, `TryGetContainer`, `Remove`) | Переробка | S–M | Unpackaged налаштування лежать у реєстрі (типізовано), packaged — у `ApplicationDataContainer`. Абстракція upstream покриває обидва |
| F8a | GlassHub: опитування, шар, sync | `Host/GlassHub.cs` + `GlassHubSync.cs` без змін логіки. `Register`/`Unregister` викликати з WinUI `WindowBackdrop` з `_window.DispatcherQueue`. `DispatcherQueue` і `DispatcherQueueTimer` уже перемаплені на `Microsoft.UI.Dispatching` (`CreateTimer` є) | 1:1 | S | `using Windows.System;` не заважає, бо аліас перемагає. `GetWindowRect` у PMv2 (BootStrapper.WinUI:51) дає ті самі фізичні пікселі. Тести `Telegram.GlassHub.Tests` не залежать від хоста |
| F8b | GlassHub: де лежать `edits.json`/`pulse.json` | `ApplicationData.Current.LocalFolder` → `AppPaths.LocalPath` | Переробка контракту з агентом | S (Telegram) + S–M (агент GlassHub) | Тека залежить від режиму. Packaged WinUI: `Packages\38833FF26BA1D.UnigramWinUI_…\LocalState\GlassHub` (нова PFN). Unpackaged: `%LOCALAPPDATA%\TelegramFZ-LLC.Windows[.Debug]\LocalState\GlassHub`; віртуалізації там немає, тож можна писати й одразу в `%APPDATA%\GlassHub`. Агента (`D:\GlassHub`) і `e2e\unigram.mjs`/`activate.ps1` треба навчити нових шляхів |
| F8c | Значення GlassHub для кожного вікна (кути, рамка, тінт, матеріал) | Через `WindowGlass` у WinUI `WindowBackdrop.Update`: матеріал вибирає `SystemBackdrop`, тінт іде на `_background`, кути й рамка — через DWM | 1:1 | S | Зміна матеріалу означає заміну `Window.SystemBackdrop`. Якщо часто перемикати (повзунки), перевірити мерехтіння. Повзунок opacity не чіпає backdrop, лише `_background` |
| F9 | HandleCollector | `Program.WinUI.cs`: `HandleCollector.Start()` перед `Application.Start` або в колбеку | 1:1 | S | Спершу **виміряти**, чи хендли так само ростуть у WinUI 3 / CoreCLR. Upstream має `GarbageCollectionMonitor` лише для .NET Native |
| F10 | `ReleaseNative` після закриття | `WindowContext.WinUI.ConsolidateAsync` після `_window.Close()`: `Dispatcher.Dispatch(ReleaseNative, Low)`; guard `_nativeReleased` злити в `WindowContext.cs` | 1:1 | S | Upstream уже кличе `ReleaseNative` з `OnUnloaded` і з `OnShutdownDrain` (`WindowContext.cs:759, 1013`), тож guard від подвійного виклику стає ще кориснішим. Перевірити, чи `Unloaded` на WinUI 3 приходить після `Window.Close` |
| F11 | Identity Primary і імпорт даних | `Telegram.WinUI.csproj`: `WinUIIdentity=Primary` (identity `UnigramPrimary`, DisplayName «Unigram»), умова на `XmlPoke` заявок (`csproj:310-313`); параметр у `Build.WinUI.ps1` (`ValidateSet 'Bundle','Layout'`) | Переробка | S (packaged) / M (unpackaged) | Packaged: `Import-UnigramData.ps1` працює як є, якщо PFN `…UnigramPrimary` той самий. Unpackaged: заявки `tg:` реєструє інсталятор (`Telegram.Installer/Telegram.iss`), а `settings.dat` (hive) треба конвертувати в реєстр `UnpackagedSettingsStore`. Готового інструмента для цього немає |
| F12 | VCLibs dedupe у Final.xslt | `Package.Win32.Final.xslt` (WinUI використовує той самий файл, `csproj:345-351`) | 1:1 / можливо не потрібно | S | Upstream передає `VCLibsName=''` і `DesktopVCLibsName` (лише Release). Наш guard `not(f:PackageDependency[@Name=…])` перенести на обидві гілки, якщо 0x80073CF3 повториться |
| F13 | Хуки старту | `Program.WinUI.cs` / `BootStrapper.WinUI.OnLaunched` | 1:1 | S | — |
| — | Наш власний non-client | Не переносити: WinUI використовує `ExtendsContentIntoTitleBar` + `InputNonClientPointerSource` (70d1cee45) | — | — | Форк `IslandWindow.NonClient.cs` не змінював |
| — | `WS_EX_NOREDIRECTIONBITMAP`, `WindowPrivate` | Не переносити | Неможливо і не потрібно | — | Вікно створює фреймворк, а прозорість кореня дає `SystemBackdrop` |
| — | `PaneMaterial` (RootWindow) | Немає цілі: гамбургер видалено (4deef1391) | Неможливо як є | — | Перепридумати для нової навігації (`MainPage`/`NavigationFrame`) або відкинути. У WinUI 3 in-app `AcrylicBrush` рендериться, на відміну від острова |
| — | In-app скло (`SmoothGlass`, `SolidGaussianBrush`, `FadingGlassBrush`, `ContentGlow`, `ProgressiveGlass`) | Спільний код, не хост | Очікується 1:1 | S–M (компіляція й перевірка) | `Compositor.CreateBackdropBrush()` є в `Microsoft.UI.Composition`. Win2D для WinUI має той самий API. Як і в острові, вони не бачать системного backdrop: семплюють лише XAML-вміст |

---

## 4. Прозорість до робочого столу: рекомендація

1. **Фаза 1 (M).** Власний `GlassBackdrop : Microsoft.UI.Xaml.Media.SystemBackdrop`:
   - у `OnTargetConnected` створює `DesktopAcrylicController`, `AddSystemBackdropTarget` і `SetSystemBackdropConfiguration(new { IsInputActive = true, Theme = … })`;
   - для «Розмиття» `TintOpacity = 0`, `LuminosityOpacity = 0`; для «Акрил» залишити типові значення;
   - щільність, як і зараз, задає тільки `WindowPresenter.Background` з альфою `BackgroundOpacity`;
   - Mica / Mica Alt, якщо їх повертати, через `MicaBackdrop`.

   Це підтримуваний API, і він не залежить від недокументованого `SetWindowCompositionAttribute`.
2. **Spike (0,5–1 дня)** для варіанта D: прозорий `SystemBackdrop` разом з нашим `Win32.SetBlurBehind` і `DWMWA_SYSTEMBACKDROP_TYPE` на `AppWindow.Id`. Якщо працює, отримуємо піксель у піксель те саме розмиття, що в Win32-хості (без шуму й люмінозності), і повторно використовуємо `WindowBackdrop.Apply` та e2e `accent`/`sbt`/`extend`. Потрібен субклас для `Refresh` (F2).
3. **Варіант C** (`CreateHostBackdropBrush` у власному `SystemBackdrop`) — якщо B недостатньо схожий, а D не працює. Він дає повний контроль над графом ефектів (сатурація, додаткова розмитість через `Windows.UI.Composition` effect factory). Ціна — свій `Windows.System.DispatcherQueueController` на UI-потоці й обробка втрати пристрою.

## 5. Порядок робіт

1. Злити upstream, видалити Win32-хост (взяти upstream-бік у 6 modify/delete файлах). Додати `SupportsWindowMaterials`. Тимчасово `-p:WinUIBannedApisAsErrors=false`.
2. F9, F13, F10, F7a, F8a/b: механічні правки (S).
3. F1 і F3 (WinUI `WindowBackdrop`, фаза 1), F4. Потім spike D, F2.
4. F6, F7b (e2e без активації), потім F5 (спершу вимір).
5. F11 (Primary для WinUI), F12, `PaneMaterial`.
6. Повернути `WinUIBannedApisAsErrors=true`, оновити `.okf` (`transparency.md`, `local-build.md`, `tech-stack.md`).

## 6. Збірка WinUI flavour

Деталі — у звіті. Коротко:
- Режими: unpackaged (`-p:Unpackaged=true` або профіль «Telegram.WinUI (Unpackaged)») і packaged loose layout (F5, профіль MsixPackage).
- Блокер: на машині немає .NET 11 SDK (`net11.0-windows10.0.26100.1`).
- CMake: першим у PATH стоїть Strawberry cmake 3.29, а треба 4.4.4 з `C:\Program Files\CMake\bin`.
- Bootstrap: `Bootstrap.ps1 -Target windows -Arch x64 -SkipWalletEngine` (tdjson і vcpkg `x64-windows` ще не зібрані).
- Збирати лише через `Telegram.WinUI.slnx`: нативні проєкти вмикають WinUI-режим за назвою рішення.
- Наш `unigram-request-id.patch` (`Libraries/tdjson/build.ps1`) замінено upstream-ним `tdjson.patch`, який накладає Bootstrap.
