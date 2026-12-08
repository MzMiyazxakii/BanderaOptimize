using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Forms;

namespace BanderaOptimize;

public partial class CrosshairWindow : Window
{
    private readonly DispatcherTimer _watcher = new() { Interval = TimeSpan.FromMilliseconds(120) };
    private int _offsetX;
    private int _offsetY;
    private string _color = "#FFFF3030";
    private IntPtr _lastTargetWindow;

    public CrosshairWindow()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            ApplyColor();
            UpdateOverlayPositionAndZOrder();
            _watcher.Tick += (_, _) => UpdateOverlayPositionAndZOrder();
            _watcher.Start();
        };
        Closed += (_, _) => _watcher.Stop();
    }

    public void Configure(int offsetX, int offsetY, string color)
    {
        _offsetX = Math.Clamp(offsetX, -100, 100);
        _offsetY = Math.Clamp(offsetY, -100, 100);
        _color = string.IsNullOrWhiteSpace(color) ? "#FFFF3030" : color;
        if (IsLoaded)
        {
            ApplyColor();
            UpdateOverlayPositionAndZOrder();
        }
    }

    private void ApplyColor()
    {
        try
        {
            var parsed = (Color)ColorConverter.ConvertFromString(_color);
            CrosshairDot.Fill = new SolidColorBrush(parsed);
        }
        catch { CrosshairDot.Fill = Brushes.Red; }
    }

    private void UpdateOverlayPositionAndZOrder()
    {
        if (!IsLoaded || !IsVisible) return;

        var foreground = Native.GetForegroundWindow();
        Native.GetWindowThreadProcessId(foreground, out var foregroundPid);
        var gameIsForeground = false;
        if (foregroundPid != 0)
        {
            try
            {
                using var p = Process.GetProcessById((int)foregroundPid);
                var n = p.ProcessName;
                gameIsForeground = n.Contains("stalzone", StringComparison.OrdinalIgnoreCase) ||
                                   n.Contains("stalcraft", StringComparison.OrdinalIgnoreCase);
            }
            catch { }
        }

        // Follow the monitor containing the active game window. If another app is active,
        // use the monitor containing the pointer so multi-monitor setups remain predictable.
        var monitor = foreground != IntPtr.Zero && gameIsForeground
            ? Screen.FromHandle(foreground)
            : Screen.FromPoint(System.Windows.Forms.Cursor.Position);
        var bounds = monitor.Bounds;
        var targetX = bounds.Left + (bounds.Width - Width) / 2 + _offsetX;
        var targetY = bounds.Top + (bounds.Height - Height) / 2 + _offsetY;

        if (Math.Abs(Left - targetX) > 0.5 || Math.Abs(Top - targetY) > 0.5)
        {
            Left = targetX;
            Top = targetY;
        }

        var hwnd = new WindowInteropHelper(this).Handle;
        var style = Native.GetWindowExStyle(hwnd);
        var desired = style | Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW |
                      Native.WS_EX_NOACTIVATE | Native.WS_EX_TOPMOST;
        if (style != desired) Native.SetWindowExStyle(hwnd, desired);

        // Reassert topmost while the game is active. This helps with borderless/windowed
        // OpenGL presentation where other overlays can otherwise cover the crosshair.
        Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, (int)targetX, (int)targetY,
            (int)Width, (int)Height,
            Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
        _lastTargetWindow = foreground;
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
        public const uint SWP_SHOWWINDOW = 0x0040;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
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