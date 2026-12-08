using System.Diagnostics;

namespace BanderaOptimize.Services;

public sealed class DiscordOptimizer
{
    private readonly Dictionary<int, DiscordSnapshot> _saved = new();
    private static readonly string[] DiscordNames = ["Discord", "DiscordCanary", "DiscordPTB"];

    // Presets adjust scheduling priority only. No hard CPU quota or process-wide EcoQoS:
    // those can damage real-time voice/video work and screen capture.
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
                    _saved[p.Id] = new DiscordSnapshot(p.PriorityClass, p.PriorityBoostEnabled);
                p.PriorityClass = intensity switch
                {
                    25 => ProcessPriorityClass.Normal,
                    50 or 75 => ProcessPriorityClass.BelowNormal,
                    _ => ProcessPriorityClass.Idle
                };
                p.PriorityBoostEnabled = intensity >= 75 ? false : _saved[p.Id].PriorityBoostEnabled;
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
                p.PriorityBoostEnabled = item.Value.PriorityBoostEnabled;
            }
            catch { }
        }
        _saved.Clear();
    }

    private readonly record struct DiscordSnapshot(ProcessPriorityClass Priority, bool PriorityBoostEnabled);
}