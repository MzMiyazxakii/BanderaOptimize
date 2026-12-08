namespace BanderaOptimize.Models;

public sealed class AppSettings
{
    public bool CheapCrosshair { get; set; }
    public bool StartWithWindows { get; set; }
    public int CrosshairOffsetX { get; set; }
    public int CrosshairOffsetY { get; set; }
    public string CrosshairColor { get; set; } = "#FFFF3030";
}