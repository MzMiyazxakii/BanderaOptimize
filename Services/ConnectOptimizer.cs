using System.IO;
using System.Diagnostics;
using System.Security.Principal;

namespace BanderaOptimize.Services;

public sealed class ConnectOptimizer
{
    private const string GamePolicy = "BanderaOptimize_CONNECT_GAME";
    private const string BackgroundPrefix = "BanderaOptimize_CONNECT_BG_";
    private readonly List<string> _createdPolicies = new();

    public bool IsAdministrator =>
        new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);

    public void Apply(string gameExe, IEnumerable<string> backgroundExes)
    {
        if (!IsAdministrator)
            throw new InvalidOperationException("Для сетевых QoS-политик запусти BanderaOptimize от имени администратора.");

        Restore();
        RunPowerShell($"New-NetQosPolicy -Name '{GamePolicy}' -AppPathNameMatchCondition '{Escape(gameExe)}' -DSCPAction 46 -PolicyStore ActiveStore -ErrorAction Stop");
        _createdPolicies.Add(GamePolicy);

        var index = 0;
        foreach (var exe in backgroundExes.Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (string.Equals(exe, gameExe, StringComparison.OrdinalIgnoreCase)) continue;
            var name = BackgroundPrefix + (++index);
            RunPowerShell($"New-NetQosPolicy -Name '{name}' -AppPathNameMatchCondition '{Escape(exe)}' -ThrottleRateActionBitsPerSecond 5000000 -PolicyStore ActiveStore -ErrorAction Stop");
            _createdPolicies.Add(name);
        }
    }

    public void Restore()
    {
        if (_createdPolicies.Count == 0) return;
        if (IsAdministrator)
        {
            foreach (var name in _createdPolicies.ToArray())
            {
                try { RunPowerShell($"Remove-NetQosPolicy -Name '{name}' -PolicyStore ActiveStore -Confirm:$false -ErrorAction Stop"); }
                catch { }
            }
        }
        _createdPolicies.Clear();
    }

    private static string Escape(string value) => value.Replace("'", "''");

    private static void RunPowerShell(string command)
    {
        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"" + command.Replace("\"", "\\\"") + "\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true
        }) ?? throw new InvalidOperationException("Не удалось запустить PowerShell.");
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(error) ? "Windows не приняла QoS-политику." : error.Trim());
    }
}
