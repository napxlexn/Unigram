//
// Copyright (c) Fela Ameghino 2015-2026
//
// Distributed under the GNU General Public License v3.0. (See accompanying
// file LICENSE or copy at https://www.gnu.org/licenses/gpl-3.0.txt)
//

using System;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace Telegram.Host
{
    /// <summary>
    /// Desktop acrylic that stays alive when the window is not the active one. The framework's own
    /// DesktopAcrylicBackdrop follows the window's activation and turns solid when it loses it;
    /// here the configuration claims input is active for good, so the glass behind the chats does
    /// not flick to a flat colour each time another window is clicked. With <c>clear</c> the tint
    /// and luminosity layers are off as well, which leaves only the blur of what is behind.
    /// </summary>
    internal sealed partial class GlassBackdrop : SystemBackdrop
    {
        private readonly bool _clear;

        private DesktopAcrylicController _controller;
        private SystemBackdropConfiguration _configuration;

        public GlassBackdrop(bool clear)
        {
            _clear = clear;
        }

        protected override void OnTargetConnected(ICompositionSupportsSystemBackdrop connectedTarget, XamlRoot xamlRoot)
        {
            base.OnTargetConnected(connectedTarget, xamlRoot);

            if (!DesktopAcrylicController.IsSupported())
            {
                return;
            }

            _configuration = new SystemBackdropConfiguration
            {
                IsInputActive = true,
                Theme = ThemeOf(xamlRoot)
            };

            _controller = new DesktopAcrylicController();

            if (_clear)
            {
                _controller.TintOpacity = 0;
                _controller.LuminosityOpacity = 0;
            }

            _controller.SetSystemBackdropConfiguration(_configuration);
            _controller.AddSystemBackdropTarget(connectedTarget);
        }

        protected override void OnTargetDisconnected(ICompositionSupportsSystemBackdrop disconnectedTarget)
        {
            if (_controller != null)
            {
                _controller.RemoveSystemBackdropTarget(disconnectedTarget);
                _controller.Dispose();
                _controller = null;
            }

            base.OnTargetDisconnected(disconnectedTarget);
        }

        // The default configuration follows activation, which is the one thing not wanted here:
        // only the theme and high contrast are taken from it.
        protected override void OnDefaultSystemBackdropConfigurationChanged(ICompositionSupportsSystemBackdrop target, XamlRoot xamlRoot)
        {
            if (_configuration != null)
            {
                _configuration.Theme = ThemeOf(xamlRoot);
            }
        }

        private static SystemBackdropTheme ThemeOf(XamlRoot root)
        {
            return root?.Content is FrameworkElement element
                ? element.ActualTheme switch
                {
                    ElementTheme.Dark => SystemBackdropTheme.Dark,
                    ElementTheme.Light => SystemBackdropTheme.Light,
                    _ => SystemBackdropTheme.Default
                }
                : SystemBackdropTheme.Default;
        }
    }

    /// <summary>
    /// The blur of what is behind the window and nothing over it - no noise, no luminosity layer,
    /// no tint, unlike any WinUI material; the tint is the presenter's layer (WindowBackdrop). The
    /// brush is the system compositor's host backdrop, the blur acrylic itself is built on.
    ///
    /// Not DWM's blur-behind accent, which the Win32 host used: on this host it never shows. With
    /// a clear brush here and the accent set the window stayed black under its clear content, and
    /// extending the frame into the client area did not change that either.
    ///
    /// Needs a system compositor, which needs a Windows.System dispatcher queue on the thread; the
    /// UI thread has only the Windows App SDK one, so a second is made for it once.
    /// </summary>
    internal sealed partial class BlurBackdrop : SystemBackdrop
    {
        [ThreadStatic]
        private static global::Windows.UI.Composition.Compositor _compositor;

        [ThreadStatic]
        private static IntPtr _queueController;

        protected override void OnTargetConnected(ICompositionSupportsSystemBackdrop connectedTarget, XamlRoot xamlRoot)
        {
            base.OnTargetConnected(connectedTarget, xamlRoot);

            var compositor = SystemCompositor();
            if (compositor != null)
            {
                connectedTarget.SystemBackdrop = compositor.CreateHostBackdropBrush();
            }
        }

        protected override void OnTargetDisconnected(ICompositionSupportsSystemBackdrop disconnectedTarget)
        {
            var brush = disconnectedTarget.SystemBackdrop;
            disconnectedTarget.SystemBackdrop = null;
            brush?.Dispose();

            base.OnTargetDisconnected(disconnectedTarget);
        }

        private static global::Windows.UI.Composition.Compositor SystemCompositor()
        {
            if (_compositor != null)
            {
                return _compositor;
            }

            if (_queueController == IntPtr.Zero)
            {
                var options = new DispatcherQueueOptions
                {
                    dwSize = System.Runtime.InteropServices.Marshal.SizeOf<DispatcherQueueOptions>(),
                    threadType = 2,   // DQTYPE_THREAD_CURRENT
                    apartmentType = 0 // DQTAT_COM_NONE
                };

                if (Win32.CreateDispatcherQueueController(options, out _queueController) < 0)
                {
                    Logger.Error("CreateDispatcherQueueController failed");
                    return null;
                }
            }

            try
            {
                _compositor = new global::Windows.UI.Composition.Compositor();
            }
            catch (Exception ex)
            {
                Logger.Error(ex);
            }

            return _compositor;
        }
    }
}
