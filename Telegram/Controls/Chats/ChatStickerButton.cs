//
// Copyright (c) Fela Ameghino 2015-2026
//
// Distributed under the GNU General Public License v3.0. (See accompanying
// file LICENSE or copy at https://www.gnu.org/licenses/gpl-3.0.txt)
//

using Microsoft.UI.Xaml.Controls;
using System;
using System.Numerics;
using Telegram.Assets.Icons;
using Telegram.Common;
using Telegram.Controls.Drawers;
using Telegram.Controls.Media;
using Telegram.Navigation;
using Telegram.Services;
using Telegram.Services.Settings;
using Telegram.Views;
using Telegram.Views.Popups;
using Windows.Devices.Input;
using Windows.UI.Composition;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Hosting;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;

namespace Telegram.Controls.Chats
{
    public partial class ChatStickerButton : AnimatedGlyphToggleButton
    {
        private Border Icon;

        // This should be held in memory, or animation will stop
        private CompositionPropertySet _props;

        private IAnimatedVisual _previous;
        private IAnimatedVisualSource2 _source;

        // The icon at rest: the icon font's glyph, drawn as text is - edges on the pixel grid and
        // their contrast lifted - like the attach and voice glyphs beside it. The Lottie's shapes,
        // 1.5 px strokes drawn with plain coverage, stayed soft at 100% however they were placed.
        // So the Lottie plays only the morph from one icon to the next, and then fades into the
        // glyph: the glyphs are drawn a little differently from the Lottie's last frames, squarer
        // and heavier, and a cut from one to the other showed as a jump.
        private TextBlock _glyph;
        private Visual _glyphVisual;

        private static readonly TimeSpan GlyphFade = TimeSpan.FromMilliseconds(150);

        public ChatStickerButton()
        {
            DefaultStyleKey = typeof(ChatStickerButton);
            Source = AppSettings.Stickers.SelectedTab;

            Click += Stickers_Click;

            RegisterPropertyChangedCallback(ForegroundProperty, OnForegroundChanged);

            _animateOnToggle = false;
        }

        #region 

        private DispatcherTimer _stickersTimer;
        private Visual _stickersPanel;
        private Visual _stickersShadow;
        private StickersPanelMode _stickersMode = StickersPanelMode.Collapsed;

        private StickerPanel _controlledPanel;
        public StickerPanel ControlledPanel
        {
            get => _controlledPanel;
            set => SetControlledPanel(value);
        }

        public event EventHandler Redirect;

        public event EventHandler Opening;
        public event EventHandler Closing;

        private void SetControlledPanel(StickerPanel value)
        {
            if (_controlledPanel != null)
            {
                return;
            }

            _controlledPanel = value;

            _stickersPanel = ElementComposition.GetElementVisual(ControlledPanel.Presenter);
            _stickersShadow = ElementCompositionPreview.GetElementChildVisual(ControlledPanel.Shadow);

            _stickersTimer = new DispatcherTimer();
            _stickersTimer.Interval = TimeSpan.FromMilliseconds(300);
            _stickersTimer.Tick += (s, args) =>
            {
                _stickersTimer.Stop();

                try
                {
                    var popups = VisualTreeHelper.GetOpenPopupsForXamlRoot(XamlRoot);

                    foreach (var popup in popups)
                    {
                        if (popup.Child is FlyoutPresenter { Content: EmojiSkinFlyout } or MenuFlyoutPresenter or ZoomableMediaPopup)
                        {
                            return;
                        }
                    }

                    Collapse_Click(null, null);
                    Redirect?.Invoke(this, EventArgs.Empty);
                }
                catch
                {
                    // All the remote procedure calls must be wrapped in a try-catch block
                }
            };

            PointerEntered += Stickers_PointerEntered;
            PointerExited += Stickers_PointerExited;

            ControlledPanel.PointerEntered += Stickers_PointerEntered;
            ControlledPanel.PointerExited += Stickers_PointerExited;

            ControlledPanel.AllowFocusOnInteraction = true;
        }

        private void Stickers_PointerExited(object sender, PointerRoutedEventArgs e)
        {
            if (IsPointerOverEnabled(e.Pointer))
            {
                _stickersTimer.Start();
            }
            else if (_stickersTimer.IsEnabled)
            {
                _stickersTimer.Stop();
            }
        }

        private bool IsPointerOverEnabled(Pointer pointer)
        {
            return pointer?.PointerDeviceType == PointerDeviceType.Mouse && AppSettings.Stickers.IsPointerOverEnabled;
        }

        private bool IsPointerOverDisabled(Pointer pointer)
        {
            return pointer != null && (pointer.PointerDeviceType != PointerDeviceType.Mouse || !AppSettings.Stickers.IsPointerOverEnabled);
        }

        private void Stickers_PointerEntered(object sender, PointerRoutedEventArgs e)
        {
            if (_stickersTimer.IsEnabled)
            {
                _stickersTimer.Stop();
            }

            if (ControlledPanel.Visibility == Visibility.Visible || IsPointerOverDisabled(e?.Pointer))
            {
                return;
            }

            _stickersMode = StickersPanelMode.Overlay;
            IsChecked = false;
            AppSettings.IsSidebarOpen = false;

            //Focus(FocusState.Programmatic);
            Redirect?.Invoke(this, EventArgs.Empty);
            Opening?.Invoke(this, EventArgs.Empty);

            ControlledPanel.Visibility = Visibility.Visible;
            ControlledPanel.Activate();

            if (!PowerSavingPolicy.AreSmoothTransitionsEnabled)
            {
                _stickersPanel.Opacity = 1;
                _stickersPanel.Clip = _stickersPanel.Compositor.CreateInsetClip(0, 0, 0, 0);

                _stickersShadow.Opacity = 1;
                _stickersShadow.Clip = _stickersPanel.Compositor.CreateInsetClip(-48, -48, -48, -4);

                return;
            }

            _stickersPanel.Opacity = 0;
            _stickersPanel.Clip = _stickersPanel.Compositor.CreateInsetClip(48, 48, 0, 0);

            _stickersShadow.Opacity = 0;
            _stickersShadow.Clip = _stickersPanel.Compositor.CreateInsetClip(48, 48, -48, -4);

            var opacity = _stickersPanel.Compositor.CreateScalarKeyFrameAnimation();
            opacity.InsertKeyFrame(0, 0);
            opacity.InsertKeyFrame(1, 1);

            var clip = _stickersPanel.Compositor.CreateScalarKeyFrameAnimation();
            clip.InsertKeyFrame(0, 48);
            clip.InsertKeyFrame(1, 0);

            var clipShadow = _stickersPanel.Compositor.CreateScalarKeyFrameAnimation();
            clipShadow.InsertKeyFrame(0, 48);
            clipShadow.InsertKeyFrame(1, -48);

            _stickersPanel.StartAnimation("Opacity", opacity);
            _stickersPanel.Clip.StartAnimation("LeftInset", clip);
            _stickersPanel.Clip.StartAnimation("TopInset", clip);

            _stickersShadow.StartAnimation("Opacity", opacity);
            _stickersShadow.Clip.StartAnimation("LeftInset", clipShadow);
            _stickersShadow.Clip.StartAnimation("TopInset", clipShadow);
        }

        private void Collapse_Click(object sender, RoutedEventArgs e)
        {
            if (ControlledPanel.Visibility == Visibility.Collapsed || _stickersMode == StickersPanelMode.Collapsed)
            {
                return;
            }

            _stickersMode = StickersPanelMode.Collapsed;
            AppSettings.IsSidebarOpen = false;

            Closing?.Invoke(this, EventArgs.Empty);

            if (!PowerSavingPolicy.AreSmoothTransitionsEnabled)
            {
                _stickersPanel.Opacity = 0;
                _stickersPanel.Clip = _stickersPanel.Compositor.CreateInsetClip(48, 48, 0, 0);

                _stickersShadow.Opacity = 0;
                _stickersShadow.Clip = _stickersPanel.Compositor.CreateInsetClip(48, 48, -48, -4);

                ControlledPanel.Visibility = Visibility.Collapsed;
                ControlledPanel.Deactivate();

                return;
            }

            var batch = BootStrapper.Current.Compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            batch.Completed += (s, args) =>
            {
                ControlledPanel.Visibility = Visibility.Collapsed;
                ControlledPanel.Deactivate();
            };

            var opacity = BootStrapper.Current.Compositor.CreateScalarKeyFrameAnimation();
            opacity.InsertKeyFrame(0, 1);
            opacity.InsertKeyFrame(1, 0);

            var clip = BootStrapper.Current.Compositor.CreateScalarKeyFrameAnimation();
            clip.InsertKeyFrame(0, 0);
            clip.InsertKeyFrame(1, 48);

            var clipShadow = BootStrapper.Current.Compositor.CreateScalarKeyFrameAnimation();
            clipShadow.InsertKeyFrame(0, -48);
            clipShadow.InsertKeyFrame(1, 48);

            _stickersPanel.StartAnimation("Opacity", opacity);
            _stickersPanel.Clip.StartAnimation("LeftInset", clip);
            _stickersPanel.Clip.StartAnimation("TopInset", clip);

            _stickersShadow.StartAnimation("Opacity", opacity);
            _stickersShadow.Clip.StartAnimation("LeftInset", clip);
            _stickersShadow.Clip.StartAnimation("TopInset", clip);

            batch.End();

            IsChecked = false;
            Source = AppSettings.Stickers.SelectedTab;
        }

        private void Stickers_Click(object sender, RoutedEventArgs e)
        {
            if (ControlledPanel.Visibility == Visibility.Collapsed || _stickersMode == StickersPanelMode.Collapsed)
            {
                Stickers_PointerEntered(sender, null);
            }
            else
            {
                Collapse_Click(null, null);
            }
        }

        public StickersPanelMode Mode => _stickersMode;

        public void Show(StickersTab tab)
        {
            if (ControlledPanel.Visibility == Visibility.Collapsed || _stickersMode == StickersPanelMode.Collapsed)
            {
                AppSettings.Stickers.SelectedTab = tab;
                Stickers_PointerEntered(null, null);
            }
            else if (AppSettings.Stickers.SelectedTab != tab)
            {
                AppSettings.Stickers.SelectedTab = tab;
                ControlledPanel.Activate();
            }
            else
            {
                Collapse();
            }
        }

        public void Collapse()
        {
            if (_stickersMode == StickersPanelMode.Overlay)
            {
                Collapse_Click(null, null);
            }
        }

        #endregion

        private void OnForegroundChanged(DependencyObject sender, DependencyProperty dp)
        {
            if (_source != null && Foreground is SolidColorBrush foreground)
            {
                _source.SetColorProperty("Color_000000", foreground.Color);
            }
        }

        protected override void OnApplyTemplate()
        {
            base.OnApplyTemplate();

            Icon = GetTemplateChild(nameof(Icon)) as Border;

            if (IsRuntimeCompatible())
            {
                _glyph = GetTemplateChild("ContentPresenter1") as TextBlock;
                _glyphVisual = _glyph != null ? ElementComposition.GetElementVisual(_glyph) : null;
            }

            OnSourceChanged(Source, StickersTab.None);
            OnGlyphChanged(GlyphOf(Source));
        }

        private static string GlyphOf(StickersTab tab)
        {
            return tab switch
            {
                StickersTab.Emoji => Icons.Emoji24,
                StickersTab.Stickers => Icons.Sticker24,
                StickersTab.Animations => Icons.Gif24,
                _ => Icons.Sticker24
            };
        }

        // The morph has come to rest on the icon: the glyph takes over, faded in over the Lottie's
        // last frame, or at once when nothing was playing.
        private void ShowGlyph(StickersTab tab, bool fade)
        {
            _glyph.Text = GlyphOf(tab);

            var lottie = _previous;
            if (fade is false || lottie == null)
            {
                _glyphVisual.StopAnimation("Opacity");
                _glyphVisual.Opacity = 1;
                RemoveLottie();
                return;
            }

            var compositor = _glyphVisual.Compositor;

            var fadeIn = compositor.CreateScalarKeyFrameAnimation();
            fadeIn.InsertKeyFrame(0, 0);
            fadeIn.InsertKeyFrame(1, 1);
            fadeIn.Duration = GlyphFade;

            var fadeOut = compositor.CreateScalarKeyFrameAnimation();
            fadeOut.InsertKeyFrame(0, 1);
            fadeOut.InsertKeyFrame(1, 0);
            fadeOut.Duration = GlyphFade;

            var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            _glyphVisual.StartAnimation("Opacity", fadeIn);
            lottie.RootVisual.StartAnimation("Opacity", fadeOut);
            batch.End();

            batch.Completed += (s, args) =>
            {
                if (_previous == lottie)
                {
                    RemoveLottie();
                }
            };
        }

        private void RemoveLottie()
        {
            if (_previous == null)
            {
                return;
            }

            ElementCompositionPreview.SetElementChildVisual(Icon, null);
            _previous.Dispose();
            _previous = null;
            _source = null;
            _props = null;
        }

        protected override bool IsRuntimeCompatible()
        {
            return Windows.Foundation.Metadata.ApiInformation.IsApiContractPresent("Windows.Foundation.UniversalApiContract", 11);
        }

        #region Source

        public StickersTab Source
        {
            get { return (StickersTab)GetValue(SourceProperty); }
            set { SetValue(SourceProperty, value); }
        }

        public static readonly DependencyProperty SourceProperty =
            DependencyProperty.Register("Source", typeof(StickersTab), typeof(ChatStickerButton), new PropertyMetadata(StickersTab.None, OnSourceChanged));

        private static void OnSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((ChatStickerButton)d).OnSourceChanged((StickersTab)e.NewValue, (StickersTab)e.OldValue);
        }

        #endregion

        private void OnSourceChanged(StickersTab newValue, StickersTab oldValue)
        {
            if (newValue == oldValue || Icon == null)
            {
                return;
            }

            if (IsRuntimeCompatible())
            {
                var animate = oldValue != StickersTab.None;
                if (animate is false && _glyph != null)
                {
                    ShowGlyph(newValue, false);
                    return;
                }

                var previous = _previous;
                var visual = GetVisual(newValue, oldValue, animate, BootStrapper.Current.Compositor, out var source, out _props);

                _source = source;
                _previous = visual;

                if (visual == null && _glyph != null)
                {
                    _previous = previous;
                    ShowGlyph(newValue, false);
                    return;
                }

                if (Foreground is SolidColorBrush brush)
                {
                    source.SetColorProperty("Color_000000", brush.Color);
                }

                ElementCompositionPreview.SetElementChildVisual(Icon, visual?.RootVisual);
                previous?.Dispose();

                // The morph starts on the icon the glyph shows, and moves from its first frame.
                if (_glyphVisual != null)
                {
                    _glyphVisual.StopAnimation("Opacity");
                    _glyphVisual.Opacity = 0;
                }
            }
            else
            {
                OnGlyphChanged(GlyphOf(newValue));
            }
        }

        private IAnimatedVisual GetVisual(StickersTab newValue, StickersTab oldValue, bool animate, Compositor compositor, out IAnimatedVisualSource2 source, out CompositionPropertySet properties)
        {
            source = GetVisual(newValue, oldValue);

            if (source == null)
            {
                properties = null;
                return null;
            }

            var visual = source.TryCreateAnimatedVisual(compositor, out _);
            if (visual == null)
            {
                properties = null;
                return null;
            }

            properties = compositor.CreatePropertySet();
            properties.InsertScalar("Progress", animate ? 0.0F : 1.0F);

            var progressAnimation = compositor.CreateExpressionAnimation("_.Progress");
            progressAnimation.SetReferenceParameter("_", properties);
            visual.RootVisual.Properties.InsertScalar("Progress", animate ? 0.0F : 1.0F);
            visual.RootVisual.Properties.StartAnimation("Progress", progressAnimation);

            visual.RootVisual.Scale = new Vector3(0.1f, 0.1f, 0);
            visual.RootVisual.Offset = new Vector3(PixelShift(), PixelShift(), 0);

            if (animate)
            {
                var linearEasing = compositor.CreateLinearEasingFunction();
                var animation = compositor.CreateScalarKeyFrameAnimation();
                animation.Duration = visual.Duration;
                animation.InsertKeyFrame(1, 1, linearEasing);

                var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
                properties.StartAnimation("Progress", animation);
                batch.End();

                // Unless another change took over meanwhile.
                batch.Completed += (s, args) =>
                {
                    if (_previous == visual && _glyph != null)
                    {
                        ShowGlyph(newValue, true);
                    }
                };
            }

            return visual;
        }

        // The morph's lines are 1.5 px strokes centred on pixel centres, which lays every straight
        // line as a full pixel between two quarter-strength ones: a soft line that reads as a
        // low-resolution icon. Moved by a quarter of a pixel, each line's edge falls on a pixel
        // boundary instead - one hard edge and a half-strength shoulder, as text is drawn - and
        // its last frame lands where the glyph's lines are. At 200% it takes half a pixel; at
        // scales that are not whole numbers the lines fall on the grid differently each, and are
        // left.
        private float PixelShift()
        {
            var scale = XamlRoot?.RasterizationScale ?? 1;
            if (scale != Math.Round(scale))
            {
                return 0;
            }

            return (float)(0.25 * scale % 1 / scale);
        }

        private IAnimatedVisualSource2 GetVisual(StickersTab newValue, StickersTab oldValue)
        {
            return newValue switch
            {
                StickersTab.Emoji => oldValue switch
                {
                    StickersTab.Stickers => new StickerToEmoji(),
                    StickersTab.Animations => new GifToEmoji(),
                    _ => new GifToEmoji()
                },
                StickersTab.Stickers => oldValue switch
                {
                    StickersTab.Emoji => new EmojiToSticker(),
                    StickersTab.Animations => new GifToSticker(),
                    _ => new GifToSticker()
                },
                StickersTab.Animations => oldValue switch
                {
                    StickersTab.Emoji => new EmojiToGif(),
                    StickersTab.Stickers => new StickerToGif(),
                    _ => new StickerToGif()
                },
                _ => new EmojiToSticker()
            };
        }

        protected override void OnToggle()
        {
            //base.OnToggle();
        }
    }
}
