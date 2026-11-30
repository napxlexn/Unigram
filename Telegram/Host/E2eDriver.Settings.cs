//
// Copyright (c) Fela Ameghino 2015-2026
//
// Distributed under the GNU General Public License v3.0. (See accompanying
// file LICENSE or copy at https://www.gnu.org/licenses/gpl-3.0.txt)
//

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using Telegram.Services.Settings;
using Windows.Foundation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;

namespace Telegram.Host
{
    /// <summary>
    /// The settings as a test found them, and put back as they were after it: a test changes
    /// them through the controls of the appearance page, and the user's own must survive it.
    /// The whole of <see cref="SettingsStore.Local"/> is written to <c>e2e\&lt;name&gt;.json</c>,
    /// every container and every value with its type; restoring sets each value back and removes
    /// what the test added. The appearance settings are cached once read, so the app is started
    /// again after. A snapshot taken in one build restores into another: that is how the settings
    /// move from the Win32 package to the WinUI one.
    /// </summary>
    internal static partial class E2eDriver
    {
        private static string SettingsSnapshot(string name)
        {
            var path = Path.Combine(_folder, name + ".json");
            var count = 0;

            using (var stream = File.Create(path))
            using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
            {
                writer.WriteStartObject();
                WriteContainer(writer, SettingsStore.Local, ref count);
                writer.WriteEndObject();
            }

            return $"ok {count} values -> {path}";
        }

        private static void WriteContainer(Utf8JsonWriter writer, ISettingsStore container, ref int count)
        {
            writer.WriteStartObject("values");

            foreach (var key in new List<string>(container.Keys))
            {
                if (container.TryGetValue(key, out var value) && WriteValue(writer, key, value))
                {
                    count++;
                }
            }

            writer.WriteEndObject();
            writer.WriteStartObject("containers");

            foreach (var name in new List<string>(container.ContainerNames))
            {
                if (container.TryGetContainer(name, out var child))
                {
                    writer.WriteStartObject(name);
                    WriteContainer(writer, child, ref count);
                    writer.WriteEndObject();
                }
            }

            writer.WriteEndObject();
        }

        private static bool WriteValue(Utf8JsonWriter writer, string key, object value)
        {
            string type;
            string text;

            switch (value)
            {
                case bool b: type = "bool"; text = b ? "1" : "0"; break;
                case byte u8: type = "u8"; text = u8.ToString(CultureInfo.InvariantCulture); break;
                case short i16: type = "i16"; text = i16.ToString(CultureInfo.InvariantCulture); break;
                case ushort u16: type = "u16"; text = u16.ToString(CultureInfo.InvariantCulture); break;
                case int i32: type = "i32"; text = i32.ToString(CultureInfo.InvariantCulture); break;
                case uint u32: type = "u32"; text = u32.ToString(CultureInfo.InvariantCulture); break;
                case long i64: type = "i64"; text = i64.ToString(CultureInfo.InvariantCulture); break;
                case ulong u64: type = "u64"; text = u64.ToString(CultureInfo.InvariantCulture); break;
                case float f: type = "f32"; text = f.ToString("R", CultureInfo.InvariantCulture); break;
                case double d: type = "f64"; text = d.ToString("R", CultureInfo.InvariantCulture); break;
                case string s: type = "str"; text = s; break;
                case char c: type = "char"; text = ((int)c).ToString(CultureInfo.InvariantCulture); break;
                case Guid g: type = "guid"; text = g.ToString(); break;
                case DateTimeOffset dto: type = "dto"; text = dto.UtcTicks.ToString(CultureInfo.InvariantCulture); break;
                case TimeSpan ts: type = "ts"; text = ts.Ticks.ToString(CultureInfo.InvariantCulture); break;
                case Point p: type = "point"; text = FormattableString.Invariant($"{p.X:R},{p.Y:R}"); break;
                case Size z: type = "size"; text = FormattableString.Invariant($"{z.Width:R},{z.Height:R}"); break;
                case Rect r: type = "rect"; text = FormattableString.Invariant($"{r.X:R},{r.Y:R},{r.Width:R},{r.Height:R}"); break;
                case byte[] bytes: type = "bytes"; text = Convert.ToBase64String(bytes); break;
                // Either store's composite: both are maps of the same scalar types.
                case IDictionary<string, object> composite:
                    writer.WriteStartObject(key);
                    writer.WriteString("t", "composite");
                    writer.WriteStartObject("v");
                    foreach (var pair in composite)
                    {
                        WriteValue(writer, pair.Key, pair.Value);
                    }
                    writer.WriteEndObject();
                    writer.WriteEndObject();
                    return true;
                default:
                    // Arrays of the above are possible but unused here; noted rather than lost.
                    type = "unknown:" + value?.GetType().Name;
                    text = string.Empty;
                    break;
            }

            writer.WriteStartObject(key);
            writer.WriteString("t", type);
            writer.WriteString("v", text);
            writer.WriteEndObject();
            return true;
        }

        private static object ReadValue(JsonElement element)
        {
            var type = element.GetProperty("t").GetString();
            var value = element.GetProperty("v");

            if (type == "composite")
            {
                // The packaged store's type: the one LocalSettings takes back. Nothing in the app
                // stores a composite today; a snapshot keeps them all the same.
                var composite = new Windows.Storage.ApplicationDataCompositeValue();
                foreach (var pair in value.EnumerateObject())
                {
                    if (ReadValue(pair.Value) is object inner)
                    {
                        composite[pair.Name] = inner;
                    }
                }

                return composite;
            }

            var text = value.GetString();
            var invariant = CultureInfo.InvariantCulture;

            double[] Numbers() => Array.ConvertAll(text.Split(','), x => double.Parse(x, invariant));

            return type switch
            {
                "bool" => text == "1",
                "u8" => byte.Parse(text, invariant),
                "i16" => short.Parse(text, invariant),
                "u16" => ushort.Parse(text, invariant),
                "i32" => int.Parse(text, invariant),
                "u32" => uint.Parse(text, invariant),
                "i64" => long.Parse(text, invariant),
                "u64" => ulong.Parse(text, invariant),
                "f32" => float.Parse(text, invariant),
                "f64" => double.Parse(text, invariant),
                "str" => text,
                "char" => (char)int.Parse(text, invariant),
                "guid" => Guid.Parse(text),
                "dto" => new DateTimeOffset(long.Parse(text, invariant), TimeSpan.Zero),
                "ts" => new TimeSpan(long.Parse(text, invariant)),
                "point" => Numbers() is var p ? new Point((float)p[0], (float)p[1]) : null,
                "size" => Numbers() is var z ? new Size((float)z[0], (float)z[1]) : null,
                "rect" => Numbers() is var r ? new Rect((float)r[0], (float)r[1], (float)r[2], (float)r[3]) : null,
                "bytes" => Convert.FromBase64String(text),
                _ => null
            };
        }

        /// <summary>
        /// What differs from the snapshot, or with <paramref name="restore"/> puts it back:
        /// changed values are set again, values added since are removed. Containers added since
        /// are emptied, not deleted.
        /// </summary>
        private static string SettingsCompare(string name, bool restore)
        {
            var path = Path.Combine(_folder, name + ".json");
            using var document = JsonDocument.Parse(File.ReadAllText(path));

            var changes = new List<string>();
            Compare(document.RootElement, SettingsStore.Local, string.Empty, restore, changes);

            if (changes.Count == 0)
            {
                return "ok identical";
            }

            return (restore ? $"ok restored {changes.Count}: " : $"ok {changes.Count} differ: ") + string.Join("; ", changes);
        }

        private static void Compare(JsonElement saved, ISettingsStore container, string prefix, bool restore, List<string> changes)
        {
            var values = saved.GetProperty("values");
            var seen = new HashSet<string>();

            foreach (var pair in values.EnumerateObject())
            {
                seen.Add(pair.Name);

                var wanted = ReadValue(pair.Value);
                if (wanted == null)
                {
                    continue;
                }

                container.TryGetValue(pair.Name, out var current);
                if (!SameValue(current, wanted))
                {
                    changes.Add($"{prefix}{pair.Name}: {Describe(current)} -> {Describe(wanted)}");
                    if (restore)
                    {
                        container.SetValue(pair.Name, wanted);
                    }
                }
            }

            foreach (var key in new List<string>(container.Keys))
            {
                if (!seen.Contains(key))
                {
                    container.TryGetValue(key, out var extra);
                    changes.Add($"{prefix}{key}: {Describe(extra)} -> (none)");
                    if (restore)
                    {
                        container.Remove(key);
                    }
                }
            }

            var containers = saved.GetProperty("containers");
            var known = new HashSet<string>();

            foreach (var pair in containers.EnumerateObject())
            {
                known.Add(pair.Name);
                Compare(pair.Value, container.GetContainer(pair.Name), prefix + pair.Name + "/", restore, changes);
            }

            foreach (var name in new List<string>(container.ContainerNames))
            {
                if (known.Contains(name) || !container.TryGetContainer(name, out var added))
                {
                    continue;
                }

                var addedCount = new List<string>(added.Keys).Count;
                if (addedCount > 0)
                {
                    changes.Add($"{prefix}{name}/: added container with {addedCount} values");
                    if (restore)
                    {
                        added.Clear();
                    }
                }
            }
        }

        private static bool SameValue(object current, object wanted)
        {
            if (current is IDictionary<string, object> a && wanted is IDictionary<string, object> b)
            {
                if (a.Count != b.Count)
                {
                    return false;
                }

                foreach (var pair in b)
                {
                    if (!a.TryGetValue(pair.Key, out var other) || !SameValue(other, pair.Value))
                    {
                        return false;
                    }
                }

                return true;
            }

            if (current is byte[] x && wanted is byte[] y)
            {
                return x.AsSpan().SequenceEqual(y);
            }

            return Equals(current, wanted);
        }

        private static string Describe(object value)
        {
            return value switch
            {
                null => "(none)",
                IDictionary<string, object> composite => $"composite[{composite.Count}]",
                byte[] bytes => $"bytes[{bytes.Length}]",
                string s => s.Length > 40 ? "\"" + s.Substring(0, 40) + "…\"" : "\"" + s + "\"",
                IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
                _ => value.ToString()
            };
        }

        /// <summary>
        /// Every slider, combo box and toggle on the page with its name and value, read only:
        /// the state a test records before it changes anything.
        /// </summary>
        private static string Controls(DependencyObject root)
        {
            var found = new StringBuilder();

            Walk(root, element =>
            {
                var name = AutomationProperties.GetName(element);
                if (string.IsNullOrEmpty(name))
                {
                    if (element is ContentControl { Content: string content })
                    {
                        name = content;
                    }
                    else
                    {
                        return false;
                    }
                }

                string value = element switch
                {
                    Slider slider => slider.Value.ToString(CultureInfo.InvariantCulture),
                    ComboBox combo => combo.SelectedIndex.ToString(CultureInfo.InvariantCulture),
                    ToggleSwitch toggle => toggle.IsOn ? "on" : "off",
                    ToggleButton toggle when element is CheckBox or RadioButton => toggle.IsChecked == true ? "on" : toggle.IsChecked == false ? "off" : "mixed",
                    _ => null
                };

                if (value != null)
                {
                    var state = element.Visibility == Visibility.Visible && element.IsEnabled() ? string.Empty : " (hidden/disabled)";
                    found.Append(element.GetType().Name).Append(':').Append(name).Append('=').Append(value).Append(state).Append(" | ");
                }

                return false;
            });

            return found.Length == 0 ? "none" : found.ToString(0, found.Length - 3);
        }

        private static bool IsEnabled(this FrameworkElement element)
        {
            return element is not Control control || control.IsEnabled;
        }
    }
}
