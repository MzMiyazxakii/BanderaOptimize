using System.Diagnostics;
using System.Runtime.InteropServices;

namespace BanderaOptimize.Services;

public sealed class ProcessOptimizer : IDisposable
{
    private const uint PROCESS_SET_INFORMATION = 0x0200;
    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
    private const uint PROCESS_MODE_BACKGROUND_BEGIN = 0x00100000;
    private const int ProcessPowerThrottling = 4;
    private const uint PROCESS_POWER_THROTTLING_CURRENT_VERSION = 1;
    private const uint PROCESS_POWER_THROTTLING_EXECUTION_SPEED = 0x1;
    private const uint PROCESS_POWER_THROTTLING_IGNORE_TIMER_RESOLUTION = 0x4;
    private readonly Dictionary<int, ProcessSnapshot> _original = new();
    private readonly HashSet<int> _managed = new();
    private readonly HashSet<string> _protected = new(StringComparer.OrdinalIgnoreCase)
    {
        "System","Registry","smss","csrss","wininit","services","lsass","winlogon","svchost",
        "fontdrvhost","dwm","explorer","audiodg","spoolsv","sihost","RuntimeBroker",
        "SearchHost","StartMenuExperienceHost","ShellExperienceHost","SecurityHealthService",
        "MsMpEng","NisSrv","WmiPrvSE","WUDFHost","dasHost","BthServ","ctfmon","taskhostw",
        "conhost","Idle"
    };

    public int Apply(string gameName, IEnumerable<string> excludedNames, string discordName, bool discordEnabled)
    {
        if (string.IsNullOrWhiteSpace(gameName)) return 0;
        var excluded = new HashSet<string>(excludedNames, StringComparer.OrdinalIgnoreCase);
        excluded.Add(gameName);
        var changed = 0;
        foreach (var process in Process.GetProcesses())
        {
            try
            {
                var name = process.ProcessName;
                if (_protected.Contains(name) || name.Equals("BanderaOptimize", StringComparison.OrdinalIgnoreCase)) continue;
                if (name.Equals(discordName, StringComparison.OrdinalIgnoreCase) && !discordEnabled) continue;
                if (excluded.Contains(name)) continue;
                if (name.Equals(gameName, StringComparison.OrdinalIgnoreCase))
                {
                    Remember(process);
                    if (process.PriorityClass != ProcessPriorityClass.High)
                        process.PriorityClass = ProcessPriorityClass.High;
                    SetEcoQos(process.Id, false);
                    _managed.Add(process.Id);
                    changed++;
                }
                else
                {
                    Remember(process);
                    if (process.PriorityClass > ProcessPriorityClass.BelowNormal)
                        process.PriorityClass = ProcessPriorityClass.BelowNormal;
                    SetEcoQos(process.Id, true);
                    _managed.Add(process.Id);
                }
            }
            catch { }
            finally { process.Dispose(); }
        }
        return changed;
    }

    public void Restore()
    {
        foreach (var pair in _original.ToArray())
        {
            try
            {
                using var p = Process.GetProcessById(pair.Key);
                if (!p.HasExited)
                {
                    p.PriorityClass = pair.Value.Priority;
                    SetEcoQos(pair.Key, pair.Value.EcoQos);
                }
            }
            catch { }
        }
        _original.Clear();
        _managed.Clear();
    }

    private void Remember(Process p)
    {
        if (_original.ContainsKey(p.Id)) return;
        try { _original[p.Id] = new ProcessSnapshot(p.PriorityClass, false); } catch { }
    }

    private static void SetEcoQos(int pid, bool enabled)
    {
        IntPtr h = OpenProcess(PROCESS_SET_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (h == IntPtr.Zero) return;
        try
        {
            var state = new POWER_THROTTLING_STATE
            {
                Version = PROCESS_POWER_THROTTLING_CURRENT_VERSION,
                ControlMask = PROCESS_POWER_THROTTLING_EXECUTION_SPEED,
                StateMask = enabled ? PROCESS_POWER_THROTTLING_EXECUTION_SPEED : 0
            };
            SetProcessInformation(h, ProcessPowerThrottling, ref state, (uint)Marshal.SizeOf<POWER_THROTTLING_STATE>());
        }
        finally { CloseHandle(h); }
    }

    public void Dispose() => Restore();
    private readonly record struct ProcessSnapshot(ProcessPriorityClass Priority, bool EcoQos);
    [StructLayout(LayoutKind.Sequential)]
    private struct POWER_THROTTLING_STATE { public uint Version; public uint ControlMask; public uint StateMask; }
    [DllImport("kernel32.dll", SetLastError=true)] private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll", SetLastError=true)] private static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll", SetLastError=true)] private static extern bool SetProcessInformation(IntPtr process, int infoClass, ref POWER_THROTTLING_STATE info, uint size);
}