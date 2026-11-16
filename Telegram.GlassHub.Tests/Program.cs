//
// Copyright (c) Fela Ameghino 2015-2026
//
// Distributed under the GNU General Public License v3.0. (See accompanying
// file LICENSE or copy at https://www.gnu.org/licenses/gpl-3.0.txt)
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Telegram.Host;

namespace Telegram.GlassHub.Tests
{
    /// <summary>
    /// Runs the GlassHub bridge's HubSync and HubPresence (Telegram\Host\GlassHubSync.cs) against
    /// hubsync.vectors.json - the same file, byte for byte, that the DiscordGlass plugin's tests run
    /// its own implementation against (D:\DiscordGlass\tests\hubsync.vectors.json, C-053). Both
    /// have to pass for the two to behave the same.
    ///
    ///   dotnet run -c Release [-- vectors.json]
    ///
    /// The plugin's copy is compared with this one when it is there (GLASSHUB_VECTORS_PEER for
    /// another path). Exit code 0: all passed.
    /// </summary>
    internal static class Program
    {
        private static int _passed;
        private static int _failed;
        private static int _skipped;

        private static int Main(string[] args)
        {
            var path = args.Length > 0 ? args[0] : Path.Combine(AppContext.BaseDirectory, "hubsync.vectors.json");
            var text = File.ReadAllText(path);
            using var document = JsonDocument.Parse(text);
            var vectors = document.RootElement;

            Test("vectors: constants match the bridge", () =>
            {
                Expect(vectors.GetProperty("confirmMs").GetInt64() == HubSync.ConfirmMs, "confirmMs");
                Expect(vectors.GetProperty("fileGraceMs").GetInt64() == HubPresence.FileGraceMs, "fileGraceMs");
                Expect(vectors.GetProperty("agentGraceMs").GetInt64() == HubPresence.AgentGraceMs, "agentGraceMs");
                Expect(vectors.GetProperty("hubsync").GetArrayLength() >= 10 && vectors.GetProperty("presence").GetArrayLength() >= 5, "enough cases");
            });

            var peer = Environment.GetEnvironmentVariable("GLASSHUB_VECTORS_PEER") ?? @"D:\DiscordGlass\tests\hubsync.vectors.json";
            if (File.Exists(peer))
            {
                Test("vectors: the plugin's copy is this one", () =>
                {
                    Expect(Normalize(File.ReadAllText(peer)) == Normalize(text), $"the copies differ - copy {peer} here");
                });
            }
            else
            {
                Skip("vectors: the plugin's copy is this one", $"no {peer}");
            }

            var keys = vectors.GetProperty("keys").EnumerateArray().Select(x => x.GetString()).ToArray();

            foreach (var test in vectors.GetProperty("hubsync").EnumerateArray())
            {
                Test("HubSync: " + test.GetProperty("name").GetString(), () => RunSync(keys, test));
            }

            foreach (var test in vectors.GetProperty("presence").EnumerateArray())
            {
                Test("HubPresence: " + test.GetProperty("name").GetString(), () => RunPresence(test));
            }

            // Only the bridge's own: what Telegram can have of GlassHub's values (the plugin passes
            // none), with the same rules around it.
            Test("HubSync (Telegram): a value the window cannot have exactly is not taken for a change of the user's", () =>
            {
                static object ToLocal(string key, object value) => key switch
                {
                    "base" when value is int n => Math.Clamp(n, 10, 100),
                    "material" when value is string m => m is "acrylic" or "none" ? m : "blur",
                    _ => value
                };

                var sync = new HubSync(new[] { "base", "material" }, ToLocal);
                var local = new Dictionary<string, object> { ["base"] = 70, ["material"] = "acrylic" };
                var hub = new Dictionary<string, object> { ["base"] = 5, ["material"] = "mica" };

                var (changes, edits) = sync.Step(local, new HubTick(1, 1, false, hub, true));
                Expect(Same(changes, new Dictionary<string, object> { ["base"] = 10, ["material"] = "blur" }), "step 1: changes " + Show(changes));
                Expect(edits == null, "step 1: edits");
                foreach (var pair in changes)
                {
                    local[pair.Key] = pair.Value;
                }

                (changes, edits) = sync.Step(local, new HubTick(2, 1, false, hub, true));
                Expect(changes.Count == 0 && edits == null, "step 2: nothing " + Show(changes));

                local["material"] = "acrylic";
                (changes, edits) = sync.Step(local, new HubTick(3, 1, false, hub, true));
                Expect(edits != null && Same(edits, new Dictionary<string, object> { ["material"] = "acrylic" }), "step 3: edits " + Show(edits));
                sync.Step(local, new HubTick(4, 1, false, hub, true));

                // GlassHub shows it: confirmed, and nothing goes back.
                (changes, edits) = sync.Step(local, new HubTick(5, 2, false, new Dictionary<string, object> { ["base"] = 5, ["material"] = "acrylic" }, true));
                Expect(changes.Count == 0 && edits == null && sync.PendingKeys.Count == 0, "step 5: confirmed " + Show(changes));
            });

            Console.WriteLine();
            Console.WriteLine($"{_passed} passed, {_failed} failed, {_skipped} skipped");
            return _failed > 0 ? 1 : 0;
        }

        private static void RunSync(string[] keys, JsonElement test)
        {
            var sync = new HubSync(keys);
            var local = ToDictionary(test.GetProperty("local"));

            long stamp = 1;
            var queued = false;
            var editable = true;
            var hub = new Dictionary<string, object>();

            var index = 0;
            foreach (var step in test.GetProperty("steps").EnumerateArray())
            {
                index++;
                var now = step.GetProperty("now").GetInt64();
                if (step.TryGetProperty("stamp", out var s))
                {
                    stamp = s.GetInt64();
                }

                if (step.TryGetProperty("queued", out var q))
                {
                    queued = q.GetBoolean();
                }

                if (step.TryGetProperty("editable", out var e))
                {
                    editable = e.GetBoolean();
                }

                if (step.TryGetProperty("hub", out var h))
                {
                    hub = ToDictionary(h);
                }

                if (step.TryGetProperty("user", out var user))
                {
                    foreach (var pair in ToDictionary(user))
                    {
                        local[pair.Key] = pair.Value;
                    }
                }

                var (changes, edits) = sync.Step(local, new HubTick(now, stamp, queued, hub, editable));

                var at = $"step {index} (now {now})";
                var expect = step.GetProperty("expect");
                if (expect.TryGetProperty("changes", out var c))
                {
                    Expect(Same(changes, ToDictionary(c)), $"{at}: changes {Show(changes)}, expected {c.GetRawText()}");
                }

                if (expect.TryGetProperty("edits", out var x))
                {
                    var ok = x.ValueKind == JsonValueKind.Null ? edits == null : edits != null && Same(edits, ToDictionary(x));
                    Expect(ok, $"{at}: edits {Show(edits)}, expected {x.GetRawText()}");
                }

                if (expect.TryGetProperty("pending", out var p))
                {
                    var actual = sync.PendingKeys.OrderBy(k => k, StringComparer.Ordinal).ToArray();
                    var wanted = p.EnumerateArray().Select(k => k.GetString()).OrderBy(k => k, StringComparer.Ordinal).ToArray();
                    Expect(actual.SequenceEqual(wanted), $"{at}: pending [{string.Join(", ", actual)}], expected [{string.Join(", ", wanted)}]");
                }

                foreach (var pair in changes)
                {
                    local[pair.Key] = pair.Value;
                }
            }
        }

        private static void RunPresence(JsonElement test)
        {
            var presence = new HubPresence();
            var index = 0;
            foreach (var step in test.GetProperty("steps").EnumerateArray())
            {
                index++;
                var now = step.GetProperty("now").GetInt64();
                var file = step.GetProperty("file").GetString() switch
                {
                    "ok" => HubFile.Ok,
                    "missing" => HubFile.Missing,
                    "error" => HubFile.Error,
                    "foreign" => HubFile.Foreign,
                    var other => throw new InvalidDataException("file: " + other)
                };

                var present = presence.Step(now, file, ToBool(step.GetProperty("agent")), ToBool(step.GetProperty("installed")));
                Expect(present == step.GetProperty("present").GetBoolean(), $"step {index} (now {now}): present {present}");
            }
        }

        private static bool? ToBool(JsonElement value)
        {
            return value.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                _ => null
            };
        }

        private static Dictionary<string, object> ToDictionary(JsonElement value)
        {
            var result = new Dictionary<string, object>();
            foreach (var property in value.EnumerateObject())
            {
                result[property.Name] = ToValue(property.Value);
            }

            return result;
        }

        private static object ToValue(JsonElement value)
        {
            return value.ValueKind switch
            {
                JsonValueKind.Number when value.TryGetInt32(out var i) => i,
                JsonValueKind.Number when value.TryGetInt64(out var l) => l,
                JsonValueKind.Number => value.GetDouble(),
                JsonValueKind.String => value.GetString(),
                JsonValueKind.Null => null,
                _ => throw new InvalidDataException("value: " + value.GetRawText())
            };
        }

        /// <summary>Exactly the same: the same keys, numbers equal as numbers, anything else equal.</summary>
        private static bool Same(Dictionary<string, object> actual, Dictionary<string, object> expected)
        {
            if (actual.Count != expected.Count)
            {
                return false;
            }

            foreach (var (key, value) in expected)
            {
                if (!actual.TryGetValue(key, out var other))
                {
                    return false;
                }

                var same = HubSync.IsNumber(value) && HubSync.IsNumber(other)
                    ? Convert.ToDouble(value) == Convert.ToDouble(other)
                    : Equals(value, other);
                if (!same)
                {
                    return false;
                }
            }

            return true;
        }

        private static string Show(Dictionary<string, object> values)
        {
            return values == null ? "null" : "{" + string.Join(", ", values.Select(x => $"{x.Key}: {(x.Value is string s ? $"\"{s}\"" : Convert.ToString(x.Value, System.Globalization.CultureInfo.InvariantCulture))}")) + "}";
        }

        private static string Normalize(string text)
        {
            return text.TrimStart('\uFEFF').Replace("\r\n", "\n");
        }

        private sealed class Failure : Exception
        {
            public Failure(string message) : base(message) { }
        }

        private static void Expect(bool condition, string message)
        {
            if (!condition)
            {
                throw new Failure(message);
            }
        }

        private static void Test(string name, Action body)
        {
            try
            {
                body();
                _passed++;
                Console.WriteLine("PASS  " + name);
            }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine("FAIL  " + name + "  — " + (ex is Failure ? ex.Message : ex.ToString()));
            }
        }

        private static void Skip(string name, string reason)
        {
            _skipped++;
            Console.WriteLine("SKIP  " + name + "  — " + reason);
        }
    }
}
