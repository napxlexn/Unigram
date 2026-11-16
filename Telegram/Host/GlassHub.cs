//
// Copyright (c) Fela Ameghino 2015-2026
//
// Distributed under the GNU General Public License v3.0. (See accompanying
// file LICENSE or copy at https://www.gnu.org/licenses/gpl-3.0.txt)
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Telegram.Services;
using Telegram.Services.Settings;
using Telegram.ViewModels.Settings;
using Windows.Storage;
using Windows.System;
using Windows.UI;

namespace Telegram.Host
{
    /// <summary>
    /// The bridge to GlassHub, the one panel for all of our glass skins (D:\GlassHub). Its agent
    /// works out the values for every monitor into %APPDATA%\GlassHub\resolved.json; this takes the
    /// ones for the monitor the main window is on and puts them where the window's glass already
    /// reads from - the appearance settings for the opacity, the material and the rim, and the
    /// overrides below for what Telegram has no setting of its own for: the window's tint, its
    /// corners and its DWM border. Without GlassHub nothing here does anything.
    ///
    /// What is changed in Telegram's own settings goes back: a change is written, with everything
    /// not yet seen in resolved.json, to LocalState\GlassHub\edits.json, which the agent takes -
    /// for Telegram on every monitor or only on the window's, as the appearance page's "For all
    /// monitors" says (allMonitors in the file).
    /// LocalState and not %APPDATA%: this is an MSIX package, and a file it creates in AppData lands
    /// in a private copy the agent never sees. The pulse goes there for the same reason.
    ///
    /// The rules are the DiscordGlass plugin's HubSync (plugin/logic.ts, unit tested there): a value
    /// from GlassHub is applied when it changes, a value the user changed is pending until
    /// resolved.json shows it, and if the agent took the change and decided otherwise, it wins.
    /// </summary>
    internal static class GlassHub
    {
        private const double PollSeconds = 1.5;
        private const double ImportRetrySeconds = 5;
        private const double ConfirmSeconds = 10;

        // The keys this window takes; Telegram's own settings are the first three.
        private static readonly string[] Keys = { "base", "material", "edge", "tintDark", "tintLight", "cornerMode", "rim", "rimColor" };
        private static readonly string[] Owned = { "base", "material", "edge" };

        // GlassHub's switch for Telegram turned off: the window as it is without the skin.
        private static readonly Dictionary<string, object> Off = new()
        {
            ["material"] = "none", ["rim"] = "system", ["cornerMode"] = "standard", ["tintDark"] = "202020", ["tintLight"] = "f3f3f3"
        };

        private static readonly string Resolved = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GlassHub", "resolved.json");

        private static DispatcherQueueTimer _timer;
        private static IntPtr _hwnd;

        private static string _stateDir;
        private static string _cacheKey;
        private static JsonDocument _cache;

        private static readonly Dictionary<string, object> _applied = new();
        private static readonly Dictionary<string, object> _seen = new();
        private static readonly Dictionary<string, Pending> _pending = new();
        private static DateTime _lastImport;
        private static string _lastPulse;

        private sealed class Pending
        {
            public object Value;
            public DateTime SentAt;
            public DateTime? ConsumedAt;
            public long ConsumedStamp;
        }

        /// <summary>The tint the window is drawn in, when GlassHub has one; otherwise Mica's.</summary>
        public static Color? TintDark { get; private set; }

        public static Color? TintLight { get; private set; }

        /// <summary>DWMWA_WINDOW_CORNER_PREFERENCE, when GlassHub has one.</summary>
        public static int? CornerPreference { get; private set; }

        /// <summary>DWMWA_BORDER_COLOR, COLORREF or one of the two special values, when GlassHub has one.</summary>
        public static uint? BorderColor { get; private set; }

        /// <summary>Raised when the tint, the corners or the border changed: the backdrops draw again.</summary>
        public static event EventHandler WindowChanged;

        public static void Start(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero)
            {
                return;
            }

            _hwnd = hwnd;

            if (_timer != null)
            {
                return;
            }

            try
            {
                _stateDir = Path.Combine(ApplicationData.Current.LocalFolder.Path, "GlassHub");
            }
            catch
            {
                return;
            }

            var queue = DispatcherQueue.GetForCurrentThread();
            if (queue == null)
            {
                return;
            }

            _timer = queue.CreateTimer();
            _timer.Interval = TimeSpan.FromSeconds(PollSeconds);
            _timer.Tick += (s, e) => Tick();
            _timer.Start();
        }

        /// <summary>The window went away: follow another one, or stop.</summary>
        public static void Forget(IntPtr hwnd, IntPtr next)
        {
            if (_hwnd == hwnd)
            {
                _hwnd = next;
            }
        }

        private static void Tick()
        {
            try
            {
                Step();
            }
            catch (Exception ex)
            {
                Logger.Error(ex);
            }
        }

        private static void Step()
        {
            if (_hwnd == IntPtr.Zero || !ReadResolved(out var root, out var stamp))
            {
                Disconnect();
                return;
            }

            if (!root.TryGetProperty("apps", out var apps) || !apps.TryGetProperty("unigram", out var app) || app.ValueKind != JsonValueKind.Object)
            {
                Disconnect();
                return;
            }

            var monitor = MonitorOfWindow(root);
            var imported = app.TryGetProperty("imported", out var i) && i.ValueKind == JsonValueKind.True;
            var enabled = !(app.TryGetProperty("enabled", out var e) && e.ValueKind == JsonValueKind.False);

            // What is changed in the settings goes to GlassHub only while Telegram's glass is on in it.
            AppearanceSettings.SetGlassHubLinked(enabled);

            var local = ReadLocal();
            if (!imported)
            {
                // The first time: GlassHub takes how Telegram looks now, so that it does not draw over
                // it with its defaults. Only Telegram's own settings - the rest it never had.
                if ((DateTime.UtcNow - _lastImport).TotalSeconds > ImportRetrySeconds)
                {
                    _lastImport = DateTime.UtcNow;
                    var own = new Dictionary<string, object>();
                    foreach (var key in Owned)
                    {
                        own[key] = local[key];
                    }

                    Send(true, monitor, own);
                }

                return;
            }

            JsonElement raw = default;
            var found = monitor != null
                && app.TryGetProperty("monitors", out var monitors) && monitors.ValueKind == JsonValueKind.Object
                && monitors.TryGetProperty(monitor, out raw) && raw.ValueKind == JsonValueKind.Object;
            if (!found && !(app.TryGetProperty("default", out raw) && raw.ValueKind == JsonValueKind.Object))
            {
                return;
            }

            var values = Clean(raw);
            if (!enabled)
            {
                foreach (var pair in Off)
                {
                    values[pair.Key] = pair.Value;
                }
            }

            var queued = File.Exists(Path.Combine(_stateDir, "edits.json"));
            var (changes, edits) = Sync(local, values, stamp, queued, enabled);

            if (changes.Count > 0)
            {
                Apply(changes);
            }

            if (edits != null && edits.Count > 0)
            {
                Send(false, monitor, edits);
            }

            var pulse = $"{monitor}|{enabled}|{stamp}";
            if (pulse != _lastPulse)
            {
                _lastPulse = pulse;
                WritePulse(monitor, enabled);
            }
        }

        /// <summary>
        /// The same steps as HubSync.step in DiscordGlass: what the user changed since the last
        /// step, what of it GlassHub now shows, and what of GlassHub's to apply.
        /// </summary>
        private static (Dictionary<string, object> Changes, Dictionary<string, object> Edits) Sync(Dictionary<string, object> local, Dictionary<string, object> hub, long stamp, bool queued, bool editable)
        {
            var now = DateTime.UtcNow;
            var fresh = new Dictionary<string, object>();

            foreach (var key in Keys)
            {
                if (_applied.TryGetValue(key, out var applied) && !Same(local[key], applied))
                {
                    _applied[key] = local[key];
                    if (editable)
                    {
                        _pending[key] = new Pending { Value = local[key], SentAt = now };
                        fresh[key] = local[key];
                    }
                }
            }

            if (fresh.Count > 0)
            {
                foreach (var pending in _pending.Values)
                {
                    pending.ConsumedAt = null;
                }
            }

            foreach (var key in new List<string>(_pending.Keys))
            {
                var pending = _pending[key];
                hub.TryGetValue(key, out var value);

                if (Same(ToLocal(key, value), pending.Value))
                {
                    _pending.Remove(key);
                    _seen[key] = value;
                }
                else if (pending.SentAt == now)
                {
                    continue;
                }
                else if (pending.ConsumedAt == null)
                {
                    if (!queued)
                    {
                        pending.ConsumedAt = now;
                        pending.ConsumedStamp = stamp;
                    }
                }
                else if (stamp != pending.ConsumedStamp || (now - pending.ConsumedAt.Value).TotalSeconds > ConfirmSeconds)
                {
                    // GlassHub decided otherwise: its value goes on below.
                    _pending.Remove(key);
                    _seen.Remove(key);
                }
            }

            var changes = new Dictionary<string, object>();
            foreach (var key in Keys)
            {
                if (!hub.TryGetValue(key, out var value) || _pending.ContainsKey(key))
                {
                    continue;
                }

                if (_seen.TryGetValue(key, out var seen) && Same(seen, value))
                {
                    _applied.TryAdd(key, local[key]);
                    continue;
                }

                _seen[key] = value;

                // Kept as the window has it, so that a value it cannot show exactly - Mica, a
                // radius of its own - is not taken next time for something the user changed.
                var mine = ToLocal(key, value);
                _applied[key] = mine;
                if (!Same(local[key], mine))
                {
                    changes[key] = mine;
                }
            }

            Dictionary<string, object> edits = null;
            if (fresh.Count > 0)
            {
                edits = new Dictionary<string, object>();
                foreach (var pair in _pending)
                {
                    edits[pair.Key] = pair.Value.Value;
                }

                foreach (var pair in fresh)
                {
                    edits[pair.Key] = pair.Value;
                }
            }

            return (changes, edits);
        }

        private static bool Same(object a, object b)
        {
            return a is int x && b is int y ? x == y : Equals(a, b);
        }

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

        private static Dictionary<string, object> ReadLocal()
        {
            var appearance = AppSettings.Appearance;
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
                ["tintDark"] = TintDark is Color d ? Hex(d) : "202020",
                ["tintLight"] = TintLight is Color l ? Hex(l) : "f3f3f3",
                ["cornerMode"] = CornerPreference switch { 1 => "square", 3 => "small", _ => "standard" },
                ["rim"] = BorderColor switch { null or 0xFFFFFFFF => "system", 0xFFFFFFFE => "none", _ => "color" },
                ["rimColor"] = _rimColor ?? "3a3a3a",
            };
        }

        private static string _rimColor;

        private static void Apply(Dictionary<string, object> changes)
        {
            var appearance = AppSettings.Appearance;
            var window = false;
            var theme = false;
            var owned = false;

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
                        appearance.WindowMaterial = m switch
                        {
                            "none" => WindowMaterial.None,
                            "acrylic" => WindowMaterial.Acrylic,
                            _ => WindowMaterial.BlurBehind
                        };
                        AppearanceSettings.RaiseMaterialChanged();
                        theme = owned = true;
                        break;
                    case "edge" when value is int n:
                        appearance.SharedRim.Intensity = n;
                        SettingsAppearanceViewModel.ApplyGlass();
                        owned = true;
                        break;
                    case "tintDark" when value is string t:
                        TintDark = Parse(t);
                        window = true;
                        break;
                    case "tintLight" when value is string t:
                        TintLight = Parse(t);
                        window = true;
                        break;
                    case "cornerMode" when value is string c:
                        CornerPreference = c switch { "square" => 1, "small" => 3, _ => 2 };
                        window = true;
                        break;
                    case "rim" or "rimColor":
                        window = true;
                        break;
                }
            }

            if (changes.ContainsKey("rim") || changes.ContainsKey("rimColor"))
            {
                var local = ReadLocal();
                var rim = changes.TryGetValue("rim", out var r) ? r as string : local["rim"] as string;
                var color = changes.TryGetValue("rimColor", out var c) ? c as string : local["rimColor"] as string;
                _rimColor = color;
                BorderColor = rim switch
                {
                    "none" => 0xFFFFFFFE,
                    "color" when Parse(color) is Color x => (uint)(x.R | (x.G << 8) | (x.B << 16)),
                    _ => 0xFFFFFFFF
                };
            }

            if (window)
            {
                WindowChanged?.Invoke(null, EventArgs.Empty);
            }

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

        /// <summary>GlassHub went away: the window as it was without it.</summary>
        private static void Disconnect()
        {
            _applied.Clear();
            _seen.Clear();
            _pending.Clear();
            _lastPulse = null;
            AppearanceSettings.SetGlassHubLinked(false);

            if (TintDark != null || TintLight != null || CornerPreference != null || BorderColor != null)
            {
                TintDark = TintLight = null;
                CornerPreference = null;
                BorderColor = null;
                _rimColor = null;
                WindowChanged?.Invoke(null, EventArgs.Empty);
            }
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
                        values[key] = (int)Math.Clamp(Math.Round(d), 0, 100);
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

        private static bool ReadResolved(out JsonElement root, out long stamp)
        {
            root = default;
            stamp = 0;

            var info = new FileInfo(Resolved);
            if (!info.Exists)
            {
                return false;
            }

            stamp = info.LastWriteTimeUtc.Ticks;
            var key = $"{stamp}:{info.Length}";
            if (key != _cacheKey)
            {
                try
                {
                    var bytes = File.ReadAllBytes(Resolved);
                    _cache?.Dispose();
                    _cache = JsonDocument.Parse(bytes);
                    _cacheKey = key;
                }
                catch
                {
                    return false;
                }
            }

            root = _cache.RootElement;
            return root.ValueKind == JsonValueKind.Object && root.TryGetProperty("version", out var version) && version.ValueKind == JsonValueKind.Number && version.GetInt32() == 1;
        }

        /// <summary>The monitor the middle of the window is on, in physical pixels like the layout.</summary>
        private static string MonitorOfWindow(JsonElement root)
        {
            if (!Win32.GetWindowRect(_hwnd, out var rect) || !root.TryGetProperty("layout", out var layout) || layout.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            var x = (rect.left + rect.right) / 2;
            var y = (rect.top + rect.bottom) / 2;

            foreach (var monitor in layout.EnumerateArray())
            {
                if (monitor.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String
                    && monitor.TryGetProperty("rect", out var r) && r.ValueKind == JsonValueKind.Array && r.GetArrayLength() == 4)
                {
                    var left = r[0].GetInt32();
                    var top = r[1].GetInt32();
                    if (x >= left && x < left + r[2].GetInt32() && y >= top && y < top + r[3].GetInt32())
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
                    switch (value)
                    {
                        case int n:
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
