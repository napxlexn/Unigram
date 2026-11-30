//
// Copyright (c) Fela Ameghino 2015-2026
//
// Distributed under the GNU General Public License v3.0. (See accompanying
// file LICENSE or copy at https://www.gnu.org/licenses/gpl-3.0.txt)
//

using System;
using Microsoft.UI.Composition.SystemBackdrops;
using Telegram.Navigation;
using Telegram.Services;
using Telegram.Services.Settings;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace Telegram.Host
{
    /// <summary>
    /// The window's material on the WinUI host, as the Win32 host had it: none, acrylic or the
    /// blur of what is behind the window, and over it one tint whose alpha is the user's opacity -
    /// the pages above are clear (Theme.GetSurfaceOpacity), so this tint alone decides how dense
    /// the glass is. The blur and acrylic carry the tint themselves; Mica and none leave it to a
    /// layer on the presenter.
    ///
    /// WinUI 2's BackdropMaterial rules still decide when not to use a material: not supported,
    /// high contrast or transparency effects off give a solid colour - the system's background in
    /// high contrast, else Mica's own tints (#F3F3F3, #202020), so the window keeps its colour and
    /// loses only its depth.
    ///
    /// One per window. It holds the UISettings and ThemeSettings instances rather than fetching
    /// them per call: their events stop firing if the object is collected. High contrast comes
    /// from the window's ThemeSettings, not AccessibilitySettings: subscribing to the latter's
    /// HighContrastChanged needs a CoreWindow, and on this host it throws "Element not found" -
    /// which took the whole backdrop down with it and left the window on WinUI's own black.
    /// </summary>
    internal sealed class WindowBackdrop
    {
        private static readonly Color LightTint = Color.FromArgb(255, 243, 243, 243);
        private static readonly Color DarkTint = Color.FromArgb(255, 32, 32, 32);

        private readonly Window _window;
        private readonly IntPtr _hwnd;
        private readonly WindowPresenter _presenter;

        private readonly DispatcherQueue _queue;

        private readonly UISettings _settings = new();
        private readonly Microsoft.UI.System.ThemeSettings _theme;

        private WindowMaterial _material = WindowMaterial.None;
        private bool _active;

        // One brush for the life of the window, recoloured rather than replaced: the opacity slider
        // moves it on every step.
        private readonly SolidColorBrush _background = new();

        // Where the backdrop carries the tint: nothing to draw, but still hit-testable.
        private readonly SolidColorBrush _clear = new(Windows.UI.Color.FromArgb(0, 0, 0, 0));

        public WindowBackdrop(Window window, IntPtr hwnd, WindowPresenter presenter)
        {
            _window = window;
            _hwnd = hwnd;
            _presenter = presenter;
            _queue = presenter.DispatcherQueue;
            _theme = Microsoft.UI.System.ThemeSettings.CreateForWindowId(window.AppWindow.Id);

            _settings.AdvancedEffectsEnabledChanged += OnAdvancedEffectsEnabledChanged;
            _theme.Changed += OnThemeSettingsChanged;
            _presenter.ActualThemeChanged += OnActualThemeChanged;
            AppearanceSettings.MaterialChanged += OnMaterialChanged;
            AppearanceSettings.BackgroundOpacityChanged += OnMaterialChanged;
            GlassHub.WindowChanged += OnMaterialChanged;

            // GlassHub's values for the monitor this window is on (the first window is the main one,
            // which the app-wide values follow).
            GlassHub.Register(hwnd, _queue);

            Update();
        }

        public void Release()
        {
            _settings.AdvancedEffectsEnabledChanged -= OnAdvancedEffectsEnabledChanged;
            _theme.Changed -= OnThemeSettingsChanged;
            _presenter.ActualThemeChanged -= OnActualThemeChanged;
            AppearanceSettings.MaterialChanged -= OnMaterialChanged;
            AppearanceSettings.BackgroundOpacityChanged -= OnMaterialChanged;
            GlassHub.WindowChanged -= OnMaterialChanged;

            GlassHub.Unregister(_hwnd);
        }

        private void OnMaterialChanged(object sender, EventArgs args)
        {
            Post();
        }

        // These arrive on a system thread, so they are marshalled before touching XAML.
        private void OnAdvancedEffectsEnabledChanged(UISettings sender, object args)
        {
            Post();
        }

        private void OnThemeSettingsChanged(Microsoft.UI.System.ThemeSettings sender, object args)
        {
            Post();
        }

        private void OnActualThemeChanged(FrameworkElement sender, object args)
        {
            Update();
        }

        private void Post()
        {
            if (_queue == null || !_queue.TryEnqueue(Update))
            {
                Update();
            }
        }

        private void Update()
        {
            // Before the backdrop, and whether or not it is on: this colours the frame DWM still
            // draws. Left alone it follows the system theme, so an app forced to dark against a
            // light system would get a light frame.
            var dark = _presenter.ActualTheme == ElementTheme.Dark;
            Win32.SetDarkMode(_hwnd, dark);

            // GlassHub's values for this window's monitor where it has any, else the settings - with
            // GlassHub's layer on them, for the main window's monitor.
            var glass = GlassHub.For(_hwnd);

            var material = glass.Material ?? AppSettings.Appearance.WindowMaterial;
            if (!IsSupported(material) || _theme.HighContrast || !_settings.AdvancedEffectsEnabled)
            {
                material = WindowMaterial.None;
            }

            if (material != _material)
            {
                _active = Apply(material) && material != WindowMaterial.None;
                _material = _active ? material : WindowMaterial.None;
            }

            var color = Fallback(glass, dark);
            if (_active)
            {
                color.A = (byte)(255 * (glass.BackgroundOpacity ?? AppSettings.Appearance.BackgroundOpacity) / 100);
            }

            _background.Color = color;

            // GlassHub's corners and border, or the system's when it has none.
            Win32.SetCornerPreference(_hwnd, glass.CornerPreference ?? 0);
            Win32.SetBorderColor(_hwnd, glass.BorderColor ?? 0xFFFFFFFF);

            // The tint goes down into the backdrop where the backdrop takes it, so the app's own
            // glass, which blurs what the app draws behind it, does not take the tint in a second
            // time; see BlurBackdrop. The presenter draws it only over Mica and with no material.
            Brush background = _background;
            if (_active && _window.SystemBackdrop is ITintedBackdrop tinted)
            {
                tinted.Tint = color;
                background = _clear;
            }

            if (_presenter.Background != background)
            {
                _presenter.Background = background;
            }
        }

        private static bool IsSupported(WindowMaterial material) => material switch
        {
            WindowMaterial.Mica or WindowMaterial.MicaAlt => MicaController.IsSupported(),
            // The blur is what acrylic is made of, so it goes wherever acrylic does.
            WindowMaterial.Acrylic or WindowMaterial.BlurBehind => DesktopAcrylicController.IsSupported(),
            _ => false
        };

        private bool Apply(WindowMaterial material)
        {
            switch (material)
            {
                case WindowMaterial.Mica:
                    _window.SystemBackdrop = new MicaBackdrop { Kind = MicaKind.Base };
                    return true;
                case WindowMaterial.MicaAlt:
                    _window.SystemBackdrop = new MicaBackdrop { Kind = MicaKind.BaseAlt };
                    return true;
                case WindowMaterial.Acrylic:
                    _window.SystemBackdrop = new GlassBackdrop();
                    return true;
                case WindowMaterial.BlurBehind:
                    _window.SystemBackdrop = new BlurBackdrop();
                    return true;
                default:
                    _window.SystemBackdrop = null;
                    Win32.SetBackdrop(_hwnd, Win32.DWMSBT_NONE);
                    return true;
            }
        }

        /// <summary>
        /// High contrast wins over the theme: the system's background colour is the only one that
        /// respects the user's scheme. Otherwise Mica's own tint, so that turning the effect off
        /// does not change the window's colour, only its depth.
        /// </summary>
        private Color Fallback(WindowGlass glass, bool dark)
        {
            if (_theme.HighContrast)
            {
                return _settings.GetColorValue(UIColorType.Background);
            }

            return dark ? glass.TintDark ?? DarkTint : glass.TintLight ?? LightTint;
        }
    }
}
