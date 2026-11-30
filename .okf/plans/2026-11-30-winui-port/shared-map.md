---
type: Analysis
title: "Перенесення спільного коду скла на upstream 13.3: карта"
description: "Конфлікти зі змінами upstream, смисловий перетин скла з острівцями, сумісність з WinUI 3."
timestamp: "2026-11-30T00:00:00+00:00"
---

# Перенесення спільного коду скла на upstream 13.3: карта

- Наш форк: `local-build` @ `c01ca4e55` (worktree `wt-leak`). Upstream: `develop` @ `a82e016fa` (worktree `wt-up`). Спільний предок: `c4c8c71ca`.
- Межі: тільки спільний код. Win32-хост (`Telegram/Host/*`, `WindowContext.Win32.cs`, `Telegram.Win32.csproj`, `Package.Win32*.xslt`, GlassHub, e2e) аналізує інший агент. Тут він згаданий лише там, де від нього залежить спільний контракт.
- Як рахували конфлікти: `git merge-tree c4c8c71ca c01ca4e55 a82e016fa` у старому режимі, який пише лише в stdout і не створює об'єктів. «N конфл.» — кількість блоків `<<<<<<<`. Без маркерів не означає, що конфлікту немає: див. «тихі» конфлікти нижче.
- Обсяг змін. У нас 92 коміти, 89 файлів, +13 048/−551. Спільний код — 54 файли, +9 035/−157. Хост — 17 файлів, +3 396. `.okf` — +327. Native/збірка — +290/−360. Upstream: 800 комітів, 1 769 файлів. **Upstream видалив Win32 XAML Islands flavour** (`f717e396a`) і hamburger-меню (`4deef1391`). Натомість додав WinUI 3 flavour (`d3a29fa63` і далі) та острівці.

---

## 1. Файли, змінені і нами, і upstream (спільний код)

Позначки: **Т** — текстовий конфлікт, **С** — смисловий, **—** — конфлікту немає.

| Файл | Що змінив upstream | Що змінили ми | Конфлікт | Як зливати |
|---|---|---|---|---|
| `Views/ChatView.xaml` | Шапка стала островом: `Header` Margin 8, `HeaderShadow`, `HeaderCard` (акрил `PageSubHeaderBackgroundBrush2`, CornerRadius 24). Видалено `HeaderBackground`, нижній роздільник шапки, `ClipperBackground` і `LinearCaster`. `ClipperOuter` — `SlidePanel` з `CardBackground`/`CardCornerRadius=16`, Margin 8. Додано `HeaderScrim` і `FooterScrim`. `ShadowCaster` перейменовано на `FooterShadow`. У `RootGrid` новий рядок, тому футер тепер у Row 4. Бічні кнопки стали островами `GiftIsland`/`FeedbackIsland`/`GigagroupInfoIsland`. Додано `ButtonStart`, `ForumSidebar` і `ForumSnapshotHost` | `x:Name` для `HeaderSeparator` і `ProfileContent`. `HeaderGlass` (Row 2, поза `ClipperOuter`). `InputGlassBand` і `FooterHitBlock` (Row 3). `TextGlass` у `Footer`. `ChatFooterGlass` у `ChatFooter`, `ButtonAction` Background=Transparent. Обробники `MessagesRoot`/`Footer` SizeChanged | **Т 3 + С** | Брати розмітку upstream і нашарувати наше (див. §2). **Тихий конфлікт:** `InputGlassBand` і `FooterHitBlock` зливаються без маркерів, але з `Grid.Row="3"`, а це тепер рядок нижніх форум-табів. Треба виставити Row 4 вручну. `HeaderSeparator` прибрати: роздільник тепер `HeaderCard.BorderThickness` у docked |
| `Views/ChatView.xaml.cs` | +1828/−916. Острови: `UpdateIslands(radius, adaptive)`, `_islandMargin=8`, `_islandSpacing=4`, docked/«злиття при 0». Скрими — дзеркало фону через `VisualSurface` з маскою. `TextAreaRadius` (лінивий). `UpdateSideButtons*`. `_clipperTranslation` (Banner/Forum/Search). `ForumPlacement`. `ThemeShadowEx` | +735. `UpdateChatHeaderStyle`, `UpdateClipperBackground`, `UpdateBarsClip`, `UpdateMessagesClip`, `UpdateFooterUnderlay`, `UpdateInputStyle`, `UpdateProfileShape`, `UpdateBarShapes`, `ComposerRadius`, `_headerInset` у `AnimatedHeight` | **Т 10 + С (сильний)** | Переписати наш шар поверх upstream. Не зливати по рядках (§2). Текстові конфлікти: 6 із 10 — це `ComposerRadius` проти `TextAreaRadius`; брати upstream `TextAreaRadius` і живити його з `RadiusTree`. Банер: замість окремої анімації `HeaderGlass` прив'язати до `_clipperTranslation`. `ClipperOuter_SizeChanged` в upstream більше немає. Що в нашому коді посилається на видалене (не скомпілюється): `ClipperBackground` (936, 942, 970, 1042, 2012), `LinearCaster` (849, 868, 1403, 1588, 1600), `ShadowCaster` (301, 848, 1386, 7390), `HeaderSeparator` (967), `_forumCollapsed`/`ForumViewType.Horizontal` (1806, 6336, 8521, 8712, 8779) |
| `Controls/MasterDetailView.cs` | `NavigationFrame`/`INavigationService`, переходи через `_transition` (`SettleBackground`), заголовок вікна, `#if WINUI3` (`DisplayArea`), банер над заголовком. `DetailHeaderBackground` **не чіпали** | +173. `HeaderStyle` (Original/Glass/Capsule) для шапок сторінок: `ApplyHeaderStyle`, `FadingGlassBrush`, `SmoothGlass`, `MinScale`/`TitleShift`/`ButtonShift` у виразах, `CenterPoint` | **Т 1** (using) | Майже механічно. Перевірити, що `ShowHideBackground`/`SettleBackground` не перезаписують `DetailHeaderBackground` після `UpdateHeaderMaterial`. Метрики капсули (12,6,12,0) варто вирівняти з островами чату (8/4) — **[РІШЕННЯ D6]** |
| `Themes/Generic.xaml` | +523/−880. `ChatBottomButton`: Background → `PageSubHeaderBackgroundBrush2`, оверлеї PointerOver/Pressed, `AppearanceStates` (accent/start). Шаблон `ReactionButton` зберігся (≈3015), з'явився `StoryReactionButton`. Інший margin у списку | `IsSurface` на `MaterialPart`, `ListItemCornerRadius` (4 місця), `GlowHost`/`RimHost` у шаблоні `ReactionButton`, Background `ChatBottomButton` → `ChatFooterGlassBrush` | **Т 1** (`ChatBottomButton` Background) + **С** | Брати upstream-стиль. Наше скло вже на `ChatFooterGlass` під `ButtonAction` з Background=Transparent, тож Background стилю можна лишити upstream. Решту наших правок застосувати як є |
| `Themes/CommonStyles.xaml` | Прибрано ReorderHintStates, `MessageSelectionBrush`, Background для `EmptyHyperlinkButtonStyle` | `CornerRadius` → `ListItemCornerRadius` | — | Механічно |
| `App.xaml` | `PageSubHeaderBackgroundTranslucentBrush` (для ManagePanel списку чатів), `MenuFlyoutPresenterInAppBackground` (акрил меню). **Rewriter WinUI очікує рівно 6 входжень `BackgroundSource="Backdrop"`** | Прибрано `SettingsItemBorderBrush` (його пише `Theme`), додано `ChatFooterBackgroundBrush`, прибрано `GlyphButtonCornerRadius` (його пише `Theme`) | — | Механічно. Не додавати в App.xaml `AcrylicBrush` з `BackgroundSource`, бо інакше впаде збірка WinUI (`Telegram.WinUI.Rewriter/Program.cs:36`) |
| `Common/Theme.cs` | `c0191d09c`: власні ресурси тепер у `_overrides`, злитому в `XamlControlsResources`. **MUXC-словники більше не енумеруються й не пишуться**, параметр `muxcCopy` прибрано з `AddOrUpdate`. `#if WINUI3` alias `AcrylicBrush`. `MessageSelectionBrush` | +389. `IsSurface`, `GetSurfaceOpacity`, `UpdateApplicationSurfaces` (альфа `FallbackColor` акрилу), `SeparatorMode` (`GetSeparatorColor`), `UpdateRadii`, `Saturate`, `GetFieldFills` (TextControlBackground*), запис WinUI-ключів (NavigationViewContentGridBorderBrush, CardStrokeColorDefaultBrush, SettingsItemBorderBrush, DividerStrokeColorDefaultBrush, SystemAccentColor*), `MessageStyle.Adjust` | **Т 2 + С** | Прибрати аргумент `muxcCopy` (рядки 705, 737, 773, 805). Наші ключі в `target` (= `_overrides.ThemeDictionaries[..]`) знаходяться раніше за MUXC, тож ефект зберігається. `SystemAccentColor*` (Color, на них посилаються StaticResource-аліаси MUXC) перевірити: зміна насиченості після старту може не підхопитись. `UpdateApplicationSurfaces` переписати: див. §2, S7 |
| `Services/Settings/AppearanceSettings.cs` | Системний акцент (`GetSystemVariant`, `UpdateSystemAccent`), `DisableNavigationBar`, `GetDefaultBackground(type)`, міграція v2, `AppPaths` | +1261: усі налаштування скла, обідка, заокруглень, `GlassHub`-шар | — | Механічно. Перевірити семантику: `WindowMaterial`, рядки 883–889 («Mica → розмиття, бо Win32-хост не має Mica»). У WinUI Mica і MicaAlt є нативно, тож це треба зняти разом з хостом |
| `Services/AppSettings.cs` | `IsDockedLayoutEnabled`, `ForumTabsPosition`, `ShowWindowTitleDetails`, `SettingsStore.Local` | `IsGhostReadEnabled`, `VerbosityLevel=2` | — | Механічно |
| `Services/ClientService.cs` | `AppPaths.LocalPath` замість `ApplicationData`, інше | Ghost read, «відкрити без прочитання», ліміт логу 10 МБ, кеш `.tgfc` 256 МБ | **Т 1** (`SetLogStream`) | Взяти `AppPaths.LocalPath` + наш ліміт 10 МБ |
| `ViewModels/DialogViewModel.cs` | Футер в одному місці (`DialogViewModel.Footer.cs`), рефакторинг | Підзаголовок «без прочитання», `Resume/EndOpenWithoutReading` | — (**С** ризик) | Механічно, але перевірити: upstream `516d5bf69` залишає сторінку закритого чату у фреймі, тож `OnNavigatedFrom` може приходити не тоді, коли ми чекаємо |
| `ViewModels/Settings/SettingsAppearanceViewModel.cs` | `UseNavigationBar`, `IsDockedLayoutEnabled`, `ShowWindowTitleDetails`, `#if WINUI3` для FontFamily, `FileItem` | +900 | — | Механічно. Поруч зі скляними опціями показати upstream `IsDockedLayoutEnabled` або злити з ними (§2) |
| `Views/Settings/SettingsAppearancePage.xaml` | Три чекбокси (NavigationBar, DockedLayout, WindowTitleDetails) | +1125 (блоки «Прозорість», «Скло», «Обідок», «Заокруглення», «Поле вводу») | — | Механічно. Перекомпонувати під рішення D1–D5 (зокрема прибрати PaneGlass) |
| `Views/Settings/SettingsAppearancePage.xaml.cs` | `PageTransition`, `OnNavigatedTo/From(NavigatedEventArgs)` | `OnExternalChanged` (GlassHub), `RefreshPreview`, обробники | **Т 1** | Перенести наші обробники під нові сигнатури |
| `Views/MainPage.xaml` | Острови списку чатів (`d2c9d6c01`, `211a0c5e9`, `17785b9ea`): папки й банери як картки `CardBackgroundFillColorDefaultBrush`, пошук-«колодязь», `ChatsGhost` | `IsSurface` на рейці папок, `ListItemCornerRadius` | — | Механічно. Перевірити вигляд карток при прозорих сторінках |
| `Views/MainPage.xaml.cs` | +1323 (острови, holes, NavigationFrame…) | Пункт меню «Відкрити без прочитання» | — | Механічно (`NavigateToChat(..., force:)` збереглося) |
| `Views/Host/RootWindow.xaml.cs` | **`4deef1391`: hamburger-меню прибрано.** `Navigation` тепер `Border`, `SplitView` немає | `UpdatePaneMaterial` (`PaneGlass` → `Navigation.PaneBackground`) | — (**С: не скомпілюється**) | Видалити або перенацілити — **[РІШЕННЯ D5]** |
| `Navigation/WindowContext.cs` | Великий рефакторинг. `ReleaseNative` під `#if NET9_0_OR_GREATER`, Win32-половину видалено | Захист `_nativeReleased` від подвійного виклику з Win32 | **Т 1** | Наш захист потрібен лише старому Win32-хосту. Взяти upstream, а захист повернути, тільки якщо WinUI-хост теж викликає двічі |
| `Navigation/WindowContext.Uwp.cs` | Рефакторинг | `SetBackdropMaterial` за налаштуванням, `SupportsWindowMaterials=false` | — | Механічно. Для WinUI потрібна половина в `WindowContext.WinUI.cs` (`SupportsWindowMaterials`, матеріали через `SystemBackdrop`) — це спільний контракт з хост-агентом |
| `Controls/Messages/MessageBubble.xaml(.cs)` | Дрібниці (`a61ce104b` — підписка після шаблону) | +222: `GlassHost`, `GlowHost`, `RefreshStyle`, `UpdateShadowCaster`, `MockupReactions` | — | Механічно |
| `Controls/Messages/ReactionButton.cs` | **`8cc3d465e`: спільна база `ReactionButtonBase`** (Icon/Count/Overlay/OnApplyTemplate у базі) | `GlowHost`/`RimHost`, `UpdateGlow`/`UpdateRim`, Loaded/Unloaded | **Т 4** | Переписати (~60 рядків): `OnApplyTemplate` override → `base.OnApplyTemplate()`, потім наші `GetTemplateChild`. Для `StoryReactionButton` — за бажанням |
| `Controls/Chats/ChatHistoryView.cs` | `Point` → float/Vector2 у ScrollIntoView, unread-логіка | `visibleHeight = ActualHeight − Padding.Bottom` | **Т 2** | Тривіально: наш `visibleHeight` у формі upstream |
| `Controls/Chats/ChatHistoryViewItem.cs` | Дрібниці | `MessageStyleChanged`, власні кольори, альфа градієнта | — | Механічно |
| `Controls/Chats/ChatBackgroundControl.cs` | Окремі дефолтні фони, екран блокування поверх шпалер | `UpdateOpacity` (`WallpaperOpacity`, Presenter Collapsed) | — (**С**) | Механічно, але взаємодіє зі скримами upstream: вони дзеркалять саме цей візуал (§2, S8) |
| `Controls/Chats/ChatPinnedMessage.xaml` | `ISlidePanelChild` / радіуси | `CornerRadius` у ContentPresenter | — | Upstream тепер сам ставить кути (`CardRadius`), тож наш TemplateBinding не заважає. Лишити |
| `Controls/HeaderedControl.cs` | `51dcf4d2a` (вимірювання у WinUI) | Радіус карток з `RadiusTree` | — | Механічно |
| `Controls/Stories/StoriesStrip.xaml.cs` | Переписано: `AttachCells()` по `FirstCacheIndex..LastCacheIndex` | Те саме по суті: анімації на кешованих контейнерах | **Т 1** | **Взяти upstream**, наш фікс зайвий |
| `Controls/Media/Icons.cs`, `Tools/IconFont/icons.json`, `Assets/Fonts/Telegram.ttf` | 22 нові іконки **U+F7A8–U+F7BD**. `ChatView.xaml` використовує `&#xF7B8;` (ForumSidebarButton) | 35 іконок **U+F7A8–U+F7CA** | **Т 1** + бінарний `.ttf` + **С (колізія кодів)** | Наші коди перенумерувати на **U+F7BE–U+F7E0**, оновити константи в `Icons.cs` і літерали `&#xF7..;` у нашому XAML. `.ttf` перегенерувати з об'єднаного `icons.json` (`python -m iconfont build/check/verify`) |
| `Telegram.csproj` (класичний UWP) | +317/−41 | +5 Compile | — (**С**) | У нас бракує 6 нових файлів: `ListRadius`, `GlassTuner`, `GlassPower`, `ProgressiveGlass`, `GlassTuning`, `RadiusNodeViewModel`. Класична UWP-збірка в нас уже зламана. Modern і WinUI збирають через glob |
| `Composition/Extensions.cs`, `Common/Utils.cs`, `Controls/FormattedTextBlock.cs` | Різне | Відновлені `using` (`c203c4c68`) | — | Взяти upstream |
| `ViewModels/Settings/SettingsPrivacyAndSecurityViewModel.cs`, `Services/Settings/DiagnosticsSettings.cs` | Дрібниці | Ghost read; DevTools за замовчуванням | — | Механічно |

Наші файли, яких upstream не чіпав (переносяться як є, з виправленнями для WinUI з §3): `Common/Glass.cs`, `Common/MessageStyle.cs`, `Common/ListRadius.cs`, `Controls/GlassTuner.cs`, `Controls/Media/{SmoothGlass, ContentGlow, FadingGlassBrush, GlassPower, ProgressiveGlass, SolidGaussianBrush, PowerSavingBrushBase}.cs`, `Services/Settings/GlassTuning.cs`, `ViewModels/Settings/RadiusNodeViewModel.cs`, `Themes/Accent.xaml`, `Themes/CheckBox_themeresources.xaml`, `Views/Settings/SettingsPrivacyAndSecurityPage.xaml`.

---

## 2. Смисловий перетин: наше скло й острівці upstream

Коміти upstream: `392d79a02` (острови шапки, смуг, форум-табів, пошуку; сайдбар тем), `31221d591` (кути від налаштування; при 0 злиття; округлі кнопки композера), `48541e5c7` (налаштування Docked), `96213854f` (покращення docked), `ae71c393a` (проміжок 4 DIP проти layout cycle при 125 %), `211a0c5e9` (острови списку чатів через 4 px), `17785b9ea` (світліші острови списку), `a8c0070b2` (скрими з маскованого дзеркала фону), `18100f99d`, `d05d0c6ad` (бічні кнопки футера як острови), `d2c9d6c01` (острів під табами папок і пошуку), `294a31e08`.

### S1. Шапка чату: наша капсула/скло проти острова шапки — **[РІШЕННЯ D1, D2]**

**Upstream.** `Header` — плаваючий острів: Margin 8, `HeaderCard` з акрилом, кут = `CornerRadius`, тінь `ThemeShadowEx`. Смуги під шапкою (pinned, translate, action bar, group call, join requests, bot, account info, sponsored) лежать на **окремій карті** `SlidePanel`: одна карта на весь видимий ряд, радіус ≤ 16, проміжок 4, власна тінь. Кожна смуга — `ISlidePanelChild` (`IsFirst`/`IsLast`/`CardRadius`) і сама округлює свої кути. Повідомлення **не** заходять під острів шапки (`RootGrid` у рядку 1), але заходять під карту смуг. Перехід дає `HeaderScrim`: дзеркало фону чату з маскою 0→81 % на 48 px. При docked або радіусі 0 острови зливаються (margin 0, spacing 0, без тіней, у `HeaderCard` нижня лінія 1 px).

**Ми.** `ChatHeaderStyle` має варіанти Original / Glass (скло на всю ширину) / FadingGlass (`ProgressiveGlass`) / Capsule (**одна** скляна капсула навколо шапки й смуг), плюс вид скла `ChatHeaderGlass`. Скляні стилі переносять `RootGrid` у рядок 0 (повідомлення йдуть під шапку й розмиваються) і додають `_headerInset` до `AnimatedHeight`. Скло намальоване на `HeaderGlass` поза `ClipperOuter`: усередині анімованої панелі backdrop-розмиття нічого не бачить. Капсула обрізає повідомлення своїм контуром (`UpdateMessagesClip`). Рядки — пігулки (`UpdateBarShapes`, `UpdateProfileShape`), низ смуг обрізаний по кутах капсули (`UpdateBarsClip`).

**Дублікати** (наше можна видалити, upstream робить те саме):
- `UpdateBarShapes` ≡ `ISlidePanelChild.CardRadius`/`IsFirst`/`IsLast` у кожній `Chat*Header`.
- `UpdateBarsClip` ≡ кліп-геометрія карти `SlidePanel` (`_cardGeometry`).
- `UpdateProfileShape` ≈ `UpdateIslands`: `Profile.CornerRadius = surface`, кнопки `max(4, r−4)`.
- `HeaderSeparator` ≡ `HeaderCard.BorderThickness` у docked.
- `FadingGlass` ≈ `HeaderScrim` за роллю. Засоби різні: у нас розмиття, в upstream дзеркало фону.
- `Glass` (скло на всю ширину) ≈ docked + наше скло.

**Суперечності.** Ми ставимо `ClipperOuter.Margin`, а upstream пише його в `UpdateForumLeftInset` (рядок ≈8863). Ми переносимо `RootGrid` у рядок 0, а upstream вважає, що шапка над повідомленнями. `AnimatedHeight`: у нас `+_headerInset`, в upstream `+LeadingSpacing`. Банер: у нас окрема анімація, в upstream `_clipperTranslation`.

**Ризик.** Карта `SlidePanel` лежить **всередині** `ClipperOuter` (Translation плюс Opacity-вирази на `card`). Наш висновок від 21.10 — backdrop-розмиття в такому шарі бачить порожнечу. Тож просто поставити наше скло як `CardBackground` скоріше за все не вийде. Скло карти треба тримати поза панеллю, як `HeaderGlass`, і вести його геометрію тими самими виразами, що `_cardOffsetAnimation`/`_cardSizeAnimation` (first/last + firstClip.TopInset). Перевірити, чи upstream-акрил на карті взагалі бачить повідомлення.

| Варіант | Суть | Плюси | Мінуси |
|---|---|---|---|
| **A. Upstream-острови + наше скло як «шкіра»** | `HeaderCard.Background=null` + `SmoothGlass.Attach(HeaderCard…)`. Для карти смуг — окремий хост поза `ClipperOuter`, геометрія виразами з `SlidePanel`. FadingGlass замінює `HeaderScrim` на `ProgressiveGlass`. `ChatHeaderStyle` стає «видом скла островів». Тіні `ThemeShadowEx` порожнисті й крізь скло не просвічують, тож їх можна лишити | Майбутні upstream-зміни шапки зливатимуться легко. Docked, нуль, форум-таби, сайдбар, пошук (`SearchMask.UpdateIsland`, `ForumView.UpdateIslandRadius`) узгоджуються самі. ≈500 наших рядків ChatView видаляються, ≈250 нових | Немає «однієї капсули»: шапка й смуги — два острови з 4 px між ними. Під островом шапки немає повідомлень, тож скло там розмиває лише шпалери, і ефект слабший |
| **B. Наше як є, острови вимкнено** | Примусово docked, а поверх наш `HeaderGlass`/капсула | Вигляд 1:1 з поточним | `UpdateIslands` щоразу перезаписує `Header.Margin`, `ClipperOuter.MaxWidth/Margin`, `Footer.*` — постійна боротьба. Кожен upstream-коміт у ChatView знову конфліктує. Форум-таби, сайдбар і пошук-острів розходяться з нами. Наш код усе одно треба переписати під нову розмітку |
| **C. Гібрид (рекомендовано)** | Каркас upstream (`UpdateIslands`, карта, `ISlidePanelChild`, docked). Original = чисті upstream-острови. Capsule = `LeadingSpacing=0`, шапка й карта в одному `SmoothGlass`-хості (наш `HeaderGlass`, розмір з виразів карти), `RootGrid` у рядку 0 тільки для скляних стилів, `HeaderScrim` під склом вимкнений. FadingGlass = `ProgressiveGlass` замість скриму | Ключова фіча зберігається, upstream за замовчуванням не змінюється | Найбільше роботи: геометрія карти → хост, `AnimatedHeight` (`_headerInset` + `LeadingSpacing`), трансляція банера/форуму/пошуку через `_clipperTranslation`. Оцінка ≈350–450 рядків |

Рекомендація: спершу A (швидко отримати робочу збірку), потім C як окремий етап. **D1:** одна капсула чи два острови? **D2:** чи мають повідомлення йти під острів шапки (розмиття повідомлень проти розмиття шпалер)?

### S2. Поле вводу: наша капсула/смуга/перехід проти острова композера й бічних островів — **[РІШЕННЯ D3]**

**Upstream.** `Footer` — острів: Margin 8 (у docked 0), у adaptive MaxWidth = 1024 − 2·8, тінь `FooterShadow` (`ThemeShadowEx`), `FooterScrim` (дзеркало фону; `Inset` анімується разом із ComposerHeader). `LinearCaster` видалено. Gift/Feedback/GigagroupInfo — окремі острови 48×48 праворуч: анімуються щокадрово через `CompositionTarget.Rendering`, а `ChatFooter.Margin`, `FooterShadow.Margin` і `TextArea.Margin` звужуються праворуч. Кути кнопок композера `max(4, r)`. На барі — accent/start-пігулка (`AccentRadius`, відступ 4).

**Ми.** `InputStyle`: Original / Capsule (`TextGlass` у формі `TextRoot` плюс **underlay**: повідомлення йдуть під композер, `Messages.Margin −h`, `Padding +h`, кліп `MessagesRoot` по контуру `Footer`, `Footer.MaxWidth = 1000 + 2r`, `FooterHitBlock`, `_footerScrollBarInset`) / Bar (`InputGlassBand` на всю ширину) / Fading (`ProgressiveGlass`). Додатково `InputFill` (власний тон `TextRoot`), вимкнення `ShadowCaster`/`LinearCaster` і `ChatFooterGlass` на кнопці каналу.

**Конфлікти.**
- `Footer.MaxWidth`/`Footer.Margin` пишуть обидва (`UpdateIslands` і `UpdateFooterUnderlay`, наші рядки 1301 і 1324).
- Контур кліпу. У нас один прямокутник `Footer`. В upstream видимий бар вужчий (Margin.Right = сума островів), поруч окремі кола по 48 px, і вони анімуються.
- `FooterScrim` дублює `InputGlassBand` у режимі Fading.
- `ShadowCaster` і `LinearCaster` зникли, тож наш код не скомпілюється.
- Бічні острови (`GiftBackground` / `FeedbackBackground` / `GigagroupInfoBackground` на акрилі) нашого скла не мають.

| Варіант | Суть | Плюси | Мінуси |
|---|---|---|---|
| **A. Острів upstream + наша шкіра** | `TextGlass`/`ChatFooterGlass` + `SmoothGlass` на трьох `*Background` бічних островів. Fading замінює `FooterScrim`, Bar ≈ docked + `InputGlassBand`. Underlay вимкнено | Просто, ≈80–120 рядків | Під скло композера не заходять повідомлення: воно розмиває лише шпалери |
| **B. Повернути старий футер** | Скасувати `d05d0c6ad` (кнопки знову всередині `ChatFooter`) | Наш underlay працює без змін | Переписувати upstream-логіку станів футера (`DialogViewModel.Footer.cs`, `ChatFooterSideButtons`). Дорого, і далі зливатиметься погано. **Не рекомендовано** |
| **C. Гібрид (рекомендовано для Capsule)** | Underlay переїжджає в `UpdateIslands`, щоб `Footer.*` писало одне місце. Кліп `MessagesRoot` — об'єднання контуру бару (`TextRoot`/`ChatFooter` з урахуванням `Margin.Right`) і кожного видимого бічного острова (`_sideValue`, масштаб 0.4–1), перераховується в `ApplySideButtons`. Під underlay `FooterScrim` прихований | Фіча зберігається, і вигляд узгоджений з островами | ≈250 рядків. Кліп перебудовується щокадрово під час анімації бічних кнопок, і це вартує CPU. Варіант: тимчасово кліпувати по bounding box |

**D3:** чи зберігати «повідомлення під композером»?

### S3. Заокруглення: дерево радіусів проти «corner radius setting in the chat islands» — **[РІШЕННЯ D4]**

**Upstream.** Усі острови чату беруть радіус з `AppSettings.Appearance.CornerRadius`. Це похідне від `BubbleRadius`: якщо r > 0, то r < 15 ? r : 24, інакше 0. Значення 0 означає **злиття** (вигляд docked). Карти мають `min(r, 16)`, кнопки `max(4, r − 4)`, у docked поверхня композера 0, а кнопки зберігають r. Це ж значення беруть форум-таби й пошук.

**Ми.** `RadiusTree`: Master (16) → Headers {ChatHeader, PageHeaders, ContentFrame}, Cards, Controls {Fields, GlyphButtons, Composer, ListItems}, Overlays, ChatCapsules {Reactions, Service, MediaButtons}. ChatView бере `ChatHeader` і `Composer`. Значення 0 означає «квадратна, але плаваюча» капсула. Дефолт 16 змінює upstream-дефолт 24.

| Варіант | Суть | Плюси | Мінуси |
|---|---|---|---|
| A | Вузли дерева живлять `UpdateIslands`: `ChatHeader` → шапка/карта/таби/пошук, `Composer` → `TextAreaRadius`. Злиття тільки за `IsDockedLayoutEnabled` | Одне джерело налаштувань | Відступ від upstream-семантики «0 = злиття», дефолт відрізняється |
| B | Острови — upstream `CornerRadius`, дерево — все інше | Мінімум коду | Два джерела правди: вузли «Шапка чату» й «Поле вводу» в дереві перестають діяти |
| **C (рекомендовано)** | Новий вузол «Острови чату» (шапка, карта, форум-таби, пошук, бічні кнопки, композер) зі значенням −1 = «як у повідомлень» (`Appearance.CornerRadius`) за замовчуванням | Дефолт = upstream, дерево діє далі, `RadiusSync` працює | Оновити `RadiusTree.Categories`, `RadiusNodeViewModel` і сторінку. Вирішити, чи 0 з дерева означає злиття |

`ComposerRadius` (наш) і `TextAreaRadius` (upstream) розв'язують ту саму проблему (NaN до активації). Брати `TextAreaRadius`, а джерело радіуса взяти з D4.

### S4. Відступи 4 px / 8 px

**Upstream.** `_islandMargin = 8`, `_islandSpacing = 4`. Значення має бути кратним 4: `ae71c393a` — при 6 DIP на 125 % (7,5 px) список історії потрапляв у layout cycle, бо проміжок доходить до padding історії й margin скролбара. Острови списку чатів теж через 4 px.

**Ми.** `HeaderGlass.Margin = (8, 4, 8, 0)` (рядок 1062), gap 4, inset рядків 12, `Header.Height +8/+4`, `Footer` margin 12/8 з бази, `Messages.Padding` inset = `ceil(footerLeft + r − 12)` (ціле число DIP, але не кратне 4), групові скляні бульбашки через 5 px.

Рекомендація: константи брати з upstream (`_islandMargin`, `_islandSpacing`). Усе, що доходить до `ChatHistoryView` (`Messages.Padding`, `_footerScrollBarInset`, приріст `Header.Height`, проміжок між бульбашками 5 px), округлювати до кратних 4. Перевірити на 125 % і 175 %.

### S5. Шапки сторінок (`HeaderStyle`) — **[РІШЕННЯ D6]**

Upstream `DetailHeaderBackground` не змінював (шапки сторінок островами не стали). Перенос механічний. Питання тільки естетичне: капсулу сторінок (12,6,12,0, радіус `PageHeaders`) вирівняти з островами чату (8/4, той самий радіус) чи лишити.

### S6. Бічна панель (`PaneGlass` / `PaneMaterial`) — **[РІШЕННЯ D5]**

Hamburger `SplitView` видалено (`4deef1391`), тож `UpdatePaneMaterial` не має цілі. Варіанти:
- (a) видалити `PaneGlass` разом з налаштуваннями й рядками сторінки, залишивши міграцію ключа;
- (b) перенацілити на меню: upstream додав `MenuFlyoutPresenterInAppBackground` (in-app акрил) — підміняти його нашим видом скла;
- (c) перенацілити на нове меню облікового запису в MainPage.

### S7. Щільність смуг (`BackgroundOpacity` → `PageSubHeaderBackgroundBrush2`) — **[РІШЕННЯ D8]**

На `PageSubHeaderBackgroundBrush2` в upstream тепер стоять **усі** острови чату: `HeaderCard`, карта `ClipperOuter`, `TextRoot`, бічні острови, `ChatBottomButton`. Плюс нові `PageSubHeaderBackgroundTranslucentBrush` і `CardBackgroundFillColorDefaultBrush` (острови списку чатів).

Наш `UpdateApplicationSurfaces` змінює **`FallbackColor`** акрилу. Це працювало тільки тому, що в XAML Islands MUX-акрил малює лише fallback. В upstream UWP (WinUI 2) і особливо у WinUI 3 in-app акрил рендериться по-справжньому, тож повзунок перестане впливати на острови. Варіанти:
- (a) керувати `TintOpacity`/`TintLuminosityOpacity`;
- (b) поки увімкнений матеріал вікна, ставити `AlwaysUseFallback=true` — поведінка як зараз;
- (c) у скляних стилях замінити фон островів на `SmoothGlass` (див. S1/S2).

`PageSubHeaderBackgroundTranslucentBrush` додати в `_barSurfaces`.

### S8. Скрими upstream проти нашої прозорості шпалер

Скрими дзеркалять `ChatBackgroundControl` (`CreateVisualSurface`, `SourceVisual` = візуал контролу). Ми знижуємо `Opacity` цього контролу і при 0 згортаємо `Presenter`. Наслідки треба перевірити:
- при вимкнених шпалерах дзеркало порожнє, і повідомлення під островами не приглушуються;
- якщо `VisualSurface` ігнорує Opacity кореня, буде видно непрозору смугу шпалер поверх прозорого вікна.

Рекомендація: коли `WindowMaterial ≠ None` або `WallpaperOpacity < 100`, ховати скрими і ставити наш `ProgressiveGlass` або тон. Інакше лишити upstream.

### S9. Роздільники (`SeparatorMode`)

Роздільник шапки в upstream існує тільки як `HeaderCard.BorderThickness` у docked, на `NavigationViewContentGridBorderBrush`. Наш `SeparatorMode` діє через цей самий ресурс, тож логіку `HeaderSeparator.Visibility` видалити.

### S10. Тіні

`ThemeShadowEx` в upstream — «порожниста» nine-grid тінь, яка не малює під формою. Тому наше «вимикати `ShadowCaster` під склом» (рядок 1386) у новій моделі не потрібне. Тіні островів можна лишити й під склом, а для прозорих видів (Clear/Liquid) вимикати через `IsVisible`, якщо так захочеться.

### S11. Канальний футер

Upstream: Background `ChatBottomButton` → акрил, `AppearanceStates` (accent/start). Наше: `ChatFooterGlass` під `ButtonAction` з Background=Transparent, плюс `ChatFooterGlassBrush`. Вони сумісні: наш Transparent перекриває стиль. **D9 (дрібне):** що робить `ChatFooterGlassBrush` в Accent.xaml — лишити як fallback-тон для Original чи прибрати.

---

## 3. WinUI 3 (`Microsoft.UI.Composition` / WinAppSDK): наш код скла

Як це влаштовано в upstream. `Telegram.WinUI.csproj` збирає ті самі джерела через glob, крім `*.Uwp.cs`; `*.Win32.cs` теж збираються. `GlobalUsings.WinUI.cs` перемаплює типи на `Microsoft.UI.*`, а `Windows.UI.Xaml.*` залишає **порожніми просторами-заглушками**. `BannedSymbols.WinUI.txt` (RS0030 — **помилка збірки**) забороняє `Windows.System.DispatcherQueue`, `CoreWindow`, `Window.Current`, `ApplicationData.Current` тощо. Пряму DComp-взаємодію upstream розвів через `#ifdef WINUI3` у native-коді (`Direct2DDevice.cpp:441–449`, `CompositionDevice.cpp`). XAML-розмітка нейтральна, патчаться тільки `App.xaml` (`BackgroundSource`) і `Generic.xaml` (EdgeWebPresenter).

Шляхи нижче — від `wt-leak/Telegram`.

| # | Файл:рядок | API | У WinUI 3 | Заміна (як робить upstream) |
|---|---|---|---|---|
| 1 | `Controls/Media/SmoothGlass.cs:19`, `:909` | `using Windows.Graphics.DirectX;` + `CreateDrawingSurface2(SizeInt32, DirectXPixelFormat…, DirectXAlphaMode…)` | `CompositionGraphicsDevice` у WinAppSDK приймає `Microsoft.Graphics.DirectX.*`, тож **CS1503** | Блок alias, як у `Charts/BaseChartView.cs:24–30` та `Controls/Cells/CaptureSessionItemCell.xaml.cs:23–29`: `#if WINUI3 using CompositionPixelFormat = Microsoft.Graphics.DirectX.DirectXPixelFormat; … #else … Windows.Graphics.DirectX … #endif` |
| 2 | `Controls/Media/SmoothGlass.cs:146`, `:186` | `Windows.System.DispatcherQueue.GetForCurrentThread()` | Заборонено (RS0030 — помилка збірки). У рантаймі повертає **null**, тож `_dispatcher?.TryEnqueue` мовчить, і після `RenderingDeviceReplaced` покриття й обідок **не перемальовуються** | `DispatcherQueue` без префікса + `using Windows.System;`, як `Common/PowerSavingPolicy.cs:43`. Або `_host.DispatcherQueue` |
| 3 | `Common/Theme.cs:221, 231, 235, 237, 284` | `Windows.UI.Xaml.Controls.Border` (повністю кваліфікований) | Простір — порожня заглушка, тож **CS0234** | `Border` (глобальний using) |
| 4 | `Common/Glass.cs:202–227` | `Windows.UI.Xaml.ElementTheme` | CS0234 | `ElementTheme` |
| 5 | `ViewModels/Settings/RadiusNodeViewModel.cs:74` | `Windows.UI.Xaml.CornerRadius` | CS0234 | `CornerRadius` |
| 6 | `ViewModels/Settings/SettingsAppearanceViewModel.cs:1005, 1254–1258` | `Windows.UI.Xaml.Media.SolidColorBrush` | CS0234 | `SolidColorBrush` + `using Windows.UI.Xaml.Media;` |
| 7 | `Controls/Media/SmoothGlass.cs:100`; `Views/ChatView.xaml.cs:1125, 1183` | `CanvasDevice.GetSharedDevice()` на UI-потоці | Компілюється й працює, але upstream (`8bdcaeb5d`) для UI-потоку використовує `ElementComposition.GetSharedDevice()` (= `CanvasComposition.GetCanvasDevice(Direct2D.Current.Device)`), а `CanvasDevice.GetSharedDevice()` лишив для фонових потоків (`GetBackgroundDevice`) | Уніфікувати на `ElementComposition.GetSharedDevice()`. Для геометрії → `CompositionPath` пристрій не критичний |
| 8 | `Controls/Media/SmoothGlass.cs:185, 945–995` (Precise rim) | `Direct2D.Current.Device` + `CanvasComposition.CreateDrawingSession(surface)` + `CanvasRenderTarget(ds,…)` + `GammaTransferEffect` | **Сумісно.** Native-пристрій створюється через `ICompositorInterop` з гілкою `#ifdef WINUI3` (`Telegram.Native/Direct2DDevice.cpp:441–449`). Win2D для WinUI (`Microsoft.Graphics.Win2D` + `Libraries/Win2D/WinUI/...Interop.dll`) має той самий API | Без змін. Після виправлення №2 перевірити перемалювання після втрати пристрою |
| 9 | `Common/Theme.cs:325–370` (`:348`) | `Microsoft.UI.Xaml.Media.AcrylicBrush.FallbackColor` | Тип є (upstream `Theme.cs:19–23` робить для нього alias), але **in-app акрил у WinUI 3 рендериться**, а `FallbackColor` видно тільки при вимкнених ефектах. Наш повзунок «щільність смуг» перестане працювати | §2 S7: `TintOpacity`/`TintLuminosityOpacity` або `AlwaysUseFallback` |
| 10 | `Common/Theme.cs:705, 737, 773, 805` | `AddOrUpdate(…, muxcCopy, …)` | Сигнатури немає (upstream `c0191d09c`) | Прибрати аргумент. Писати тільки в `target` (`_overrides`), MUXC-словників не чіпати |
| 11 | `Controls/Media/SolidGaussianBrush.cs:79`, `FadingGlassBrush.cs:58`, `ContentGlow.cs:244` | `Compositor.CreateBackdropBrush()` | Працює для in-app вмісту; upstream використовує без `#if` (`SolidGaussianBrush`, `LinearGaussianBrush`, `ChatBackgroundPresenter`). Обмеження ті самі, що в XAML Islands: `SystemBackdrop` вікна (Mica/Acrylic) малює DWM під деревом, і backdrop його не бачить; розмиття всередині шару (анімований контейнер) не бачить того, що позаду | Без змін (див. ризик S1 з картою `SlidePanel`) |
| 12 | — (у нашому спільному коді немає) | `CreateHostBackdropBrush` | У WinUI 3 не підтримується | Не використовуємо. Розмиття за вікном — через `SystemBackdrop` (`DesktopAcrylicController`, `MicaController` Kind=BaseAlt або власний `SystemBackdrop` з прозорим тоном + DWM). Зараз upstream ставить `MicaBackdrop` (`WindowContext.WinUI.cs:990–993`) — це хост-агент |
| 13 | `Controls/Media/SmoothGlass.cs:818` | `ElementCompositionPreview.GetPointerPositionPropertySet` | Є в `Microsoft.UI.Xaml.Hosting` | Без змін |
| 14 | `Controls/Media/SmoothGlass.cs:468–469` | `ColorKeyFrameAnimation.InterpolationColorSpace = CompositionColorSpace.Hsl` | Є | Без змін |
| 15 | `SmoothGlass.cs:271, 434–436, 498, 557, 822` | `ExpressionAnimation` (Cos/Sin, Vector2, тернарні вирази) | Та сама граматика | Без змін |
| 16 | `SmoothGlass.cs:528, 638, 663`; `ContentGlow.cs:233` | `CreateVisualSurface` | Є; upstream сам будує на ньому скрими | Без змін |
| 17 | `SmoothGlass.cs:917–1006` | `CompositionNineGridBrush.SetInsets/SetInsetScales`, `CompositionMaskBrush` | Є | Без змін |
| 18 | `SmoothGlass.cs:129, 622`; `SolidGaussianBrush.cs` | `ConditionalWeakTable<Compositor, CompositionEffectFactory>`, `CreateEffectFactory(effect, animatableProps)`, Win2D-ефекти (`IGraphicsEffect`) | Є. Compositor у WinUI один на потік (`BootStrapper.cs:69–72`, `CompositionTarget.GetCompositorForCurrentThread()`), кеш працює | Без змін |
| 19 | `FadingGlassBrush.cs:25`, `PowerSavingBrushBase.cs:15` | `XamlCompositionBrushBase` | Є (upstream `PowerSavingBrushBase` і `MessageBubbleBrush` компілюються) | Без змін |
| 20 | `SmoothGlass.cs:1020–1055` | `XamlRoot.Changed`, `XamlRoot.RasterizationScale`, `CompositionGraphicsDevice.RenderingDeviceReplaced` | Є | Без змін |
| 21 | `Controls/GlassTuner.cs:332, 348` | `Clipboard.SetContent`; `open.Dispatcher.Dispatch(open.Activate)`; `ViewService.OpenAsync(ViewServiceOptions{Content=…})` | Clipboard працює в desktop. `WindowContext.Dispatcher` тепер `IDispatcherContext.Dispatch(DispatcherQueueHandler…)`, і група методів підходить. `ViewService.WinUI.cs:35` є | Без змін (перевірити `PersistedId` + `WindowLayout.Restore`) |
| 22 | `Controls/Media/GlassPower.cs:123–157` | `WindowContext.Active`, `ForXamlRoot`, `Activated`, `VisibilityChanged` | Є у спільному `WindowContext.cs` (1095, 1154, 1722, 1751) | Без змін |
| 23 | `Navigation/WindowContext.{Uwp,Win32}.cs` | `SupportsWindowMaterials`, `SetBackdropMaterial` | Win32-половину видалено. WinUI-половина є лише як `MicaBackdrop` | Додати в `WindowContext.WinUI.cs`: `SupportsWindowMaterials => true` + матеріали через `SystemBackdrop`. Зняти обмеження «Mica → розмиття» (`AppearanceSettings.cs:883–889`). Це **спільний контракт з хост-агентом** |
| 24 | `Themes/Accent.xaml` | `muxm:RadialGradientBrush` (`using:Microsoft.UI.Xaml.Media`) | Є в WinUI 3 | Без змін |
| 25 | наш XAML (`SettingsAppearancePage.xaml` та ін.) | `SettingsButton`/`SettingsComboBox`/`Slider`/`HeaderedControl`/`ToggleHelper` | Фреймворк-нейтральні; ні `BackgroundSource`, ні `RevealBrush`, ні `using:Windows.*` | Без змін |
| 26 | `ChatView` (наш код) | `Visual.Clip = CreateGeometricClip(PathGeometry)` на handoff-візуалі `MessagesRoot`/`ClipperOuter` | Працює. Upstream переписав лише DComp-кліпи (`IDCompositionVisual2`, `4e869c897`), а ми їх не використовуємо | Без змін |

Підсумок для WinUI: **6 місць не скомпілюються** (№1, 3, 4, 5, 6, 10), **1 скомпілюється, але зламається мовчки** (№2), **1 поведінкова зміна** (№9), решта сумісна. Ядро скла (SmoothGlass/Direct2D-обідок, ProgressiveGlass, ContentGlow, ефект-фабрики, вирази) переноситься майже без змін — завдяки тому, що upstream уже переніс native `ICompositorInterop` і Win2D.

---

## 4. Обсяг

**Коміти: 92**
- 42 зачіпають спільний код. З них 22 зачіпають файли, що потребують переписування: ChatView, Theme, RootWindow, ReactionButton, StoriesStrip, WindowContext, Generic. Повторювати їх по одному немає сенсу: це ітерації одного й того самого. Переносити треба **кінцевий стан** файлів.
- 31 — тільки `.okf`.
- 16 — тільки хост або e2e (інший агент).
- 3 — native, збірка, реверти (tgcalls/webrtc; їх треба переглянути заново проти upstream).

**Рядки спільного коду (+9 035):**

| Категорія | ≈ рядків | Частка | Що входить |
|---|---|---|---|
| Майже механічно (нові файли й налаштування + точкові WinUI-фікси з §3) | **≈7 500** | ~83 % | SmoothGlass 1307, AppearanceSettings 1261, SettingsAppearancePage.xaml 1125, SettingsAppearanceViewModel 900, GlassTuner 368, Glass 323, ContentGlow 281, MessageBubble 222, MessageStyle 220, GlassTuning 210, GlassPower 182, ProgressiveGlass 176, MasterDetailView 173, page.cs 140, ClientService 135, FadingGlassBrush 109, RadiusNodeViewModel 89, ListRadius 64, SolidGaussianBrush 61, PowerSavingBrushBase 40, ChatHistoryViewItem 40, дрібні правки XAML, ресурсів, VM і Chat*. Близько 150–250 рядків у налаштуваннях і на сторінці доведеться змінити залежно від D1–D5 (PaneGlass, стилі шапки/поля, радіуси) |
| Переписати або перепроєктувати | **≈1 100–1 200** | ~13 % | ChatView.xaml(.cs) 777 (наш шар скла поверх островів, §2 S1–S4), Theme.cs ≈150 з 389 (muxc, акрил/щільність), ReactionButton ≈60 (на `ReactionButtonBase`), RootWindow 51 (PaneGlass — видалити або перенацілити), Generic/ChatBottomButton, перенумерація іконок 35 кодів + `.ttf` |
| Викинути як дублікати upstream | ≈450 | ~5 % | `UpdateBarShapes`, `UpdateBarsClip`, частина `UpdateProfileShape`, `HeaderSeparator`, `ComposerRadius`, фікс StoriesStrip, `_nativeReleased`, `ClipperBackground`-логіка |

Чорнова оцінка трудомісткості:
- механічна частина + WinUI-фікси — 1–2 дні;
- варіант A для шапки й поля — ще 1–2 дні;
- варіант C (капсула + underlay поверх островів) — ще 3–5 днів разом з e2e-перевіркою на 100/125/175 %;
- перенос хоста (WindowBackdrop/GlassHub/e2e → WinUI) — окремо, у звіті іншого агента.

---

## 5. Рекомендований порядок

1. Механічне злиття: нові файли, налаштування, VM, сторінка, MessageBubble, Chat*. Прибрати `muxcCopy`, внести всі 6 нових файлів у `Telegram.csproj`.
2. WinUI-фікси з §3 (№1–6, 10). Окремим комітом — №2 (DispatcherQueue).
3. Перенумерувати іконки (U+F7BE–U+F7E0) і перегенерувати `Telegram.ttf`.
4. ChatView: взяти upstream повністю, з нуля додати наш шар за варіантом A. Виправити `Grid.Row` у `InputGlassBand`/`FooterHitBlock`. Банер — через `_clipperTranslation`.
5. Ухвалити рішення D1–D9. Далі варіант C для Capsule (шапка) і underlay (композер).
6. Перевірити разом із хост-агентом: S7 (щільність акрилу), S8 (скрими й прозорі шпалери), відступи, кратні 4, на 125 %.

## Рішення, потрібні від користувача
- **D1** — шапка: одна скляна капсула (наше) чи два острови, шапка + карта смуг (upstream)?
- **D2** — чи мають повідомлення прокручуватись під острів шапки (розмиття повідомлень) чи лише під карту смуг (як в upstream)?
- **D3** — композер: зберігати «повідомлення під склом композера» (underlay з кліпом навколо бічних островів) чи прийняти острів upstream?
- **D4** — заокруглення: окремий вузол «Острови чату» з дефолтом «як у повідомлень» (C) чи інше? Чи означає 0 «злиття»?
- **D5** — `PaneGlass`: видалити чи перенацілити на меню (`MenuFlyoutPresenterInAppBackground`)?
- **D6** — шапки сторінок: вирівняти метрики капсули з островами чату?
- **D7** — upstream-налаштування Docked: показувати окремо чи злити з нашими стилями (Glass ≈ docked + скло, Bar ≈ docked-композер)?
- **D8** — щільність смуг на справжньому акрилі: `TintOpacity` чи `AlwaysUseFallback`, чи замінювати островам фон на наше скло?
- **D9** — `ChatFooterGlassBrush` / `ChatFooterBackgroundBrush`: лишати чи прибрати на користь upstream-стилю?
