using System.Diagnostics;
using System.Runtime.InteropServices;

namespace BanderaOptimize.Services;

public sealed class DiscordOptimizer
{
    private readonly Dictionary<int, ProcessPriorityClass> _saved = new();
    private static readonly string[] DiscordNames = ["Discord", "DiscordCanary", "DiscordPTB", "Update"];

    // Percentage is an intensity preset, not a false promise of a hard CPU quota.
    // Discord's renderer/GPU/video capture are too interdependent for safe arbitrary CPU caps.
    public int Apply(int intensity)
    {
        if (intensity <= 0) { Restore(); return 0; }
        var count = 0;
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (!DiscordNames.Contains(p.ProcessName, StringComparer.OrdinalIgnoreCase)) continue;
                if (!_saved.ContainsKey(p.Id)) _saved[p.Id] = p.PriorityClass;
                p.PriorityClass = intensity switch
                {
                    25 => ProcessPriorityClass.Idle,
                    50 => ProcessPriorityClass.BelowNormal,
                    75 => ProcessPriorityClass.BelowNormal,
                    _ => ProcessPriorityClass.Normal
                };
                SetEcoQos(p.Id, intensity < 100);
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
            try { using var p = Process.GetProcessById(item.Key); if (!p.HasExited) { p.PriorityClass = item.Value; SetEcoQos(item.Key, false); } }
            catch { }
        }
        _saved.Clear();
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
    [StructLayout(LayoutKind.Sequential)] private struct POWER_THROTTLING_STATE { public uint Version, ControlMask, StateMask; }
    [DllImport("kernel32.dll", SetLastError=true)] private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll", SetLastError=true)] private static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll", SetLastError=true)] private static extern bool SetProcessInformation(IntPtr process, int infoClass, ref POWER_THROTTLING_STATE info, uint size);
}