//
// Copyright (c) Fela Ameghino 2015-2026
//
// Distributed under the GNU General Public License v3.0. (See accompanying
// file LICENSE or copy at https://www.gnu.org/licenses/gpl-3.0.txt)
//

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.UI.Composition.SystemBackdrops;
using Telegram.Navigation;
using Telegram.Services;
using Telegram.Services.Settings;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace Telegram.Host
{
    /// <summary>
    /// The window's material on the WinUI host, as the Win32 host had it: none, Mica, acrylic or
    /// the blur of what is behind the window, and over it one tint whose alpha is the user's
    /// opacity - the pages above are clear (Theme.GetSurfaceOpacity), so this tint alone decides
    /// how dense the glass is.
    ///
    /// Two ways, by the composition engine. On the system one - the fork's default, and what the
    /// Win32 host's island ran on - it is the Win32 host's way: DWM draws the material (the
    /// blur-behind accent, or the system backdrop attribute) and the tint is a layer on the
    /// presenter, which the glass in the app blurs together with the desktop under it, as it was
    /// made to. On the in-process engine DWM's material never shows and the glass in the app sees
    /// neither the desktop nor a scroll viewer's content, so the window takes WinUI's system
    /// backdrops, which carry the tint themselves (ITintedBackdrop) so that the glass does not
    /// take it in a second time.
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
    internal sealed unsafe partial class WindowBackdrop
    {
        private static readonly Color LightTint = Color.FromArgb(255, 243, 243, 243);
        private static readonly Color DarkTint = Color.FromArgb(255, 32, 32, 32);

        // The blur-behind tint, AABBGGRR: a near-black at ~11%, as on the Win32 host. The tint
        // layer on the presenter carries the real colour; this only keeps bright windows behind
        // from glaring.
        private const uint BlurTintDark = 0x1C121212;
        private const uint BlurTintLight = 0x1CF3F3F3;

        private const nuint SubclassId = 0x57424B44; // "WBKD"
        private const uint WM_DPICHANGED = 0x02E0;
        private const uint WM_EXITSIZEMOVE = 0x0232;
        private const uint WM_WINDOWPOSCHANGED = 0x0047;
        private const uint SWP_SHOWWINDOW = 0x0040;

        // Every live backdrop by its HWND, for the window procedure to find after a drag or a
        // change of scale.
        private static readonly Dictionary<IntPtr, WindowBackdrop> _windows = new();

        private readonly Window _window;
        private readonly IntPtr _hwnd;
        private readonly WindowPresenter _presenter;

        private readonly DispatcherQueue _queue;

        private readonly UISettings _settings = new();
        private readonly Microsoft.UI.System.ThemeSettings _theme;

        // Read once: the engine is chosen per process, before the first window.
        private readonly bool _system = Program.UsesSystemCompositor;

        private WindowMaterial _material = WindowMaterial.None;
        private bool _active;
        private bool _blurDark;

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

            if (_system)
            {
                _windows[hwnd] = this;
                SetWindowSubclass(hwnd, &WindowProc, SubclassId, 0);

                // Set before the window is first shown, the accent does not survive the showing.
                _presenter.Loaded += OnPresenterLoaded;
            }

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

            _presenter.Loaded -= OnPresenterLoaded;

            if (_windows.Remove(_hwnd))
            {
                RemoveWindowSubclass(_hwnd, &WindowProc, SubclassId);
            }

            GlassHub.Unregister(_hwnd);
        }

        // DWM sometimes drops the blur-behind accent when the window is dragged across monitors or
        // changes scale, leaving a flat tint, and one set before the window is shown does not
        // survive the showing. Turning it off and on again brings it back.
        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static IntPtr WindowProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam, nuint id, nuint data)
        {
            var result = DefSubclassProc(hwnd, msg, wParam, lParam);

            if (_windows.TryGetValue(hwnd, out var backdrop))
            {
                if (msg is WM_EXITSIZEMOVE or WM_DPICHANGED)
                {
                    backdrop.Refresh();
                }
                else if (msg == WM_WINDOWPOSCHANGED && (((WINDOWPOS*)lParam)->flags & SWP_SHOWWINDOW) != 0)
                {
                    backdrop.RefreshLater();
                }
            }

            return result;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WINDOWPOS
        {
            public IntPtr hwnd;
            public IntPtr hwndInsertAfter;
            public int x;
            public int y;
            public int cx;
            public int cy;
            public uint flags;
        }

        private void OnPresenterLoaded(object sender, RoutedEventArgs e)
        {
            _presenter.Loaded -= OnPresenterLoaded;
            RefreshLater();
        }

        // After whatever the showing still does on this pass.
        private void RefreshLater()
        {
            _queue?.TryEnqueue(DispatcherQueuePriority.Low, Refresh);
        }

        private void Refresh()
        {
            if (_active && _material == WindowMaterial.BlurBehind)
            {
                ApplyBlur(true);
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
            // draws, and the blur's tint. Left alone it follows the system theme, so an app forced
            // to dark against a light system would get a light frame.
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

            // Blur-behind is also applied again when the theme flips, since its tint follows it.
            if (material != _material || (_system && material == WindowMaterial.BlurBehind && dark != _blurDark))
            {
                _blurDark = dark;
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

            // On the in-process engine the tint goes down into the backdrop where the backdrop
            // takes it, so the app's glass does not take it in a second time; see BlurBackdrop.
            Brush background = _background;
            if (!_system && _active && _window.SystemBackdrop is ITintedBackdrop tinted)
            {
                tinted.Tint = color;
                background = _clear;
            }

            if (_presenter.Background != background)
            {
                _presenter.Background = background;
            }
        }

        private bool IsSupported(WindowMaterial material) => material switch
        {
            WindowMaterial.Mica or WindowMaterial.MicaAlt => _system ? Win32.IsBackdropTypeSupported(Win32.DWMSBT_MAINWINDOW) : MicaController.IsSupported(),
            WindowMaterial.Acrylic => _system ? Win32.IsBackdropTypeSupported(Win32.DWMSBT_TRANSIENTWINDOW) : DesktopAcrylicController.IsSupported(),
            // The accent policy is older than Mica and works on Windows 10 as well; the host
            // backdrop goes wherever acrylic does.
            WindowMaterial.BlurBehind => _system || DesktopAcrylicController.IsSupported(),
            _ => false
        };

        private bool Apply(WindowMaterial material)
        {
            return _system ? ApplySystem(material) : ApplyInProcess(material);
        }

        // The Win32 host's way: DWM draws the material behind a window whose content is clear.
        private bool ApplySystem(WindowMaterial material)
        {
            // Nothing drawn by the framework under the content, so that what DWM puts behind the
            // window shows through it.
            if (_window.SystemBackdrop is not ClearBackdrop)
            {
                _window.SystemBackdrop = new ClearBackdrop();
            }

            // Off first, whatever comes next: the accent and a system backdrop draw on top of each
            // other if both are left set.
            if (material != WindowMaterial.BlurBehind)
            {
                ApplyBlur(false);
            }

            switch (material)
            {
                case WindowMaterial.Mica:
                    return Win32.SetBackdrop(_hwnd, Win32.DWMSBT_MAINWINDOW);
                case WindowMaterial.MicaAlt:
                    return Win32.SetBackdrop(_hwnd, Win32.DWMSBT_TABBEDWINDOW);
                case WindowMaterial.Acrylic:
                    return Win32.SetBackdrop(_hwnd, Win32.DWMSBT_TRANSIENTWINDOW);
                case WindowMaterial.BlurBehind:
                    Win32.SetBackdrop(_hwnd, Win32.DWMSBT_NONE);
                    return ApplyBlur(true);
                default:
                    Win32.SetBackdrop(_hwnd, Win32.DWMSBT_NONE);
                    return true;
            }
        }

        private bool ApplyBlur(bool enabled)
        {
            return Win32.SetBlurBehind(_hwnd, enabled, _blurDark ? BlurTintDark : BlurTintLight);
        }

        // WinUI's way, where DWM's material does not show: the framework's system backdrops.
        private bool ApplyInProcess(WindowMaterial material)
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

        [LibraryImport("comctl32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool SetWindowSubclass(IntPtr hwnd, delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr, IntPtr, nuint, nuint, IntPtr> proc, nuint id, nuint data);

        [LibraryImport("comctl32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool RemoveWindowSubclass(IntPtr hwnd, delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr, IntPtr, nuint, nuint, IntPtr> proc, nuint id);

        [LibraryImport("comctl32.dll")]
        private static partial IntPtr DefSubclassProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
    }
}
