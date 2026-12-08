using Microsoft.Win32;

namespace BanderaOptimize.Services;

public static class StartupManager
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppName = "BanderaOptimize";

    public static void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, true)
            ?? Registry.CurrentUser.CreateSubKey(RunKey, true);
        if (enabled)
        {
            var path = Environment.ProcessPath ?? throw new InvalidOperationException("Не удалось определить путь программы.");
            key.SetValue(AppName, $"\\\"{path}\\\"");
        }
        else key.DeleteValue(AppName, false);
    }
}