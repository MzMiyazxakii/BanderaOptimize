using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using BanderaOptimize.Models;
using BanderaOptimize.Services;
using Forms = System.Windows.Forms;
using Microsoft.Web.WebView2.Wpf;

namespace BanderaOptimize;

public partial class MainWindow : Window
{
    private readonly ProcessOptimizer _optimizer = new();
    private readonly DiscordOptimizer _discord = new();
    private readonly ConnectOptimizer _connect = new();
    private bool _connectEnabled;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(5) };
    private int _discordIntensity = 50;
    private bool _enabled;
    private bool _closing;
    private bool _allowExit;
    private readonly AppSettings _appSettings = AppSettingsStore.Load();
    private Forms.NotifyIcon? _trayIcon;
    private CrosshairWindow? _crosshairWindow;
    private bool _settingsInitialized;
    private WebView2? _stalzoneBrowser;
    private bool _stalzoneInitializing;

    public MainWindow()
    {
        InitializeComponent();
        StartupCheck.IsChecked = _appSettings.StartWithWindows;
        CrosshairCheck.IsChecked = _appSettings.CheapCrosshair;
        CrosshairXSlider.Value = _appSettings.CrosshairOffsetX;
        CrosshairYSlider.Value = _appSettings.CrosshairOffsetY;
        UpdateCrosshairColorPreview();
        UpdateDiscordPreset();
        RefreshProcesses();
        _timer.Tick += (_, _) => ApplyPass();
        InitializeTrayIcon();
        _settingsInitialized = true;
        ApplyGameSettings();
        Closing += MainWindow_Closing;
    }



    private void MainTabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is TabControl tabs && ReferenceEquals(tabs.SelectedItem, StalzoneTab))
            _ = NavigateStalzoneAsync("https://stalzone.wiki/items");
    }

    private async void StalzoneItems_Click(object sender, RoutedEventArgs e)
    {
        await NavigateStalzoneAsync("https://stalzone.wiki/items");
    }

    private async void StalzoneBuilds_Click(object sender, RoutedEventArgs e)
    {
        await NavigateStalzoneAsync("https://stalzone.wiki/builds-calculator");
    }

    private async void StalzoneReload_Click(object sender, RoutedEventArgs e)
    {
        if (_stalzoneBrowser?.CoreWebView2 is not null)
        {
            _stalzoneBrowser.Reload();
            StalzoneStatus.Text = "Страница обновляется...";
        }
        else
        {
            await NavigateStalzoneAsync("https://stalzone.wiki/items");
        }
    }

    private async Task NavigateStalzoneAsync(string url)
    {
        if (_stalzoneBrowser?.CoreWebView2 is not null)
        {
            _stalzoneBrowser.CoreWebView2.Navigate(url);
            StalzoneStatus.Text = url.Contains("builds-calculator", StringComparison.OrdinalIgnoreCase)
                ? "Калькулятор сборок STALZONE Wiki"
                : "База предметов STALZONE Wiki";
            return;
        }

        if (_stalzoneInitializing) return;
        _stalzoneInitializing = true;
        StalzoneStatus.Text = "Подключение к STALZONE Wiki...";
        StalzoneLoadingText.Text = "Загружаю встроенный браузер и данные сайта...";
        try
        {
            var browser = new WebView2
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                DefaultBackgroundColor = System.Drawing.Color.FromArgb(13, 16, 17)
            };
            _stalzoneBrowser = browser;
            StalzoneBrowserHost.Children.Clear();
            StalzoneBrowserHost.Children.Add(browser);
            await browser.EnsureCoreWebView2Async();
            browser.CoreWebView2.Settings.AreDefaultContextMenusEnabled = true;
            browser.CoreWebView2.Settings.IsStatusBarEnabled = false;
            browser.Source = new Uri(url);
            StalzoneStatus.Text = "Подключено к STALZONE Wiki";
        }
        catch (Exception ex)
        {
            _stalzoneBrowser = null;
            StalzoneBrowserHost.Children.Clear();
            StalzoneLoadingText.Text =
                "Не удалось запустить встроенный браузер: " + ex.Message +
                "\n\nУстанови Microsoft Edge WebView2 Runtime и повторно открой вкладку STALZONE.";
            StalzoneBrowserHost.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(18, 26, 39)),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(24),
                Child = new TextBlock
                {
                    Text = StalzoneLoadingText.Text,
                    Foreground = new SolidColorBrush(Color.FromRgb(170, 184, 204)),
                    FontSize = 13,
                    TextWrapping = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center
                }
            });
            StalzoneStatus.Text = "Ошибка подключения к встроенному браузеру";
        }
        finally
        {
            _stalzoneInitializing = false;
        }
    }

    private void CrosshairCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (!_settingsInitialized) return;
        _appSettings.CheapCrosshair = CrosshairCheck.IsChecked == true;
        try
        {
            AppSettingsStore.Save(_appSettings);
            ApplyGameSettings();
            SettingsSaveStatus.Text = _appSettings.CheapCrosshair
                ? "Прицел включён и отображается поверх окон."
                : "Прицел выключен.";
        }
        catch (Exception ex)
        {
            SettingsSaveStatus.Text = "Не удалось применить прицел: " + ex.Message;
        }
    }

    private void InitializeTrayIcon()
    {
        var iconPath = Environment.ProcessPath;
        var tray = new Forms.NotifyIcon
        {
            Text = "Bandera Optimize",
            Icon = !string.IsNullOrWhiteSpace(iconPath) ? System.Drawing.Icon.ExtractAssociatedIcon(iconPath) : System.Drawing.SystemIcons.Application,
            Visible = true
        };
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Открыть", null, (_, _) => ShowFromTray());
        menu.Items.Add("Выход", null, (_, _) => ExitApplication());
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += (_, _) => ShowFromTray();
        _trayIcon = tray;
    }

    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!_allowExit)
        {
            e.Cancel = true;
            Hide();
            _trayIcon?.ShowBalloonTip(1500, "Bandera Optimize", "Программа продолжает работать в системном трее.", Forms.ToolTipIcon.Info);
            return;
        }
        StopAndRestore();
        _crosshairWindow?.Close();
        if (_trayIcon is not null) { _trayIcon.Visible = false; _trayIcon.Dispose(); _trayIcon = null; }
    }

    private void ShowFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    private void ExitApplication()
    {
        _allowExit = true;
        Close();
        System.Windows.Application.Current.Shutdown();
    }

    private void SaveInlineSettings_Click(object sender, RoutedEventArgs e)
    {
        _appSettings.StartWithWindows = StartupCheck.IsChecked == true;
        _appSettings.CheapCrosshair = CrosshairCheck.IsChecked == true;
        _appSettings.CrosshairOffsetX = (int)CrosshairXSlider.Value;
        _appSettings.CrosshairOffsetY = (int)CrosshairYSlider.Value;
        try
        {
            StartupManager.SetEnabled(_appSettings.StartWithWindows);
            AppSettingsStore.Save(_appSettings);
            ApplyGameSettings();
            SettingsSaveStatus.Text = "Настройки сохранены.";
        }
        catch (Exception ex)
        {
            SettingsSaveStatus.Text = "Не удалось сохранить: " + ex.Message;
        }
    }

    private void OpenSettings_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SettingsWindow(_appSettings) { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            try
            {
                StartupManager.SetEnabled(_appSettings.StartWithWindows);
                AppSettingsStore.Save(_appSettings);
                ApplyGameSettings();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось применить настройку: " + ex.Message,
                    "Настройки", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }

    private void CrosshairOffset_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (CrosshairXValue is null || CrosshairYValue is null) return;
        CrosshairXValue.Text = $"{(int)CrosshairXSlider.Value} px";
        CrosshairYValue.Text = $"{(int)CrosshairYSlider.Value} px";
        _appSettings.CrosshairOffsetX = (int)CrosshairXSlider.Value;
        _appSettings.CrosshairOffsetY = (int)CrosshairYSlider.Value;
        if (_crosshairWindow is not null)
            _crosshairWindow.Configure(_appSettings.CrosshairOffsetX, _appSettings.CrosshairOffsetY, _appSettings.CrosshairColor);
    }

    private void ChooseCrosshairColor_Click(object sender, RoutedEventArgs e)
    {
        using var picker = new Forms.ColorDialog { FullOpen = true, Color = System.Drawing.ColorTranslator.FromHtml(_appSettings.CrosshairColor) };
        if (picker.ShowDialog() != Forms.DialogResult.OK) return;
        var c = picker.Color;
        _appSettings.CrosshairColor = $"#FF{c.R:X2}{c.G:X2}{c.B:X2}";
        UpdateCrosshairColorPreview();
        _crosshairWindow?.Configure(_appSettings.CrosshairOffsetX, _appSettings.CrosshairOffsetY, _appSettings.CrosshairColor);
    }

    private void UpdateCrosshairColorPreview()
    {
        try
        {
            var color = (Color)ColorConverter.ConvertFromString(_appSettings.CrosshairColor);
            CrosshairColorPreview.Background = new SolidColorBrush(color);
            CrosshairColorText.Text = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
        }
        catch
        {
            _appSettings.CrosshairColor = "#FFFF3030";
            CrosshairColorPreview.Background = Brushes.Red;
            CrosshairColorText.Text = "#FF3030";
        }
        if (CrosshairXValue is not null) CrosshairXValue.Text = $"{_appSettings.CrosshairOffsetX} px";
        if (CrosshairYValue is not null) CrosshairYValue.Text = $"{_appSettings.CrosshairOffsetY} px";
    }

    private void ApplyGameSettings()
    {
        if (_appSettings.CheapCrosshair)
        {
            if (_crosshairWindow is null)
            {
                _crosshairWindow = new CrosshairWindow();
                _crosshairWindow.Configure(_appSettings.CrosshairOffsetX, _appSettings.CrosshairOffsetY, _appSettings.CrosshairColor);
                _crosshairWindow.Show();
            }
            else
            {
                _crosshairWindow.Configure(_appSettings.CrosshairOffsetX, _appSettings.CrosshairOffsetY, _appSettings.CrosshairColor);
                if (!_crosshairWindow.IsVisible) _crosshairWindow.Show();
            }
        }
        else
        {
            _crosshairWindow?.Close();
            _crosshairWindow = null;
        }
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
        ConnectGameCombo.ItemsSource = entries;
        ConnectExclusionList.ItemsSource = entries;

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


    private void RefreshConnectProcesses_Click(object sender, RoutedEventArgs e) => RefreshProcesses();

    private void ToggleConnect_Click(object sender, RoutedEventArgs e)
    {
        if (_connectEnabled)
        {
            _connect.Restore();
            _connectEnabled = false;
            ConnectStatus.Text = "CONNECT выключен — QoS-политики удалены";
            ConnectToggleButton.Content = "ВКЛЮЧИТЬ CONNECT";
            ConnectToggleButton.Background = new SolidColorBrush(Color.FromRgb(124, 58, 237));
            return;
        }

        if (ConnectGameCombo.SelectedItem is not ProcessEntry game)
        {
            MessageBox.Show("Выбери запущенную игру из списка.", "CONNECT",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            using var gameProcess = Process.GetProcessById(game.Id);
            var gamePath = gameProcess.MainModule?.FileName;
            if (string.IsNullOrWhiteSpace(gamePath))
                throw new InvalidOperationException("Не удалось определить EXE игры.");

            var excluded = ConnectExclusionList.SelectedItems.Cast<ProcessEntry>()
                .Select(x => x.Id).ToHashSet();
            var background = new List<string>();
            foreach (var entry in (ConnectGameCombo.ItemsSource as IEnumerable<ProcessEntry>) ?? [])
            {
                if (entry.Id == game.Id || excluded.Contains(entry.Id)) continue;
                try
                {
                    using var p = Process.GetProcessById(entry.Id);
                    var path = p.MainModule?.FileName;
                    if (!string.IsNullOrWhiteSpace(path)) background.Add(path);
                }
                catch { }
            }

            _connect.Apply(gamePath, background);
            _connectEnabled = true;
            ConnectStatus.Text = $"Активно: {game.FriendlyName} · DSCP 46 · фоновые приложения ограничены";
            ConnectToggleButton.Content = "ВЫКЛЮЧИТЬ CONNECT";
            ConnectToggleButton.Background = new SolidColorBrush(Color.FromRgb(190, 55, 75));
            ConnectDiagnostics.Text = "QoS-политики применены. Проверка IP-узлов доступна отдельно. Реальный игровой ping зависит также от сервера и маршрута провайдера.";
        }
        catch (Exception ex)
        {
            _connect.Restore();
            MessageBox.Show(ex.Message, "CONNECT", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ScanConnectRoute_Click(object sender, RoutedEventArgs e)
    {
        if (ConnectGameCombo.SelectedItem is not ProcessEntry game)
        {
            ConnectDiagnostics.Text = "Сначала выбери запущенную игру.";
            return;
        }

        try
        {
            var endpoints = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using var netstat = Process.Start(new ProcessStartInfo
            {
                FileName = "netstat.exe", Arguments = "-n",
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true
            })!;
            var output = netstat.StandardOutput.ReadToEnd();
            netstat.WaitForExit();
            using var target = Process.GetProcessById(game.Id);
            var pid = target.Id.ToString();
            // netstat -ano includes PID; collect established TCP endpoints owned by the selected process.
            using var detailed = Process.Start(new ProcessStartInfo
            {
                FileName = "netstat.exe", Arguments = "-ano",
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true
            })!;
            var lines = detailed.StandardOutput.ReadToEnd().Split('\n');
            detailed.WaitForExit();
            foreach (var line in lines)
            {
                var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 5 || parts[^1] != pid) continue;
                var remote = parts.Length >= 5 ? parts[^2] : "";
                if (remote.StartsWith("[") && remote.Contains("]"))
                    remote = remote[1..remote.IndexOf(']')];
                else if (remote.Count(ch => ch == ':') == 1)
                    remote = remote[..remote.LastIndexOf(':')];
                if (System.Net.IPAddress.TryParse(remote, out var ip) &&
                    !System.Net.IPAddress.IsLoopback(ip) &&
                    !ip.ToString().StartsWith("0.") &&
                    !ip.IsIPv6LinkLocal)
                    endpoints.Add(ip.ToString());
            }

            if (endpoints.Count == 0)
            {
                ConnectDiagnostics.Text = "Не найдены удалённые TCP-узлы этого процесса. Игра может использовать UDP — его удалённые адреса Windows netstat обычно не показывает. Подключись к матчу и повтори проверку.";
                return;
            }

            var results = new List<(string Ip, string Ping)>();
            foreach (var ip in endpoints.Take(8))
            {
                try
                {
                    using var ping = Process.Start(new ProcessStartInfo
                    {
                        FileName = "ping.exe", Arguments = $"-n 2 -w 900 {ip}",
                        UseShellExecute = false, CreateNoWindow = true,
                        RedirectStandardOutput = true
                    })!;
                    var text = ping.StandardOutput.ReadToEnd();
                    ping.WaitForExit();
                    var match = System.Text.RegularExpressions.Regex.Match(text, @"Average = ([0-9]+)ms|Среднее = ([0-9]+)мс");
                    results.Add((ip, match.Success ? (match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value) + " ms" : "ICMP без ответа"));
                }
                catch { results.Add((ip, "ошибка проверки")); }
            }
            ConnectDiagnostics.Text = "Найденные TCP-узлы (ICMP — не игровой ping):\n" +
                string.Join("\n", results.Select(x => $"{x.Ip}  —  {x.Ping}")) +
                "\n\nRoblox и часть игровых клиентов используют UDP; для них список может быть неполным.";
        }
        catch (Exception ex) { ConnectDiagnostics.Text = "Ошибка диагностики: " + ex.Message; }
    }

    private void StopAndRestore()
    {
        if (_closing) return;
        _closing = true;
        _timer.Stop();
        _optimizer.Restore();
        _connect.Restore();
        _connectEnabled = false;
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