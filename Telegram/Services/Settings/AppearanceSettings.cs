//
// Copyright (c) Fela Ameghino 2015-2026
//
// Distributed under the GNU General Public License v3.0. (See accompanying
// file LICENSE or copy at https://www.gnu.org/licenses/gpl-3.0.txt)
//

using System;
using System.Collections.Generic;
using System.Text;
using Telegram.Common;
using Telegram.Navigation;
using Telegram.Td.Api;
using Telegram.ViewModels.Settings;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace Telegram.Services.Settings
{
    public enum TelegramTheme
    {
        Light = 1 << 1,
        Dark = 1 << 2
    }

    public enum TelegramThemeType
    {
        Classic = 0,
        Day = 1,
        Night = 2,
        Tinted = 3,
        Custom = 4
    }

    public enum NightMode
    {
        Disabled,
        Scheduled,
        Automatic,
        System
    }

    /// <summary>
    /// What the window draws behind its content. Only the Win32 host can ask DWM for anything
    /// but Mica; the UWP host treats every value other than None as Mica.
    /// </summary>
    public enum WindowMaterial
    {
        None,
        Mica,
        MicaAlt,
        Acrylic,
        BlurBehind
    }

    /// <summary>
    /// One list of glass for every part of the window that can wear it - the side pane, the
    /// headers, the channel footer, bubbles, reactions and service pills - so that a name means
    /// the same everywhere. Glass.Resolve says what each is made of; an element that cannot show
    /// part of it (a pane has no rim, a pill no scanlines) shows the rest. Stored as numbers, so
    /// new ones go last.
    /// </summary>
    public enum GlassKind
    {
        Original,
        Clear,
        Frosted,
        Liquid,
        Dark,
        Light,
        Smoke,
        Ice,
        Glow,
        Terminal,
        Amber,
        Neon,
        Aurora,
        Solid,
        Pearl,
        Candle
    }

    /// <summary>
    /// The light along the edge of the glass, for every element that has one.
    /// </summary>
    public enum RimStyle
    {
        None,
        Thin,
        Soft,
        TopLight,
        Double,
        Glowing,
        Bold,
        Iridescent
    }

    /// <summary>
    /// Where the rim takes its colour from.
    /// </summary>
    public enum RimColorMode
    {
        // The glass kind's own, or white light.
        Auto,
        Accent,
        // The colour of what it rims - the bubble, the header - brightened.
        Element,
        Custom
    }

    /// <summary>
    /// How the light falls along the rim.
    /// </summary>
    public enum RimLight
    {
        // As the rim style draws it: brighter at the top for most.
        Style,
        Even,
        TopDown,
        BottomUp,
        Diagonal
    }

    public enum RimAnimation
    {
        None,
        // Breathes, brighter and dimmer.
        Pulse,
        // A glint runs along it.
        Shimmer,
        // Two beats, then a rest.
        Heartbeat,
        // Unsteady, as a flame.
        Flicker,
        // A light circles the edge.
        Rotate,
        // The colours of the rainbow flow along it.
        Rainbow
    }

    /// <summary>
    /// How the message composer is drawn under glass.
    /// </summary>
    public enum InputStyle
    {
        Original,
        // Glass in the composer's own rounded shape, the messages going on under it and cut to
        // its outline, as under the capsule header.
        Capsule,
        // A band of glass the whole width, the composer clear on it.
        Bar,
        // Glass rising from the bottom and fading out above the composer, as the fading header
        // does downwards.
        Fading
    }

    /// <summary>
    /// How the rim's edges are smoothed - experiments, to be compared side by side.
    /// </summary>
    public enum RimSmoothing
    {
        // The shape as Composition antialiases it.
        Standard,
        // Thickness and inset on whole device pixels.
        PixelSnap,
        // The crisp line over a blurred copy of itself.
        Blend,
        // A blur of under a pixel.
        Soft,
        // A wider, faint line under each one.
        Halo,
        // Drawn by Direct2D, each pixel lit by how much of it the line covers.
        Precise
    }

    /// <summary>
    /// What the glass does under the mouse.
    /// </summary>
    public enum RimHover
    {
        None,
        // The rim lights up around the pointer.
        Spotlight,
        // The rim glows while the pointer is over the element.
        Glow,
        // A soft highlight on the glass follows the pointer.
        Sheen,
        All
    }

    /// <summary>
    /// The chat's own header - the title bar over the messages together with the pinned message,
    /// the translate bar and the rest under it, as one element. The glass ones let the messages
    /// scroll beneath and blur them.
    /// </summary>
    public enum ChatHeaderStyle
    {
        Original,
        Glass,
        FadingGlass,
        Capsule
    }

    /// <summary>
    /// The hairlines between parts of the interface. Dark and light are told apart by the
    /// line's own colour, whatever the theme.
    /// </summary>
    public enum SeparatorMode
    {
        Original,
        HideAll,
        HideDark,
        DarkToLight
    }

    /// <summary>
    /// The shape of the header over a page; what it is made of is a GlassKind of its own.
    /// </summary>
    public enum HeaderStyle
    {
        Original,
        Glass,
        Capsule
    }

    public enum MessageTextStyle
    {
        Theme,
        Brighter,
        Softer
    }

    /// <summary>
    /// What the glass does while its window is not the active one - next to a game, mostly.
    /// </summary>
    public enum GlassInactiveEffects
    {
        // Everything keeps going.
        Always,
        // The rim animations and the pointer effects stop until the window is active again.
        PauseAnimations,
        // As above, and the glows and the window's live blur are dropped too.
        Economy
    }

    /// <summary>
    /// The colour of what lies on the glass: the theme's, or light or dark as the glass itself is,
    /// so that dark glass on the light theme does not carry black text.
    /// </summary>
    public enum GlassTextMode
    {
        Auto,
        Theme
    }

    /// <summary>
    /// The date and service pills: dark as Telegram has them whatever the theme, or the glass's.
    /// </summary>
    public enum ServicePillStyle
    {
        Dark,
        Glass
    }

    /// <summary>
    /// The rim of light glass on the light theme: the white edge of the glass, or a faint dark
    /// line that keeps a floating capsule's outline on a white page.
    /// </summary>
    public enum LightThemeRim
    {
        Light,
        DarkOutline
    }

    /// <summary>
    /// The text on the retro terminals: white with a halo of the phosphor's colour, or in the
    /// phosphor's colour itself, as a monochrome screen.
    /// </summary>
    public enum TerminalText
    {
        WhiteGlow,
        Phosphor
    }

    public enum AccentShade
    {
        Default,
        Light1,
        Light2,
        Light3,
        Dark1,
        Dark2,
        Dark3
    }

    public readonly struct Acrylic
    {
        public static Acrylic<Color> Color(Color tint, Color fallback, double opacity, double? luminosity = null)
        {
            return new Acrylic<Color>(tint, fallback, opacity, luminosity);
        }

        public static Acrylic<AccentShade> Shade(AccentShade tint, AccentShade fallback, double opacity, double? luminosity = null)
        {
            return new Acrylic<AccentShade>(tint, fallback, opacity, luminosity);
        }
    }

    public readonly struct Acrylic<T> where T : struct
    {
        public T TintColor { get; }

        public T FallbackColor { get; }

        public double TintOpacity { get; }

        public double? TintLuminosityOpacity { get; }

        public Acrylic(T tint, T fallback, double opacity, double? tonality = null)
        {
            TintColor = tint;
            FallbackColor = fallback;
            TintOpacity = opacity;
            TintLuminosityOpacity = tonality;
        }
    }

    public partial class InstalledEmojiSet
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public int Version { get; set; }
    }

    /// <summary>
    /// What can be rounded, in a few categories, each with the elements in it for those who want
    /// to go further. Ids are what the settings are stored under.
    /// </summary>
    public static class RadiusTree
    {
        public const int Maximum = 28;

        public const string Master = "Master";

        public const string Headers = "Headers";
        public const string ChatHeader = "ChatHeader";
        public const string PageHeaders = "PageHeaders";
        public const string ContentFrame = "ContentFrame";

        public const string Cards = "Cards";
        public const string SettingsItems = "SettingsItems";
        public const string Preview = "Preview";

        public const string Controls = "Controls";
        public const string Fields = "Fields";
        public const string GlyphButtons = "GlyphButtons";
        public const string Composer = "Composer";
        public const string ListItems = "ListItems";

        public const string Overlays = "Overlays";

        public const string ChatCapsules = "ChatCapsules";
        public const string Reactions = "Reactions";
        public const string Service = "Service";
        public const string MediaButtons = "MediaButtons";

        public static readonly (string Id, string Label, (string Id, string Label)[] Children)[] Categories =
        {
            (Headers, "Шапки й панелі", new[] { (ChatHeader, "Шапка чату"), (PageHeaders, "Шапки сторінок"), (ContentFrame, "Рамка вмісту вікна") }),
            (Cards, "Пункти налаштувань і картки", new[] { (SettingsItems, "Пункти налаштувань"), (Preview, "Попередній перегляд") }),
            (Controls, "Кнопки й поля вводу", new[] { (Fields, "Кнопки, поля й списки"), (GlyphButtons, "Кнопки-значки"), (Composer, "Поле вводу повідомлення"), (ListItems, "Пункти списків: чати, папки, таблиці") }),
            (Overlays, "Меню й спливаючі вікна", System.Array.Empty<(string, string)>()),
            (ChatCapsules, "Капсули в чаті", new[] { (Reactions, "Реакції"), (Service, "Дати й сервісні повідомлення"), (MediaButtons, "Кнопки на фото й відео") }),
        };

        public static string ParentOf(string id)
        {
            if (id == Master)
            {
                return null;
            }

            foreach (var category in Categories)
            {
                if (category.Id == id)
                {
                    return Master;
                }

                foreach (var child in category.Children)
                {
                    if (child.Id == id)
                    {
                        return category.Id;
                    }
                }
            }

            return Master;
        }

        public static System.Collections.Generic.IEnumerable<string> All()
        {
            yield return Master;

            foreach (var category in Categories)
            {
                yield return category.Id;

                foreach (var child in category.Children)
                {
                    yield return child.Id;
                }
            }
        }
    }

    /// <summary>
    /// Every setting of a rim, as one: the one the elements share, or - prefixed - the bubbles'
    /// own, where a setting never changed falls back to the shared one.
    /// </summary>
    public sealed class RimProfile
    {
        private readonly AppearanceSettings _owner;
        private readonly string _prefix;
        private readonly System.Collections.Generic.Dictionary<string, int> _cache = new();

        public RimProfile(AppearanceSettings owner, string prefix)
        {
            _owner = owner;
            _prefix = prefix;
        }

        private bool IsShared => _prefix == null;

        private int Get(string key, int fallback)
        {
            if (_cache.TryGetValue(key, out var value))
            {
                return value;
            }

            value = _owner.GetValueOrDefault(_prefix + key, int.MinValue);
            if (value == int.MinValue)
            {
                return fallback;
            }

            _cache[key] = value;
            return value;
        }

        private void Set(string key, int value)
        {
            _cache[key] = value;
            _owner.AddOrUpdateValue(_prefix + key, value);
        }

        /// <summary>
        /// Gives the bubbles' rim each setting it does not have yet, as the shared rim has it now.
        /// Called when the bubbles get a rim of their own: from then on the two are apart, where
        /// otherwise everything never set on the bubbles would go on following the shared rim.
        /// </summary>
        public void Snapshot()
        {
            if (IsShared)
            {
                return;
            }

            var color = _owner.RimCustomColor;

            Keep("RimStyle", (int)_owner.RimStyle);
            Keep("RimIntensity", _owner.RimIntensity);
            Keep("RimColorMode", (int)_owner.RimColorMode);
            Keep("RimCustomColor", unchecked((int)((uint)color.A << 24 | (uint)color.R << 16 | (uint)color.G << 8 | color.B)));
            Keep("RimLight", (int)_owner.RimLight);
            Keep("RimAnimation", (int)_owner.RimAnimation);
            Keep("RimAnimationIntensity", _owner.RimAnimationIntensity);
            Keep("RimWidth", _owner.RimWidth);
            Keep("RimSmoothing", (int)_owner.RimSmoothing);
            Keep("RimHover", (int)_owner.RimHover);
            Keep("RimHoverIntensity", _owner.RimHoverIntensity);
        }

        private void Keep(string key, int value)
        {
            if (Get(key, int.MinValue) == int.MinValue)
            {
                Set(key, value);
            }
        }

        public RimStyle Style
        {
            get => IsShared ? _owner.RimStyle : (RimStyle)Get("RimStyle", (int)_owner.RimStyle);
            set { if (IsShared) _owner.RimStyle = value; else Set("RimStyle", (int)value); }
        }

        public int Intensity
        {
            get => IsShared ? _owner.RimIntensity : Math.Clamp(Get("RimIntensity", _owner.RimIntensity), 0, 200);
            set { if (IsShared) _owner.RimIntensity = value; else Set("RimIntensity", Math.Clamp(value, 0, 200)); }
        }

        public RimColorMode ColorMode
        {
            get => IsShared ? _owner.RimColorMode : (RimColorMode)Get("RimColorMode", (int)_owner.RimColorMode);
            set { if (IsShared) _owner.RimColorMode = value; else Set("RimColorMode", (int)value); }
        }

        public Windows.UI.Color CustomColor
        {
            get
            {
                if (IsShared)
                {
                    return _owner.RimCustomColor;
                }

                var shared = _owner.RimCustomColor;
                var value = unchecked((uint)Get("RimCustomColor", unchecked((int)((uint)shared.A << 24 | (uint)shared.R << 16 | (uint)shared.G << 8 | shared.B))));
                return Windows.UI.Color.FromArgb((byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value);
            }
            set
            {
                if (IsShared)
                {
                    _owner.RimCustomColor = value;
                }
                else
                {
                    Set("RimCustomColor", unchecked((int)((uint)value.A << 24 | (uint)value.R << 16 | (uint)value.G << 8 | value.B)));
                }
            }
        }

        public RimLight Light
        {
            get => IsShared ? _owner.RimLight : (RimLight)Get("RimLight", (int)_owner.RimLight);
            set { if (IsShared) _owner.RimLight = value; else Set("RimLight", (int)value); }
        }

        public RimAnimation Animation
        {
            get => IsShared ? _owner.RimAnimation : (RimAnimation)Get("RimAnimation", (int)_owner.RimAnimation);
            set { if (IsShared) _owner.RimAnimation = value; else Set("RimAnimation", (int)value); }
        }

        public int AnimationIntensity
        {
            get => IsShared ? _owner.RimAnimationIntensity : Math.Clamp(Get("RimAnimationIntensity", _owner.RimAnimationIntensity), 0, 100);
            set { if (IsShared) _owner.RimAnimationIntensity = value; else Set("RimAnimationIntensity", Math.Clamp(value, 0, 100)); }
        }

        public int Width
        {
            get => IsShared ? _owner.RimWidth : Math.Clamp(Get("RimWidth", _owner.RimWidth), 50, 400);
            set { if (IsShared) _owner.RimWidth = value; else Set("RimWidth", Math.Clamp(value, 50, 400)); }
        }

        public RimSmoothing Smoothing
        {
            get => IsShared ? _owner.RimSmoothing : (RimSmoothing)Get("RimSmoothing", (int)_owner.RimSmoothing);
            set { if (IsShared) _owner.RimSmoothing = value; else Set("RimSmoothing", (int)value); }
        }

        public RimHover Hover
        {
            get => IsShared ? _owner.RimHover : (RimHover)Get("RimHover", (int)_owner.RimHover);
            set { if (IsShared) _owner.RimHover = value; else Set("RimHover", (int)value); }
        }

        public int HoverIntensity
        {
            get => IsShared ? _owner.RimHoverIntensity : Math.Clamp(Get("RimHoverIntensity", _owner.RimHoverIntensity), 0, 100);
            set { if (IsShared) _owner.RimHoverIntensity = value; else Set("RimHoverIntensity", Math.Clamp(value, 0, 100)); }
        }
    }

    public partial class AppearanceSettings : SettingsServiceBase
    {
        public AppearanceSettings()
            : base("Theme")
        {
            Migrate();
            MigrateRadii();
        }

        private string _emojiSet;
        public string EmojiSet
        {
            get => _emojiSet ??= GetValueOrDefault(_container, "EmojiSetId", "apple");
            set => AddOrUpdateValue(ref _emojiSet, _container, "EmojiSetId", value);
        }

        // Taken by every public method of the appearance model. UpdateDefaultBackground is called
        // on each account's TDLib thread while windows read and write the same state on theirs.
        // Always before a store's own lock, never inside one. What the methods hand out is never
        // changed in place - worn and stored settings are replaced - so it stays safe to read after.
        private readonly object _themeLock = new();

        private ThemeStore _presets;
        private ThemeVariantStore _variants;
        private ThemeStore _themeFiles;

        // A preset is not customizable: its colours are the server's or the house's, so all this
        // keeps is the background it was last worn with.
        private ThemeStore Presets
        {
            get
            {
                lock (_themeLock)
                {
                    return _presets ??= new ThemeStore(_container.GetContainer("Presets"));
                }
            }
        }

        /// <summary>
        /// The themes page's variants, keyed on the built-in and an id. Entirely the user's.
        /// </summary>
        public ThemeVariantStore Variants
        {
            get
            {
                lock (_themeLock)
                {
                    return _variants ??= new ThemeVariantStore(_container.GetContainer("Variants"));
                }
            }
        }

        // The background of each installed theme file; its colours are in the file.
        private ThemeStore ThemeFiles
        {
            get
            {
                lock (_themeLock)
                {
                    return _themeFiles ??= new ThemeStore(_container.GetContainer("ThemeFiles"));
                }
            }
        }

        private TelegramTheme? _requestedTheme;
        public TelegramTheme RequestedTheme
        {
            get => _requestedTheme ??= (TelegramTheme)GetValueOrDefault(_container, "Theme", (int)GetSystemTheme());
            set => AddOrUpdateValue(_container, "Theme", (int)(_requestedTheme = value));
        }

        private NightMode? _nightMode;
        public NightMode NightMode
        {
            get => _nightMode ??= (NightMode)GetValueOrDefault(_container, "NightMode", (int)NightMode.Disabled);
            set => AddOrUpdateValue(_container, "NightMode", (int)(_nightMode = value));
        }

        private bool? _forceNightMode;
        public bool ForceNightMode
        {
            get => _forceNightMode ??= GetValueOrDefault(_container, "ForceNightMode", false);
            set => AddOrUpdateValue(ref _forceNightMode, _container, "ForceNightMode", value);
        }

        private bool? _isLocationBased;
        public bool IsLocationBased
        {
            get => _isLocationBased ??= GetValueOrDefault(_container, "IsLocationBased", false);
            set => AddOrUpdateValue(_container, "IsLocationBased", _isLocationBased = value);
        }

        private TimeSpan? _from;
        public TimeSpan From
        {
            get
            {
                if (_from == null)
                {
                    var value = GetValueOrDefault("From", 22 * 60 + 0);
                    var currentHour = value / 60;

                    _from = new TimeSpan(currentHour, value - currentHour * 60, 0);
                }

                return _from ?? new TimeSpan(22, 0, 0);
            }
            set
            {
                _from = value;
                AddOrUpdateValue("From", value.Hours * 60 + value.Minutes);
            }
        }

        private TimeSpan? _to;
        public TimeSpan To
        {
            get
            {
                if (_to == null)
                {
                    var value = GetValueOrDefault("To", 9 * 60 + 0);
                    var currentHour = value / 60;

                    _to = new TimeSpan(currentHour, value - currentHour * 60, 0);
                }

                return _to ?? new TimeSpan(9, 0, 0);
            }
            set
            {
                _to = value;
                AddOrUpdateValue("To", value.Hours * 60 + value.Minutes);
            }
        }

        private Location _location;
        public Location Location
        {
            get => _location ??= new Location { Latitude = GetValueOrDefault("Latitude", 0d), Longitude = GetValueOrDefault("Longitude", 0d) };
            set
            {
                _location = value;
                AddOrUpdateValue("Latitude", value.Latitude);
                AddOrUpdateValue("Longitude", value.Longitude);
            }
        }

        private string _town;
        public string Town
        {
            get => _town ??= GetValueOrDefault("Town", string.Empty);
            set => AddOrUpdateValue("Town", _town = value);
        }

        // RequestedTheme defaults to whatever the system is set to, so this has to stay on the
        // settings rather than move to NightModeService: the service reads the settings, and a
        // dependency the other way would recurse through both singletons' constructors.
        public TelegramTheme GetSystemTheme()
        {
            var app = BootStrapper.Current as App;
            var current = app.UISettings.GetColorValue(UIColorType.Background);

            return current == Colors.Black ? TelegramTheme.Dark : TelegramTheme.Light;
        }

        private static bool? _useDefaultScaling;
        public bool UseDefaultScaling
        {
            get => _useDefaultScaling ??= GetValueOrDefault("UseDefaultScaling", true);
            set => AddOrUpdateValue(ref _useDefaultScaling, "UseDefaultScaling", value);
        }

        private static int? _scaling;
        public int Scaling
        {
            get => _scaling ??= GetValueOrDefault("Scaling", 0);
            set => AddOrUpdateValue(ref _scaling, "Scaling", value);
        }

        private static int? _messageFontSize;
        public int MessageFontSize
        {
            get => _messageFontSize ??= (int)GetValueOrDefault("MessageFontSize", 14d);
            set => AddOrUpdateValue("MessageFontSize", (double)(_messageFontSize = value));
        }

        public int CaptionFontSize => MessageFontSize - 2;

        private static int? _bubbleRadius;
        public int BubbleRadius
        {
            get => _bubbleRadius ??= GetValueOrDefault("BubbleRadius", 15);
            set => AddOrUpdateValue(ref _bubbleRadius, "BubbleRadius", value);
        }

        public int CornerRadius => BubbleRadius > 0 ? BubbleRadius < 15 ? BubbleRadius : 24 : 0;

        /// <summary>
        /// Raised when <see cref="WindowMaterial"/> changes, so that every open window can swap
        /// its backdrop without a restart. Kept apart from the wallpaper event on purpose: a
        /// blur-behind backdrop is restarted whenever it is applied, and a slider would make it
        /// flicker on every step.
        /// </summary>
        public static event EventHandler MaterialChanged;

        public static void RaiseMaterialChanged()
        {
            MaterialChanged?.Invoke(null, EventArgs.Empty);
        }

        /// <summary>
        /// Raised when <see cref="BackgroundOpacity"/> changes. On a host with window materials it
        /// recolours a single tint layer, so it is cheap enough to raise on every slider step.
        /// </summary>
        public static event EventHandler BackgroundOpacityChanged;

        public static void RaiseBackgroundOpacityChanged()
        {
            BackgroundOpacityChanged?.Invoke(null, EventArgs.Empty);
        }

        /// <summary>
        /// Raised when the window's glass settings were changed from outside the app - by GlassHub,
        /// the one panel for all of the glass skins - so that an open appearance page shows the new
        /// values instead of writing its stale ones back.
        /// </summary>
        public static event EventHandler ExternalChanged;

        public static void RaiseExternalChanged()
        {
            ExternalChanged?.Invoke(null, EventArgs.Empty);
        }

        /// <summary>
        /// GlassHub is there and takes the glass changes made here - set by the Win32 host's bridge
        /// to it. The appearance page then shows where they go (<see cref="GlassHubAllMonitors"/>).
        /// </summary>
        public static bool IsGlassHubLinked { get; private set; }

        public static void SetGlassHubLinked(bool linked)
        {
            if (IsGlassHubLinked != linked)
            {
                IsGlassHubLinked = linked;
                RaiseExternalChanged();
            }
        }

        #region GlassHub layer

        // GlassHub's values lie over the user's own as a layer, and are never written into the
        // settings (C-040): while the layer is on, the window material, the background opacity and
        // the shared rim brightness read from it, and a change made in the app goes into it - and
        // from there, through the Win32 host's bridge, to GlassHub - instead of into the settings.
        // When GlassHub is gone the layer comes off and the user's own settings, untouched, are
        // back (C-041). A key the layer has nothing for yet reads the user's own.

        private static bool _glassHubLayer;
        private static WindowMaterial? _hubWindowMaterial;
        private static int? _hubBackgroundOpacity;
        private static int? _hubRimIntensity;

        /// <summary>GlassHub's layer is on: the glass settings read from and write to it.</summary>
        public static bool HasGlassHubLayer => _glassHubLayer;

        /// <summary>
        /// Puts the layer on, empty - the user's own values show through until GlassHub's are
        /// applied - or takes it off. The caller raises the events for what that changed.
        /// </summary>
        public static void SetGlassHubLayer(bool on)
        {
            _glassHubLayer = on;
            _hubWindowMaterial = null;
            _hubBackgroundOpacity = null;
            _hubRimIntensity = null;
        }

        #endregion

        /// <summary>
        /// Raised when <see cref="WallpaperOpacity"/> changes.
        /// </summary>
        public static event EventHandler WallpaperOpacityChanged;

        public static void RaiseWallpaperOpacityChanged()
        {
            WallpaperOpacityChanged?.Invoke(null, EventArgs.Empty);
        }

        private static int? _windowMaterial;
        public WindowMaterial WindowMaterial
        {
            get
            {
                var material = _hubWindowMaterial ?? (WindowMaterial)(_windowMaterial ??= GetValueOrDefault("WindowMaterial", (int)WindowMaterial.BlurBehind));

                // Mica and Mica Alt only ever showed a tinted wallpaper, never what is behind the
                // window, so the Win32 host no longer offers them; a stored one becomes the blur.
                // The UWP host has nothing but Mica, which is what any value other than None means
                // there.
                if (WindowContext.SupportsWindowMaterials && material is WindowMaterial.Mica or WindowMaterial.MicaAlt)
                {
                    return WindowMaterial.BlurBehind;
                }

                // So the UWP picker, which lists None and Mica, shows the one in effect.
                if (!WindowContext.SupportsWindowMaterials && material != WindowMaterial.None)
                {
                    return WindowMaterial.Mica;
                }

                return material;
            }
            set
            {
                // GlassHub's layer, while it is on: see SetGlassHubLayer.
                if (_glassHubLayer)
                {
                    _hubWindowMaterial = value;
                }
                else
                {
                    AddOrUpdateValue(ref _windowMaterial, "WindowMaterial", (int)value);
                }
            }
        }

        // Percent, 10-100, of the tint laid over the window material. 100 is fully opaque.
        private static int? _backgroundOpacity;
        public int BackgroundOpacity
        {
            get => _hubBackgroundOpacity ?? (_backgroundOpacity ??= Math.Clamp(GetValueOrDefault("BackgroundOpacity", 70), 10, 100));
            set
            {
                if (_glassHubLayer)
                {
                    _hubBackgroundOpacity = Math.Clamp(value, 10, 100);
                }
                else
                {
                    AddOrUpdateValue(ref _backgroundOpacity, "BackgroundOpacity", Math.Clamp(value, 10, 100));
                }
            }
        }

        // Where a glass change made here goes in GlassHub: for Telegram on every monitor, or only
        // for the monitor the window is on.
        private static bool? _glassHubAllMonitors;
        public bool GlassHubAllMonitors
        {
            get => _glassHubAllMonitors ??= GetValueOrDefault("GlassHubAllMonitors", true);
            set => AddOrUpdateValue(ref _glassHubAllMonitors, "GlassHubAllMonitors", value);
        }

        public static event EventHandler PaneMaterialChanged;

        public static void RaisePaneMaterialChanged()
        {
            PaneMaterialChanged?.Invoke(null, EventArgs.Empty);
        }

        #region Glass

        // Each element's glass. The keys are new; the first read carries over what the earlier,
        // per-element lists had chosen, mapped onto the one list.

        private static int? _paneGlass;
        public GlassKind PaneGlass
        {
            get => (GlassKind)(_paneGlass ??= GetValueOrDefault("PaneGlass", (int)(GetValueOrDefault("PaneMaterial", 0) switch
            {
                1 => GlassKind.Frosted,
                2 => GlassKind.Clear,
                3 => GlassKind.Solid,
                _ => GlassKind.Original
            })));
            set => AddOrUpdateValue(ref _paneGlass, "PaneGlass", (int)value);
        }

        private static int? _headerGlass;
        public GlassKind HeaderGlass
        {
            get => (GlassKind)(_headerGlass ??= GetValueOrDefault("HeaderGlass", (int)GlassKind.Clear));
            set => AddOrUpdateValue(ref _headerGlass, "HeaderGlass", (int)value);
        }

        private static int? _chatHeaderGlass;
        public GlassKind ChatHeaderGlass
        {
            get => (GlassKind)(_chatHeaderGlass ??= GetValueOrDefault("ChatHeaderGlass", (int)GlassKind.Frosted));
            set => AddOrUpdateValue(ref _chatHeaderGlass, "ChatHeaderGlass", (int)value);
        }

        #region Corner radius

        // A radius never set follows the one above it in RadiusTree - a category its master, an
        // element its category - so the master moves everything nobody has touched, and leaves
        // alone what someone has. "Set" is having a stored value; -1 is none.
        private readonly System.Collections.Generic.Dictionary<string, int> _radii = new();

        public int GetRadius(string id)
        {
            var own = GetOwnRadius(id);
            if (own >= 0)
            {
                return own;
            }

            return RadiusTree.ParentOf(id) is string parent
                ? GetRadius(parent)
                : 16;
        }

        public int GetOwnRadius(string id)
        {
            if (!_radii.TryGetValue(id, out var value))
            {
                _radii[id] = value = GetValueOrDefault("Radius." + id, -1);
            }

            return value;
        }

        public void SetRadius(string id, int value)
        {
            value = value < 0 ? -1 : Math.Clamp(value, 0, RadiusTree.Maximum);
            _radii[id] = value;
            AddOrUpdateValue("Radius." + id, value);
        }

        /// <summary>
        /// Before the tree there were three sliders - headers, cards, controls - and what they
        /// were set to carries over onto those categories. Only while nothing in the tree has been
        /// set: a radius chosen there since is the newer choice, and the old keys just go.
        /// </summary>
        private void MigrateRadii()
        {
            var legacy = new[] { ("HeaderRadius", RadiusTree.Headers), ("CardRadius", RadiusTree.Cards), ("ControlRadius", RadiusTree.Controls) };

            var found = false;
            foreach (var (key, _) in legacy)
            {
                found |= _container.ContainsKey(key);
            }

            if (!found)
            {
                return;
            }

            var untouched = true;
            foreach (var id in RadiusTree.All())
            {
                if (_container.ContainsKey("Radius." + id))
                {
                    untouched = false;
                    break;
                }
            }

            foreach (var (key, id) in legacy)
            {
                var value = GetValueOrDefault(key, -1);
                if (untouched && value >= 0)
                {
                    SetRadius(id, value);
                }

                _container.Remove(key);
            }
        }

        // Every slider moves every radius at once.
        private static bool? _radiusSync;
        public bool RadiusSync
        {
            get => _radiusSync ??= GetValueOrDefault("RadiusSync", false);
            set => AddOrUpdateValue(ref _radiusSync, "RadiusSync", value);
        }

        #endregion

        // Percent, 0-150, of the theme's colours' saturation: 100 is the theme as it is, 0 grey.
        private static int? _themeSaturation;
        public int ThemeSaturation
        {
            get => _themeSaturation ??= Math.Clamp(GetValueOrDefault("ThemeSaturation", 100), 0, 150);
            set => AddOrUpdateValue(ref _themeSaturation, "ThemeSaturation", Math.Clamp(value, 0, 150));
        }

        // The composer's fading glass: percent of its kind's blur, and how far above the
        // composer it fades out, in pixels.
        private static int? _inputBlur;
        public int InputBlur
        {
            get => _inputBlur ??= Math.Clamp(GetValueOrDefault("InputBlur", 100), 0, 200);
            set => AddOrUpdateValue(ref _inputBlur, "InputBlur", Math.Clamp(value, 0, 200));
        }

        private static int? _inputFadeHeight;
        public int InputFadeHeight
        {
            get => _inputFadeHeight ??= Math.Clamp(GetValueOrDefault("InputFadeHeight", 24), 0, 160);
            set => AddOrUpdateValue(ref _inputFadeHeight, "InputFadeHeight", Math.Clamp(value, 0, 160));
        }

        // The composer's own fill under glass, percent: how much it stands out from the glass.
        private static int? _inputFill;
        public int InputFill
        {
            get => _inputFill ??= Math.Clamp(GetValueOrDefault("InputFill", 45), 0, 100);
            set => AddOrUpdateValue(ref _inputFill, "InputFill", Math.Clamp(value, 0, 100));
        }

        private static int? _inputStyle;
        public InputStyle InputStyle
        {
            get => (InputStyle)(_inputStyle ??= GetValueOrDefault("InputStyle", (int)InputStyle.Capsule));
            set => AddOrUpdateValue(ref _inputStyle, "InputStyle", (int)value);
        }

        private static int? _inputGlass;
        public GlassKind InputGlass
        {
            get => (GlassKind)(_inputGlass ??= GetValueOrDefault("InputGlass", (int)GlassKind.Frosted));
            set => AddOrUpdateValue(ref _inputGlass, "InputGlass", (int)value);
        }

        // Every other text field: search boxes, the forms in settings and popups.
        private static int? _fieldGlass;
        public GlassKind FieldGlass
        {
            get => (GlassKind)(_fieldGlass ??= GetValueOrDefault("FieldGlass", (int)GlassKind.Original));
            set => AddOrUpdateValue(ref _fieldGlass, "FieldGlass", (int)value);
        }

        private static int? _footerGlass;
        public GlassKind FooterGlass
        {
            get => (GlassKind)(_footerGlass ??= GetValueOrDefault("FooterGlass", (int)GlassKind.Frosted));
            set => AddOrUpdateValue(ref _footerGlass, "FooterGlass", (int)value);
        }

        private static int? _bubbleGlass;
        public GlassKind BubbleGlass
        {
            get => (GlassKind)(_bubbleGlass ??= GetValueOrDefault("BubbleGlass", (int)(GetValueOrDefault("BubbleStyle", 0) switch
            {
                1 => GlassKind.Clear,
                2 => GlassKind.Frosted,
                3 => GlassKind.Glow,
                4 => GlassKind.Liquid,
                5 => GlassKind.Terminal,
                _ => GlassKind.Original
            })));
            set => AddOrUpdateValue(ref _bubbleGlass, "BubbleGlass", (int)value);
        }

        private static int? _reactionGlass;
        public GlassKind ReactionGlass
        {
            get => (GlassKind)(_reactionGlass ??= GetValueOrDefault("ReactionGlass", (int)(GetValueOrDefault("ReactionStyle", 0) switch
            {
                1 => GlassKind.Clear,
                2 => GlassKind.Glow,
                _ => GlassKind.Original
            })));
            set => AddOrUpdateValue(ref _reactionGlass, "ReactionGlass", (int)value);
        }

        private static int? _serviceGlass;
        public GlassKind ServiceGlass
        {
            get => (GlassKind)(_serviceGlass ??= GetValueOrDefault("ServiceGlass", (int)(GetValueOrDefault("ServiceStyle", 0) switch
            {
                1 => GlassKind.Dark,
                2 => GlassKind.Light,
                3 => GlassKind.Clear,
                _ => GlassKind.Original
            })));
            set => AddOrUpdateValue(ref _serviceGlass, "ServiceGlass", (int)value);
        }

        private static int? _rimStyle;
        public RimStyle RimStyle
        {
            get => (RimStyle)(_rimStyle ??= GetValueOrDefault("RimStyle", (int)RimStyle.Thin));
            set => AddOrUpdateValue(ref _rimStyle, "RimStyle", (int)value);
        }

        private static int? _rimColorMode;
        public RimColorMode RimColorMode
        {
            get => (RimColorMode)(_rimColorMode ??= GetValueOrDefault("RimColorMode", (int)RimColorMode.Auto));
            set => AddOrUpdateValue(ref _rimColorMode, "RimColorMode", (int)value);
        }

        public Windows.UI.Color RimCustomColor
        {
            get => GetColor("RimCustomColor", 0xFFB4C8FF);
            set => SetColor("RimCustomColor", value);
        }

        private static int? _rimLight;
        public RimLight RimLight
        {
            get => (RimLight)(_rimLight ??= GetValueOrDefault("RimLight", (int)RimLight.Style));
            set => AddOrUpdateValue(ref _rimLight, "RimLight", (int)value);
        }

        private static int? _rimAnimation;
        public RimAnimation RimAnimation
        {
            get => (RimAnimation)(_rimAnimation ??= GetValueOrDefault("RimAnimation", (int)RimAnimation.None));
            set => AddOrUpdateValue(ref _rimAnimation, "RimAnimation", (int)value);
        }

        // The bubbles' rim set apart from the one the headers and panels share.
        private static bool? _separateBubbleRim;
        public bool SeparateBubbleRim
        {
            get => _separateBubbleRim ??= GetValueOrDefault("SeparateBubbleRim", false);
            set => AddOrUpdateValue(ref _separateBubbleRim, "SeparateBubbleRim", value);
        }

        private RimProfile _sharedRim;
        private RimProfile _bubbleRim;

        public RimProfile SharedRim => _sharedRim ??= new RimProfile(this, null);

        public RimProfile BubbleRim => _bubbleRim ??= new RimProfile(this, "Bubble");

        /// <summary>
        /// The rim an element is drawn with: the bubbles' own when they have one.
        /// </summary>
        public RimProfile RimFor(bool bubbles)
        {
            return bubbles && SeparateBubbleRim ? BubbleRim : SharedRim;
        }

        // The settings card under the appearance preview.
        private static bool? _previewHaze;
        public bool PreviewHaze
        {
            get => _previewHaze ??= GetValueOrDefault("PreviewHaze", true);
            set => AddOrUpdateValue(ref _previewHaze, "PreviewHaze", value);
        }

        private static int? _rimSmoothing;
        public RimSmoothing RimSmoothing
        {
            get => (RimSmoothing)(_rimSmoothing ??= GetValueOrDefault("RimSmoothing", (int)RimSmoothing.Precise));
            set => AddOrUpdateValue(ref _rimSmoothing, "RimSmoothing", (int)value);
        }

        private static int? _rimHover;
        public RimHover RimHover
        {
            get => (RimHover)(_rimHover ??= GetValueOrDefault("RimHover", (int)RimHover.None));
            set => AddOrUpdateValue(ref _rimHover, "RimHover", (int)value);
        }

        // Percents, 0-100, of how strongly the rim animations and the pointer effects show.
        private static int? _rimAnimationIntensity;
        public int RimAnimationIntensity
        {
            get => _rimAnimationIntensity ??= Math.Clamp(GetValueOrDefault("RimAnimationIntensity", 100), 0, 100);
            set => AddOrUpdateValue(ref _rimAnimationIntensity, "RimAnimationIntensity", Math.Clamp(value, 0, 100));
        }

        private static int? _rimHoverIntensity;
        public int RimHoverIntensity
        {
            get => _rimHoverIntensity ??= Math.Clamp(GetValueOrDefault("RimHoverIntensity", 70), 0, 100);
            set => AddOrUpdateValue(ref _rimHoverIntensity, "RimHoverIntensity", Math.Clamp(value, 0, 100));
        }

        // Percent, 50-400, of the rim's usual thickness.
        private static int? _rimWidth;
        public int RimWidth
        {
            get => _rimWidth ??= Math.Clamp(GetValueOrDefault("RimWidth", 100), 50, 400);
            set => AddOrUpdateValue(ref _rimWidth, "RimWidth", Math.Clamp(value, 50, 400));
        }

        // Which elements get a rim at all.
        private static bool? _rimOnBubbles;
        public bool RimOnBubbles
        {
            get => _rimOnBubbles ??= GetValueOrDefault("RimOnBubbles", true);
            set => AddOrUpdateValue(ref _rimOnBubbles, "RimOnBubbles", value);
        }

        private static bool? _rimOnReactions;
        public bool RimOnReactions
        {
            get => _rimOnReactions ??= GetValueOrDefault("RimOnReactions", true);
            set => AddOrUpdateValue(ref _rimOnReactions, "RimOnReactions", value);
        }

        private static bool? _rimOnPanels;
        public bool RimOnPanels
        {
            get => _rimOnPanels ??= GetValueOrDefault("RimOnPanels", true);
            set => AddOrUpdateValue(ref _rimOnPanels, "RimOnPanels", value);
        }

        // Percents, 0-100, of the effects: how bright the rim, how strong the lamp glow and the
        // inner light, how visible the scanlines, how far the blur reaches.
        private static int? _rimIntensity;
        public int RimIntensity
        {
            get => _hubRimIntensity ?? (_rimIntensity ??= Math.Clamp(GetValueOrDefault("RimIntensity", 60), 0, 200));
            set
            {
                // GlassHub's edge, while its layer is on: see SetGlassHubLayer.
                if (_glassHubLayer)
                {
                    _hubRimIntensity = Math.Clamp(value, 0, 200);
                }
                else
                {
                    AddOrUpdateValue(ref _rimIntensity, "RimIntensity", Math.Clamp(value, 0, 200));
                }
            }
        }

        private static int? _glowIntensity;
        public int GlowIntensity
        {
            get => _glowIntensity ??= Math.Clamp(GetValueOrDefault("GlowIntensity", 50), 0, 100);
            set => AddOrUpdateValue(ref _glowIntensity, "GlowIntensity", Math.Clamp(value, 0, 100));
        }

        // Percents, 0-100, of each glow on its own: of the text in the bubbles, of the emoji and
        // the count in the reaction capsules, of the glowing rims - neon and the glowing style.
        private static int? _bubbleGlowIntensity;
        public int BubbleGlowIntensity
        {
            get => _bubbleGlowIntensity ??= Math.Clamp(GetValueOrDefault("BubbleGlowIntensity", GlowIntensity), 0, 100);
            set => AddOrUpdateValue(ref _bubbleGlowIntensity, "BubbleGlowIntensity", Math.Clamp(value, 0, 100));
        }

        private static int? _reactionGlowIntensity;
        public int ReactionGlowIntensity
        {
            get => _reactionGlowIntensity ??= Math.Clamp(GetValueOrDefault("ReactionGlowIntensity", 70), 0, 100);
            set => AddOrUpdateValue(ref _reactionGlowIntensity, "ReactionGlowIntensity", Math.Clamp(value, 0, 100));
        }

        private static int? _rimGlowIntensity;
        public int RimGlowIntensity
        {
            get => _rimGlowIntensity ??= Math.Clamp(GetValueOrDefault("RimGlowIntensity", 60), 0, 100);
            set => AddOrUpdateValue(ref _rimGlowIntensity, "RimGlowIntensity", Math.Clamp(value, 0, 100));
        }

        private static int? _scanlineIntensity;
        public int ScanlineIntensity
        {
            get => _scanlineIntensity ??= Math.Clamp(GetValueOrDefault("ScanlineIntensity", 40), 0, 100);
            set => AddOrUpdateValue(ref _scanlineIntensity, "ScanlineIntensity", Math.Clamp(value, 0, 100));
        }

        private static int? _blurIntensity;
        public int BlurIntensity
        {
            get => _blurIntensity ??= Math.Clamp(GetValueOrDefault("BlurIntensity", 60), 0, 100);
            set => AddOrUpdateValue(ref _blurIntensity, "BlurIntensity", Math.Clamp(value, 0, 100));
        }

        private static int? _inactiveEffects;
        public GlassInactiveEffects InactiveEffects
        {
            get => (GlassInactiveEffects)(_inactiveEffects ??= GetValueOrDefault("InactiveEffects", (int)GlassInactiveEffects.PauseAnimations));
            set => AddOrUpdateValue(ref _inactiveEffects, "InactiveEffects", (int)value);
        }

        private static int? _glassText;
        public GlassTextMode GlassText
        {
            get => (GlassTextMode)(_glassText ??= GetValueOrDefault("GlassText", (int)GlassTextMode.Auto));
            set => AddOrUpdateValue(ref _glassText, "GlassText", (int)value);
        }

        private static int? _servicePills;
        public ServicePillStyle ServicePills
        {
            get => (ServicePillStyle)(_servicePills ??= GetValueOrDefault("ServicePills", (int)ServicePillStyle.Dark));
            set => AddOrUpdateValue(ref _servicePills, "ServicePills", (int)value);
        }

        // How much the glass behind text - the headers, the footer, the composer - tones down
        // bright content under it: 0 none, 1 some, 2 a lot.
        private static int? _panelReadability;
        public int PanelReadability
        {
            get => _panelReadability ??= Math.Clamp(GetValueOrDefault("PanelReadability", 1), 0, 2);
            set => AddOrUpdateValue(ref _panelReadability, "PanelReadability", Math.Clamp(value, 0, 2));
        }

        private static int? _lightThemeRim;
        public LightThemeRim LightThemeRim
        {
            get => (LightThemeRim)(_lightThemeRim ??= GetValueOrDefault("LightThemeRim", (int)LightThemeRim.Light));
            set => AddOrUpdateValue(ref _lightThemeRim, "LightThemeRim", (int)value);
        }

        private static int? _terminalText;
        public TerminalText TerminalText
        {
            get => (TerminalText)(_terminalText ??= GetValueOrDefault("TerminalText", (int)TerminalText.WhiteGlow));
            set => AddOrUpdateValue(ref _terminalText, "TerminalText", (int)value);
        }

        private static bool? _rimOnService;
        public bool RimOnService
        {
            get => _rimOnService ??= GetValueOrDefault("RimOnService", true);
            set => AddOrUpdateValue(ref _rimOnService, "RimOnService", value);
        }

        /// <summary>
        /// Raised for any glass change, element or effect; whatever draws glass redraws it.
        /// </summary>
        public static event EventHandler GlassChanged;

        public static void RaiseGlassChanged()
        {
            GlassChanged?.Invoke(null, EventArgs.Empty);
        }

        #endregion

        #region Message styles

        // Percent, 20-100, of a glass bubble's fill.
        private static int? _bubbleOpacity;
        public int BubbleOpacity
        {
            get => _bubbleOpacity ??= Math.Clamp(GetValueOrDefault("BubbleOpacity", 70), 20, 100);
            set => AddOrUpdateValue(ref _bubbleOpacity, "BubbleOpacity", Math.Clamp(value, 20, 100));
        }

        private static int? _messageTextStyle;
        public MessageTextStyle MessageTextStyle
        {
            get => (MessageTextStyle)(_messageTextStyle ??= GetValueOrDefault("MessageTextStyle", (int)MessageTextStyle.Theme));
            set => AddOrUpdateValue(ref _messageTextStyle, "MessageTextStyle", (int)value);
        }

        // Own colours for messages, taking over from whatever the app theme, its variant or a
        // chat's theme would put there - outgoing gradients included.
        private static bool? _useCustomMessageColors;
        public bool UseCustomMessageColors
        {
            get => _useCustomMessageColors ??= GetValueOrDefault("UseCustomMessageColors", false);
            set => AddOrUpdateValue(ref _useCustomMessageColors, "UseCustomMessageColors", value);
        }

        public Windows.UI.Color CustomIncomingColor
        {
            get => GetColor("CustomIncomingColor", 0xFF2B2B33);
            set => SetColor("CustomIncomingColor", value);
        }

        public Windows.UI.Color CustomOutgoingColor
        {
            get => GetColor("CustomOutgoingColor", 0xFF6E57B8);
            set => SetColor("CustomOutgoingColor", value);
        }

        public Windows.UI.Color CustomIncomingTextColor
        {
            get => GetColor("CustomIncomingTextColor", 0xFFF2F2F7);
            set => SetColor("CustomIncomingTextColor", value);
        }

        public Windows.UI.Color CustomOutgoingTextColor
        {
            get => GetColor("CustomOutgoingTextColor", 0xFFFFFFFF);
            set => SetColor("CustomOutgoingTextColor", value);
        }

        public Windows.UI.Color CustomReactionColor
        {
            get => GetColor("CustomReactionColor", 0xFF3C3C46);
            set => SetColor("CustomReactionColor", value);
        }

        private Windows.UI.Color GetColor(string key, uint fallback)
        {
            var value = unchecked((uint)GetValueOrDefault(key, unchecked((int)fallback)));
            return Windows.UI.Color.FromArgb((byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value);
        }

        private void SetColor(string key, Windows.UI.Color color)
        {
            AddOrUpdateValue(key, unchecked((int)((uint)color.A << 24 | (uint)color.R << 16 | (uint)color.G << 8 | color.B)));
        }

        /// <summary>
        /// Raised whenever a message style or colour changes, for what draws its own fill - the
        /// outgoing gradient - and has to resolve it again.
        /// </summary>
        public static event EventHandler MessageStyleChanged;

        public static void RaiseMessageStyleChanged()
        {
            MessageStyleChanged?.Invoke(null, EventArgs.Empty);
        }

        #endregion

        public static event EventHandler GlassHeaderChanged;

        public static void RaiseGlassHeaderChanged()
        {
            GlassHeaderChanged?.Invoke(null, EventArgs.Empty);
        }

        // The header over a page: the original darker bar with a hairline, glass that fades out
        // downwards so the page scrolls under it gradually, or a floating glass capsule like the
        // settings cards. A header set by the earlier on/off switch carries over as glass.
        private static int? _headerStyle;
        public HeaderStyle HeaderStyle
        {
            get => (HeaderStyle)(_headerStyle ??= GetValueOrDefault("HeaderStyle",
                (int)(GetValueOrDefault("IsGlassHeaderEnabled", false) ? HeaderStyle.Glass : HeaderStyle.Original)));
            set => AddOrUpdateValue(ref _headerStyle, "HeaderStyle", (int)value);
        }

        // The chat header: upstream's islands in glass (original), glass the messages scroll under
        // edge to edge, the same fading out downwards, or the floating glass capsule - the fork's
        // own look, and so what an install that never chose starts with.
        private static int? _chatHeaderStyle;
        public ChatHeaderStyle ChatHeaderStyle
        {
            get => (ChatHeaderStyle)(_chatHeaderStyle ??= GetValueOrDefault("ChatHeaderStyle", (int)ChatHeaderStyle.Capsule));
            set => AddOrUpdateValue(ref _chatHeaderStyle, "ChatHeaderStyle", (int)value);
        }

        // What happens to the hairlines between parts of the interface. The earlier on/off
        // switch carries over as hiding them all.
        private static int? _separatorMode;
        public SeparatorMode SeparatorMode
        {
            get => (SeparatorMode)(_separatorMode ??= GetValueOrDefault("SeparatorMode",
                (int)(GetValueOrDefault("HideSeparators", false) ? SeparatorMode.HideAll : SeparatorMode.Original)));
            set => AddOrUpdateValue(ref _separatorMode, "SeparatorMode", (int)value);
        }

        // Off draws no wallpaper at all, whatever its opacity: the chat sits on the same glass as
        // the rest of the window. Kept apart from the opacity so that turning it back on returns
        // to the opacity it had.
        private static bool? _isWallpaperEnabled;
        public bool IsWallpaperEnabled
        {
            get => _isWallpaperEnabled ??= GetValueOrDefault("IsWallpaperEnabled", true);
            set => AddOrUpdateValue(ref _isWallpaperEnabled, "IsWallpaperEnabled", value);
        }

        // Percent, 0-100, of the chat wallpaper. 0 leaves only the material behind the messages.
        private static int? _wallpaperOpacity;
        public int WallpaperOpacity
        {
            get => _wallpaperOpacity ??= Math.Clamp(GetValueOrDefault("WallpaperOpacity", 100), 0, 100);
            set => AddOrUpdateValue(ref _wallpaperOpacity, "WallpaperOpacity", Math.Clamp(value, 0, 100));
        }

        private bool? _isQuickReplySelected;
        public bool IsQuickReplySelected
        {
            get => _isQuickReplySelected ??= GetValueOrDefault("IsQuickReplySelected", true);
            set => AddOrUpdateValue(ref _isQuickReplySelected, "IsQuickReplySelected", value);
        }

        private string _fontFamily;
        public string FontFamily
        {
            get => _fontFamily ??= GetValueOrDefault("FontFamily", string.Empty);
            set => AddOrUpdateValue(ref _fontFamily, "FontFamily", value);
        }

        private bool? _disableNavigationBar;
        public bool DisableNavigationBar
        {
            get => _disableNavigationBar ??= GetValueOrDefault("DisableNavigationBar", true);
            set => AddOrUpdateValue(ref _disableNavigationBar, "DisableNavigationBar", value);
        }

        #region Worn theme

        private sealed class WornTheme
        {
            public ThemeIdentity Identity;
            public ThemeSettings Settings;
        }

        private WornTheme _wornLight;
        private WornTheme _wornDark;

        private WornTheme GetWornTheme(TelegramTheme requested)
        {
            if (requested == TelegramTheme.Light)
            {
                return _wornLight ??= LoadWorn(TelegramTheme.Light);
            }

            return _wornDark ??= LoadWorn(TelegramTheme.Dark);
        }

        private WornTheme LoadWorn(TelegramTheme requested)
        {
            if (_container.TryGetContainer(WornKey(requested), out ISettingsStore container))
            {
                var identity = new ThemeIdentity(
                    (ThemeKind)container.GetValueOrDefault("Kind", 0),
                    container.GetValueOrDefault("Id", string.Empty),
                    (TelegramThemeType)container.GetValueOrDefault("Type", 0));

                if (identity.Id.Length > 0)
                {
                    return new WornTheme
                    {
                        Identity = identity,
                        Settings = Rebuild(requested, identity, ThemeSettingsStore.Load(container))
                    };
                }
            }

            var house = ThemeIdentity.Preset(ThemeData.DefaultThemeId);
            return new WornTheme
            {
                Identity = house,
                Settings = Rebuild(requested, house, null)
            };
        }

        // Only what cannot be computed is read back: the house's colours are code, and a theme
        // file's path follows its name.
        private static ThemeSettings Rebuild(TelegramTheme requested, ThemeIdentity identity, ThemeSettings stored)
        {
            if (identity.Kind == ThemeKind.File)
            {
                return CreateThemeFile(identity.Id, stored, stored?.Background);
            }
            else if (identity.Kind == ThemeKind.Preset && identity.Id == ThemeData.DefaultThemeId)
            {
                return ThemeSettingsStore.WithBackground(GetHouse(requested), stored?.Background);
            }
            else if (identity.Kind == ThemeKind.Variant && identity.Id == ThemeData.SystemThemeId)
            {
                return GetSystemVariant(identity.Type, stored?.Background);
            }

            return stored;
        }

        /// <summary>
        /// Puts the current system accent on whatever wears the system variant, and says whether
        /// that changed anything.
        /// </summary>
        public bool UpdateSystemAccent()
        {
            lock (_themeLock)
            {
                var changed = false;

                foreach (var requested in new[] { TelegramTheme.Light, TelegramTheme.Dark })
                {
                    var worn = GetWornTheme(requested);
                    if (worn.Identity.Kind != ThemeKind.Variant || worn.Identity.Id != ThemeData.SystemThemeId)
                    {
                        continue;
                    }

                    if (worn.Settings.AccentColor != GetSystemAccent())
                    {
                        worn.Settings = GetSystemVariant(worn.Identity.Type, worn.Settings.Background);
                        SaveWorn(requested, worn);
                        changed = true;
                    }
                }

                return changed;
            }
        }

        private void Wear(TelegramTheme requested, ThemeIdentity identity, ThemeSettings settings)
        {
            var worn = GetWornTheme(requested);
            worn.Identity = identity;
            worn.Settings = settings;

            SaveWorn(requested, worn);

            // A change still in flight for another theme is abandoned: when no update comes back for
            // it, as when the wallpaper picked is the one TDLib already holds, the marker would
            // otherwise claim the update this theme's own background produces.
            var key = PendingKey(requested == TelegramTheme.Dark);
            if (_container.ContainsKey(key) && GetPending(key) != identity)
            {
                RemovePending(key);
            }
        }

        private void SaveWorn(TelegramTheme requested, WornTheme worn)
        {
            var container = _container.GetContainer(WornKey(requested));
            ThemeSettingsStore.Save(container, ThemeSettingsStore.Storable(worn.Settings));

            container.SetValue("Kind", (int)worn.Identity.Kind);
            container.SetValue("Id", worn.Identity.Id);
            container.SetValue("Type", (int)worn.Identity.Type);
        }

        private static string WornKey(TelegramTheme requested)
        {
            return requested == TelegramTheme.Light ? "WornLight" : "WornDark";
        }

        /// <summary>
        /// What a window is drawn with: null for the bundled theme, <see cref="CustomThemeSettings"/>
        /// for a theme file.
        /// </summary>
        /// <remarks>
        /// Read from the local store rather than from TDLib, because a window is themed at creation -
        /// long before a connection exists.
        /// </remarks>
        public ThemeSettings GetSettings(TelegramTheme requested)
        {
            lock (_themeLock)
            {
                var worn = GetWornTheme(requested);
                if (worn.Identity.Kind == ThemeKind.File)
                {
                    return System.IO.File.Exists(GetThemeFilePath(worn.Identity.Id)) ? worn.Settings : null;
                }
                else if (IsBundled(requested, worn))
                {
                    return null;
                }

                return worn.Settings;
            }
        }

        // The light house preset is the bundled theme, which carries no values of its own:
        // colorizing it is a deliberate switch, not a side effect. Keyed on the identity, because a
        // chat theme based on Classic is colorized like any other - and so is Classic's 🏠 variant,
        // which is the user's to edit.
        private static bool IsBundled(TelegramTheme requested, WornTheme worn)
        {
            return worn.Identity.Kind == ThemeKind.Preset
                && worn.Identity.Id == ThemeData.DefaultThemeId
                && ThemeSettingsStore.ToThemeType(worn.Settings.BaseTheme, requested) == TelegramThemeType.Classic;
        }

        public ThemeIdentity GetWorn(TelegramTheme requested)
        {
            lock (_themeLock)
            {
                return GetWornTheme(requested).Identity;
            }
        }

        /// <summary>
        /// The built-in <paramref name="requested"/> is drawn on, derived from what it wears:
        /// <see cref="TelegramThemeType.Custom"/> for a theme file.
        /// </summary>
        public TelegramThemeType GetBuiltIn(TelegramTheme requested)
        {
            lock (_themeLock)
            {
                var worn = GetWornTheme(requested);
                if (worn.Identity.Kind == ThemeKind.File)
                {
                    return TelegramThemeType.Custom;
                }

                return ThemeSettingsStore.ToThemeType(worn.Settings.BaseTheme, requested);
            }
        }

        #endregion

        #region Houses

        /// <summary>
        /// The house - 🏠 - of a base: its default built-in's, Classic or Night. Built in code,
        /// never stored.
        /// </summary>
        public static ThemeSettings GetHouse(TelegramTheme requested)
        {
            return GetHouse(requested == TelegramTheme.Dark ? TelegramThemeType.Night : TelegramThemeType.Classic);
        }

        /// <summary>
        /// A built-in's own defaults, which is what its 🏠 variant starts as. The values are today's
        /// and may change; what matters is that each built-in has its own.
        /// </summary>
        public static ThemeSettings GetHouse(TelegramThemeType type)
        {
            if (type == TelegramThemeType.Night)
            {
                return new ThemeSettings
                {
                    BaseTheme = new BuiltInThemeNight(),
                    AccentColor = 0x258DE5,
                    HasOutgoingMessageAccentColor = true,
                    OutgoingMessageAccentColor = 0x258DE5,
                    OutgoingMessageFill = new BackgroundFillFreeformGradient(new[] { 0x258DE5, 0x4272DF, 0x8146D7, 0x9F3EAA }),
                    Background = GetDefaultBackground(type)
                };
            }
            else if (type == TelegramThemeType.Classic)
            {
                return new ThemeSettings
                {
                    BaseTheme = new BuiltInThemeClassic(),
                    AccentColor = 0x158DCD,
                    HasOutgoingMessageAccentColor = true,
                    OutgoingMessageAccentColor = 0xF0FDDF,
                    OutgoingMessageFill = new BackgroundFillSolid(0xF0FDDF),
                    Background = GetDefaultBackground(type)
                };
            }

            // Day and Tinted are their accent and nothing else: with no outgoing accent and no
            // fill, the colorizer derives the outgoing bubble from it.
            var accent = ThemeInfoBase.Accents[type].ToValue();

            return new ThemeSettings
            {
                BaseTheme = ThemeSettingsStore.ToBuiltInTheme(type),
                AccentColor = accent,
                OutgoingMessageAccentColor = accent,
                Background = GetDefaultBackground(type)
            };
        }

        /// <summary>
        /// The system variant: an accent over the built-in, the way production drew one, with the
        /// accent the system has now. Built in code like the houses, and not editable: only its
        /// background is the user's.
        /// </summary>
        public static ThemeSettings GetSystemVariant(TelegramThemeType type, Background background)
        {
            var settings = CreateLegacyVariant(type, GetSystemAccent());
            settings.Background = background;

            return settings;
        }

        public static int GetSystemAccent()
        {
            return BootStrapper.Current.UISettings.GetColorValue(UIColorType.Accent).ToValue();
        }

        public static TelegramTheme GetBase(TelegramThemeType type)
        {
            return type is TelegramThemeType.Night or TelegramThemeType.Tinted
                ? TelegramTheme.Dark
                : TelegramTheme.Light;
        }

        public static Background GetDefaultBackground(TelegramThemeType type)
        {
            if (type == TelegramThemeType.Tinted)
            {
                type = TelegramThemeType.Night;
            }

            var dark = type is TelegramThemeType.Night or TelegramThemeType.Tinted;
            var freeform = type switch
            {
                TelegramThemeType.Tinted => new[] { 0x0E141A, 0x172431, 0x0F171E, 0x141C2B },
                TelegramThemeType.Night => new[] { 0x6C7FA6, 0x2E344B, 0x7874A7, 0x333258 },
                _ => new[] { 0xDBDDBB, 0x6BA587, 0xD5D88D, 0x88B884 }

            };
            var intensity = type switch
            {
                TelegramThemeType.Tinted => 38,
                TelegramThemeType.Night => 57,
                _ => 50
            };
            return new Background(0, true, dark, string.Empty,
                new Document(string.Empty, "application/x-tgwallpattern", null, null, TdExtensions.GetLocalFile("Assets\\Background.tgv", "Background")),
                new BackgroundTypePattern(new BackgroundFillFreeformGradient(freeform), intensity, type is TelegramThemeType.Night, false));
        }

        #endregion

        #region Wearing

        /// <summary>
        /// Wears 🏠 or a chat theme on one base, and says whether there was anything to wear: a chat
        /// theme may have nothing for this base.
        /// </summary>
        /// <remarks>
        /// The colours always come from <paramref name="colors"/> or the house, because a preset is
        /// not customizable. Only its background is remembered, seeded the first time from the one
        /// it comes with.
        /// </remarks>
        public bool WearPreset(TelegramTheme requested, string emoji, ThemeSettings colors)
        {
            lock (_themeLock)
            {
                ThemeSettings settings;

                if (string.IsNullOrEmpty(emoji) || emoji == ThemeData.DefaultThemeId)
                {
                    emoji = ThemeData.DefaultThemeId;
                    settings = GetHouse(requested);
                }
                else if (colors == null)
                {
                    return false;
                }
                else
                {
                    settings = colors;
                }

                var stored = Presets.Get(requested.ToString(), emoji);
                if (stored == null)
                {
                    Presets.Set(requested.ToString(), emoji, ThemeSettingsStore.WithBackground(new ThemeSettings(), settings.Background));
                    stored = Presets.Get(requested.ToString(), emoji);
                }

                Wear(requested, ThemeIdentity.Preset(emoji), ThemeSettingsStore.WithBackground(settings, stored.Background));
                return true;
            }
        }

        /// <summary>
        /// Wears a variant, storing <paramref name="seed"/> as its copy if it has none yet.
        /// </summary>
        /// <param name="recent">Whether the 🎨 card points at it: only for a pick on the themes page.</param>
        /// <remarks>
        /// Copied on wear and not only on edit: the window is themed before TDLib connects, so
        /// whatever a base wears has to be in the store already.
        /// </remarks>
        public void WearVariant(TelegramThemeType type, string id, ThemeSettings seed, bool recent)
        {
            lock (_themeLock)
            {
                var stored = Variants.Get(type, id);
                if (stored == null)
                {
                    if (seed == null)
                    {
                        return;
                    }

                    SaveVariant(type, id, seed);
                    stored = Variants.Get(type, id);
                }

                var requested = GetBase(type);
                var identity = ThemeIdentity.Variant(type, id);

                AddOrUpdateValue($"LastVariant{type}", id);

                if (recent)
                {
                    SetRecent(requested, identity);
                }

                Wear(requested, identity, ThemeSettingsStore.Copy(stored));
            }
        }

        /// <summary>
        /// Wears a built-in: the variant it was last worn with, or its 🏠 variant.
        /// </summary>
        public void WearBuiltIn(TelegramThemeType type, bool recent)
        {
            lock (_themeLock)
            {
                var id = GetLastVariant(type);
                WearVariant(type, Variants.Has(type, id) ? id : ThemeData.DefaultThemeId, GetHouse(type), recent);
            }
        }

        /// <summary>
        /// The variant a built-in was last worn with, which is also the one its list highlights.
        /// </summary>
        public string GetLastVariant(TelegramThemeType type)
        {
            return GetValueOrDefault($"LastVariant{type}", ThemeData.DefaultThemeId);
        }

        /// <param name="fallback">
        /// What a file without a background of its own starts with, the first time it is worn; null
        /// leaves it empty, so it adopts the next background TDLib sends.
        /// </param>
        public void WearThemeFile(TelegramTheme requested, string path, bool recent, Background fallback = null)
        {
            lock (_themeLock)
            {
                var id = GetThemeFileId(path);
                if (id == null)
                {
                    return;
                }

                var identity = ThemeIdentity.File(id);
                var header = ThemeCustomInfo.ReadSettings(path, requested);

                // As a chat theme seeds its preset: the file's own background the first time, and from
                // then on the one the user left it with.
                var stored = ThemeFiles.Get(FilePrefix, id);
                if (stored == null)
                {
                    ThemeFiles.Set(FilePrefix, id, ThemeSettingsStore.WithBackground(new ThemeSettings(), header?.Background ?? fallback));
                    stored = ThemeFiles.Get(FilePrefix, id);
                }

                if (recent)
                {
                    SetRecent(requested, identity);
                }

                Wear(requested, identity, CreateThemeFile(id, header, stored.Background));
            }
        }

        // A v1 file has no header, which leaves everything but the path and the background empty.
        private static CustomThemeSettings CreateThemeFile(string id, ThemeSettings header, Background background)
        {
            return new CustomThemeSettings
            {
                Path = GetThemeFilePath(id),
                BaseTheme = header?.BaseTheme,
                AccentColor = header?.AccentColor ?? 0,
                HasOutgoingMessageAccentColor = header?.HasOutgoingMessageAccentColor ?? false,
                OutgoingMessageAccentColor = header?.OutgoingMessageAccentColor ?? 0,
                OutgoingMessageFill = header?.OutgoingMessageFill,
                AnimateOutgoingMessageFill = header?.AnimateOutgoingMessageFill ?? false,
                Background = background
            };
        }

        /// <summary>
        /// The variant or theme file last applied from the themes page - the appearance page's 🎨
        /// card. A pointer, not a copy: editing the variant edits the card.
        /// </summary>
        public bool TryGetRecent(TelegramTheme requested, out ThemeIdentity identity)
        {
            var id = GetValueOrDefault($"Recent{requested}Id", string.Empty);
            if (id.Length == 0)
            {
                identity = null;
                return false;
            }

            identity = new ThemeIdentity(
                (ThemeKind)GetValueOrDefault($"Recent{requested}Kind", 0),
                id,
                (TelegramThemeType)GetValueOrDefault($"Recent{requested}Type", 0));

            return true;
        }

        private void SetRecent(TelegramTheme requested, ThemeIdentity identity)
        {
            AddOrUpdateValue($"Recent{requested}Kind", (int)(identity?.Kind ?? ThemeKind.Preset));
            AddOrUpdateValue($"Recent{requested}Id", identity?.Id ?? string.Empty);
            AddOrUpdateValue($"Recent{requested}Type", (int)(identity?.Type ?? TelegramThemeType.Classic));
        }

        /// <summary>
        /// Wears what the 🎨 card points at, and says whether there was anything to wear.
        /// </summary>
        public bool WearRecent(TelegramTheme requested)
        {
            lock (_themeLock)
            {
                if (!TryGetRecent(requested, out ThemeIdentity identity))
                {
                    return false;
                }

                if (identity.Kind == ThemeKind.File)
                {
                    var path = GetThemeFilePath(identity.Id);
                    if (!System.IO.File.Exists(path))
                    {
                        return false;
                    }

                    WearThemeFile(requested, path, true);
                }
                else if (Variants.Has(identity.Type, identity.Id))
                {
                    WearVariant(identity.Type, identity.Id, null, true);
                }
                else
                {
                    return false;
                }

                return true;
            }
        }

        #endregion

        #region Variants and theme files

        public void SaveVariant(TelegramThemeType type, string id, ThemeSettings settings)
        {
            lock (_themeLock)
            {
                // From the key, never from what was passed: the store is keyed on the very thing this
                // field names, so the two can only ever disagree by being wrong.
                var copy = ThemeSettingsStore.Copy(settings);
                copy.BaseTheme = ThemeSettingsStore.ToBuiltInTheme(type);

                Variants.Set(type, id, copy);

                var requested = GetBase(type);
                var worn = GetWornTheme(requested);

                if (worn.Identity == ThemeIdentity.Variant(type, id))
                {
                    worn.Settings = ThemeSettingsStore.Copy(Variants.Get(type, id));
                    SaveWorn(requested, worn);
                }
            }
        }

        public string CreateVariant(TelegramThemeType type, ThemeSettings settings)
        {
            lock (_themeLock)
            {
                var copy = ThemeSettingsStore.Copy(settings);
                copy.BaseTheme = ThemeSettingsStore.ToBuiltInTheme(type);

                return Variants.Create(type, copy);
            }
        }

        /// <summary>
        /// Puts a seeded variant back to <paramref name="defaults"/>. Unless it is worn, that is the
        /// same as having no copy at all.
        /// </summary>
        public void ResetVariant(TelegramThemeType type, string id, ThemeSettings defaults)
        {
            lock (_themeLock)
            {
                if (GetWorn(GetBase(type)) == ThemeIdentity.Variant(type, id))
                {
                    SaveVariant(type, id, defaults);
                }
                else
                {
                    Variants.Remove(type, id);
                }
            }
        }

        /// <summary>
        /// Deletes a variant made with "+", and says whether its base now wears something else.
        /// </summary>
        public bool DeleteVariant(TelegramThemeType type, string id)
        {
            lock (_themeLock)
            {
                var requested = GetBase(type);
                var identity = ThemeIdentity.Variant(type, id);

                Variants.Remove(type, id);

                if (GetLastVariant(type) == id)
                {
                    _container.Remove($"LastVariant{type}");
                }

                if (TryGetRecent(requested, out ThemeIdentity recent) && recent == identity)
                {
                    SetRecent(requested, null);
                }

                if (GetWorn(requested) == identity)
                {
                    WearBuiltIn(type, false);
                    return true;
                }

                return false;
            }
        }

        /// <summary>
        /// Forgets a deleted theme file, and says whether a base now wears something else.
        /// </summary>
        public bool DeleteThemeFile(string path)
        {
            lock (_themeLock)
            {
                var id = GetThemeFileId(path);
                if (id == null)
                {
                    return false;
                }

                ThemeFiles.Remove(FilePrefix, id);

                // Not short-circuited: either base may wear it, and both have to forget it.
                return ForgetThemeFile(TelegramTheme.Light, id) | ForgetThemeFile(TelegramTheme.Dark, id);
            }
        }

        private bool ForgetThemeFile(TelegramTheme requested, string id)
        {
            var identity = ThemeIdentity.File(id);

            if (TryGetRecent(requested, out ThemeIdentity recent) && recent == identity)
            {
                SetRecent(requested, null);
            }

            if (GetWorn(requested) == identity)
            {
                WearPreset(requested, ThemeData.DefaultThemeId, null);
                return true;
            }

            return false;
        }

        private const string FilePrefix = "File";

        public static string GetThemeFileId(string path)
        {
            var name = System.IO.Path.GetFileName(path);
            return string.IsNullOrEmpty(name) ? null : name;
        }

        // Where ThemeService installs them; the id is only the name so that it survives the folder
        // moving, as LocalState does on a reinstall.
        public static string GetThemeFilePath(string id)
        {
            return System.IO.Path.Combine(AppPaths.LocalPath, "themes", id);
        }

        #endregion

        #region Backgrounds

        /// <summary>
        /// The background a theme remembers, and whether it remembers anything at all: a preset never
        /// worn has nothing stored, and shows the one it comes with.
        /// </summary>
        public bool TryGetBackground(TelegramTheme requested, ThemeIdentity identity, out Background background)
        {
            lock (_themeLock)
            {
                var stored = GetStored(requested, identity);
                background = stored?.Background;
                return stored != null;
            }
        }

        private ThemeSettings GetStored(TelegramTheme requested, ThemeIdentity identity)
        {
            return identity.Kind switch
            {
                ThemeKind.Preset => Presets.Get(requested.ToString(), identity.Id),
                ThemeKind.Variant => Variants.Get(identity.Type, identity.Id),
                _ => ThemeFiles.Get(FilePrefix, identity.Id)
            };
        }

        private bool SetBackground(TelegramTheme requested, ThemeIdentity identity, Background background)
        {
            var stored = GetStored(requested, identity);
            if (stored == null && identity.Kind == ThemeKind.Variant)
            {
                return false;
            }

            var updated = ThemeSettingsStore.WithBackground(stored ?? new ThemeSettings(), background);

            switch (identity.Kind)
            {
                case ThemeKind.Preset:
                    Presets.Set(requested.ToString(), identity.Id, updated);
                    break;
                case ThemeKind.Variant:
                    Variants.Set(identity.Type, identity.Id, updated);
                    break;
                default:
                    ThemeFiles.Set(FilePrefix, identity.Id, updated);
                    break;
            }

            var worn = GetWornTheme(requested);
            if (worn.Identity == identity)
            {
                worn.Settings = ThemeSettingsStore.WithBackground(worn.Settings, background);
                SaveWorn(requested, worn);
            }

            return true;
        }

        /// <summary>
        /// Records that a background change is in flight on a session, and which theme it is for, so
        /// the update it produces is written there and a session merely replaying its state is not.
        /// </summary>
        /// <remarks>
        /// The write happens in <see cref="UpdateDefaultBackground"/> rather than here: a local
        /// file uploads asynchronously and the result may only arrive on a later launch, so the
        /// marker is persisted. TDLib holds a background per account while the theme, and with it
        /// the wallpaper, is one app-wide thing here as in every other client - which is why the
        /// session has to be part of the marker rather than ignored.
        /// </remarks>
        public void SetDefaultBackground(int session, bool forDarkTheme)
        {
            lock (_themeLock)
            {
                var key = PendingKey(forDarkTheme);
                var identity = GetWorn(forDarkTheme ? TelegramTheme.Dark : TelegramTheme.Light);

                AddOrUpdateValue(key, session);
                AddOrUpdateValue(key + "Kind", (int)identity.Kind);
                AddOrUpdateValue(key + "Id", identity.Id);
                AddOrUpdateValue(key + "Type", (int)identity.Type);
            }
        }

        /// <summary>
        /// As <see cref="SetDefaultBackground"/>: deleting produces an update too.
        /// </summary>
        public void DeleteDefaultBackground(int session, bool forDarkTheme)
        {
            SetDefaultBackground(session, forDarkTheme);
        }

        /// <summary>
        /// Writes a background onto the theme it was chosen for, or adopts it onto the worn theme if
        /// that has none, and says whether it did either.
        /// </summary>
        public bool UpdateDefaultBackground(int session, bool forDarkTheme, Background background)
        {
            lock (_themeLock)
            {
                var requested = forDarkTheme ? TelegramTheme.Dark : TelegramTheme.Light;
                var key = PendingKey(forDarkTheme);

                ThemeIdentity identity;

                if (GetValueOrDefault(key, -1) == session)
                {
                    identity = GetPending(key);
                    RemovePending(key);
                }
                else
                {
                    identity = GetWorn(requested);

                    // Any other session is replaying what its account happens to hold, which must not
                    // overwrite a wallpaper the user chose. Adopting when there is none is what lets a
                    // fresh install inherit whatever the account already had.
                    if (TryGetBackground(requested, identity, out Background stored) && stored != null)
                    {
                        return false;
                    }
                }

                return SetBackground(requested, identity, background);
            }
        }

        private static string PendingKey(bool forDarkTheme)
        {
            return forDarkTheme ? "PendingBackgroundDark" : "PendingBackgroundLight";
        }

        private ThemeIdentity GetPending(string key)
        {
            return new ThemeIdentity(
                (ThemeKind)GetValueOrDefault(key + "Kind", 0),
                GetValueOrDefault(key + "Id", string.Empty),
                (TelegramThemeType)GetValueOrDefault(key + "Type", 0));
        }

        private void RemovePending(string key)
        {
            _container.Remove(key);
            _container.Remove(key + "Kind");
            _container.Remove(key + "Id");
            _container.Remove(key + "Type");
        }

        #endregion

        #region Migration

        /// <summary>
        /// Moves a production install onto worn themes. Only production keys are read; what beta
        /// builds wrote is dropped. The production keys are left in place, so a downgrade still
        /// finds them.
        /// </summary>
        private void Migrate()
        {
            var version = GetValueOrDefault("AppearanceVersion", 0);
            if (version >= 2)
            {
                return;
            }

            if (version == 0)
            {
                MigrateThemePath();
                DropBeta();

                var light = MigrateBase(TelegramTheme.Light);
                var dark = MigrateBase(TelegramTheme.Dark);

                // An accent picked for a built-in that is not worn is still the user's choice.
                foreach (var type in new[] { TelegramThemeType.Day, TelegramThemeType.Night, TelegramThemeType.Tinted })
                {
                    if (type == light || type == dark)
                    {
                        continue;
                    }

                    if (HasLegacySystemAccent(type))
                    {
                        SaveVariant(type, ThemeData.SystemThemeId, GetSystemVariant(type, null));
                        AddOrUpdateValue($"LastVariant{type}", ThemeData.SystemThemeId);
                    }
                    else if (TryGetLegacyAccent(type, out int accent))
                    {
                        Variants.Create(type, CreateLegacyVariant(type, accent));
                    }
                }
            }
            else
            {
                RepairSystemAccents();
            }

            AddOrUpdateValue("AppearanceVersion", 2);
        }

        // Version 1 read production's "follow the system accent" as black, and created a black
        // variant for it. The production keys are still there to say which ones those were. Each
        // becomes the system variant, which keeps only its background.
        private void RepairSystemAccents()
        {
            foreach (var type in new[] { TelegramThemeType.Day, TelegramThemeType.Night, TelegramThemeType.Tinted })
            {
                if (!HasLegacySystemAccent(type))
                {
                    continue;
                }

                foreach (var id in Variants.GetCreated(type))
                {
                    var stored = Variants.Get(type, id);
                    if (!IsCreatedByMigration(id) || stored == null || stored.AccentColor != 0)
                    {
                        continue;
                    }

                    var requested = GetBase(type);
                    var identity = ThemeIdentity.Variant(type, id);
                    var recent = TryGetRecent(requested, out ThemeIdentity pointer) && pointer == identity;

                    SaveVariant(type, ThemeData.SystemThemeId, GetSystemVariant(type, stored.Background));

                    if (GetWorn(requested) == identity)
                    {
                        WearVariant(type, ThemeData.SystemThemeId, null, recent);
                    }
                    else
                    {
                        AddOrUpdateValue($"LastVariant{type}", ThemeData.SystemThemeId);

                        if (recent)
                        {
                            SetRecent(requested, ThemeIdentity.Variant(type, ThemeData.SystemThemeId));
                        }
                    }

                    // After the pointers moved, so nothing falls back to 🏠 on the way.
                    DeleteVariant(type, id);
                    break;
                }
            }
        }

        // Version 1 ran on an empty store and made at most one variant for each of Day, Night and
        // Tinted, and ids are never reused, so +1 to +3 can only be its own. A black variant the
        // user made later is a choice and is left alone.
        private static bool IsCreatedByMigration(string id)
        {
            return int.TryParse(id.Substring(1), out int number) && number <= 3;
        }

        // The single theme setting of old builds, before light and dark were kept apart.
        private void MigrateThemePath()
        {
            if (TryGetValue(_container, "ThemePath", out string path))
            {
                if (path.EndsWith("Assets\\Themes\\DarkBlue.unigram-theme"))
                {
                    RequestedTheme = TelegramTheme.Dark;
                    AddOrUpdateValue("ThemeTypeDark", (int)TelegramThemeType.Tinted);
                }
                else if (path.Length > 0 && System.IO.File.Exists(path))
                {
                    AddOrUpdateValue($"ThemeType{RequestedTheme}", (int)TelegramThemeType.Custom);
                    AddOrUpdateValue($"ThemeCustom{RequestedTheme}", path);
                }

                _container.Remove("ThemePath");
            }
            else if (TryGetValue(_container, "ThemeType", out int type))
            {
                AddOrUpdateValue($"ThemeType{RequestedTheme}", type);

                if ((TelegramThemeType)type == TelegramThemeType.Custom && TryGetValue(_container, "ThemeCustom", out string custom))
                {
                    AddOrUpdateValue($"ThemeCustom{RequestedTheme}", custom);
                }

                _container.Remove("ThemeCustom");
                _container.Remove("ThemeType");
            }
        }

        // Only beta builds wrote these, and under this model nothing in them is worth carrying.
        private void DropBeta()
        {
            // Copied: deleting while enumerating the live container names is not allowed.
            foreach (var name in new List<string>(_container.ContainerNames))
            {
                if (name == "Variants" || IsBetaPreset(name))
                {
                    _container.DeleteContainer(name);
                }
            }

            foreach (var requested in new[] { TelegramTheme.Light, TelegramTheme.Dark })
            {
                for (var type = TelegramThemeType.Classic; type <= TelegramThemeType.Tinted; type++)
                {
                    _container.Remove($"ThemeEmoji{requested}{type}");
                    _container.Remove($"ThemeVariant{requested}{type}");
                }

                _container.Remove($"ThemeRecentType{requested}");
                _container.Remove($"ThemeRecentId{requested}");

                var pending = PendingKey(requested == TelegramTheme.Dark);
                _container.Remove(pending);
                _container.Remove(pending + "Type");
                _container.Remove(pending + "Id");
                _container.Remove(pending + "Variant");
            }

            _container.Remove("VariantsStore");
            _container.Remove("LegacyAccentsMigrated");
        }

        // "DaySettings", "Day_1F981Settings" and so on: one per built-in and chat theme.
        private static bool IsBetaPreset(string name)
        {
            if (!name.EndsWith("Settings"))
            {
                return false;
            }

            for (var type = TelegramThemeType.Classic; type <= TelegramThemeType.Custom; type++)
            {
                if (name.StartsWith(type.ToString()))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Wears what production showed on one base, and returns the built-in whose accent that
        /// used, if any.
        /// </summary>
        private TelegramThemeType? MigrateBase(TelegramTheme requested)
        {
            var type = (TelegramThemeType)GetValueOrDefault($"ThemeType{requested}", 0);

            if (requested == TelegramTheme.Dark && type is TelegramThemeType.Classic or TelegramThemeType.Day)
            {
                type = TelegramThemeType.Night;
            }
            else if (requested == TelegramTheme.Light && type is TelegramThemeType.Night or TelegramThemeType.Tinted)
            {
                type = TelegramThemeType.Classic;
            }

            // The chat theme came first: it was app-wide, cached without a built-in, and drawn on
            // the base's own, with Classic and theme files tinted as Day and Tinted.
            var name = GetValueOrDefault<string>("ChatThemeName", null);
            if (name != null && _container.TryGetContainer(requested == TelegramTheme.Light ? "ChatThemeLight" : "ChatThemeDark", out ISettingsStore cached))
            {
                var half = ThemeSettingsStore.Load(cached);
                half.BaseTheme = ThemeSettingsStore.ToBuiltInTheme(type switch
                {
                    TelegramThemeType.Classic => TelegramThemeType.Day,
                    TelegramThemeType.Custom => requested == TelegramTheme.Light ? TelegramThemeType.Day : TelegramThemeType.Tinted,
                    _ => type
                });

                WearPreset(requested, name, half);
                return null;
            }

            if (type == TelegramThemeType.Custom)
            {
                var id = GetThemeFileId(GetValueOrDefault($"ThemeCustom{requested}", string.Empty));
                if (id != null && System.IO.File.Exists(GetThemeFilePath(id)))
                {
                    WearThemeFile(requested, GetThemeFilePath(id), true);
                    return null;
                }

                type = requested == TelegramTheme.Light ? TelegramThemeType.Classic : TelegramThemeType.Night;
            }

            if (HasLegacySystemAccent(type))
            {
                WearVariant(type, ThemeData.SystemThemeId, GetSystemVariant(type, null), true);
            }
            else if (TryGetLegacyAccent(type, out int accent))
            {
                WearVariant(type, Variants.Create(type, CreateLegacyVariant(type, accent)), null, true);
            }
            else if (type == ThemeSettingsStore.ToThemeType(GetHouse(requested).BaseTheme, requested))
            {
                WearPreset(requested, ThemeData.DefaultThemeId, null);
            }
            else
            {
                WearBuiltIn(type, false);
            }

            return type;
        }

        // ARGB as an int: ColorEx.ToHex's output, despite the name. Equal to the default is no choice.
        // Zero is not a colour; see HasLegacySystemAccent.
        private bool TryGetLegacyAccent(TelegramThemeType type, out int accent)
        {
            if (TryGetValue(_container, $"{type}Accent", out int argb) && argb != 0)
            {
                accent = ColorEx.FromHex(argb).ToValue();
                return accent != ThemeInfoBase.Accents[type].ToValue();
            }

            accent = 0;
            return false;
        }

        // Production stored "follow the system accent" as default(Color), transparent black, which
        // is zero; a black picked by hand is 0xFF000000.
        private bool HasLegacySystemAccent(TelegramThemeType type)
        {
            return TryGetValue(_container, $"{type}Accent", out int argb) && argb == 0;
        }

        // How production drew an accent: the outgoing bubble derived from it, Night's on its
        // own gradient.
        private static ThemeSettings CreateLegacyVariant(TelegramThemeType type, int accent)
        {
            var settings = new ThemeSettings
            {
                BaseTheme = ThemeSettingsStore.ToBuiltInTheme(type),
                AccentColor = accent,
                OutgoingMessageAccentColor = accent
            };

            if (type == TelegramThemeType.Night)
            {
                settings.OutgoingMessageFill = new BackgroundFillFreeformGradient(new[] { 0x258DE5, 0x4272DF, 0x8146D7, 0x9F3EAA });
            }

            return settings;
        }

        #endregion
    }

    /// <summary>
    /// A theme read from a file. It carries the path and, for a v2 file, the settings of its header;
    /// the key overrides behind it are parsed by <see cref="ThemeCustomInfo"/> on demand and have no
    /// business in settings.dat.
    /// </summary>
    public partial class CustomThemeSettings : ThemeSettings
    {
        public string Path { get; set; }
    }

    /// <summary>
    /// Reads and writes the fields of a <see cref="ThemeSettings"/> that survive a restart, for the
    /// presets, the variants and the theme files.
    /// </summary>
    public static class ThemeSettingsStore
    {
        public static void Save(ISettingsStore container, ThemeSettings settings)
        {
            if (settings != null)
            {
                container.SetValue("BaseTheme", ToId(settings.BaseTheme));
                container.SetValue("AccentColor", settings.AccentColor);
                container.SetValue("HasOutgoingMessageAccentColor", settings.HasOutgoingMessageAccentColor);
                container.SetValue("OutgoingMessageAccentColor", settings.OutgoingMessageAccentColor);
                container.SetValue("OutgoingMessageFill", TdBackground.ToString(settings.OutgoingMessageFill) ?? string.Empty);
                container.SetValue("AnimateOutgoingMessageFill", settings.AnimateOutgoingMessageFill);

                // The link, because a Background carries a Document and that cannot live here. The
                // document is resolved from the name when it is needed; a fill needs no resolving.
                container.SetValue("Background", settings.Background != null
                    ? TdBackground.GetBackgroundLink(settings.Background.Name, settings.Background.Type) ?? string.Empty
                    : string.Empty);

                // The id is not in the link, and it is what InputBackgroundRemote takes: applying
                // this wallpaper to another account is a send, not a search, because of it.
                container.SetValue("BackgroundId", settings.Background?.Id ?? 0L);
                container.SetValue("BackgroundIsDark", settings.Background?.IsDark ?? false);
            }
            else
            {
                container.Remove("BaseTheme");
                container.Remove("AccentColor");
                container.Remove("HasOutgoingMessageAccentColor");
                container.Remove("OutgoingMessageAccentColor");
                container.Remove("OutgoingMessageFill");
                container.Remove("AnimateOutgoingMessageFill");
                container.Remove("Background");
                container.Remove("BackgroundId");
                container.Remove("BackgroundIsDark");
            }
        }

        /// <summary>
        /// What may be stored of <paramref name="settings"/>. The bundled background is only what a
        /// card draws when a theme has none: stored, it would make the theme look as if it had one,
        /// and the theme would never adopt the next updateDefaultBackground.
        /// </summary>
        /// <remarks>
        /// A copy rather than a change: the caller's object is usually the card still on screen.
        /// </remarks>
        public static ThemeSettings Storable(ThemeSettings settings)
        {
            if (settings?.Background is not Background background || !IsBundledBackground(background))
            {
                return settings;
            }

            return WithBackground(settings, null);
        }

        /// <summary>
        /// A copy, keeping a theme file's path: stored and worn settings are never an object the
        /// caller still holds.
        /// </summary>
        public static ThemeSettings Copy(ThemeSettings settings)
        {
            if (settings is CustomThemeSettings custom)
            {
                return new CustomThemeSettings
                {
                    Path = custom.Path,
                    BaseTheme = custom.BaseTheme,
                    AccentColor = custom.AccentColor,
                    HasOutgoingMessageAccentColor = custom.HasOutgoingMessageAccentColor,
                    OutgoingMessageAccentColor = custom.OutgoingMessageAccentColor,
                    OutgoingMessageFill = custom.OutgoingMessageFill,
                    AnimateOutgoingMessageFill = custom.AnimateOutgoingMessageFill,
                    Background = custom.Background
                };
            }

            return new ThemeSettings(settings.BaseTheme, settings.AccentColor, settings.Background, settings.OutgoingMessageFill, settings.AnimateOutgoingMessageFill, settings.HasOutgoingMessageAccentColor, settings.OutgoingMessageAccentColor);
        }

        public static ThemeSettings WithBackground(ThemeSettings settings, Background background)
        {
            var copy = Copy(settings);
            copy.Background = background;
            return copy;
        }

        // Every pattern has a slug except the one bundled with the app, and a stored link without
        // one could not be resolved back into anything. Not the id: the backgrounds page gives the
        // same pattern a sentinel instead of zero.
        public static bool IsBundledBackground(Background background)
        {
            return string.IsNullOrEmpty(background.Name) && background.Type is BackgroundTypePattern;
        }

        public static ThemeSettings Load(ISettingsStore container)
        {
            // Zero is a valid colour, so it cannot double as absent: an outgoing accent that was
            // never written has to read back as the accent, not as black.
            var accent = container.GetValueOrDefault("AccentColor", 0);
            var outgoing = container.GetValueOrDefault("OutgoingMessageAccentColor", accent);

            return new ThemeSettings
            {
                BaseTheme = FromId(container.GetValueOrDefault("BaseTheme", 0)),
                AccentColor = accent,
                // A cache written before td_api carried the flag falls back to what we inferred
                // from it then: an outbox accent that differs from the theme's was a real one.
                HasOutgoingMessageAccentColor = container.GetValueOrDefault("HasOutgoingMessageAccentColor", accent != outgoing),
                OutgoingMessageAccentColor = outgoing,
                OutgoingMessageFill = TdBackground.FromString(container.GetValueOrDefault("OutgoingMessageFill", string.Empty)),
                AnimateOutgoingMessageFill = container.GetValueOrDefault("AnimateOutgoingMessageFill", false),
                Background = LoadBackground(container.GetValueOrDefault("Background", string.Empty),
                    container.GetValueOrDefault("BackgroundId", 0L),
                    container.GetValueOrDefault("BackgroundIsDark", false))
            };
        }

        /// <summary>
        /// The background a link describes, with no document: whoever draws it resolves that from
        /// <see cref="Background.Name"/>, and a fill has nothing to resolve.
        /// </summary>
        /// <summary>
        /// Which built-in a set of settings is based on, falling back to the slot when the server
        /// names one we have no palette for - Arctic, today.
        /// </summary>
        public static TelegramThemeType ToThemeType(BuiltInTheme baseTheme, TelegramTheme requested)
        {
            return baseTheme switch
            {
                BuiltInThemeClassic => TelegramThemeType.Classic,
                BuiltInThemeDay => TelegramThemeType.Day,
                BuiltInThemeNight => TelegramThemeType.Night,
                BuiltInThemeTinted => TelegramThemeType.Tinted,
                _ => requested == TelegramTheme.Dark
                    ? TelegramThemeType.Night
                    : TelegramThemeType.Classic
            };
        }

        public static BuiltInTheme ToBuiltInTheme(TelegramThemeType type)
        {
            return type switch
            {
                TelegramThemeType.Classic => new BuiltInThemeClassic(),
                TelegramThemeType.Day => new BuiltInThemeDay(),
                TelegramThemeType.Night => new BuiltInThemeNight(),
                TelegramThemeType.Tinted => new BuiltInThemeTinted(),
                _ => null
            };
        }

        public static Background LoadBackground(string link, long id, bool dark)
        {
            var type = TdBackground.FromLink(link, out string name);
            if (type == null)
            {
                return null;
            }

            var background = new Background(id, false, dark, name ?? string.Empty, null, type);

            // Builds before Storable wrote the bundled pattern as a nameless link; reading it back
            // as absent is what puts those themes back to adopting.
            return IsBundledBackground(background) ? null : background;
        }

        // An explicit table rather than an ordinal: BuiltInTheme is generated from td_api, so a new
        // member landing in the middle would silently repoint every value already stored. Zero is
        // "absent", which is what a theme saved before this was written reads back as.
        private static int ToId(BuiltInTheme baseTheme)
        {
            return baseTheme switch
            {
                BuiltInThemeClassic => 1,
                BuiltInThemeDay => 2,
                BuiltInThemeNight => 3,
                BuiltInThemeTinted => 4,
                BuiltInThemeArctic => 5,
                _ => 0
            };
        }

        private static BuiltInTheme FromId(int id)
        {
            return id switch
            {
                1 => new BuiltInThemeClassic(),
                2 => new BuiltInThemeDay(),
                3 => new BuiltInThemeNight(),
                4 => new BuiltInThemeTinted(),
                5 => new BuiltInThemeArctic(),
                _ => null
            };
        }
    }

    public enum ThemeKind
    {
        Preset,
        Variant,
        File
    }

    /// <summary>
    /// Which theme a base wears or a card shows: what the UI selects, and where an edit or a
    /// background is written back. <see cref="Type"/> only means something for a variant.
    /// </summary>
    public sealed record ThemeIdentity(ThemeKind Kind, string Id, TelegramThemeType Type)
    {
        public static ThemeIdentity Preset(string emoji)
        {
            return new ThemeIdentity(ThemeKind.Preset, emoji, TelegramThemeType.Classic);
        }

        public static ThemeIdentity Variant(TelegramThemeType type, string id)
        {
            return new ThemeIdentity(ThemeKind.Variant, id, type);
        }

        public static ThemeIdentity File(string name)
        {
            return new ThemeIdentity(ThemeKind.File, name, TelegramThemeType.Classic);
        }
    }

    /// <summary>
    /// Theme settings keyed on a prefix and an id, each in a container of its own.
    /// </summary>
    /// <remarks>
    /// What <see cref="Get"/> returns is the cached instance: copy it before changing anything.
    /// </remarks>
    public partial class ThemeStore : SettingsServiceBase
    {
        private readonly Dictionary<string, ThemeSettings> _settings = new();

        // The variants store is also used directly by the view models, outside AppearanceSettings'
        // own lock, so the cache needs one of its own. Never held while taking that one.
        protected readonly object _lock = new();

        public ThemeStore(ISettingsStore container)
            : base(container)
        {
        }

        /// <summary>
        /// The stored settings, or null when there are none.
        /// </summary>
        public ThemeSettings Get(string prefix, string id)
        {
            var key = ToKey(prefix, id);

            lock (_lock)
            {
                if (_settings.TryGetValue(key, out ThemeSettings value))
                {
                    return value;
                }

                if (_container.TryGetContainer(key, out ISettingsStore container))
                {
                    value = ThemeSettingsStore.Load(container);
                }

                return _settings[key] = value;
            }
        }

        public void Set(string prefix, string id, ThemeSettings value)
        {
            var key = ToKey(prefix, id);
            value = ThemeSettingsStore.Storable(value);

            lock (_lock)
            {
                _settings[key] = value;
                ThemeSettingsStore.Save(_container.GetContainer(key), value);
            }
        }

        public void Remove(string prefix, string id)
        {
            var key = ToKey(prefix, id);

            lock (_lock)
            {
                _settings.Remove(key);
                _container.DeleteContainer(key);
            }
        }

        // Container names stop at 255 characters, and an escape is up to 7 for a single one of the
        // id's: a non-Latin file name of 40 would already throw in GetContainer. Well below that, so
        // the prefix never matters.
        private const int MaximumKeyLength = 128;

        // An id can be an emoji or a file name, and either can hold anything a container name
        // cannot, so everything but ASCII letters and digits is escaped. The trailing underscore
        // ends the escape: without it "_41" + "B" and "_41B" would be the same key.
        private static string ToKey(string prefix, string id)
        {
            var builder = new StringBuilder();
            builder.Append(prefix);
            builder.Append('_');

            for (int i = 0; i < id.Length;)
            {
                // A lone surrogate is escaped as itself: ConvertToUtf32 would throw on it.
                int point;
                if (char.IsSurrogatePair(id, i))
                {
                    point = char.ConvertToUtf32(id, i);
                    i += 2;
                }
                else
                {
                    point = id[i];
                    i++;
                }

                if (point < 0x80 && char.IsLetterOrDigit((char)point))
                {
                    builder.Append((char)point);
                }
                else
                {
                    builder.Append('_');
                    builder.Append(point.ToString("X"));
                    builder.Append('_');
                }
            }

            if (builder.Length <= MaximumKeyLength)
            {
                return builder.ToString();
            }

            // Hashed instead, with a double underscore the escaping can never produce right after
            // the prefix, so the two forms cannot collide. FNV-1a and not GetHashCode: these
            // names are on disk, and GetHashCode changes from one run to the next.
            var hash = 14695981039346656037UL;

            for (int i = 0; i < id.Length; i++)
            {
                hash ^= id[i];
                hash *= 1099511628211UL;
            }

            return prefix + "__" + hash.ToString("X16");
        }
    }

    /// <summary>
    /// The themes page's variants of each built-in. A seeded one takes the id of what it was seeded
    /// from - the house or a chat theme's name; one made with "+" has a generated id, see
    /// <see cref="IsCreated"/>, and is listed in creation order.
    /// </summary>
    public partial class ThemeVariantStore : ThemeStore
    {
        private readonly Dictionary<TelegramThemeType, List<string>> _created = new();

        public ThemeVariantStore(ISettingsStore container)
            : base(container)
        {
        }

        public static bool IsCreated(string id)
        {
            return id.StartsWith('+');
        }

        public ThemeSettings Get(TelegramThemeType type, string id)
        {
            var stored = Get(type.ToString(), id);
            if (stored == null || id != ThemeData.SystemThemeId)
            {
                return stored;
            }

            // Its colours are only ever written from code, so the accent is all that can go stale.
            // Stored again rather than patched on the way out, so a changed accent is a new
            // instance: that is how the themes page tells a card needs redrawing.
            if (stored.AccentColor != AppearanceSettings.GetSystemAccent())
            {
                Set(type, id, AppearanceSettings.GetSystemVariant(type, stored.Background));
                stored = Get(type.ToString(), id);
            }

            return stored;
        }

        public bool Has(TelegramThemeType type, string id)
        {
            return Get(type, id) != null;
        }

        public void Set(TelegramThemeType type, string id, ThemeSettings value)
        {
            Set(type.ToString(), id, value);
        }

        /// <summary>
        /// The variants made with "+", in creation order. A copy: the list can change on another
        /// thread while the caller walks it.
        /// </summary>
        public IReadOnlyList<string> GetCreated(TelegramThemeType type)
        {
            lock (_lock)
            {
                return new List<string>(GetCreatedList(type));
            }
        }

        // Under _lock only.
        private List<string> GetCreatedList(TelegramThemeType type)
        {
            if (_created.TryGetValue(type, out List<string> value))
            {
                return value;
            }

            var stored = GetValueOrDefault($"Created{type}", string.Empty);
            return _created[type] = stored.Length > 0
                ? new List<string>(stored.Split(','))
                : new List<string>();
        }

        public string Create(TelegramThemeType type, ThemeSettings settings)
        {
            lock (_lock)
            {
                var next = GetValueOrDefault("NextId", 1);
                AddOrUpdateValue("NextId", next + 1);

                // Never reused, so a stale pointer to a deleted variant cannot pick up a new one.
                var id = "+" + next;

                var created = GetCreatedList(type);
                created.Add(id);

                AddOrUpdateValue($"Created{type}", string.Join(",", created));
                Set(type, id, settings);

                return id;
            }
        }

        /// <summary>
        /// Drops the stored copy, and for a created variant the variant itself.
        /// </summary>
        public void Remove(TelegramThemeType type, string id)
        {
            lock (_lock)
            {
                Remove(type.ToString(), id);

                if (IsCreated(id))
                {
                    var created = GetCreatedList(type);
                    if (created.Remove(id))
                    {
                        AddOrUpdateValue($"Created{type}", string.Join(",", created));
                    }
                }
            }
        }
    }
}
