//
// Copyright (c) Fela Ameghino 2015-2026
//
// Distributed under the GNU General Public License v3.0. (See accompanying
// file LICENSE or copy at https://www.gnu.org/licenses/gpl-3.0.txt)
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using Telegram.Services;
using Telegram.Services.Settings;
using Telegram.ViewModels.Settings;
using Windows.Storage;
using Windows.System;
using Windows.UI;

namespace Telegram.Host
{
    /// <summary>
    /// GlassHub's values for one window - what the window draws itself: the material, the opacity
    /// of its tint layer, the tint, the corners and the DWM border. Null: the window's own, which
    /// is Telegram's settings (GlassHub's layer over them, for the main window's monitor) for the
    /// first two and the system's for the rest.
    /// </summary>
    internal sealed class WindowGlass
    {
        public static readonly WindowGlass None = new(null, null, null, null, null, null);

        public WindowGlass(WindowMaterial? material, int? backgroundOpacity, Color? tintDark, Color? tintLight, int? cornerPreference, uint? borderColor)
        {
            Material = material;
            BackgroundOpacity = backgroundOpacity;
            TintDark = tintDark;
            TintLight = tintLight;
            CornerPreference = cornerPreference;
            BorderColor = borderColor;
        }

        public WindowMaterial? Material { get; }

        public int? BackgroundOpacity { get; }

        /// <summary>The tint the window is drawn in; otherwise Mica's.</summary>
        public Color? TintDark { get; }

        public Color? TintLight { get; }

        /// <summary>DWMWA_WINDOW_CORNER_PREFERENCE.</summary>
        public int? CornerPreference { get; }

        /// <summary>DWMWA_BORDER_COLOR, COLORREF or one of the two special values.</summary>
        public uint? BorderColor { get; }

        public bool IsNone => SameAs(None);

        public bool SameAs(WindowGlass other)
        {
            return other != null
                && Material == other.Material
                && BackgroundOpacity == other.BackgroundOpacity
                && Nullable.Equals(TintDark, other.TintDark)
                && Nullable.Equals(TintLight, other.TintLight)
                && CornerPreference == other.CornerPreference
                && BorderColor == other.BorderColor;
        }
    }

    /// <summary>
    /// The bridge to GlassHub, the one panel for all of our glass skins (D:\GlassHub). Its agent
    /// works out the values for every monitor into %APPDATA%\GlassHub\resolved.json; this takes the
    /// ones for the monitor of each window.
    ///
    /// GlassHub's values are a layer over Telegram's own settings and are never written into them
    /// (C-040): for the main window's monitor they are the appearance settings' GlassHub layer
    /// (AppearanceSettings.SetGlassHubLayer) - the opacity, the material and the rim brightness,
    /// which the whole app reads - and, for what Telegram has no setting of its own for, the
    /// window's tint, corners and DWM border. Every other window takes its own monitor's values
    /// for what it draws itself (C-024); the app-wide ones follow the main window. When GlassHub
    /// is gone (HubPresence: no resolved.json, the agent long stopped or uninstalled) the layer
    /// comes off and Telegram looks as it does without it (C-041). Without GlassHub nothing here
    /// does anything.
    ///
    /// What is changed in Telegram's settings while the layer is on goes into the layer and back
    /// to GlassHub: a change is written, with everything not yet seen in resolved.json, to
    /// LocalState\GlassHub\edits.json, which the agent takes - for Telegram on every monitor or
    /// only on the main window's, as the appearance page's "For all monitors" says. LocalState and
    /// not %APPDATA%: this is an MSIX package, and a file it creates in AppData lands in a private
    /// copy the agent never sees. The pulse goes there for the same reason.
    ///
    /// The rules are HubSync and HubPresence (GlassHubSync.cs), the DiscordGlass plugin's
    /// (plugin/logic.ts) step for step and run against the same test vectors.
    /// </summary>
    internal static class GlassHub
    {
        private const double PollSeconds = 1.5;
        private const long ImportRetryMs = 5000;

        // The keys the main window takes; Telegram's own settings are the first three.
        private static readonly string[] Keys = { "base", "material", "edge", "tintDark", "tintLight", "cornerMode", "rim", "rimColor" };
        private static readonly string[] Owned = { "base", "material", "edge" };

        // GlassHub's switch for Telegram turned off: the window as it is without the skin. A state
        // of the layer, like any other of GlassHub's values, never the user's settings.
        private static readonly Dictionary<string, object> Off = new()
        {
            ["material"] = "none", ["rim"] = "system", ["cornerMode"] = "standard", ["tintDark"] = "202020", ["tintLight"] = "f3f3f3"
        };

        private static readonly string Resolved = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GlassHub", "resolved.json");

        // Where install.ps1 puts the agent; uninstall.ps1 takes the folder away.
        private static readonly string AgentExe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "GlassHub", "glasshub.exe");

        // The agent's single-instance mutex (src/main.rs): there for as long as it runs.
        private const string AgentMutex = @"Local\GlassHub.Single";

        // Every window, in the order they came; the first is the main one, whose thread the timer
        // runs on. Guarded by _lock: each window may have a thread of its own.
        private static readonly object _lock = new();
        private static readonly List<IntPtr> _order = new();
        private static readonly Dictionary<IntPtr, DispatcherQueue> _queues = new();
        private static readonly Dictionary<IntPtr, WindowGlass> _glass = new();

        // One step at a time: while the main window hands over to the next, the old timer may still
        // fire on its thread as the new one starts on another.
        private static readonly object _step = new();

        private static DispatcherQueueTimer _timer;
        private static IntPtr _timerOwner;

        private static string _stateDir;
        private static string _cacheKey;
        private static JsonDocument _cache;

        private static HubSync _sync = NewSync();
        private static readonly HubPresence _presence = new();
        private static long? _lastImport;
        private static string _lastPulse;

        // The main window's tint, corners and border as GlassHub gave them, and the rim colour
        // behind the border.
        private static WindowGlass _main = WindowGlass.None;
        private static string _rimColor;

        /// <summary>Raised when a window's GlassHub values changed: the backdrops draw again.</summary>
        public static event EventHandler WindowChanged;

        /// <summary>GlassHub's values for a window, or none.</summary>
        public static WindowGlass For(IntPtr hwnd)
        {
            lock (_lock)
            {
                return _glass.TryGetValue(hwnd, out var glass) ? glass : WindowGlass.None;
            }
        }

        /// <summary>A window came: it gets its monitor's values. The first one is the main one.</summary>
        public static void Register(IntPtr hwnd, DispatcherQueue queue)
        {
            if (hwnd == IntPtr.Zero || queue == null)
            {
                return;
            }

            lock (_lock)
            {
                if (!_queues.ContainsKey(hwnd))
                {
                    _order.Add(hwnd);
                }

                _queues[hwnd] = queue;

                if (_stateDir == null)
                {
                    try
                    {
                        _stateDir = Path.Combine(ApplicationData.Current.LocalFolder.Path, "GlassHub");
                    }
                    catch
                    {
                        return;
                    }
                }

                if (_timerOwner == IntPtr.Zero)
                {
                    StartTimer(_order[0], _queues[_order[0]]);
                }
            }
        }

        /// <summary>A window went away; if it was the main one, the next one is.</summary>
        public static void Unregister(IntPtr hwnd)
        {
            lock (_lock)
            {
                _order.Remove(hwnd);
                _queues.Remove(hwnd);
                _glass.Remove(hwnd);

                if (_timerOwner == hwnd)
                {
                    // Released on the window's own thread, which the timer runs on.
                    try
                    {
                        _timer?.Stop();
                    }
                    catch
                    {
                        // The thread's queue is already shutting down: the timer goes with it.
                    }

                    _timer = null;
                    _timerOwner = IntPtr.Zero;

                    if (_order.Count > 0)
                    {
                        StartTimer(_order[0], _queues[_order[0]]);
                    }
                }
            }
        }

        /// <summary>The timer on the main window's thread, with a first step at once: GlassHub's
        /// values come with the window rather than a moment after its own.</summary>
        private static void StartTimer(IntPtr hwnd, DispatcherQueue queue)
        {
            _timerOwner = hwnd;
            queue.TryEnqueue(() =>
            {
                lock (_lock)
                {
                    if (_timerOwner != hwnd || _timer != null)
                    {
                        return;
                    }

                    _timer = queue.CreateTimer();
                    _timer.Interval = TimeSpan.FromSeconds(PollSeconds);
                    _timer.Tick += (s, e) => Tick();
                    _timer.Start();
                }

                Tick();
            });
        }

        private static void Tick()
        {
            if (!Monitor.TryEnter(_step))
            {
                return;
            }

            try
            {
                Step();
            }
            catch (Exception ex)
            {
                Logger.Error(ex);
            }
            finally
            {
                Monitor.Exit(_step);
            }
        }

        private static void Step()
        {
            IntPtr main;
            IntPtr[] windows;
            lock (_lock)
            {
                if (_order.Count == 0)
                {
                    return;
                }

                main = _order[0];
                windows = _order.ToArray();
            }

            var now = Environment.TickCount64;
            var file = ReadResolved(out var root, out var stamp);
            var agent = AgentRunning();
            bool? installed = agent == false ? File.Exists(AgentExe) : null;

            if (!_presence.Step(now, file, agent, installed))
            {
                // GlassHub is gone, or not there yet: Telegram as it is without it.
                Detach();
                return;
            }

            if (file != HubFile.Ok)
            {
                // GlassHub is there, but this read was bad (the file is being replaced, or held):
                // everything stays as it is (C-053).
                return;
            }

            var app = root.GetProperty("apps").GetProperty("unigram");
            var monitor = MonitorOfWindow(main, root);
            var imported = app.TryGetProperty("imported", out var i) && i.ValueKind == JsonValueKind.True;
            var enabled = !(app.TryGetProperty("enabled", out var e) && e.ValueKind == JsonValueKind.False);

            if (!imported)
            {
                // The first time: GlassHub takes how Telegram looks without it, so that it does not
                // draw over it with its defaults. Only Telegram's own settings - the rest it never
                // had - and with the layer off they read the user's own.
                Detach();
                if (_lastImport == null || now - _lastImport.Value > ImportRetryMs)
                {
                    _lastImport = now;
                    var local = ReadLocal();
                    var own = new Dictionary<string, object>();
                    foreach (var key in Owned)
                    {
                        own[key] = local[key];
                    }

                    Send(true, monitor, own);
                }

                return;
            }

            if (!AppearanceSettings.HasGlassHubLayer)
            {
                // Empty: Telegram's own values show through until GlassHub's are applied below.
                AppearanceSettings.SetGlassHubLayer(true);
                _sync = NewSync();
            }

            // What is changed in the settings goes to GlassHub only while Telegram's glass is on in it.
            AppearanceSettings.SetGlassHubLinked(enabled);

            var values = ValuesFor(app, monitor, enabled);
            if (values == null)
            {
                return;
            }

            var queued = File.Exists(Path.Combine(_stateDir, "edits.json"));
            var (changes, edits) = _sync.Step(ReadLocal(), new HubTick(now, stamp, queued, values, enabled));

            if (changes.Count > 0)
            {
                Apply(changes);
            }

            if (edits != null && edits.Count > 0)
            {
                Send(false, monitor, edits);
            }

            UpdateWindows(windows, main, monitor, root, app, enabled);

            var pulse = $"{monitor}|{enabled}|{stamp}";
            if (pulse != _lastPulse)
            {
                _lastPulse = pulse;
                WritePulse(monitor, enabled);
            }
        }

        private static HubSync NewSync() => new(Keys, ToLocal);

        /// <summary>GlassHub's value as this window can have it.</summary>
        private static object ToLocal(string key, object value)
        {
            return key switch
            {
                "base" when value is int n => Math.Clamp(n, 10, 100),
                // The Win32 host has no Mica: it only ever showed a tinted wallpaper.
                "material" when value is string m => m is "acrylic" or "none" ? m : "blur",
                "cornerMode" when value is string c => c == "custom" ? "standard" : c,
                _ => value
            };
        }

        /// <summary>The main window's values as Telegram has them now - GlassHub's layer, where it is on.</summary>
        private static Dictionary<string, object> ReadLocal()
        {
            var appearance = AppSettings.Appearance;
            var main = _main;
            return new Dictionary<string, object>
            {
                ["base"] = appearance.BackgroundOpacity,
                ["material"] = appearance.WindowMaterial switch
                {
                    WindowMaterial.None => "none",
                    WindowMaterial.Acrylic => "acrylic",
                    _ => "blur"
                },
                ["edge"] = Math.Min(100, appearance.SharedRim.Intensity),
                ["tintDark"] = main.TintDark is Color d ? Hex(d) : "202020",
                ["tintLight"] = main.TintLight is Color l ? Hex(l) : "f3f3f3",
                ["cornerMode"] = main.CornerPreference switch { 1 => "square", 3 => "small", _ => "standard" },
                ["rim"] = main.BorderColor switch { null or 0xFFFFFFFF => "system", 0xFFFFFFFE => "none", _ => "color" },
                ["rimColor"] = _rimColor ?? "3a3a3a",
            };
        }

        /// <summary>GlassHub's values into its layer - the settings are on it, so their setters write
        /// there - and into the main window's own; then what the appearance page does after these.</summary>
        private static void Apply(Dictionary<string, object> changes)
        {
            var appearance = AppSettings.Appearance;
            var theme = false;
            var owned = false;

            var main = _main;
            var tintDark = main.TintDark;
            var tintLight = main.TintLight;
            var corner = main.CornerPreference;
            var border = main.BorderColor;

            foreach (var (key, value) in changes)
            {
                switch (key)
                {
                    case "base" when value is int n:
                        appearance.BackgroundOpacity = n;
                        AppearanceSettings.RaiseBackgroundOpacityChanged();
                        theme = owned = true;
                        break;
                    case "material" when value is string m:
                        appearance.WindowMaterial = ToMaterial(m);
                        AppearanceSettings.RaiseMaterialChanged();
                        theme = owned = true;
                        break;
                    case "edge" when value is int n:
                        appearance.SharedRim.Intensity = n;
                        SettingsAppearanceViewModel.ApplyGlass();
                        owned = true;
                        break;
                    case "tintDark" when value is string t:
                        tintDark = Parse(t);
                        break;
                    case "tintLight" when value is string t:
                        tintLight = Parse(t);
                        break;
                    case "cornerMode" when value is string c:
                        corner = Corner(c);
                        break;
                }
            }

            if (changes.ContainsKey("rim") || changes.ContainsKey("rimColor"))
            {
                var local = ReadLocal();
                var rim = changes.TryGetValue("rim", out var r) ? r as string : local["rim"] as string;
                var color = changes.TryGetValue("rimColor", out var c) ? c as string : local["rimColor"] as string;
                _rimColor = color;
                border = Border(rim, color);
            }

            // Drawn with the next UpdateWindows, which every window's backdrop hears of.
            _main = new WindowGlass(null, null, tintDark, tintLight, corner, border);

            // As the appearance page does after these: the surfaces and the header bars are
            // transparent or not, and tinted, by a theme pass.
            if (theme)
            {
                NightModeService.Current.Update(false, updateBackground: false);
            }

            if (owned)
            {
                AppearanceSettings.RaiseExternalChanged();
            }
        }

        /// <summary>
        /// Each window's values (C-024): the main window, and any other on its monitor, GlassHub's
        /// layer and the main window's own; a window on another monitor that monitor's values for
        /// all it draws itself - the app-wide ones (the page surfaces, the rim brightness) follow
        /// the main window.
        /// </summary>
        private static void UpdateWindows(IntPtr[] windows, IntPtr main, string mainMonitor, JsonElement root, JsonElement app, bool enabled)
        {
            var mainGlass = _main;
            var byMonitor = new Dictionary<string, WindowGlass>();
            var changed = false;

            foreach (var hwnd in windows)
            {
                var glass = mainGlass;
                if (hwnd != main)
                {
                    var monitor = MonitorOfWindow(hwnd, root);
                    if (monitor != mainMonitor)
                    {
                        var key = monitor ?? string.Empty;
                        if (!byMonitor.TryGetValue(key, out glass))
                        {
                            var values = ValuesFor(app, monitor, enabled);
                            glass = byMonitor[key] = values != null ? Build(values) : mainGlass;
                        }
                    }
                }

                lock (_lock)
                {
                    if (_queues.ContainsKey(hwnd) && !(_glass.TryGetValue(hwnd, out var old) && old.SameAs(glass)))
                    {
                        _glass[hwnd] = glass;
                        changed = true;
                    }
                }
            }

            if (changed)
            {
                WindowChanged?.Invoke(null, EventArgs.Empty);
            }
        }

        /// <summary>A window's values from its monitor's, as the window can have them.</summary>
        private static WindowGlass Build(Dictionary<string, object> values)
        {
            WindowMaterial? material = values.TryGetValue("material", out var m) && ToLocal("material", m) is string ms ? ToMaterial(ms) : null;
            int? opacity = values.TryGetValue("base", out var b) && ToLocal("base", b) is int n ? n : null;
            Color? tintDark = values.TryGetValue("tintDark", out var td) && td is string tds ? Parse(tds) : null;
            Color? tintLight = values.TryGetValue("tintLight", out var tl) && tl is string tls ? Parse(tls) : null;
            int? corner = values.TryGetValue("cornerMode", out var c) && ToLocal("cornerMode", c) is string cs ? Corner(cs) : null;
            uint? border = values.TryGetValue("rim", out var r) && r is string rim
                ? Border(rim, values.TryGetValue("rimColor", out var rc) ? rc as string : null)
                : null;

            return new WindowGlass(material, opacity, tintDark, tintLight, corner, border);
        }

        /// <summary>
        /// GlassHub is gone, or has not taken Telegram's own look yet: the layer comes off, every
        /// window loses GlassHub's values, and whatever that changed is drawn again - Telegram's
        /// own settings, which were never written, are back.
        /// </summary>
        private static void Detach()
        {
            _sync = NewSync();
            _lastPulse = null;
            AppearanceSettings.SetGlassHubLinked(false);

            var appearance = AppSettings.Appearance;
            var material = appearance.WindowMaterial;
            var opacity = appearance.BackgroundOpacity;
            var rim = appearance.SharedRim.Intensity;

            if (AppearanceSettings.HasGlassHubLayer)
            {
                AppearanceSettings.SetGlassHubLayer(false);
            }

            var windows = !_main.IsNone;
            _main = WindowGlass.None;
            _rimColor = null;

            lock (_lock)
            {
                if (_glass.Count > 0)
                {
                    _glass.Clear();
                    windows = true;
                }
            }

            var theme = false;
            if (appearance.WindowMaterial != material)
            {
                AppearanceSettings.RaiseMaterialChanged();
                theme = true;
            }

            if (appearance.BackgroundOpacity != opacity)
            {
                AppearanceSettings.RaiseBackgroundOpacityChanged();
                theme = true;
            }

            if (appearance.SharedRim.Intensity != rim)
            {
                SettingsAppearanceViewModel.ApplyGlass();
            }

            if (theme)
            {
                NightModeService.Current.Update(false, updateBackground: false);
            }

            if (theme || appearance.SharedRim.Intensity != rim)
            {
                AppearanceSettings.RaiseExternalChanged();
            }

            if (windows)
            {
                WindowChanged?.Invoke(null, EventArgs.Empty);
            }
        }

        /// <summary>The values for a monitor - or the primary's, off the known ones - with the glass
        /// off where GlassHub has it off. Null: resolved.json has neither.</summary>
        private static Dictionary<string, object> ValuesFor(JsonElement app, string monitor, bool enabled)
        {
            JsonElement raw = default;
            var found = monitor != null
                && app.TryGetProperty("monitors", out var monitors) && monitors.ValueKind == JsonValueKind.Object
                && monitors.TryGetProperty(monitor, out raw) && raw.ValueKind == JsonValueKind.Object;
            if (!found && !(app.TryGetProperty("default", out raw) && raw.ValueKind == JsonValueKind.Object))
            {
                return null;
            }

            var values = Clean(raw);
            if (!enabled)
            {
                foreach (var pair in Off)
                {
                    values[pair.Key] = pair.Value;
                }
            }

            return values;
        }

        /// <summary>Only known keys and values that pass: resolved.json can be written by any process of the user's.</summary>
        private static Dictionary<string, object> Clean(JsonElement raw)
        {
            var values = new Dictionary<string, object>();
            foreach (var key in Keys)
            {
                if (!raw.TryGetProperty(key, out var v))
                {
                    continue;
                }

                switch (key)
                {
                    case "base" or "edge" when v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d) && double.IsFinite(d):
                        values[key] = (int)Math.Clamp(HubSync.RoundHalfUp(d), 0, 100);
                        break;
                    case "tintDark" or "tintLight" or "rimColor" when v.ValueKind == JsonValueKind.String && Parse(v.GetString()) != null:
                        values[key] = v.GetString().ToLowerInvariant();
                        break;
                    case "material" when v.ValueKind == JsonValueKind.String && v.GetString() is "blur" or "acrylic" or "mica" or "none":
                    case "cornerMode" when v.ValueKind == JsonValueKind.String && v.GetString() is "square" or "small" or "standard" or "custom":
                    case "rim" when v.ValueKind == JsonValueKind.String && v.GetString() is "system" or "none" or "color":
                        values[key] = v.GetString();
                        break;
                }
            }

            return values;
        }

        /// <summary>
        /// resolved.json, parsed once per change. Read sharing writing and deleting too: the agent
        /// replaces the file by renaming another over it, and that fails while a reader holds it
        /// without FILE_SHARE_DELETE (C-007).
        /// </summary>
        private static HubFile ReadResolved(out JsonElement root, out long stamp)
        {
            root = default;
            stamp = 0;

            string key;
            try
            {
                var info = new FileInfo(Resolved);
                if (!info.Exists)
                {
                    return HubFile.Missing;
                }

                stamp = info.LastWriteTimeUtc.Ticks;
                key = $"{stamp}:{info.Length}";
            }
            catch
            {
                return HubFile.Error;
            }

            if (key != _cacheKey)
            {
                try
                {
                    using var stream = new FileStream(Resolved, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    using var copy = new MemoryStream();
                    stream.CopyTo(copy);

                    var document = JsonDocument.Parse(copy.ToArray());
                    _cache?.Dispose();
                    _cache = document;
                    _cacheKey = key;
                }
                catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
                {
                    return HubFile.Missing;
                }
                catch
                {
                    return HubFile.Error;
                }
            }

            root = _cache.RootElement;
            return root.ValueKind == JsonValueKind.Object
                && root.TryGetProperty("version", out var version) && version.ValueKind == JsonValueKind.Number && version.TryGetInt32(out var v) && v == 1
                && root.TryGetProperty("apps", out var apps) && apps.ValueKind == JsonValueKind.Object
                && apps.TryGetProperty("unigram", out var app) && app.ValueKind == JsonValueKind.Object
                ? HubFile.Ok
                : HubFile.Foreign;
        }

        /// <summary>Whether the agent runs: its single-instance mutex is there. Null: not known.</summary>
        private static bool? AgentRunning()
        {
            try
            {
                if (Mutex.TryOpenExisting(AgentMutex, out var mutex))
                {
                    mutex.Dispose();
                    return true;
                }

                return false;
            }
            catch (UnauthorizedAccessException)
            {
                // There, only not ours to open.
                return true;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>The monitor the middle of the window is on, in physical pixels like the layout.</summary>
        private static string MonitorOfWindow(IntPtr hwnd, JsonElement root)
        {
            if (!Win32.GetWindowRect(hwnd, out var rect) || !root.TryGetProperty("layout", out var layout) || layout.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            var x = (rect.left + rect.right) / 2;
            var y = (rect.top + rect.bottom) / 2;

            foreach (var monitor in layout.EnumerateArray())
            {
                if (monitor.ValueKind == JsonValueKind.Object
                    && monitor.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String
                    && monitor.TryGetProperty("rect", out var r) && r.ValueKind == JsonValueKind.Array && r.GetArrayLength() == 4
                    && r[0].TryGetInt32(out var left) && r[1].TryGetInt32(out var top) && r[2].TryGetInt32(out var width) && r[3].TryGetInt32(out var height))
                {
                    if (x >= left && x < left + width && y >= top && y < top + height)
                    {
                        return id.GetString();
                    }
                }
            }

            return null;
        }

        private static void Send(bool import, string monitor, Dictionary<string, object> values)
        {
            Write("edits.json", writer =>
            {
                writer.WriteBoolean("import", import);
                if (monitor != null)
                {
                    writer.WriteString("monitor", monitor);
                }
                else
                {
                    writer.WriteNull("monitor");
                }

                // For Telegram on every monitor, or only on the window's; an import goes to
                // Telegram as a whole anyway.
                writer.WriteBoolean("allMonitors", !import && AppSettings.Appearance.GlassHubAllMonitors);

                writer.WriteStartObject("values");
                foreach (var (key, value) in values)
                {
                    switch (HubSync.Round(value))
                    {
                        case int n:
                            writer.WriteNumber(key, n);
                            break;
                        case long n:
                            writer.WriteNumber(key, n);
                            break;
                        case string s:
                            writer.WriteString(key, s);
                            break;
                    }
                }

                writer.WriteEndObject();
            });
        }

        private static void WritePulse(string monitor, bool enabled)
        {
            Write("pulse.json", writer =>
            {
                writer.WriteString("adapter", "Unigram Glass");
                var v = Windows.ApplicationModel.Package.Current.Id.Version;
                writer.WriteString("version", $"{v.Major}.{v.Minor}.{v.Build}.{v.Revision}");
                if (monitor != null)
                {
                    writer.WriteString("monitor", monitor);
                }
                else
                {
                    writer.WriteNull("monitor");
                }

                writer.WriteString("source", "glasshub");
                writer.WriteBoolean("enabled", enabled);
                writer.WriteString("appliedAt", DateTime.UtcNow.ToString("o"));
            });
        }

        /// <summary>A whole file or none: the agent never reads half of one.</summary>
        private static void Write(string name, Action<Utf8JsonWriter> body)
        {
            try
            {
                Directory.CreateDirectory(_stateDir);
                var path = Path.Combine(_stateDir, name);
                var temp = path + ".tmp";

                using (var stream = File.Create(temp))
                using (var writer = new Utf8JsonWriter(stream))
                {
                    writer.WriteStartObject();
                    body(writer);
                    writer.WriteEndObject();
                }

                File.Move(temp, path, true);
            }
            catch (Exception ex)
            {
                Logger.Error(ex);
            }
        }

        /// <summary>For the e2e driver: the glass in effect, the layer, and each window's values.</summary>
        public static string Describe()
        {
            lock (_step)
            {
                return DescribeLocked();
            }
        }

        private static string DescribeLocked()
        {
            var appearance = AppSettings.Appearance;
            using var buffer = new MemoryStream();
            using (var writer = new Utf8JsonWriter(buffer))
            {
                writer.WriteStartObject();
                writer.WriteBoolean("present", _presence.IsPresent);
                writer.WriteBoolean("layer", AppearanceSettings.HasGlassHubLayer);
                writer.WriteBoolean("linked", AppearanceSettings.IsGlassHubLinked);
                writer.WriteString("material", appearance.WindowMaterial.ToString());
                writer.WriteNumber("base", appearance.BackgroundOpacity);
                writer.WriteNumber("edge", appearance.SharedRim.Intensity);

                writer.WriteStartArray("pending");
                foreach (var key in _sync.PendingKeys)
                {
                    writer.WriteStringValue(key);
                }

                writer.WriteEndArray();

                writer.WriteStartArray("windows");
                lock (_lock)
                {
                    foreach (var hwnd in _order)
                    {
                        var glass = _glass.TryGetValue(hwnd, out var g) ? g : WindowGlass.None;
                        writer.WriteStartObject();
                        writer.WriteString("hwnd", $"0x{hwnd.ToInt64():x}");
                        writer.WriteBoolean("main", hwnd == _order[0]);
                        WriteOptional(writer, "material", glass.Material?.ToString());
                        WriteOptional(writer, "base", glass.BackgroundOpacity);
                        WriteOptional(writer, "tintDark", glass.TintDark is Color d ? Hex(d) : null);
                        WriteOptional(writer, "tintLight", glass.TintLight is Color l ? Hex(l) : null);
                        WriteOptional(writer, "corner", glass.CornerPreference);
                        WriteOptional(writer, "border", glass.BorderColor is uint b ? $"0x{b:x8}" : null);
                        writer.WriteEndObject();
                    }
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            }

            return Encoding.UTF8.GetString(buffer.ToArray());
        }

        private static void WriteOptional(Utf8JsonWriter writer, string name, string value)
        {
            if (value != null)
            {
                writer.WriteString(name, value);
            }
            else
            {
                writer.WriteNull(name);
            }
        }

        private static void WriteOptional(Utf8JsonWriter writer, string name, long? value)
        {
            if (value is long n)
            {
                writer.WriteNumber(name, n);
            }
            else
            {
                writer.WriteNull(name);
            }
        }

        private static WindowMaterial ToMaterial(string material)
        {
            return material switch
            {
                "none" => WindowMaterial.None,
                "acrylic" => WindowMaterial.Acrylic,
                _ => WindowMaterial.BlurBehind
            };
        }

        private static int Corner(string cornerMode)
        {
            return cornerMode switch { "square" => 1, "small" => 3, _ => 2 };
        }

        private static uint Border(string rim, string color)
        {
            return rim switch
            {
                "none" => 0xFFFFFFFE,
                "color" when Parse(color) is Color x => (uint)(x.R | (x.G << 8) | (x.B << 16)),
                _ => 0xFFFFFFFF
            };
        }

        private static Color? Parse(string hex)
        {
            if (hex is not { Length: 6 } || !uint.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out var n))
            {
                return null;
            }

            return Color.FromArgb(255, (byte)(n >> 16), (byte)(n >> 8), (byte)n);
        }

        private static string Hex(Color color)
        {
            return $"{color.R:x2}{color.G:x2}{color.B:x2}";
        }
    }
}
