using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using BanderaOptimize.Models;
using BanderaOptimize.Services;

namespace BanderaOptimize;

public partial class MainWindow : Window
{
    private readonly ProcessOptimizer _optimizer = new();
    private readonly DiscordOptimizer _discord = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(5) };
    private int _discordIntensity = 50;
    private bool _enabled;
    private bool _closing;

    public MainWindow()
    {
        InitializeComponent();
        UpdateDiscordPreset();
        RefreshProcesses();
        _timer.Tick += (_, _) => ApplyPass();
        Closing += (_, _) => StopAndRestore();
    }

    private void RefreshProcesses_Click(object sender, RoutedEventArgs e) => RefreshProcesses();

    private void BrowseGame_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "Исполняемые файлы (*.exe)|*.exe|Все файлы (*.*)|*.*",
            Title = "Выбери игру или программу"
        };
        if (dialog.ShowDialog(this) == true)
        {
            GameCombo.SelectedItem = null;
            GameCombo.Text = Path.GetFileNameWithoutExtension(dialog.FileName);
        }
    }

    private string GetGameName() =>
        (GameCombo.SelectedItem as ProcessEntry)?.Name ??
        Path.GetFileNameWithoutExtension(GameCombo.Text.Trim());

    private void RefreshProcesses()
    {
        var currentGame = (GameCombo.SelectedItem as ProcessEntry)?.Name ?? GameCombo.Text;
        var currentExcluded = ExclusionList.SelectedItems.Cast<ProcessEntry>()
            .Select(x => x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var entries = new List<ProcessEntry>();
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (p.Id == Environment.ProcessId ||
                    p.MainWindowHandle == IntPtr.Zero ||
                    string.IsNullOrWhiteSpace(p.MainWindowTitle))
                    continue;

                string? executablePath = null;
                try { executablePath = p.MainModule?.FileName; } catch { }

                var description = string.Empty;
                if (!string.IsNullOrWhiteSpace(executablePath))
                {
                    try
                    {
                        var version = FileVersionInfo.GetVersionInfo(executablePath);
                        description = version.FileDescription ?? version.ProductName ?? string.Empty;
                    }
                    catch { }
                }

                entries.Add(new ProcessEntry
                {
                    Id = p.Id,
                    Name = p.ProcessName,
                    FriendlyName = string.IsNullOrWhiteSpace(description) ? p.ProcessName : description,
                    WindowTitle = p.MainWindowTitle,
                    Icon = ProcessIconProvider.GetIcon(executablePath)
                });
            }
            catch { }
            finally { p.Dispose(); }
        }

        entries = entries
            .GroupBy(x => x.Id)
            .Select(x => x.First())
            .OrderBy(x => x.FriendlyName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Id)
            .ToList();

        GameCombo.ItemsSource = entries;
        ExclusionList.ItemsSource = entries;

        var selected = entries.FirstOrDefault(x =>
            x.Name.Equals(currentGame, StringComparison.OrdinalIgnoreCase));
        if (selected is not null)
            GameCombo.SelectedItem = selected;
        else if (string.IsNullOrWhiteSpace(currentGame))
            GameCombo.SelectedIndex = -1;
        else
        {
            GameCombo.SelectedIndex = -1;
            GameCombo.Text = currentGame;
        }

        foreach (var entry in entries)
            if (currentExcluded.Contains(entry.Name))
                ExclusionList.SelectedItems.Add(entry);

        ActivityText.Text = $"Активных приложений: {entries.Count}";
    }

    private void DiscordPreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && int.TryParse(button.Tag?.ToString(), out var value))
        {
            _discordIntensity = Math.Clamp(value, 0, 100);
            UpdateDiscordPreset();
            if (_enabled) ApplyPass();
        }
    }

    private void UpdateDiscordPreset()
    {
        DiscordPercent.Text = _discordIntensity == 0 ? "ВЫКЛ" : $"{_discordIntensity}%";
        DiscordDescription.Text = _discordIntensity switch
        {
            0 => "Discord не оптимизируется. Его приоритет не меняется.",
            25 => "Лёгкий режим: приоритет Normal. Минимальное вмешательство.",
            50 => "Сбалансированный режим: приоритет Below Normal.",
            75 => "Усиленный режим: Below Normal и отключение динамического повышения приоритета.",
            _ => "Максимальный режим: Idle. Под нагрузкой Discord может заметно тормозить."
        };

        var normal = new SolidColorBrush(Color.FromRgb(38, 53, 75));
        var selected = new SolidColorBrush(Color.FromRgb(124, 58, 237));
        DiscordOffButton.Background = _discordIntensity == 0 ? selected : normal;
        Discord25Button.Background = _discordIntensity == 25 ? selected : normal;
        Discord50Button.Background = _discordIntensity == 50 ? selected : normal;
        Discord75Button.Background = _discordIntensity == 75 ? selected : normal;
        Discord100Button.Background = _discordIntensity == 100 ? selected : normal;
    }

    private void ToggleOptimization_Click(object sender, RoutedEventArgs e)
    {
        if (_enabled) StopAndRestore();
        else StartOptimization();
    }

    private void StartOptimization()
    {
        var gameName = GetGameName();
        if (string.IsNullOrWhiteSpace(gameName))
        {
            MessageBox.Show("Выбери активное приложение из списка или укажи его EXE-файл.",
                "Bandera Optimize", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        _enabled = true;
        GameCombo.IsEnabled = false;
        ExclusionList.IsEnabled = false;
        RefreshProcessesButton.IsEnabled = false;
        BrowseGameButton.IsEnabled = false;
        ToggleButton.Content = "ВЫКЛЮЧИТЬ ОПТИМИЗАЦИЮ";
        ToggleButton.Background = new SolidColorBrush(Color.FromRgb(190, 55, 75));
        StatusDot.Fill = new SolidColorBrush(Color.FromRgb(52, 211, 153));
        StatusText.Text = "ОПТИМИЗАЦИЯ АКТИВНА";
        StatusText.Foreground = new SolidColorBrush(Color.FromRgb(110, 231, 183));
        ActivityText.Text = $"Цель: {gameName}  ·  Discord: {_discordIntensity}%";

        ApplyPass();
        _timer.Start();
    }

    private void ApplyPass()
    {
        if (!_enabled) return;
        var gameName = GetGameName();
        if (string.IsNullOrWhiteSpace(gameName)) return;

        var exclusions = ExclusionList.SelectedItems.Cast<ProcessEntry>()
            .Select(x => x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        exclusions.Add("Discord");
        exclusions.Add("DiscordCanary");
        exclusions.Add("DiscordPTB");

        try
        {
            var boosted = _optimizer.Apply(gameName, exclusions);
            var discordCount = _discord.Apply(_discordIntensity);
            var gameState = boosted > 0 ? "High" : "ожидание запуска";
            ActivityText.Text =
                $"Активно  ·  {gameName}: {gameState}  ·  Discord: {discordCount} процессов  ·  Исключений: {exclusions.Count}";
        }
        catch (Exception ex)
        {
            ActivityText.Text = $"Часть настроек не применена: {ex.Message}";
        }
    }

    private void StopAndRestore()
    {
        if (_closing) return;
        _closing = true;
        _timer.Stop();
        _optimizer.Restore();
        _discord.Restore();
        _enabled = false;

        if (ToggleButton is not null)
        {
            ToggleButton.Content = "ВКЛЮЧИТЬ ОПТИМИЗАЦИЮ";
            ToggleButton.Background = new SolidColorBrush(Color.FromRgb(124, 58, 237));
        }
        if (GameCombo is not null) GameCombo.IsEnabled = true;
        if (ExclusionList is not null) ExclusionList.IsEnabled = true;
        if (RefreshProcessesButton is not null) RefreshProcessesButton.IsEnabled = true;
        if (BrowseGameButton is not null) BrowseGameButton.IsEnabled = true;
        if (StatusDot is not null)
            StatusDot.Fill = new SolidColorBrush(Color.FromRgb(100, 116, 139));
        if (StatusText is not null)
        {
            StatusText.Text = "ОПТИМИЗАЦИЯ ВЫКЛЮЧЕНА";
            StatusText.Foreground = new SolidColorBrush(Color.FromRgb(182, 195, 213));
        }
        if (ActivityText is not null)
            ActivityText.Text = "Настройки процессов восстановлены";
        _closing = false;
    }
}