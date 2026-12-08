using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;\nusing Microsoft.Win32;
using System.Windows.Threading;
using BanderaOptimize.Models;
using BanderaOptimize.Services;

namespace BanderaOptimize;

public partial class MainWindow : Window
{
    private readonly ProcessOptimizer _optimizer = new();
    private readonly DiscordOptimizer _discord = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(5) };
    private bool _enabled;
    private bool _closing;

    public MainWindow()
    {
        InitializeComponent();
        RefreshProcesses();
        _timer.Tick += (_, _) => ApplyPass();
        Closing += (_, _) => StopAndRestore();
    }

    private void RefreshProcesses_Click(object sender, RoutedEventArgs e) => RefreshProcesses();\n\n    private void BrowseGame_Click(object sender, RoutedEventArgs e)\n    {\n        var dialog = new OpenFileDialog { Filter = "Исполняемые файлы (*.exe)|*.exe|Все файлы (*.*)|*.*", Title = "Выбери игру или программу" };\n        if (dialog.ShowDialog(this) == true) { GameCombo.SelectedItem = null; GameCombo.Text = Path.GetFileNameWithoutExtension(dialog.FileName); }\n    }\n\n    private string GetGameName() => (GameCombo.SelectedItem as ProcessEntry)?.Name ?? Path.GetFileNameWithoutExtension(GameCombo.Text.Trim());

    private void RefreshProcesses()
    {
        var currentGame = (GameCombo.SelectedItem as ProcessEntry)?.Name ?? GameCombo.Text;
        var currentExcluded = ExclusionList.SelectedItems.Cast<ProcessEntry>().Select(x => x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var entries = new List<ProcessEntry>();
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (p.Id == Environment.ProcessId) continue;
                var name = p.ProcessName;
                if (entries.Any(x => x.Id == p.Id)) continue;
                entries.Add(new ProcessEntry { Id = p.Id, Name = name });
            }
            catch { }
            finally { p.Dispose(); }
        }
        entries = entries.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Id).ToList();
        GameCombo.ItemsSource = entries;
        ExclusionList.ItemsSource = entries;
        var selected = entries.FirstOrDefault(x => x.Name.Equals(currentGame, StringComparison.OrdinalIgnoreCase));
        if (selected is not null) GameCombo.SelectedItem = selected;\n        else if (string.IsNullOrWhiteSpace(currentGame)) GameCombo.SelectedItem = entries.FirstOrDefault(x => x.Name.Contains("javaw", StringComparison.OrdinalIgnoreCase));\n        else GameCombo.Text = currentGame;
        foreach (var entry in entries)
            if (currentExcluded.Contains(entry.Name)) ExclusionList.SelectedItems.Add(entry);
        ActivityText.Text = $"Найдено процессов: {entries.Count}";
    }

    private void DiscordSlider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (DiscordPercent is null) return;
        var value = (int)Math.Round(e.NewValue / 25) * 25;
        DiscordPercent.Text = value == 0 ? "ВЫКЛ" : $"{value}%";
        DiscordDescription.Text = value switch
        {
            0 => "Discord не оптимизируется. Его приоритет и режим энергосбережения не меняются.",
            25 => "Лёгкий режим: приоритет Normal, без EcoQoS. Минимальное вмешательство.",
            50 => "Сбалансированный режим: Below Normal + EcoQoS для снижения фоновой активности.",
            75 => "Усиленный режим: Below Normal и отключение динамического повышения приоритета. Возможны задержки.",
            _ => "Максимальный режим: Idle + EcoQoS. Не рекомендуется во время звонков, видео и демонстрации экрана."
        };
    }

    private void ToggleOptimization_Click(object sender, RoutedEventArgs e)
    {
        if (_enabled) StopAndRestore();
        else StartOptimization();
    }

    private void StartOptimization()
    {
        if (GameCombo.SelectedItem is not ProcessEntry game)
        {
            MessageBox.Show("Сначала выбери основную игру или программу.", "Bandera Optimize", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        _enabled = true;
        ToggleButton.Content = "ВЫКЛЮЧИТЬ ОПТИМИЗАЦИЮ";
        ToggleButton.Background = new SolidColorBrush(Color.FromRgb(190, 55, 75));
        StatusDot.Fill = new SolidColorBrush(Color.FromRgb(52, 211, 153));
        StatusText.Text = "ОПТИМИЗАЦИЯ АКТИВНА";
        StatusText.Foreground = new SolidColorBrush(Color.FromRgb(110, 231, 183));
        ActivityText.Text = $"Цель: {gameName}  ·  Discord: {(int)DiscordSlider.Value}%";
        ApplyPass();
        _timer.Start();
    }

    private void ApplyPass()
    {
        if (!_enabled) return;\n        var gameName = GetGameName();\n        if (string.IsNullOrWhiteSpace(gameName)) return;
        var exclusions = ExclusionList.SelectedItems.Cast<ProcessEntry>().Select(x => x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        exclusions.Add("Discord");
        exclusions.Add("DiscordCanary");
        exclusions.Add("DiscordPTB");
        var discordIntensity = (int)DiscordSlider.Value;
        try
        {
            var boosted = _optimizer.Apply(gameName, exclusions);
            var discordCount = _discord.Apply(discordIntensity);
            ActivityText.Text = $"Активно  ·  {gameName}: High  ·  Discord: {discordCount} процессов  ·  Исключений: {exclusions.Count}";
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
        if (StatusDot is not null) StatusDot.Fill = new SolidColorBrush(Color.FromRgb(100, 116, 139));
        if (StatusText is not null)
        {
            StatusText.Text = "ОПТИМИЗАЦИЯ ВЫКЛЮЧЕНА";
            StatusText.Foreground = new SolidColorBrush(Color.FromRgb(182, 195, 213));
        }
        if (ActivityText is not null) ActivityText.Text = "Настройки процессов восстановлены";
        _closing = false;
    }
}