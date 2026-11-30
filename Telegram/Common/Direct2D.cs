//
// Copyright (c) Fela Ameghino 2015-2026
//
// Distributed under the GNU General Public License v3.0. (See accompanying
// file LICENSE or copy at https://www.gnu.org/licenses/gpl-3.0.txt)
//

using System;
using System.Threading.Tasks;
using Telegram.Native;
using Telegram.Navigation;
using Telegram.Services;
using Telegram.Td.Api;
using Windows.Storage;
using Windows.UI.Composition;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;

namespace Telegram.Common
{
    public static class Direct2D
    {
        [ThreadStatic]
        private static Direct2DDevice _current;

        public static Direct2DDevice Current
        {
            get
            {
                if (_current == null)
                {
                    try
                    {
                        _current = new Direct2DDevice(BootStrapper.Current.Compositor);
                    }
                    catch
                    {
                        Logger.Error(Environment.StackTrace);
                        throw;
                    }
                }

                _current.HandleDeviceLost();
                return _current;
            }
        }

        public static void Release()
        {
            if (_glass != null)
            {
                _current?.ReleaseGraphicsDevice(_glass);
                _glass = null;
            }

            _current?.Dispose();
            _current = null;
        }

        [ThreadStatic]
        private static CompositionGraphicsDevice _glass;

        /// <summary>
        /// The graphics device the glass draws its outlines and rims on (SmoothGlass), apart from
        /// <see cref="Direct2DDevice.Device"/>. A surface takes a slot on a shared atlas page, and a
        /// page goes only once every surface on it has: every bubble's and every reaction's glass
        /// lives as long as its container, so on the view's device it pinned the pages of text,
        /// patterns and masks long gone, and each pinned page is a shared texture that dwm.exe
        /// holds handles for. Registered with the device, so it gets a new rendering device after
        /// a loss like the rest; the view's own device when one cannot be made.
        /// </summary>
        public static CompositionGraphicsDevice GlassDevice
        {
            get
            {
                if (_glass == null)
                {
                    try
                    {
                        _glass = Current.CreateGraphicsDevice();
                    }
                    catch (Exception ex)
                    {
                        Logger.Error(ex);
                    }
                }

                return _glass ?? Current.Device;
            }
        }

        private static Direct2DDevice _shared;
        private static readonly object _sharedLock = new();

        public static Direct2DDevice Shared
        {
            get
            {
                lock (_sharedLock)
                {
                    if (_shared == null)
                    {
                        try
                        {
                            _shared = new Direct2DDevice(null as Compositor);
                        }
                        catch
                        {
                            Logger.Error(Environment.StackTrace);
                            throw;
                        }
                    }

                    _shared.HandleDeviceLost();
                    return _shared;
                }
            }
        }


        public static ImageSource GetBitmap(IClientService clientService, PhotoSize photoSize)
        {
            return GetBitmap(clientService, photoSize.Photo, photoSize.Width, photoSize.Height);
        }

        public static ImageSource GetBitmap(IClientService clientService, File file, int width, int height)
        {
            if (file.Local.IsDownloadingCompleted)
            {
                return UriEx.ToBitmap(file.Local.Path, width, height);
            }
            else if (file.Local.CanBeDownloaded && !file.Local.IsDownloadingActive && clientService != null)
            {
                clientService.DownloadFile(file.Id, 1);
            }

            return null;
        }

        public static async Task<ChatBackgroundPattern> LoadBitmapAsync(File file)
        {
            try
            {
                var item = await StorageFile.GetFileFromPathAsync(file.Local.Path);
                using (var stream = await item.OpenReadAsync())
                {
                    var surface = LoadedImageSurface.StartLoadFromStream(stream);
                    return new ChatBackgroundPattern(surface);
                }
            }
            catch
            {
                return null;
            }
        }

        public static async Task<ChatBackgroundPattern> LoadPatternBitmapAsync(File file, float intensity, bool negative, double rasterizationScale, float minimumHeight)
        {
            return await Current.DrawSvgAsync(file.Local.Path, 1, false, rasterizationScale, minimumHeight);
        }

        public static async void GetBlurred(SoftwareBitmapSource source, string path, float amount = 3)
        {
            try
            {
                var bitmap = await Task.Run(() => Shared.DrawBlurred(path, amount));
                await source.SetBitmapAsync(bitmap);
            }
            catch { }
        }

        public static async void GetBlurred(SoftwareBitmapSource source, byte[] bytes, float amount = 3)
        {
            try
            {
                var bitmap = await Task.Run(() => Shared.DrawBlurred(bytes, amount));
                await source.SetBitmapAsync(bitmap);
            }
            catch { }
        }
    }
}
