//
// Copyright (c) Fela Ameghino 2015-2026
//
// Distributed under the GNU General Public License v3.0. (See accompanying
// file LICENSE or copy at https://www.gnu.org/licenses/gpl-3.0.txt)
//

using System;
using System.Collections.Generic;

namespace Telegram.Host
{
    /// <summary>
    /// What the GlassHub bridge decides, with nothing of the app in it, so that it can be run
    /// against the test vectors it shares with the DiscordGlass plugin (D:\DiscordGlass\tests\
    /// hubsync.vectors.json, run here by Telegram.GlassHub.Tests). HubSync and HubPresence are the
    /// plugin's (plugin/logic.ts) step for step: change one, change the other, and the vectors.
    /// </summary>
    internal readonly struct HubTick
    {
        public HubTick(long now, long stamp, bool editsQueued, IReadOnlyDictionary<string, object> values, bool editable)
        {
            Now = now;
            Stamp = stamp;
            EditsQueued = editsQueued;
            Values = values;
            Editable = editable;
        }

        /// <summary>Milliseconds, from any steady clock.</summary>
        public long Now { get; }

        /// <summary>When resolved.json was last written.</summary>
        public long Stamp { get; }

        /// <summary>The file of changes is still there, not yet taken by the agent.</summary>
        public bool EditsQueued { get; }

        /// <summary>GlassHub's values for the window's monitor.</summary>
        public IReadOnlyDictionary<string, object> Values { get; }

        /// <summary>Whether the user's changes go back to GlassHub - not while it has the glass off.</summary>
        public bool Editable { get; }
    }

    /// <summary>
    /// Keeps the window's values and GlassHub's in step. A value from GlassHub is applied when it
    /// changes (or the first time); a value the user changed is pending, and goes to the agent,
    /// until resolved.json shows it - an older value of GlassHub's does not undo it meanwhile. If
    /// the agent took the change and GlassHub decided otherwise, GlassHub wins.
    ///
    /// Values are numbers (int, long or double) or strings. Numbers are the same when they round
    /// to the same whole number, the way JavaScript's Math.round does, and go to the agent rounded.
    /// </summary>
    internal sealed class HubSync
    {
        /// <summary>How long an agent that took a change has to show it in resolved.json.</summary>
        public const long ConfirmMs = 10_000;

        private sealed class Pending
        {
            public object Value;
            public long SentAt;
            public long? ConsumedAt;
            public long? ConsumedStamp;
        }

        private readonly string[] _keys;
        private readonly Func<string, object, object> _toLocal;

        private readonly Dictionary<string, object> _applied = new();
        private readonly Dictionary<string, object> _seen = new();

        // In the order the keys first went pending, as the plugin's Map keeps them.
        private readonly List<string> _order = new();
        private readonly Dictionary<string, Pending> _pending = new();

        /// <param name="keys">The keys the window takes.</param>
        /// <param name="toLocal">GlassHub's value as the window can have it, so that one it cannot
        /// show exactly is not taken next time for something the user changed. Null: as it is.</param>
        public HubSync(IEnumerable<string> keys, Func<string, object, object> toLocal = null)
        {
            _keys = new List<string>(keys).ToArray();
            _toLocal = toLocal ?? ((key, value) => value);
        }

        public IReadOnlyList<string> PendingKeys => _order.AsReadOnly();

        public (Dictionary<string, object> Changes, Dictionary<string, object> Edits) Step(IReadOnlyDictionary<string, object> local, HubTick t)
        {
            // What the user changed since the last step goes to the agent, always - even back to
            // GlassHub's value, which has to undo a change the agent has not taken yet.
            var fresh = new Dictionary<string, object>();
            foreach (var key in _keys)
            {
                var mine = Get(local, key);
                if (_applied.TryGetValue(key, out var applied) && !Same(mine, applied))
                {
                    _applied[key] = mine;
                    if (t.Editable && (mine is string || IsNumber(mine)))
                    {
                        SetPending(key, new Pending { Value = mine, SentAt = t.Now });
                        fresh[key] = mine;
                    }
                }
            }

            if (fresh.Count > 0)
            {
                foreach (var pending in _pending.Values)
                {
                    pending.ConsumedAt = null;
                    pending.ConsumedStamp = null;
                }
            }

            foreach (var key in _order.ToArray())
            {
                var pending = _pending[key];
                var value = Get(t.Values, key);

                if (Same(_toLocal(key, value), pending.Value))
                {
                    RemovePending(key);
                    _seen[key] = value;
                }
                else if (pending.SentAt == t.Now)
                {
                    continue;
                }
                else if (pending.ConsumedAt == null)
                {
                    if (!t.EditsQueued)
                    {
                        pending.ConsumedAt = t.Now;
                        pending.ConsumedStamp = t.Stamp;
                    }
                }
                else if (t.Stamp != pending.ConsumedStamp || t.Now - pending.ConsumedAt.Value > ConfirmMs)
                {
                    // GlassHub decided otherwise: its value goes on below.
                    RemovePending(key);
                    _seen.Remove(key);
                }
            }

            var changes = new Dictionary<string, object>();
            foreach (var key in _keys)
            {
                if (t.Values == null || !t.Values.TryGetValue(key, out var value) || value == null || _pending.ContainsKey(key))
                {
                    continue;
                }

                if (_seen.TryGetValue(key, out var seen) && Same(seen, value))
                {
                    _applied.TryAdd(key, Get(local, key));
                    continue;
                }

                _seen[key] = value;

                var mine = _toLocal(key, value);
                _applied[key] = mine;
                if (!Same(Get(local, key), mine))
                {
                    changes[key] = mine;
                }
            }

            Dictionary<string, object> edits = null;
            if (fresh.Count > 0)
            {
                edits = new Dictionary<string, object>();
                foreach (var key in _order)
                {
                    edits[key] = Round(_pending[key].Value);
                }

                foreach (var pair in fresh)
                {
                    edits[pair.Key] = Round(pair.Value);
                }
            }

            return (changes, edits);
        }

        private void SetPending(string key, Pending pending)
        {
            if (!_pending.ContainsKey(key))
            {
                _order.Add(key);
            }

            _pending[key] = pending;
        }

        private void RemovePending(string key)
        {
            _pending.Remove(key);
            _order.Remove(key);
        }

        private static object Get(IReadOnlyDictionary<string, object> values, string key)
        {
            return values != null && values.TryGetValue(key, out var value) ? value : null;
        }

        public static bool IsNumber(object value)
        {
            return value is int or long or double or float or decimal;
        }

        /// <summary>JavaScript's Math.round: halves go up.</summary>
        public static double RoundHalfUp(double value)
        {
            return Math.Floor(value + 0.5);
        }

        /// <summary>Numbers: the same whole number; anything else: equal.</summary>
        public static bool Same(object a, object b)
        {
            if (IsNumber(a) && IsNumber(b))
            {
                return RoundHalfUp(Convert.ToDouble(a)) == RoundHalfUp(Convert.ToDouble(b));
            }

            return Equals(a, b);
        }

        /// <summary>A number as a whole one, the way it goes to the agent.</summary>
        public static object Round(object value)
        {
            if (!IsNumber(value))
            {
                return value;
            }

            var rounded = RoundHalfUp(Convert.ToDouble(value));
            return rounded is >= int.MinValue and <= int.MaxValue ? (int)rounded : (long)rounded;
        }
    }

    /// <summary>resolved.json as read: there and ours; not there; not read (being replaced, held,
    /// cut short); or not in a format of ours (no apps entry, another version).</summary>
    internal enum HubFile
    {
        Ok,
        Missing,
        Error,
        Foreign
    }

    /// <summary>
    /// Whether GlassHub is there. Its values are a layer over the window's own settings, and once
    /// it is gone the layer comes off and the window looks as it does without it (C-040, C-041).
    /// Gone is not any hiccup, or the window would flicker:
    ///  - resolved.json missing, unreadable or not ours for longer than FileGraceMs. A single
    ///    failed read (the file is being replaced) resets nothing (C-053): the step is skipped;
    ///  - the agent not running (no Local\GlassHub.Single mutex) for longer than AgentGraceMs - a
    ///    restart or an update takes seconds; not running with its exe gone (uninstalled) at once;
    ///  - not knowing whether the agent runs (null) counts as running.
    /// GlassHub only comes with a good file and the agent running: one that is installed but not
    /// started does not show its values at every launch only to take them away a minute later.
    /// </summary>
    internal sealed class HubPresence
    {
        public const long FileGraceMs = 10_000;
        public const long AgentGraceMs = 90_000;

        private bool _present;
        private long? _badSince;
        private long? _agentLostSince;

        public bool IsPresent => _present;

        /// <param name="agent">The agent runs; null: not known.</param>
        /// <param name="installed">Its exe is there; null: not looked at (the agent runs).</param>
        public bool Step(long now, HubFile file, bool? agent, bool? installed)
        {
            if (file == HubFile.Ok)
            {
                _badSince = null;
            }
            else
            {
                _badSince ??= now;
            }

            if (agent == false)
            {
                _agentLostSince ??= now;
            }
            else
            {
                _agentLostSince = null;
            }

            if (!_present)
            {
                _present = file == HubFile.Ok && agent != false;
            }
            else
            {
                var fileGone = _badSince != null && now - _badSince.Value >= FileGraceMs;
                var agentGone = _agentLostSince != null && (installed == false || now - _agentLostSince.Value >= AgentGraceMs);
                if (fileGone || agentGone)
                {
                    _present = false;
                }
            }

            return _present;
        }
    }
}
