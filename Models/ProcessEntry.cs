using System.Windows.Media;

namespace BanderaOptimize.Models;

public sealed class ProcessEntry
{
    public int Id { get; init; }
    public string Name { get; init; } = "";
    public string FriendlyName { get; init; } = "";
    public string WindowTitle { get; init; } = "";
    public ImageSource? Icon { get; init; }
    public string DisplayName => FriendlyName;
    public override string ToString() => DisplayName;
}