using System.Windows;
using Microsoft.Win32;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace CleanSlate;

/// <summary>
/// Owns the app theme. WPF-UI's <see cref="ApplicationThemeManager"/> switches the
/// library's Fluent resources; this class swaps the matching monochrome token
/// dictionary (Colors.Dark.xaml / Colors.Light.xaml) in <c>App.Resources</c>.
/// Persisted as a string value under HKCU\Software\CleanSlate\Theme.
/// </summary>
public static class ThemeManager
{
    private const string RegistryKeyPath = @"Software\CleanSlate";
    private const string ThemeValueName = "Theme";

    public static ApplicationTheme Current { get; private set; } = ApplicationTheme.Dark;

    public static bool IsDark => Current == ApplicationTheme.Dark;

    public static event EventHandler? ThemeChanged;

    public static void Initialize()
    {
        SetTheme(LoadTheme(), persist: false);
    }

    public static void SetTheme(ApplicationTheme theme, bool persist = true)
    {
        Current = theme;

        ApplicationThemeManager.Apply(theme, WindowBackdropType.None, updateAccent: false);
        SwapColorDictionary(theme);

        if (persist)
        {
            SaveTheme(theme);
        }

        ThemeChanged?.Invoke(null, EventArgs.Empty);
    }

    public static void Toggle()
    {
        SetTheme(IsDark ? ApplicationTheme.Light : ApplicationTheme.Dark);
    }

    private static void SwapColorDictionary(ApplicationTheme theme)
    {
        var merged = Application.Current?.Resources.MergedDictionaries;
        if (merged is null) return;

        string fileName = theme == ApplicationTheme.Light ? "Colors.Light.xaml" : "Colors.Dark.xaml";
        var replacement = new ResourceDictionary
        {
            Source = new Uri($"pack://application:,,,/CleanSlate;component/Resources/{fileName}", UriKind.Absolute),
        };

        int index = -1;
        for (int i = 0; i < merged.Count; i++)
        {
            string? source = merged[i].Source?.OriginalString;
            if (source is not null && source.Contains("Colors.", StringComparison.OrdinalIgnoreCase))
            {
                index = i;
                break;
            }
        }

        if (index >= 0)
        {
            merged[index] = replacement;
        }
        else
        {
            merged.Add(replacement);
        }
    }

    private static ApplicationTheme LoadTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegistryKeyPath, writable: false);
            if (key?.GetValue(ThemeValueName) is string value &&
                value.Equals("Light", StringComparison.OrdinalIgnoreCase))
            {
                return ApplicationTheme.Light;
            }
        }
        catch
        {
            // Fall back to the default theme if the preference cannot be read.
        }

        return ApplicationTheme.Dark;
    }

    private static void SaveTheme(ApplicationTheme theme)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RegistryKeyPath);
            key?.SetValue(ThemeValueName, theme == ApplicationTheme.Light ? "Light" : "Dark", RegistryValueKind.String);
        }
        catch
        {
            // Theme persistence is best-effort; the switch still applies for this session.
        }
    }
}
