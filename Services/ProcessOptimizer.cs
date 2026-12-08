using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace BanderaOptimize.Services;

public sealed class ProcessOptimizer : IDisposable
{
    private const uint SetInformation = 0x0200, QueryLimitedInformation = 0x1000;
    private const int ProcessPowerThrottling = 4;
    private const uint ExecutionSpeed = 0x1;
    private readonly Dictionary<int, ProcessSnapshot> _original = new();
    private readonly int _sessionId = Process.GetCurrentProcess().SessionId;
    private readonly string _windowsDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
    private readonly HashSet<int> _managed = new();
    private readonly HashSet<string> _protected = new(StringComparer.OrdinalIgnoreCase)
    {
        "System","Registry","smss","csrss","wininit","services","lsass","winlogon","svchost",
        "fontdrvhost","dwm","explorer","audiodg","spoolsv","sihost","RuntimeBroker",
        "SearchHost","StartMenuExperienceHost","ShellExperienceHost","SecurityHealthService",
        "MsMpEng","NisSrv","WmiPrvSE","WUDFHost","dasHost","BthServ","ctfmon","taskhostw",
        "conhost","Idle","taskmgr","ApplicationFrameHost","TextInputHost","SearchIndexer",
        "SearchProtocolHost","SearchFilterHost","LockApp","LogonUI","WidgetService"
    };

    public int Apply(string gameName, IEnumerable<string> excludedNames)
    {
        if (string.IsNullOrWhiteSpace(gameName)) return 0;
        var excluded = new HashSet<string>(excludedNames, StringComparer.OrdinalIgnoreCase)
        {
            gameName, "BanderaOptimize"
        };
        var boosted = 0;

        foreach (var p in Process.GetProcesses())
        {
            try
            {
                var name = p.ProcessName;
                if (_protected.Contains(name)) continue;

                if (_managed.Contains(p.Id))
                {
                    if (name.Equals(gameName, StringComparison.OrdinalIgnoreCase)) boosted++;
                    continue;
                }

                if (p.SessionId != _sessionId) continue;
                var executablePath = p.MainModule?.FileName;
                if (string.IsNullOrWhiteSpace(executablePath) || executablePath.StartsWith(_windowsDirectory, StringComparison.OrdinalIgnoreCase)) continue;

                if (name.Equals(gameName, StringComparison.OrdinalIgnoreCase))
                {
                    Remember(p);
                    if (p.PriorityClass != ProcessPriorityClass.High)
                        p.PriorityClass = ProcessPriorityClass.High;
                    SetEcoQos(p.Id, false);
                    _managed.Add(p.Id);
                    boosted++;
                }
                else if (!excluded.Contains(name))
                {
                    Remember(p);
                    if ((int)p.PriorityClass > (int)ProcessPriorityClass.BelowNormal)
                        p.PriorityClass = ProcessPriorityClass.BelowNormal;
                    SetEcoQos(p.Id, true);
                    _managed.Add(p.Id);
                }
            }
            catch { }
            finally { p.Dispose(); }
        }
        return boosted;
    }

    public void Restore()
    {
        foreach (var pair in _original.ToArray())
        {
            try
            {
                using var p = Process.GetProcessById(pair.Key);
                if (p.HasExited) continue;
                p.PriorityClass = pair.Value.Priority;
                if (pair.Value.PowerState is PowerState state)
                    SetPowerState(pair.Key, state.ControlMask, state.StateMask);
            }
            catch { }
        }
        _original.Clear();
        _managed.Clear();
    }

    private void Remember(Process p)
    {
        if (_original.ContainsKey(p.Id)) return;
        try { _original[p.Id] = new ProcessSnapshot(p.PriorityClass, ReadPowerState(p.Id)); }
        catch { }
    }

    private static PowerState? ReadPowerState(int pid)
    {
        var h = OpenProcess(QueryLimitedInformation, false, pid);
        if (h == IntPtr.Zero) return null;
        try
        {
            var s = new POWER_THROTTLING_STATE { Version = 1 };
            return GetProcessInformation(h, ProcessPowerThrottling, ref s,
                (uint)Marshal.SizeOf<POWER_THROTTLING_STATE>())
                ? new PowerState(s.ControlMask, s.StateMask) : null;
        }
        finally { CloseHandle(h); }
    }

    private static void SetEcoQos(int pid, bool enabled) =>
        SetPowerState(pid, ExecutionSpeed, enabled ? ExecutionSpeed : 0);

    private static void SetPowerState(int pid, uint controlMask, uint stateMask)
    {
        var h = OpenProcess(SetInformation | QueryLimitedInformation, false, pid);
        if (h == IntPtr.Zero) return;
        try
        {
            var s = new POWER_THROTTLING_STATE
            {
                Version = 1,
                ControlMask = controlMask,
                StateMask = stateMask
            };
            SetProcessInformation(h, ProcessPowerThrottling, ref s,
                (uint)Marshal.SizeOf<POWER_THROTTLING_STATE>());
        }
        finally { CloseHandle(h); }
    }

    public void Dispose() => Restore();

    private readonly record struct PowerState(uint ControlMask, uint StateMask);
    private readonly record struct ProcessSnapshot(ProcessPriorityClass Priority, PowerState? PowerState);
    [StructLayout(LayoutKind.Sequential)]
    private struct POWER_THROTTLING_STATE { public uint Version, ControlMask, StateMask; }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetProcessInformation(IntPtr process, int infoClass,
        ref POWER_THROTTLING_STATE info, uint size);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetProcessInformation(IntPtr process, int infoClass,
        ref POWER_THROTTLING_STATE info, uint size);
}