using System;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Interop;
using System.Windows.Media;

namespace BanderaOptimize;

public partial class CrosshairWindow : Window
{
    private int _offsetX;
    private int _offsetY;
    private string _color = "#FFFF3030";

    public CrosshairWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => ApplyOverlay();
        LocationChanged += (_, _) => KeepTopMost();
    }

    public void Configure(int offsetX, int offsetY, string color)
    {
        _offsetX = Math.Clamp(offsetX, -100, 100);
        _offsetY = Math.Clamp(offsetY, -100, 100);
        _color = string.IsNullOrWhiteSpace(color) ? "#FFFF3030" : color;
        if (IsLoaded) ApplyOverlay();
    }

    private void ApplyOverlay()
    {
        var screen = Screen.FromPoint(System.Windows.Forms.Cursor.Position).Bounds;
        Left = screen.Left + (screen.Width - Width) / 2 + _offsetX;
        Top = screen.Top + (screen.Height - Height) / 2 + _offsetY;

        try
        {
            var parsed = (Color)ColorConverter.ConvertFromString(_color);
            CrosshairDot.Fill = new SolidColorBrush(parsed);
        }
        catch { CrosshairDot.Fill = Brushes.Red; }

        var hwnd = new WindowInteropHelper(this).Handle;
        var style = Native.GetWindowExStyle(hwnd);
        Native.SetWindowExStyle(hwnd, style | Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW |
            Native.WS_EX_NOACTIVATE | Native.WS_EX_TOPMOST);
        Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, (int)Left, (int)Top, (int)Width, (int)Height,
            Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
    }

    private void KeepTopMost()
    {
        if (!IsLoaded) return;
        var hwnd = new WindowInteropHelper(this).Handle;
        Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, (int)Left, (int)Top, (int)Width, (int)Height,
            Native.SWP_NOACTIVATE | Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_SHOWWINDOW);
    }

    private static class Native
    {
        public static readonly IntPtr HWND_TOPMOST = new(-1);
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TRANSPARENT = 0x20;
        public const int WS_EX_TOOLWINDOW = 0x80;
        public const int WS_EX_NOACTIVATE = 0x08000000;
        public const int WS_EX_TOPMOST = 0x00000008;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_SHOWWINDOW = 0x0040;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        public static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
        [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
        [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        public static int GetWindowExStyle(IntPtr h) => GetWindowLong(h, GWL_EXSTYLE);
        public static void SetWindowExStyle(IntPtr h, int s) => SetWindowLong(h, GWL_EXSTYLE, s);
    }
}