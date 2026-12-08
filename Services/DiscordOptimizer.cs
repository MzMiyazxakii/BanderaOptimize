using System.Diagnostics;
using System.Runtime.InteropServices;

namespace BanderaOptimize.Services;

public sealed class DiscordOptimizer
{
    private readonly Dictionary<int, DiscordSnapshot> _saved = new();
    private static readonly string[] DiscordNames = ["Discord", "DiscordCanary", "DiscordPTB"];

    // This is an optimization-strength preset, not a literal CPU percentage cap.
    public int Apply(int intensity)
    {
        if (intensity <= 0) { Restore(); return 0; }
        var count = 0;
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (!DiscordNames.Contains(p.ProcessName, StringComparer.OrdinalIgnoreCase)) continue;
                if (!_saved.ContainsKey(p.Id))
                    _saved[p.Id] = new DiscordSnapshot(p.PriorityClass, ReadEcoQos(p.Id));
                p.PriorityClass = intensity switch
                {
                    25 => ProcessPriorityClass.Normal,
                    50 or 75 => ProcessPriorityClass.BelowNormal,
                    _ => ProcessPriorityClass.Idle
                };
                SetEcoQos(p.Id, intensity >= 50);
                count++;
            }
            catch { }
            finally { p.Dispose(); }
        }
        return count;
    }

    public void Restore()
    {
        foreach (var item in _saved.ToArray())
        {
            try
            {
                using var p = Process.GetProcessById(item.Key);
                if (p.HasExited) continue;
                p.PriorityClass = item.Value.Priority;
                if (item.Value.EcoQos is bool eco) SetEcoQos(item.Key, eco);
            }
            catch { }
        }
        _saved.Clear();
    }

    private static bool? ReadEcoQos(int pid)
    {
        var h = OpenProcess(0x1000, false, pid);
        if (h == IntPtr.Zero) return null;
        try
        {
            var s = new POWER_THROTTLING_STATE { Version = 1 };
            return GetProcessInformation(h, 4, ref s, (uint)Marshal.SizeOf<POWER_THROTTLING_STATE>()) ? (s.StateMask & 1) != 0 : null;
        }
        finally { CloseHandle(h); }
    }

    private static void SetEcoQos(int pid, bool enabled)
    {
        var h = OpenProcess(0x0200 | 0x1000, false, pid);
        if (h == IntPtr.Zero) return;
        try
        {
            var s = new POWER_THROTTLING_STATE { Version = 1, ControlMask = 1, StateMask = enabled ? 1u : 0u };
            SetProcessInformation(h, 4, ref s, (uint)Marshal.SizeOf<POWER_THROTTLING_STATE>());
        }
        finally { CloseHandle(h); }
    }

    private readonly record struct DiscordSnapshot(ProcessPriorityClass Priority, bool? EcoQos);
    [StructLayout(LayoutKind.Sequential)] private struct POWER_THROTTLING_STATE { public uint Version, ControlMask, StateMask; }
    [DllImport("kernel32.dll", SetLastError=true)] private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll", SetLastError=true)] private static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll", SetLastError=true)] private static extern bool SetProcessInformation(IntPtr process, int infoClass, ref POWER_THROTTLING_STATE info, uint size);
    [DllImport("kernel32.dll", SetLastError=true)] private static extern bool GetProcessInformation(IntPtr process, int infoClass, ref POWER_THROTTLING_STATE info, uint size);
}