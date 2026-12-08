using System.Windows;
using BanderaOptimize.Models;

namespace BanderaOptimize;

public partial class SettingsWindow : Window
{
    private readonly AppSettings _settings;
    public SettingsWindow(AppSettings settings)
    {
        InitializeComponent();
        _settings = settings;
        AutoAimCheck.IsChecked = settings.AutoAim;
        CrosshairCheck.IsChecked = settings.CheapCrosshair;
        StartupCheck.IsChecked = settings.StartWithWindows;
    }

    private void Done_Click(object sender, RoutedEventArgs e)
    {
        _settings.AutoAim = AutoAimCheck.IsChecked == true;
        _settings.CheapCrosshair = CrosshairCheck.IsChecked == true;
        _settings.StartWithWindows = StartupCheck.IsChecked == true;
        DialogResult = true;
    }
}