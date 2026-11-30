//
// Copyright (c) Fela Ameghino 2015-2026
//
// Distributed under the GNU General Public License v3.0. (See accompanying
// file LICENSE or copy at https://www.gnu.org/licenses/gpl-3.0.txt)
//

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Telegram.Host
{
    /// <summary>
    /// Test hook, from the <c>--no-activate</c> command line switch: windows never take the
    /// foreground, so the app can be driven by <see cref="E2eDriver"/> beside a full-screen app
    /// without stealing its input. The framework creates the window here, so what the Win32 host
    /// did at CreateWindowEx and in its window procedure is done afterwards: the extended style is
    /// added, and a subclass answers a click with MA_NOACTIVATE and hands an activation that got
    /// through anyway straight back to the window that lost it.
    /// </summary>
    internal static unsafe partial class NoActivate
    {
        public static readonly bool IsEnabled = Array.IndexOf(Environment.GetCommandLineArgs(), "--no-activate") >= 0;

        private const int GWL_EXSTYLE = -20;
        private const nuint SubclassId = 0x4E4F4143; // "NOAC"

        public static void Attach(IntPtr hwnd)
        {
            if (!IsEnabled || hwnd == IntPtr.Zero)
            {
                return;
            }

            var style = Win32.GetWindowLongPtrW(hwnd, GWL_EXSTYLE);
            Win32.SetWindowLongPtrW(hwnd, GWL_EXSTYLE, (IntPtr)((long)style | Win32.WS_EX_NOACTIVATE));

            SetWindowSubclass(hwnd, &WindowProc, SubclassId, 0);
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static IntPtr WindowProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam, nuint id, nuint data)
        {
            switch (msg)
            {
                case Win32.WM_MOUSEACTIVATE:
                    return (IntPtr)Win32.MA_NOACTIVATE;

                case Win32.WM_ACTIVATE when ((int)wParam & 0xFFFF) != Win32.WA_INACTIVE && lParam != IntPtr.Zero:
                    // Activated anyway - by a focus change, say - so the foreground goes straight
                    // back to the window that just lost it.
                    Win32.SetForegroundWindow(lParam);
                    break;
            }

            return DefSubclassProc(hwnd, msg, wParam, lParam);
        }

        [LibraryImport("comctl32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool SetWindowSubclass(IntPtr hwnd, delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr, IntPtr, nuint, nuint, IntPtr> proc, nuint id, nuint data);

        [LibraryImport("comctl32.dll")]
        private static partial IntPtr DefSubclassProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
    }
}
