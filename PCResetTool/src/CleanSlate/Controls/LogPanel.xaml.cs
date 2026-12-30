using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using CleanSlate.Actions;
using CleanSlate.Core;

namespace CleanSlate.Controls;

public enum LogTone
{
    Normal,
    Muted,
    Success,
    Warning,
    Danger,
    Info,
}

/// <summary>
/// One line in the log panel. Brushes are resolved from the active color token
/// dictionary and re-resolved by <see cref="RefreshBrushes"/> when the theme changes.
/// </summary>
public sealed class LogEntry : INotifyPropertyChanged
{
    public LogEntry(string prefix, LogTone prefixTone, string text, LogTone textTone, bool bold)
    {
        Prefix = prefix;
        PrefixTone = prefixTone;
        Text = text;
        TextTone = textTone;
        IsBold = bold;
    }

    public string Prefix { get; }
    public LogTone PrefixTone { get; }
    public string Text { get; }
    public LogTone TextTone { get; }
    public bool IsBold { get; }

    public Brush PrefixBrush => Resolve(PrefixTone);
    public Brush TextBrush => Resolve(TextTone);
    public FontWeight FontWeight => IsBold ? FontWeights.SemiBold : FontWeights.Normal;

    public event PropertyChangedEventHandler? PropertyChanged;

    public void RefreshBrushes()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PrefixBrush)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TextBrush)));
    }

    private static Brush Resolve(LogTone tone)
    {
        string key = tone switch
        {
            LogTone.Normal => "ColorForeground",
            LogTone.Muted => "ColorForegroundMuted",
            LogTone.Success => "ColorAccentSuccess",
            LogTone.Warning => "ColorAccentWarning",
            LogTone.Danger => "ColorAccentDanger",
            LogTone.Info => "ColorAccentInfo",
            _ => "ColorForeground",
        };

        return Application.Current?.TryFindResource(key) as Brush ?? Brushes.Gray;
    }
}

public partial class LogPanel : UserControl
{
    private readonly ObservableCollection<LogEntry> _entries = new();

    public LogPanel()
    {
        InitializeComponent();
        EntriesList.ItemsSource = _entries;
        _entries.CollectionChanged += OnEntriesChanged;
    }

    public void RefreshTheme()
    {
        foreach (var entry in _entries)
        {
            entry.RefreshBrushes();
        }
    }

    public void Clear() => _entries.Clear();

    public void AppendInfo(string message) =>
        Add(new LogEntry("INFO", LogTone.Info, message, LogTone.Muted, bold: false));

    public void AppendWarning(string message) =>
        Add(new LogEntry("!", LogTone.Warning, message, LogTone.Warning, bold: false));

    public void AppendError(string message) =>
        Add(new LogEntry("FAIL", LogTone.Danger, message, LogTone.Danger, bold: true));

    public void AppendLine(string text, LogTone tone = LogTone.Normal, bool bold = false) =>
        Add(new LogEntry(string.Empty, LogTone.Normal, text, tone, bold));

    public void AppendTag(string tag, LogTone tone, string text, bool bold = false) =>
        Add(new LogEntry(tag, tone, text, LogTone.Normal, bold));

    public void AppendSpacer() =>
        Add(new LogEntry(string.Empty, LogTone.Normal, string.Empty, LogTone.Normal, bold: false));

    public void AppendResult(ResetActionResult result)
    {
        ResultStatus status = ResultStatusHelper.GetStatus(result);
        (string tag, LogTone tone) = status switch
        {
            ResultStatus.Ok => ("OK", LogTone.Success),
            ResultStatus.Skip => ("SKIP", LogTone.Warning),
            _ => ("FAIL", LogTone.Danger),
        };

        Add(new LogEntry(tag, tone, result.Summary, LogTone.Normal, bold: true));

        foreach (var detail in result.Details)
        {
            string trimmed = detail.TrimStart();
            LogTone detailTone = LogTone.Muted;

            if (trimmed.StartsWith("Skipped", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("Warning", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("Note:", StringComparison.OrdinalIgnoreCase))
            {
                detailTone = LogTone.Warning;
            }
            else if (trimmed.StartsWith("FAILED", StringComparison.OrdinalIgnoreCase) ||
                     trimmed.StartsWith("Failed", StringComparison.OrdinalIgnoreCase))
            {
                detailTone = LogTone.Danger;
            }

            Add(new LogEntry(string.Empty, LogTone.Normal, detail, detailTone, bold: false));
        }

        AppendSpacer();
    }

    private void Add(LogEntry entry) => _entries.Add(entry);

    private void OnEntriesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => LogScroll.ScrollToEnd()));
        }
    }
}
