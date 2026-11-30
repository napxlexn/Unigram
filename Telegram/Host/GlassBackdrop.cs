//
// Copyright (c) Fela Ameghino 2015-2026
//
// Distributed under the GNU General Public License v3.0. (See accompanying
// file LICENSE or copy at https://www.gnu.org/licenses/gpl-3.0.txt)
//

using System;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace Telegram.Host
{
    /// <summary>
    /// A window backdrop that carries the window's tint itself, so that nothing in the app's own
    /// tree has to: see <see cref="WindowBackdrop"/>.
    /// </summary>
    internal interface ITintedBackdrop
    {
        /// <summary>
        /// The window's tint, its alpha the user's background opacity.
        /// </summary>
        Windows.UI.Color Tint { set; }
    }

    /// <summary>
    /// Desktop acrylic that stays alive when the window is not the active one. The framework's own
    /// DesktopAcrylicBackdrop follows the window's activation and turns solid when it loses it;
    /// here the configuration claims input is active for good, so the glass behind the chats does
    /// not flick to a flat colour each time another window is clicked. The window's tint is the
    /// controller's own.
    /// </summary>
    internal sealed partial class GlassBackdrop : SystemBackdrop, ITintedBackdrop
    {
        private DesktopAcrylicController _controller;
        private SystemBackdropConfiguration _configuration;

        private Windows.UI.Color? _tint;

        public Windows.UI.Color Tint
        {
            set
            {
                _tint = value;
                ApplyTint();
            }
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
            ApplyTint();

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

        private void ApplyTint()
        {
            if (_controller != null && _tint is Windows.UI.Color tint)
            {
                _controller.TintColor = Windows.UI.Color.FromArgb(255, tint.R, tint.G, tint.B);
                _controller.TintOpacity = tint.A / 255f;
            }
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
    /// The blur of what is behind the window with the window's tint over it, and nothing else -
    /// no noise, no luminosity layer, unlike any WinUI material. The blur is the system
    /// compositor's host backdrop, the one acrylic itself is built on.
    ///
    /// The tint is drawn here rather than by the presenter: the glass in the app blurs what the
    /// app draws behind it, which is the presenter's background and never the system backdrop,
    /// and a tint drawn by the presenter went into every piece of glass a second time - glass
    /// over the empty window came out darker than the window around it, the opposite of glass.
    /// With the tint down here the glass finds nothing behind it there, and lets the blur and the
    /// tint through as they are.
    ///
    /// Not DWM's blur-behind accent, which the Win32 host used: on this host it never shows. With
    /// a clear brush here and the accent set the window stayed black under its clear content, and
    /// extending the frame into the client area did not change that either.
    ///
    /// Needs a system compositor, which needs a Windows.System dispatcher queue on the thread; the
    /// UI thread has only the Windows App SDK one, so a second is made for it once.
    /// </summary>
    internal sealed partial class BlurBackdrop : SystemBackdrop, ITintedBackdrop
    {
        [ThreadStatic]
        private static global::Windows.UI.Composition.Compositor _compositor;

        [ThreadStatic]
        private static global::Windows.UI.Composition.CompositionEffectFactory _factory;

        [ThreadStatic]
        private static IntPtr _queueController;

        private global::Windows.UI.Composition.CompositionEffectBrush _brush;
        private Windows.UI.Color _tint;

        public Windows.UI.Color Tint
        {
            set
            {
                _tint = value;
                _brush?.Properties.InsertColor("Tint.Color", value);
            }
        }

        protected override void OnTargetConnected(ICompositionSupportsSystemBackdrop connectedTarget, XamlRoot xamlRoot)
        {
            base.OnTargetConnected(connectedTarget, xamlRoot);

            var compositor = SystemCompositor();
            if (compositor == null)
            {
                return;
            }

            if (_factory == null)
            {
                var effect = new CompositeEffect { Mode = CanvasComposite.SourceOver };
                effect.Sources.Add(new global::Windows.UI.Composition.CompositionEffectSourceParameter("Backdrop"));
                effect.Sources.Add(new ColorSourceEffect { Name = "Tint", Color = default });

                _factory = compositor.CreateEffectFactory(effect, new[] { "Tint.Color" });
            }

            _brush = _factory.CreateBrush();
            _brush.SetSourceParameter("Backdrop", compositor.CreateHostBackdropBrush());
            _brush.Properties.InsertColor("Tint.Color", _tint);

            connectedTarget.SystemBackdrop = _brush;
        }

        protected override void OnTargetDisconnected(ICompositionSupportsSystemBackdrop disconnectedTarget)
        {
            var brush = disconnectedTarget.SystemBackdrop;
            disconnectedTarget.SystemBackdrop = null;
            brush?.Dispose();
            _brush = null;

            base.OnTargetDisconnected(disconnectedTarget);
        }

        internal static global::Windows.UI.Composition.Compositor SystemCompositor()
        {
            if (_compositor != null)
            {
                return _compositor;
            }

            // The system composition engine gives the thread a Windows.System queue of its own,
            // and then making another fails; the compositor just needs one to be there.
            try
            {
                _compositor = new global::Windows.UI.Composition.Compositor();
                return _compositor;
            }
            catch
            {
                // No queue yet: the in-process engine's thread has only the Windows App SDK one.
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

    /// <summary>
    /// A backdrop that draws nothing, for the system composition engine: the window's content is
    /// laid on a clear brush, so what DWM puts behind the window - the blur-behind accent, a
    /// system backdrop - shows through, as on the Win32 host.
    /// </summary>
    internal sealed partial class ClearBackdrop : SystemBackdrop
    {
        protected override void OnTargetConnected(ICompositionSupportsSystemBackdrop connectedTarget, XamlRoot xamlRoot)
        {
            base.OnTargetConnected(connectedTarget, xamlRoot);

            var compositor = BlurBackdrop.SystemCompositor();
            if (compositor != null)
            {
                connectedTarget.SystemBackdrop = compositor.CreateColorBrush(Windows.UI.Color.FromArgb(0, 0, 0, 0));
            }
        }

        protected override void OnTargetDisconnected(ICompositionSupportsSystemBackdrop disconnectedTarget)
        {
            var brush = disconnectedTarget.SystemBackdrop;
            disconnectedTarget.SystemBackdrop = null;
            brush?.Dispose();

            base.OnTargetDisconnected(disconnectedTarget);
        }
    }
}
