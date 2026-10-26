//
// Copyright (c) Fela Ameghino 2015-2026
//
// Distributed under the GNU General Public License v3.0. (See accompanying
// file LICENSE or copy at https://www.gnu.org/licenses/gpl-3.0.txt)
//

using System;
using System.Runtime.CompilerServices;
using Telegram.Common;
using Telegram.Navigation;
using Telegram.Services;
using Telegram.Services.Settings;
using Windows.UI.Xaml;

namespace Telegram.Controls.Media
{
    public sealed class GlassPowerChangedEventArgs : EventArgs
    {
        public GlassPowerChangedEventArgs(WindowContext window)
        {
            Window = window;
        }

        /// <summary>
        /// The window whose answer changed, or null when it may have changed for every window -
        /// power saving, a setting.
        /// </summary>
        public WindowContext Window { get; }
    }

    /// <summary>
    /// Whether the glass may spend the GPU on what is only decoration - the rim animations, the
    /// pointer effects, the glows, the window's live blur - in a given window, now. The user
    /// keeps the app open on a second screen while a game runs on the first: a window that is not
    /// the active one, or not visible at all, gets as little as the setting asks.
    ///
    /// Changed is raised on whichever thread the change came from - a window's own, or the main
    /// one for power saving and the settings - so a listener goes through its own dispatcher.
    /// </summary>
    public static class GlassPower
    {
        private sealed class State
        {
            public bool Active;
            public bool Visible = true;
        }

        private static readonly ConditionalWeakTable<WindowContext, State> _states = new();
        private static readonly object _lock = new();
        private static bool _policyHooked;

        public static event EventHandler<GlassPowerChangedEventArgs> Changed;

        /// <summary>
        /// The materials as power saving allows them: blur at all, or flat tints.
        /// </summary>
        public static bool AreMaterialsEnabled => PowerSavingPolicy.AreMaterialsEnabled;

        /// <summary>
        /// The rim animations and the pointer effects: off with power saving or the system's
        /// animations off, and in a hidden window; in a window in the background as the setting
        /// says.
        /// </summary>
        public static bool AreAnimationsAllowed(XamlRoot root)
        {
            if (!PowerSavingPolicy.AreSmoothTransitionsEnabled)
            {
                return false;
            }

            var state = GetState(root);
            if (state == null)
            {
                return true;
            }

            if (!state.Visible)
            {
                return false;
            }

            return state.Active || AppSettings.Appearance.InactiveEffects == GlassInactiveEffects.Always;
        }

        /// <summary>
        /// The economy setting in force: the window is in the background, or hidden, and the user
        /// asked for the glows and the window's live blur to go with it.
        /// </summary>
        public static bool IsEconomy(XamlRoot root)
        {
            if (AppSettings.Appearance.InactiveEffects != GlassInactiveEffects.Economy)
            {
                return false;
            }

            var state = GetState(root);
            return state != null && (!state.Active || !state.Visible);
        }

        /// <summary>
        /// The same for a window rather than one of its elements: the host's window backdrop.
        /// </summary>
        public static bool IsEconomy(WindowContext window)
        {
            if (window == null || AppSettings.Appearance.InactiveEffects != GlassInactiveEffects.Economy)
            {
                return false;
            }

            var state = GetState(window);
            return !state.Active || !state.Visible;
        }

        /// <summary>
        /// For the appearance page, after the setting changed.
        /// </summary>
        public static void RaiseSettingsChanged()
        {
            Changed?.Invoke(null, new GlassPowerChangedEventArgs(null));
        }

        private static State GetState(XamlRoot root)
        {
            var window = WindowContext.ForXamlRoot(root);
            return window != null ? GetState(window) : null;
        }

        private static State GetState(WindowContext window)
        {
            if (_states.TryGetValue(window, out var state))
            {
                return state;
            }

            lock (_lock)
            {
                if (_states.TryGetValue(window, out state))
                {
                    return state;
                }

                if (!_policyHooked)
                {
                    _policyHooked = true;
                    PowerSavingPolicy.Changed += OnPolicyChanged;
                }

                state = new State { Active = WindowContext.Active == window };
                _states.Add(window, state);

                window.Activated += OnActivated;
                window.VisibilityChanged += OnVisibilityChanged;

                return state;
            }
        }

        private static void OnActivated(object sender, WindowActivatedEventArgs e)
        {
            if (sender is WindowContext window && _states.TryGetValue(window, out var state) && state.Active != e.IsActive)
            {
                state.Active = e.IsActive;
                Changed?.Invoke(null, new GlassPowerChangedEventArgs(window));
            }
        }

        private static void OnVisibilityChanged(object sender, WindowVisibilityEventArgs e)
        {
            if (sender is WindowContext window && _states.TryGetValue(window, out var state) && state.Visible != e.IsVisible)
            {
                state.Visible = e.IsVisible;
                Changed?.Invoke(null, new GlassPowerChangedEventArgs(window));
            }
        }

        private static void OnPolicyChanged(object sender, EventArgs e)
        {
            Changed?.Invoke(null, new GlassPowerChangedEventArgs(null));
        }
    }
}
