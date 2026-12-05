# Directory Update Log

## 2026-12-05
* **update**: WinUI title bar: back buttons laid over a SetTitleBar element (media viewer, stories, sign-in pages) only dragged the window - WinUI takes the whole element as caption. Buttons drawn over it are now reported as passthrough regions (WindowContext.WinUI.UpdateTitleBarPassthrough), kept current on layout. e2e: 'gallery' opens the newest photo, 'pel' finds elements in popups; scratchpad nchit.ps1 hit tests a client point.

## 2026-12-01
* **update**: Channel footer: the gift and direct message side buttons showed empty glass - SmoothGlass was attached to the border holding the button, and its child visual draws over the host's content. Each island now has an empty glass border behind its button. e2e: 'channel [n]' opens a channel read as a subscriber.
* **update**: WinUI port: translate bar back under the pinned message (user's call; reverts the order part of 5ab1c7896).
* **update**: WinUI port: sticker button - glyph-at-rest dropped (user: morphs no longer played as before from first to last frame). The Lottie alone again, drawn like text on every frame: quarter-pixel shift (edges on the grid) + LayerVisual with a ColorMatrix effect scaling coverage x1.4, clamped (half-covered pixel -> 70%); straight lines measure [100%, 70%] like the glyph's [100%, 69%] (3666e0df1).
* **update**: WinUI port: composer emoji/GIF/sticker icon - quarter-pixel shift was not crisp enough for the user; at rest the icon font's glyph is shown, the Lottie plays only the morph and crossfades into the glyph over 150 ms (glyphs differ from the Lottie end frames, a cut showed a jump).
* **update**: WinUI port: composer emoji/GIF/sticker Lottie icon sharpened by a quarter-pixel shift (1.5 px strokes sat centred on pixel centres -> 1 px core + 25% halo both sides; now one hard edge + 50% shoulder, as text); glyph-at-rest variant rejected - font glyphs differ from the Lottie end frames, morph ended in a jump (dc61cedde). Dark band over the composer fixed: inline panel's offsets stayed on the islands' radius while its shadow height took the composer's, so the empty panel read as open (3e277841d).

## 2026-11-30
* **update**: WinUI port, step 7: capsule rows aligned again - header buttons inset to the bars' edge with the row's 40 px height, one button radius (capsule's less 4) on header and bars, profile hover as the same pill; capsule and fork composer styles back on the fork's roundness tree (ChatHeader/Composer nodes) instead of upstream's bubble-derived radius (94f3ebdee). Reaction glow (Amber) checked against the old build: identical, no stale glow while scrolling - waiting for the user's description.
* **update**: WinUI port, step 6 (user: the old build looked cleaner): side-by-side e2e comparison against the Win32 fork at the same screen place. Root cause of 'translucent without blur' and dark glass: WinUI's in-process composition engine - an in-app backdrop sees neither the desktop nor a scroll viewer's content (messages under the capsule showed sharp; wallpaper test proved the blur itself works). The fork now runs on the system composition engine by default (UseSystemCompositor) with the Win32 host's materials: clear system backdrop + DWM blur-behind accent (re-applied after the window shows, after drags/DPI via subclass) and the tint as a presenter layer (cde3e044e) - background measured within 1-2 units of the old build. Reverted the mask->clip and service-pill workarounds. Also: hamburger button and translate-above-pinned (5ab1c7896), composer styles Capsule/Bar/Fading/Original over upstream's island with underlay and outline clip, side islands and channel footer glass (c90435944), side pane glass + its setting (9ff372bcf).
* **update**: WinUI port, step 5 (user feedback 2026-11-30): (1) glass came out darker than in the Win32 fork - the window tint was the presenter's background, so every in-app glass took it into its blur and was drawn over it again; BlurBackdrop/GlassBackdrop now carry the tint themselves (ITintedBackdrop), the presenter keeps a clear brush (5667f7bab). Ruled out: system composition engine (system backdrops render black under it), in-app host backdrop (Microsoft.UI.Composition has no CreateHostBackdropBrush). (2) service pills never thinner than 50% tint; chat list cards on ChatFooterGlassBrush instead of the 5% card fill (5cbaf7853). (3) side pane back: upstream 4deef1391 reverted onto NavigationFrame, the top-left button opens the pane, e2e 'pane' command back (1777b2ed6).
* **update**: WinUI port, step 4 (Task 6 + Task 10): header styles over upstream's islands - glass on the header island and a glass brush on SlidePanel's animated card (03383fe58); Capsule (default) is one glass again around the header and the bars (654b10da7): SlidePanel.CardBounds exposes the card's animated top/bottom, SmoothGlass.BindHeight lets the nine-grid glass follow a composition expression, ChatView's CapsuleGlass grows with the card, messages go under via a negative ContentPanel margin and are clipped to the capsule outline. Settings moved from the daily Win32 build into the WinUI package: e2e snapshot, merged Theme container + IsAdaptiveWideEnabled/IsLeftTabsEnabled/DialogsWidthRatio only, restored (107 values; AppearanceVersion 1 -> upstream's v2 repair runs).
* **update**: WinUI port, step 3 (Task 5, part): e2e driver back on the WinUI host (fab3a8e22) - Host/NoActivate.cs (WS_EX_NOACTIVATE + subclass), WindowContext.Activate only shows in that mode, settings snapshot/diff/restore through SettingsStore.Local so a snapshot moves between packages; pane command dropped; ReleaseNative queued at Low after a window closes. GlassHub agent reads edits/pulse from both the Win32 and the WinUI package (glasshub-dev b9dbb48, not installed yet). GlassHub vectors 27/27, agent tests 138/138.
* **update**: WinUI port, step 2: window materials on the WinUI host (cd48cad32, 17a927361). WindowBackdrop's constructor died on AccessibilitySettings.HighContrastChanged (needs a CoreWindow, 0x80070490) and left the window on WinUI's black: high contrast now from ThemeSettings, failures logged. DWM blur-behind accent never shows in a WinUI window, so 'Blur' is BlurBackdrop (system compositor HostBackdropBrush), stays blurred when inactive; accent, its restart and SetBlurBehind removed. Win32 daily build got the leak hotfix (deploy-hotfix.ps1; resources.pri swapped by rename, it was mapped by the shell).
* **update**: WinUI port, step 1: local-build merged into upstream 13.3 (2dc8d1170) on port/winui; Win32 host dropped (upstream f717e396a), tgcalls/webrtc reverts and unigram-request-id.patch retired; glass icons moved to U+F7BE-F7E0 and Telegram.ttf rebuilt; WinUI build fixes (plain XAML type names, DirectX aliases, SupportsWindowMaterials, DispatcherQueue alias in SmoothGlass); handle leak fixed (Direct2D.GlassDevice, SmoothGlass/ContentGlow close their textures on Detach, HandleCollector full GC every 10 min of use, started from Program.WinUI.cs); side pane glass setting dropped; upstream git guard lets merges and .okf Markdown through. Plan: .okf/plans/2026-11-30-winui-port/plan.md

## 2026-11-17
* **update**: GlassHub bridge: GlassHub's values are an in-memory layer over the appearance settings, never written to LocalSettings (C-040); HubPresence - own look back when resolved.json is gone 10 s or the agent is stopped 90 s / uninstalled (C-041); HubSync/HubPresence moved to Host/GlassHubSync.cs and run against the vectors shared with DiscordGlass by Telegram.GlassHub.Tests (C-053); resolved.json read with FileShare.ReadWrite|Delete (C-007); per-window values for every window's monitor (C-024)

## 2026-11-16
* **update**: W6: GlassHub 'For all monitors' checkbox on the appearance page (GlassHubAllMonitors, default on, shown only while GlassHub takes the changes: AppearanceSettings.IsGlassHubLinked); edits.json carries allMonitors (contract K5); texts uk/en by LocaleService

## 2026-11-13
* **update**: GlassHub bridge (Host/GlassHub.cs): opacity, material, rim intensity from and to GlassHub; window tint, corners and DWM border from GlassHub; edits/pulse in LocalState; live check 15/15

## 2026-10-25
* **update**: Reaction capsules' rim now drawn by SmoothGlass (style, smoothing, light, animation, hover, width apply); composer outline in bar/fading styles follows rim-on-panels; e2e check ? is read-only
* **update**: Resize drag: content laid out only when the pointer rests (150 ms) or lets go; frame follows the pointer freely
* **update**: Resize: window frame follows the pointer (island layout throttled while dragging), nine-grid glass coverage, stories strip keeps collapse animations on cached containers; user build switched to Release

## 2026-10-24
* **update**: Rim smoothing 'Precise' (Direct2D coverage, gamma-aware) is the new default; found that CompositionVisualSurface renders shapes without AA. Fixed 11 review findings (bot keyboard under glass, double channel-footer glass, capsule header clip, hit-test beside capsule composer, composer clip radius, header/bubble theme refresh, banner glass, bar corners, UWP material picker, open-without-reading on back nav, tuner labels)
* **update**: WebView DevTools default off (was on in Debug builds, opened DevTools with every video); opt-in via Diagnostics
* **update**: Composer style option labels shortened (Скляна капсула / Скляна смуга / Скло з переходом) so the combo no longer overlaps the row title
* **update**: Власні іконки налаштувань скла; демонстрація пакетів іконок
* **update**: Колонка повідомлень під прямим краєм капсули поля вводу
* **update**: Повідомлення під скляною капсулою поля вводу й кнопки сповіщень
* **update**: Рядки капсули шапки однаковими пілюлями, кнопки вирівняно; фон вікна налагодження

## 2026-10-23
* **update**: Вікно налагодження скла, поступове скло шапки, наведення за формою капсули й живі заокруглення списків

## 2026-10-21
* **fix**: Сяйво при наведенні гасне при прокрутці
* **fix**: Застаріле сяйво в перевикористаних бульбашках
* **update**: Перехід розмиття над полем вводу опущено до 24 px
* **update**: Прогресивне розмиття над полем вводу
* **update**: Дерево заокруглень, видиме поле вводу, насиченість теми
* **update**: Скло поля вводу та інших полів, шапка-капсула без вмісту над нею, відступи шапки, заокруглення
* **update**: Окремий обідок для повідомлень, ореол ShadowCaster, відступи, сяйво реакцій, повзунки сяйва
* **update**: Повзунки сили ефектів; експериментальні способи згладжування обідка
* **update**: Анімації обідка, реакція на курсор, закріплений перегляд із перемикачем матовості
* **update**: Обідок: колір, світло, анімація, товщина, де показувати; виправлено ореол бульбашок
* **update**: Майданчик прибрано; налаштування повідомлень перенесено під стандартний перегляд
* **update**: transparency: unified GlassKind, rim styles, effect strengths, capsule header as one element, open without reading
* **update**: transparency: glass chat header, separator modes, content glow, SmoothGlass; local-build: Primary identity and data import
* **update**: transparency: header styles, own message colours, layered footer, RO_E_CLOSED fix

## 2026-10-20
* **update**: Скляні стилі повідомлень, шапка з плавним переходом, читання без позначки
* **update**: Матеріали: прибрано Mica, додано матеріал бічної панелі, папки, розділювачі, щільний футер; імпорт теми з оригіналу; HandleCollector, лог TDLib і кеш .tgfc
* **update**: Прозорість: єдиний шар тінту, вимикач шпалер, виправлено blur-behind і шпалери на 0 %; e2e-режим --no-activate
* **update**: Локальна збірка Win32 працює: патч TDLib request_id, wallet-engine, VCLibs у маніфесті, відкат неопублікованого tgcalls
* **add**: Форк napxlexn/Unigram: додано функцію прозорості вікна (матеріал + повзунки фону та шпалер)
* **Initialization**: Scaffolded OKF bundle for Unigram
