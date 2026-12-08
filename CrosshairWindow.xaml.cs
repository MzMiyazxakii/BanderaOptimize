using System.Windows;
using System.Windows.Forms;
using System.Windows.Interop;

namespace BanderaOptimize;

public partial class CrosshairWindow : Window
{
    public CrosshairWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => CenterOnScreen();
    }

    private void CenterOnScreen()
    {
        var area = Screen.FromPoint(System.Windows.Forms.Cursor.Position).Bounds;
        Left = area.Left + (area.Width - Width) / 2;
        Top = area.Top + (area.Height - Height) / 2;
        var hwnd = new WindowInteropHelper(this).Handle;
        Native.SetWindowExStyle(hwnd, Native.GetWindowExStyle(hwnd) | Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE);
    }

    private static class Native
    {
        public const int WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000, GWL_EXSTYLE = -20;
        [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
        public static int GetWindowExStyle(IntPtr h) => GetWindowLong(h, GWL_EXSTYLE);
        public static void SetWindowExStyle(IntPtr h, int s) => SetWindowLong(h, GWL_EXSTYLE, s);
    }
}