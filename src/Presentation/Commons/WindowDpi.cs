using Microsoft.UI.Xaml;
using Windows.Graphics;
using Windows.Win32;
using Windows.Win32.Foundation;
using WinRT.Interop;

namespace Rok.Commons;

/// <summary>
/// Converts logical window sizes to the physical pixels expected by <c>AppWindow.Resize</c>.
/// </summary>
internal static class WindowDpi
{
    private const double DefaultDpi = 96.0;

    internal static double GetScale(Window window)
    {
        try
        {
            uint dpi = PInvoke.GetDpiForWindow(new HWND(WindowNative.GetWindowHandle(window)));

            return dpi > 0 ? dpi / DefaultDpi : 1.0;
        }
        catch (Exception)
        {
            return 1.0;
        }
    }

    internal static SizeInt32 ToPhysical(int width, int height, double scale)
    {
        if (scale <= 0)
            scale = 1.0;

        return new SizeInt32
        {
            Width = (int)Math.Round(width * scale),
            Height = (int)Math.Round(height * scale)
        };
    }
}