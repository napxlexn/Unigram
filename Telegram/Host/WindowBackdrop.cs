//
// Copyright (c) Fela Ameghino 2015-2026
//
// Distributed under the GNU General Public License v3.0. (See accompanying
// file LICENSE or copy at https://www.gnu.org/licenses/gpl-3.0.txt)
//

using System;
using System.Collections.Generic;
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
    /// blur of what is behind the window, and over it one tint layer on the presenter whose alpha
    /// is the user's opacity - the pages above are clear (Theme.GetSurfaceOpacity), so this layer
    /// alone decides how dense the glass is.
    ///
    /// WinUI 2's BackdropMaterial rules still decide when not to use a material: not supported,
    /// high contrast or transparency effects off give a solid colour - the system's background in
    /// high contrast, else Mica's own tints (#F3F3F3, #202020), so the window keeps its colour and
    /// loses only its depth.
    ///
    /// One per window. It holds the UISettings and AccessibilitySettings instances rather than
    /// fetching them per call: their events stop firing if the object is collected.
    /// </summary>
    internal sealed class WindowBackdrop
    {
        private static readonly Color LightTint = Color.FromArgb(255, 243, 243, 243);
        private static readonly Color DarkTint = Color.FromArgb(255, 32, 32, 32);

        // The blur-behind tint, AABBGGRR: a near-black at ~11%, as on the Win32 host. The tint
        // layer on the presenter carries the real colour; this only keeps bright windows behind
        // from glaring.
        private const uint BlurTintDark = 0x1C121212;
        private const uint BlurTintLight = 0x1CF3F3F3;

        // Every live backdrop by its HWND, so that the window's message hook can ask for the blur
        // to be restarted after a drag or a DPI change.
        private static readonly Dictionary<IntPtr, WindowBackdrop> _windows = new();

        private readonly Window _window;
        private readonly IntPtr _hwnd;
        private readonly WindowPresenter _presenter;

        private readonly DispatcherQueue _queue;

        private readonly UISettings _settings = new();
        private readonly AccessibilitySettings _accessibility = new();

        private WindowMaterial _material = WindowMaterial.None;
        private bool _active;
        private bool _blurDark;

        // One brush for the life of the window, recoloured rather than replaced: the opacity slider
        // moves it on every step.
        private readonly SolidColorBrush _background = new();

        public WindowBackdrop(Window window, IntPtr hwnd, WindowPresenter presenter)
        {
            _window = window;
            _hwnd = hwnd;
            _presenter = presenter;
            _queue = presenter.DispatcherQueue;

            _settings.AdvancedEffectsEnabledChanged += OnAdvancedEffectsEnabledChanged;
            _accessibility.HighContrastChanged += OnHighContrastChanged;
            _presenter.ActualThemeChanged += OnActualThemeChanged;
            AppearanceSettings.MaterialChanged += OnMaterialChanged;
            AppearanceSettings.BackgroundOpacityChanged += OnMaterialChanged;
            GlassHub.WindowChanged += OnMaterialChanged;

            _windows[hwnd] = this;

            // GlassHub's values for the monitor this window is on (the first window is the main one,
            // which the app-wide values follow).
            GlassHub.Register(hwnd, _queue);

            Update();
        }

        public void Release()
        {
            _settings.AdvancedEffectsEnabledChanged -= OnAdvancedEffectsEnabledChanged;
            _accessibility.HighContrastChanged -= OnHighContrastChanged;
            _presenter.ActualThemeChanged -= OnActualThemeChanged;
            AppearanceSettings.MaterialChanged -= OnMaterialChanged;
            AppearanceSettings.BackgroundOpacityChanged -= OnMaterialChanged;
            GlassHub.WindowChanged -= OnMaterialChanged;

            _windows.Remove(_hwnd);

            GlassHub.Unregister(_hwnd);
        }

        /// <summary>
        /// DWM sometimes drops the blur-behind accent when the window is dragged across monitors
        /// or changes scale, leaving a flat tint. Turning it off and on again brings it back.
        /// </summary>
        public static void Refresh(IntPtr hwnd)
        {
            if (_windows.TryGetValue(hwnd, out var backdrop) && backdrop._active && backdrop._material == WindowMaterial.BlurBehind)
            {
                backdrop.ApplyBlur(true);
            }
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

        private void OnHighContrastChanged(AccessibilitySettings sender, object args)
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
            // draws and the blur's tint. Left alone it follows the system theme, so an app forced
            // to dark against a light system would get a light frame.
            var dark = _presenter.ActualTheme == ElementTheme.Dark;
            Win32.SetDarkMode(_hwnd, dark);

            // GlassHub's values for this window's monitor where it has any, else the settings - with
            // GlassHub's layer on them, for the main window's monitor.
            var glass = GlassHub.For(_hwnd);

            var material = glass.Material ?? AppSettings.Appearance.WindowMaterial;
            if (!IsSupported(material) || _accessibility.HighContrast || !_settings.AdvancedEffectsEnabled)
            {
                material = WindowMaterial.None;
            }

            // Blur-behind is also re-applied when the theme flips, since its tint follows it.
            if (material != _material || (material == WindowMaterial.BlurBehind && dark != _blurDark))
            {
                _active = Apply(material, dark) && material != WindowMaterial.None;
                _material = _active ? material : WindowMaterial.None;
                _blurDark = dark;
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

            if (_presenter.Background != _background)
            {
                _presenter.Background = _background;
            }
        }

        private static bool IsSupported(WindowMaterial material) => material switch
        {
            WindowMaterial.Mica or WindowMaterial.MicaAlt => MicaController.IsSupported(),
            WindowMaterial.Acrylic => DesktopAcrylicController.IsSupported(),
            // The accent policy is older than Mica and works on Windows 10 as well.
            WindowMaterial.BlurBehind => true,
            _ => false
        };

        private bool Apply(WindowMaterial material, bool dark)
        {
            // Off first, whatever comes next: the accent and a system backdrop draw on top of each
            // other if both are left set.
            if (material != WindowMaterial.BlurBehind)
            {
                ApplyBlur(false);
            }

            switch (material)
            {
                case WindowMaterial.Mica:
                    _window.SystemBackdrop = new MicaBackdrop { Kind = MicaKind.Base };
                    return true;
                case WindowMaterial.MicaAlt:
                    _window.SystemBackdrop = new MicaBackdrop { Kind = MicaKind.BaseAlt };
                    return true;
                case WindowMaterial.Acrylic:
                    _window.SystemBackdrop = new GlassBackdrop(clear: false);
                    return true;
                case WindowMaterial.BlurBehind:
                    // The content goes clear and DWM's accent blur shows through it, as on the
                    // Win32 host: no noise and no luminosity layer, unlike any WinUI material.
                    if (_window.SystemBackdrop is not ClearBackdrop)
                    {
                        _window.SystemBackdrop = new ClearBackdrop();
                    }

                    return ApplyBlur(true, dark);
                default:
                    _window.SystemBackdrop = null;
                    Win32.SetBackdrop(_hwnd, Win32.DWMSBT_NONE);
                    return true;
            }
        }

        private bool ApplyBlur(bool enabled, bool? dark = null)
        {
            if (!enabled)
            {
                return Win32.SetBlurBehind(_hwnd, false, 0);
            }

            var tint = (dark ?? _blurDark) ? BlurTintDark : BlurTintLight;
            return Win32.SetBlurBehind(_hwnd, true, tint);
        }

        /// <summary>
        /// High contrast wins over the theme: the system's background colour is the only one that
        /// respects the user's scheme. Otherwise Mica's own tint, so that turning the effect off
        /// does not change the window's colour, only its depth.
        /// </summary>
        private Color Fallback(WindowGlass glass, bool dark)
        {
            if (_accessibility.HighContrast)
            {
                return _settings.GetColorValue(UIColorType.Background);
            }

            return dark ? glass.TintDark ?? DarkTint : glass.TintLight ?? LightTint;
        }
    }
}
