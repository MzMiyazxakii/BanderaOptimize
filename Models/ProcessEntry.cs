namespace BanderaOptimize.Models;
public sealed class ProcessEntry
{
    public int Id { get; init; }
    public string Name { get; init; } = "";
    public string DisplayName => $"{Name}  ·  PID {Id}";
    public override string ToString() => DisplayName;
}