using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using CleanSlate.Actions;
using CleanSlate.Controls;
using CleanSlate.Core;
using CleanSlate.Logging;
using Wpf.Ui.Controls;

namespace CleanSlate;

public partial class MainWindow : FluentWindow
{
    private readonly List<ActionChecklistItem> _items = new();
    private readonly RestartRequirementTracker _restartTracker = new();
    private bool _isRunning;
    private bool _restartPending;

    public MainWindow()
    {
        InitializeComponent();
        ThemeManager.ThemeChanged += OnThemeChanged;

        PopulateChecklist();
        UpdateThemeLabel();
        UpdateButtonStates();

        LogOutput.AppendInfo($"{AppContextInfo.AppName} v{AppContextInfo.Version} — select actions, then Dry Run or Execute.");
        LogOutput.AppendInfo("Dry Run previews changes without modifying anything; Execute asks first.");
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (_isRunning)
        {
            e.Cancel = true;
            LogOutput.AppendInfo("A run is in progress — wait for it to finish before closing.");
            return;
        }

        ThemeManager.ThemeChanged -= OnThemeChanged;
        base.OnClosing(e);
    }

    private void PopulateChecklist()
    {
        _items.Clear();

        foreach (var action in ResetActionRegistry.GetActions())
        {
            var item = new ActionChecklistItem
            {
                Action = action,
                IsChecked = false,
            };
            item.CheckedChanged += (_, _) => UpdateButtonStates();
            _items.Add(item);
        }

        ChecklistItems.ItemsSource = _items;
    }

    private void SelectAllButton_Click(object sender, RoutedEventArgs e) => SetAllChecked(true);

    private void SelectNoneButton_Click(object sender, RoutedEventArgs e) => SetAllChecked(false);

    private void ThemeButton_Click(object sender, RoutedEventArgs e) => ThemeManager.Toggle();

    private void SetAllChecked(bool value)
    {
        if (_isRunning) return;

        foreach (var item in _items)
        {
            item.IsChecked = value;
        }

        UpdateButtonStates();
    }

    private List<IResetAction> GetSelectedActions() =>
        _items.Where(item => item.IsChecked && item.Action is not null)
              .Select(item => item.Action!)
              .ToList();

    private void UpdateButtonStates()
    {
        bool anySelected = _items.Any(item => item.IsChecked);

        DryRunButton.Visibility = _restartPending ? Visibility.Collapsed : Visibility.Visible;
        ExecuteButton.Visibility = _restartPending ? Visibility.Collapsed : Visibility.Visible;
        RestartNowButton.Visibility = _restartPending ? Visibility.Visible : Visibility.Collapsed;

        DryRunButton.IsEnabled = !_isRunning && anySelected && !_restartPending;
        ExecuteButton.IsEnabled = !_isRunning && anySelected && !_restartPending;
        RestartNowButton.IsEnabled = !_isRunning && _restartPending;
        SelectAllButton.IsEnabled = !_isRunning;
        SelectNoneButton.IsEnabled = !_isRunning;
        ThemeButton.IsEnabled = !_isRunning;
        ChecklistItems.IsEnabled = !_isRunning;

        if (!_isRunning)
        {
            if (_restartPending)
            {
                StatusText.Text = "Restart required";
            }
            else
            {
                int selectedCount = _items.Count(item => item.IsChecked);
                StatusText.Text = selectedCount == 0 ? "Ready" : $"{selectedCount} selected";
            }
        }
    }

    private void UpdateThemeLabel()
    {
        ThemeButton.Content = ThemeManager.IsDark ? "Light mode" : "Dark mode";
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        UpdateThemeLabel();
        LogOutput.RefreshTheme();
    }

    private async void DryRunButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isRunning) return;

        var selected = GetSelectedActions();
        if (selected.Count == 0) return;

        await RunAsync(selected, dryRun: true);
    }

    private async void ExecuteButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isRunning) return;

        var selected = GetSelectedActions();
        if (selected.Count == 0) return;

        var confirm = new ConfirmDialog(selected) { Owner = this };
        if (confirm.ShowDialog() != true)
        {
            LogOutput.AppendInfo("Execute cancelled at confirmation.");
            return;
        }

        await RunAsync(selected, dryRun: false);
    }

    private async Task RunAsync(IReadOnlyList<IResetAction> selected, bool dryRun)
    {
        _isRunning = true;
        RestartBanner.Visibility = Visibility.Collapsed;
        RestartBannerText.Text = string.Empty;
        _restartTracker.Clear();
        UpdateButtonStates();
        StatusText.Text = dryRun ? "Running dry run..." : "Executing...";

        LogOutput.AppendInfo($"{(dryRun ? "Dry Run" : "Live Run")} started {DateTime.Now:yyyy-MM-dd HH:mm:ss} — {selected.Count} action(s) selected.");

        RunLogger? logger = null;
        string? logPath = null;
        string? logError = null;

        try
        {
            logger = RunLogger.Create(dryRun);
            logPath = logger.FilePath;
        }
        catch (Exception ex)
        {
            logError = ex.Message;
            LogOutput.AppendInfo($"File logging unavailable: {ex.Message}");
        }

        var results = new List<ResetActionResult>();
        bool runFailed = false;

        try
        {
            var progress = new Progress<ResetActionResult>(result =>
            {
                LogOutput.AppendResult(result);
                logger?.WriteResult(result);
            });

            var runner = new ResetRunner();
            var runResults = dryRun
                ? await runner.RunDryRun(selected, progress)
                : await runner.RunLive(selected, progress);

            results.AddRange(runResults);

            for (int i = 0; i < selected.Count && i < results.Count; i++)
            {
                _restartTracker.Record(selected[i], results[i]);
            }

            logger?.WriteFooter(results, _restartTracker.ActionNames, dryRun);
        }
        catch (Exception ex)
        {
            runFailed = true;
            LogOutput.AppendError($"Run failed: {ex.Message}");
            logger?.WriteLine($"Run failed: {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            logger?.Dispose();
            _isRunning = false;
            UpdateButtonStates();

            if (runFailed)
            {
                StatusText.Text = "Run failed";
            }

            if (!dryRun)
            {
                UpdateRestartBanner();
            }
            else if (_restartTracker.AnyRestartRequired)
            {
                LogOutput.AppendInfo($"Restart would be required to apply: {string.Join(", ", _restartTracker.ActionNames)}");
            }
        }

        if (!dryRun)
        {
            var summary = new SummaryDialog(
                selected,
                results,
                _restartTracker.ActionNames.ToList(),
                logPath,
                logError)
            {
                Owner = this,
            };
            summary.ShowDialog();
        }
    }

    private void RestartNowButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isRunning || !_restartPending) return;

        var choice = System.Windows.MessageBox.Show(
            this,
            "Restart Windows now to apply changes? Save any open work first.",
            "Restart Windows",
            System.Windows.MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            System.Windows.MessageBoxResult.No);

        if (choice != System.Windows.MessageBoxResult.Yes) return;

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "shutdown.exe",
                Arguments = "/r /t 0",
                UseShellExecute = false,
                CreateNoWindow = true,
            });
        }
        catch (Exception ex)
        {
            LogOutput.AppendError($"Failed to restart Windows: {ex.Message}");
        }
    }

    private void UpdateRestartBanner()
    {
        if (_restartTracker.AnyRestartRequired)
        {
            _restartPending = true;
            RestartBannerText.Text = "Restart required to apply: " + string.Join(", ", _restartTracker.ActionNames);
            RestartBanner.Visibility = Visibility.Visible;
        }
        else
        {
            _restartPending = false;
            RestartBannerText.Text = string.Empty;
            RestartBanner.Visibility = Visibility.Collapsed;
        }

        UpdateButtonStates();
    }
}
