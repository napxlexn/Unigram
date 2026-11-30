---
type: Plan
title: "Перенесення форку на upstream 13.3 і WinUI 3"
description: "Покроковий план: гаряче виправлення витоку в поточній збірці, злиття з 13.3, перенесення хоста на WinUI 3, режими шапки й поля вводу поверх острівців upstream."
timestamp: "2026-11-30T00:00:00+00:00"
---

# Перенесення форку на upstream 13.3 і WinUI 3 — план

> **Для виконавців:** REQUIRED SUB-SKILL: superpowers:executing-plans (нативно) з агентами для паралельних частин
> (Task 0 ∥ Tasks 1–2). Кроки — чекбокси `- [ ]`.

**Мета:** форк працює на upstream 13.3 у WinUI 3 flavour з усім нашим склом, GlassHub і E2E, без витоку дескрипторів,
а шапка й поле вводу мають обидва режими (наш і острівці upstream) з нашим за замовчуванням.

**Архітектура:** upstream-гілка `develop` (a82e016fa) зливається з `local-build` (c01ca4e55) одним merge-комітом на гілці
`port/winui`: історія 92 комітів зберігається, force-push не потрібен, `local-build` наприкінці просто перемотується.
Win32-хост не відновлюємо: його функції переносимо у WinUI-хост upstream (`WindowContext.WinUI.cs`, власний
`SystemBackdrop`, сабклас HWND як у `TaskbarButton.cs:122`). Наше скло накладається на каркас острівців upstream
(`UpdateIslands`, `SlidePanel`, `ApplySideButtons`) і їде на його анімаціях.

**Стек:** C# / .NET 11, WinUI 3 (Windows App SDK, CsWinRT 3), Microsoft.UI.Composition, Win2D для WinUI, C++/WinRT
(`Telegram.Native`), TDLib (`x64-windows`), MSBuild з VS 18.11.

**Специфікація:** [host-map.md](host-map.md), [shared-map.md](shared-map.md), [leak-report.md](leak-report.md) у цій теці,
а також рішення користувача від 2026-11-30 (нижче, у «Глобальних обмеженнях»).

## Глобальні обмеження
- Автор усіх комітів — лише користувач: **жодних `Co-Authored-By`** чи згадок моделі.
- Повідомлення комітів англійською, у стилі репозиторію (повне речення в наказовому способі, що описує поведінку).
- Після кожного значущого кроку — запис у `.okf/log.md` і `python ~/.claude/okf/okf_tool.py validate D:/Unigram/.okf` з 0 помилок.
- Пуш лише з точкою відновлення (тег `okf/pre-sync-<ts>-<гілка>` + запис у `~/.claude/okf/undo-log.json`), лише
  `--force-with-lease`, ніколи `--force`.
- Збірка лише через `Telegram.WinUI.slnx`, Debug|x64; першим у PATH — `C:\Program Files\CMake\bin` (4.4.4); .NET SDK 11.0.100.
- Цільовий режим запуску — packaged loose layout, ідентичність `38833FF26BA1D.UnigramWinUI` (ApplicationData як зараз).
- Шапка чату: режими «Капсула» (наш, **за замовчуванням**), «Скло», «Скло з переходом», «Острівці» (upstream).
- Поле вводу: режими «Капсула» з повідомленнями під склом (наш, **за замовчуванням**), «Смуга», «Скло з переходом», «Острівець» (upstream).
- Заокруглення: новий вузол «Острівці чату», значення −1 = «як у повідомлень» (`AppSettings.Appearance.CornerRadius`) за
  замовчуванням; злиття острівців лише перемикачем Docked.
- **Анімації upstream зберігаються:** виїзд/розмір картки смуг (`392d79a02`), прилиплі заголовки (`08c0c61f0`), бічні острівці
  0.4→1 (`d05d0c6ad`), футер завантажень з кола (`af3b13042`), злиття Docked (`96213854f`). Геометрія нашого скла (розмір,
  зсув, кліп) прив'язується до тих самих `ExpressionAnimation`/покадрових колбеків і ніколи не задається статично поверх них.
- Відступи, що доходять до `ChatHistoryView`, кратні 4 DIP (`ae71c393a`: інакше layout cycle на 125 %).
- `App.xaml`: рівно 6 `BackgroundSource="Backdrop"`; `Generic.xaml`: рівно 1 блок `EdgeWebPresenter` (вимога `Telegram.WinUI.Rewriter`).
- Заборонені API (RS0030, `BannedSymbols.WinUI.txt`): `ApplicationData.Current` → `AppPaths`/`SettingsStore`;
  `Windows.System.DispatcherQueue` → `DispatcherQueue` (Microsoft.UI.Dispatching).
- Скло не тримає поверхні до GC: усе, що `SmoothGlass`/`ContentGlow` створюють, закривається при `Detach`.
- Дані користувача лише копіюються, ніколи не переносяться; перед копіюванням — резервна копія.

## Фокус перевірки
1. **Сон/пробудження з анімованими емодзі й реакціями** → анімації відновлюються, дескриптори Telegram і dwm повертаються до бази (Task 0, Task 3).
2. **Масштаб 125 % і 175 %, перемикання режимів шапки/поля вводу** → жодного зависання розкладки (Task 6, 7, 9).
3. **Неактивне вікно** → скло вікна лишається прозорим, а не суцільним (Task 4).
4. **Анімація бічних острівців / картки смуг у режимі «Капсула»** → кліп повідомлень і контур скла не відстають і не смикаються (Task 6, 7).
5. **Перший запуск WinUI-збірки після перенесення налаштувань** → вигляд як у старій збірці, акаунт працює (Task 10).

---

### Task 0: Гаряче виправлення витоку в поточній Win32-збірці (паралельно, агент)

**Файли (гілка `local-build`, окреме дерево `D:\Unigram-win32`):** зміни з `leak-fix-c01ca4e55.diff` (10 файлів:
`Telegram.Native/Direct2DDevice.{cpp,h,idl}`, `Telegram/Common/Direct2D.cs`, `Controls/AnimatedImage.cs`,
`Controls/Media/{ContentGlow,SmoothGlass}.cs`, `Host/HandleCollector.cs`).

- [ ] `git worktree add D:\Unigram-win32 local-build`, сабмодулі, `Constants.Secret.cs` скопіювати з `D:\Unigram\Telegram`.
- [ ] `git apply` диф; збірка за `.okf/local-build.md` (кроки 3–5, Release). Очікувано: 0 помилок.
- [ ] Резервна копія `D:\Unigram\Telegram\bin\win32\x64\Release\net10.0-windows10.0.26100.0\win-x64` → `D:\Unigram-win32-bin-backup`;
  закрити форк; скопіювати новий вихід поверх зареєстрованої теки (реєстрацію пакета не чіпати).
- [ ] Перевірка (коротка, функціональна): сценарій A і B з leak-report.md. Добові заміри користувач скасував (2026-11-30):
  причина зрозуміла, одразу виправляємо. `handle-sampler.ps1` лишається в теці на випадок повторення симптому.
- [ ] Коміти на `local-build` (окремо: порт `0887c9db7`, порт `fcf2aafac`, скло/ContentGlow, HandleCollector), запис у `.okf/log.md`, пуш з тегом.

### Task 1: Базова WinUI-збірка upstream 13.3 без наших змін

**Файли:** лише `D:\Unigram` на `port/winui` (=a82e016fa); нічого не комітимо.

- [ ] `MSBuild Telegram.WinUI.slnx -t:Telegram_WinUI -restore -p:Configuration=Debug -p:Platform=x64`. Очікувано: 0 помилок.
- [ ] Зареєструвати loose layout `UnigramWinUI`, запустити. Користувач один раз входить в акаунт (окрема сесія; спільний ключ із Win32-збіркою не копіюємо).
- [ ] Записати базові дескриптори (Telegram, dwm) і точну команду збірки/реєстрації в `.okf/local-build.md` (переписується в Task 11).

### Task 2: Злиття `local-build` у `port/winui` і робоча збірка

**Файли:** merge-коміт + компіляційні виправлення.
- Видалити (взяти upstream): `Build.Win32.ps1`, `Telegram/Telegram.Win32.csproj`, `Host/{IslandWindow,Program,WindowBackdrop}.cs`,
  `Navigation/WindowContext.Win32.cs`, `Package.Win32.Final.xslt` (наш guard VCLibs — лише якщо 0x80073CF3 повториться).
- Взяти upstream: `Libraries/tgcalls`, `Libraries/vcpkg-ports/webrtc/*`, `Telegram.Native.Calls/*`, `Libraries/tdjson/build.ps1`
  (наші відкати й `unigram-request-id.patch` застаріли: upstream має `tdjson.patch`); `StoriesStrip.xaml.cs` (наш фікс уже в upstream).
- `Views/ChatView.xaml(.cs)`: взяти upstream цілком; наші режими повертаються в Task 6–7 (джерело — `git show c01ca4e55:<path>`).
- Злити вручну за shared-map.md §1: `Theme.cs` (без `muxcCopy`), `ReactionButton.cs` (на `ReactionButtonBase`), `ChatHistoryView.cs`,
  `MasterDetailView.cs`, `WindowContext.cs` (+ guard `_nativeReleased`), `WindowContext.Uwp.cs`, `ClientService.cs`, `Generic.xaml`,
  `SettingsAppearancePage.xaml.cs`, `Interop.cs`, `App.xaml` (6 Backdrop), `Telegram.csproj` (+6 наших файлів).
- Іконки: наші 35 кодів U+F7A8–F7CA → U+F7BE–F7E0 у `Tools/IconFont/icons.json`, `Controls/Media/Icons.cs` і XAML; перегенерувати `Telegram.ttf`.
- `RootWindow.xaml.cs`: прибрати `PaneGlass`/`UpdatePaneMaterial` (цілі немає після `4deef1391`); ключ налаштування лишити для міграції.
- WinUI-виправлення (shared-map.md §3): №1 alias `DirectXPixelFormat` у `SmoothGlass.cs`; №3–6 прибрати повні `Windows.UI.Xaml.*`;
  №10 `AddOrUpdate` без `muxcCopy`. **Окремим комітом** №2: `Windows.System.DispatcherQueue.GetForCurrentThread()` → `DispatcherQueue.GetForCurrentThread()` у `SmoothGlass.cs:146,186`.
- `Host/{GlassHub,GlassHubSync,E2eDriver,E2eDriver.Settings,HandleCollector}.cs` тимчасово `<Compile Remove>` у `Telegram.WinUI.csproj` (знімає Task 5).
- `.okf/` і `notes/` приходять злиттям; ця тека `plans/` комітиться разом із ними.

- [x] `git merge --no-ff --no-commit local-build`, розв'язати за списком, `git commit` («Merge local-build into upstream 13.3 for the WinUI port») — 2dc8d1170.
- [x] Збірка (команда Task 1). Очікувано: 0 помилок, 0 нових попереджень RS0030. Команда: `MSBuild Telegram.WinUI.slnx -m -p:Configuration=Debug -p:Platform=x64 -p:RestorePackagesConfig=true`.
- [ ] Запуск: сторінка «Вигляд» відкривається, скло бульбашок і реакцій (Precise rim) малюється, після втрати пристрою (`dxcap -forcetdr`) обідок перемальовується.
- [x] Коміти компіляційних виправлень окремо від merge (fbf41596e, 27c00c048, 4b4df276b; хук — 58e685c23; `.gitignore` пропускає `.okf/**/*.md`).

### Task 3: Виправлення витоку скла на коді 13.3

**Файли:** `Telegram/Common/Direct2D.cs`, `Controls/Media/SmoothGlass.cs`, `Controls/Media/ContentGlow.cs`, `Host/HandleCollector.cs`
(частини 3–5 з leak-report.md; частини 1–2 уже в 13.3).
**Produces:** `Direct2D.GlassDevice` (окремий `CompositionGraphicsDevice` для скла, замінюється разом з пристроєм рендерингу).

- [x] Перенести частини 3–5 дифу на 13.3 (e79a6039a; `GlassDevice` на `CreateGraphicsDevice` з 13.3, нативних змін не треба; `HandleCollector.Start()` у `Program.WinUI.cs`) (`SmoothGlass` малює на `Direct2D.GlassDevice`, `Detach` закриває поверхні; `ContentGlow` закриває копію й спрайт; повний GC раз на 10 хв).
- [ ] Перевірка: сценарій B (Section, DxgkCompositionObject у Telegram; Section, DxgkSharedResource, DxgkCompositionObject у dwm) повертаються до бази Task 1 ±5 %.
- [ ] Коміт; запис у `.okf/log.md`.

### Task 4: Матеріали вікна у WinUI-хості

**Файли:** Create `Telegram/Host/GlassBackdrop.cs` (`sealed class GlassBackdrop : Microsoft.UI.Xaml.Media.SystemBackdrop`),
`Telegram/Host/WindowBackdrop.cs` (WinUI-версія: тінт-шар на `WindowPresenter.Background`, DWM кути/рамка);
Modify `Navigation/WindowContext.WinUI.cs` (`SupportsWindowMaterials => true`, `SetBackdropMaterial`, Dispose у `ConsolidateAsync`), `Host/Interop.cs` (атрибути 33/34).
**Produces:** `WindowBackdrop.Register(WindowContext)`/`Update(WindowGlass?)` — їх споживає GlassHub (Task 5).

- [x] Spike (≤1 дня): прозорий `SystemBackdrop` + наш `Win32.SetBlurBehind` на `AppWindow.Id`. Якщо розмиття видно і є стабільним — варіант D (піксель у піксель зі старим) + сабклас `WM_DPICHANGED`/`WM_EXITSIZEMOVE` → `Refresh`. **Результат: accent у WinUI-вікні не видно (чорне); сабклас не потрібен.**
- [x] Інакше варіант B: `GlassBackdrop` на `DesktopAcrylicController` з власною `SystemBackdropConfiguration { IsInputActive = true }`; «Розмиття» = `TintOpacity 0`, `LuminosityOpacity 0`; «Акрил» — типові; «Немає» = `SystemBackdrop null` + непрозорий тінт. **Зроблено точніше: «Розмиття» = `BlurBackdrop` з `HostBackdropBrush` (без шуму й яскравості); «Акрил» = `GlassBackdrop`. Плюс виправлено падіння конструктора на `AccessibilitySettings.HighContrastChanged` → `ThemeSettings` (17a927361).**
- [ ] Перевірка: «Акрил»/«Розмиття»/«Немає» перемикаються наживо; **неактивне вікно лишається прозорим** (✓ розмиття, знімок 2026-11-30); перетягування між моніторами 100 %↔150 % не губить розмиття; High Contrast → «Немає».
- [x] Коміт; `.okf/transparency.md` (розділ WinUI). cd48cad32, 17a927361.

### Task 5: Сервіси хоста: GlassHub, E2E, HandleCollector, ReleaseNative

**Файли:** зняти `<Compile Remove>` з Task 2; `Host/GlassHub.cs` (`ApplicationData.Current.LocalFolder` → `AppPaths.LocalPath`),
`Host/E2eDriver.cs` (`IslandWindow.All` → `WindowContext.All`; прапорець `--no-activate` переїжджає в `WindowContext.WinUI.cs`: `WS_EX_NOACTIVATE`,
`AppWindow.Show(false)`, сабклас `WM_MOUSEACTIVATE`→`MA_NOACTIVATE`), `Host/E2eDriver.Settings.cs` (на `ISettingsStore`), `Program.WinUI.cs`
(`HandleCollector.Start()`, `E2eDriver.Start()`), `WindowContext.WinUI.ConsolidateAsync` (`ReleaseNative` з `Low`). Команду e2e `pane` прибрати.
Окремий репозиторій `D:\GlassHub`: шлях `edits.json`/`pulse.json` → `Packages\38833FF26BA1D.UnigramWinUI_g9c9v27vpyspw\LocalState\GlassHub`.

- [x] `dotnet run -c Release --project Telegram.GlassHub.Tests` — усі вектори проходять (до і після). 27/27; агент `cargo test` 138/138.
- [x] E2E: `check ?`, `combo`, `slider`, snapshot/compare/restore налаштувань працюють у `--no-activate` без крадіжки фокусу. fab3a8e22: `state`, `glasshub`, `nav`, `controls`, `settings-snapshot`/`settings-diff` перевірено, фокус не змінювався.
- [ ] GlassHub: значення для кожного монітора застосовуються, правки повертаються з «Для всіх моніторів»; без агента 10 с → наш вигляд. Значення з `resolved.json` WinUI-збірка вже бере (base 50, blur). Агент читає правки й пульс обох пакетів — коміт `b9dbb48` у `D:\GlassHub`, **ще не встановлено** (`install.ps1` перезапускає агента — на рішення користувача).
- [ ] Resize: виміряти, чи рамка відстає від курсора; переносити відкладений layout (F5 з host-map.md) лише якщо так.
- [ ] Коміти (Telegram і GlassHub окремо).

### Task 6: Шапка чату — чотири режими поверх острівців

**Файли:** `Views/ChatView.xaml(.cs)`, `Services/Settings/AppearanceSettings.cs` (`ChatHeaderStyle.Original` тепер означає острівці upstream —
нового значення enum не додаємо, збережені налаштування не мігруються; типове значення для незбережених → `Capsule`), сторінка «Вигляд» і ViewModel.
Джерело нашої логіки: `git show c01ca4e55:Telegram/Views/ChatView.xaml.cs` (`HeaderGlass`, `ProgressiveGlass`, `UpdateMessagesClip`, `_headerInset`).

- [x] «Острівці»: upstream як є + наше скло-«шкіра» на `HeaderCard`; скло картки смуг — у хості **поза** `ClipperOuter`, геометрія з `_cardOffsetAnimation`/`_cardSizeAnimation`. Зроблено простіше: картка смуг — пензель `SolidGaussianBrush` на самій картці, яку `SlidePanel` уже обрізає анімованою геометрією (03383fe58).
- [x] «Капсула» (за замовчуванням): `LeadingSpacing = 0`, шапка й картка в одному `SmoothGlass`-хості (`HeaderGlass`), розмір/зсув — вирази від анімацій картки; `RootGrid` у рядку 0 (повідомлення під склом), `HeaderScrim` прихований, кліп повідомлень по контуру капсули. 654b10da7: `CapsuleGlass` + `SlidePanel.CardBounds` + `SmoothGlass.BindHeight`; замість переносу `RootGrid` — `ContentPanel` з від'ємним відступом (`ContentPanelMargin`); кліп — за кінцевою висотою смуг. Користувач обрав одну капсулу (2026-11-30).
- [ ] «Скло» = docked + скло на всю ширину; «Скло з переходом» = `ProgressiveGlass` замість `HeaderScrim`. «Суцільна» зроблена (шапка від краю до краю); «Скло з переходом» поки = капсула-острівець + `HeaderScrim` upstream.
- [ ] Видалити дублікати: `UpdateBarShapes`, `UpdateBarsClip`, `HeaderSeparator`, частину `UpdateProfileShape`. Банер — через `_clipperTranslation`; `AnimatedHeight` = `_headerInset` + `LeadingSpacing`.
- [ ] Перевірка в кожному режимі: відкрити/закрити закріплене, смугу перекладу, групового дзвінка, форум-теми й пошук; прокрутка під склом; 100/125/175 %; без смикання під час анімацій.
- [ ] Коміт.

### Task 7: Поле вводу — чотири режими поверх острівця

**Файли:** `Views/ChatView.xaml(.cs)` (логіка underlay переїжджає в `UpdateIslands`, щоб `Footer.MaxWidth/Margin` писало одне місце),
`AppearanceSettings.cs` (`InputStyle.Original` = острівець upstream; типове значення → `Capsule`), сторінка й ViewModel.

- [ ] «Острівець»: upstream + `SmoothGlass` на `TextRoot` і трьох `*Background` бічних острівців.
- [ ] «Капсула» (за замовчуванням): повідомлення під склом (`Messages.Margin −h`, `Padding +h` кратні 4), кліп `MessagesRoot` = об'єднання контуру бару (з `Margin.Right`) і видимих бічних острівців (`_sideValue`, масштаб 0.4–1), перебудова в `ApplySideButtons` щокадру; якщо CPU > 2 % на 240 Гц — під час анімації кліп по bounding box. `FooterScrim` під underlay прихований.
- [ ] «Смуга» = docked + `InputGlassBand`; «Скло з переходом» = `ProgressiveGlass` замість `FooterScrim`. `InputGlassBand`/`FooterHitBlock` у `Grid.Row="4"`.
- [ ] Перевірка: поява/зникнення кнопок подарунка й відгуку, футер завантажень з кола, відповіді/редагування, голосове; 100/125/175 %.
- [ ] Коміт.

### Task 8: Вузол заокруглень «Острівці чату»

**Файли:** `RadiusTree.Categories`, `ViewModels/Settings/RadiusNodeViewModel.cs`, сторінка «Вигляд», `ChatView.UpdateIslands`, `ForumView.UpdateIslandRadius`, `SearchMask.UpdateIsland`.
**Produces:** `double AppearanceSettings.ChatIslandsRadius` (−1 = `Appearance.CornerRadius`).

- [ ] Вузол живить шапку, картку (`min(r, 16)`), форум-таби, пошук, бічні кнопки (`max(4, r − 4)`), композер (`TextAreaRadius`; наш `ComposerRadius` прибрати).
- [ ] Перевірка: −1 повторює upstream при зміні радіуса повідомлень; 0 дає квадратні плаваючі острівці; злиття лише з Docked.
- [ ] Коміт.

### Task 9: Решта узгоджень

- [ ] Docked (`48541e5c7`) — окремий перемикач upstream на сторінці «Вигляд», не змішаний з нашими стилями.
- [ ] Щільність смуг: поки матеріал вікна ≠ «Немає», острівцям `AlwaysUseFallback = true` (поведінка як зараз); `PageSubHeaderBackgroundTranslucentBrush` у `_barSurfaces`.
- [ ] Скрими upstream приховані, коли матеріал вікна ≠ «Немає» або прозорість шпалер < 100 %; там — наш `ProgressiveGlass` або тон.
- [ ] Проміжок групових бульбашок 5 → 4 DIP; усі відступи до `ChatHistoryView` кратні 4. Шапки сторінок і `ChatFooterGlassBrush` без змін.
- [ ] Перевірка на 125 % і 175 %: прокрутка довгої історії без зависання. Коміт.

### Task 10: Перенесення налаштувань і перехід

- [ ] Обидві збірки закриті; резервна копія `LocalState` і `Settings` обох пакетів.
- [ ] Старою збіркою (E2E `snapshot`) зняти налаштування вигляду й скла; новою (E2E `restore`) застосувати лише контейнери вигляду/скла/GlassHub. Сесії й теки акаунтів не копіювати.
- [ ] Перевірка: вигляд збігається зі старою збіркою на тих самих чатах; акаунт працює; дескриптори в межах бази.

### Task 11: Документація, гілки, фінальна перевірка

- [ ] `.okf/local-build.md` переписати під WinUI (інструменти, Bootstrap, збірка, реєстрація, ідентичність), `tech-stack.md`, `transparency.md`, `log.md`; `notes/architecture.md` — оновити зачеплені розділи і їх `verified=` SHA; `okf_tool validate` — 0 помилок.
- [ ] Фінальне ревʼю всієї гілки свіжим агентом-рецензентом; виправити підтверджене.
- [ ] Після згоди користувача: тег відновлення → `local-build` перемотати на `port/winui` (fast-forward), пуш; `feature/transparency` лишити як архів (не оновлювати).
