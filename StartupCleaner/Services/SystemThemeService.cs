using System;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace StartupCleaner.Services;

public static class SystemThemeService
{
    private const string PersonalizeRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string AppsUseLightThemeValueName = "AppsUseLightTheme";

    private static Application? _application;
    private static UserPreferenceChangedEventHandler? _userPreferenceChangedHandler;

    public static void ApplySystemTheme(Application application)
    {
        if (SystemParameters.HighContrast)
        {
            ApplyHighContrastTheme(application.Resources);
            return;
        }

        var useLightTheme = IsWindowsLightAppThemeEnabled();

        if (useLightTheme)
            ApplyLightTheme(application.Resources);
        else
            ApplyDarkTheme(application.Resources);
    }

    public static void StartWatching(Application application)
    {
        StopWatching();

        _application = application;
        _userPreferenceChangedHandler = (_, _) =>
        {
            var app = _application;
            if (app == null)
                return;

            app.Dispatcher.BeginInvoke(new Action(() => ApplySystemTheme(app)));
        };

        SystemEvents.UserPreferenceChanged += _userPreferenceChangedHandler;
    }

    public static void StopWatching()
    {
        if (_userPreferenceChangedHandler != null)
            SystemEvents.UserPreferenceChanged -= _userPreferenceChangedHandler;

        _userPreferenceChangedHandler = null;
        _application = null;
    }

    private static bool IsWindowsLightAppThemeEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(PersonalizeRegistryPath);
            var value = key?.GetValue(AppsUseLightThemeValueName);

            return value switch
            {
                int intValue => intValue != 0,
                long longValue => longValue != 0,
                byte byteValue => byteValue != 0,
                _ => true
            };
        }
        catch
        {
            // If Windows does not expose the Personalize key, fall back to light mode.
            return true;
        }
    }

    private static void ApplyLightTheme(ResourceDictionary resources)
    {
        resources["AppBackgroundBrush"] = CreateBrush("#F3F3F3");
        resources["AppForegroundBrush"] = CreateBrush("#1F1F1F");
        resources["AppSurfaceBrush"] = CreateBrush("#FFFFFF");
        resources["AppBorderBrush"] = CreateBrush("#D6D6D6");
        resources["AppMutedForegroundBrush"] = CreateBrush("#5F6368");
        resources["AppWarningForegroundBrush"] = CreateBrush("#B45100");
        resources["AppAccentBrush"] = CreateBrush("#2563EB");
        resources["AppButtonBackgroundBrush"] = CreateBrush("#FFFFFF");
        resources["AppGridHeaderBrush"] = CreateBrush("#EFEFEF");
        resources["AppGridRowBrush"] = CreateBrush("#FFFFFF");
        resources["AppGridAlternatingRowBrush"] = CreateBrush("#FAFAFA");
        resources["AppSelectionBrush"] = CreateBrush("#CCE8FF");
    }

    private static void ApplyDarkTheme(ResourceDictionary resources)
    {
        resources["AppBackgroundBrush"] = CreateBrush("#1E1E1E");
        resources["AppForegroundBrush"] = CreateBrush("#F2F2F2");
        resources["AppSurfaceBrush"] = CreateBrush("#252526");
        resources["AppBorderBrush"] = CreateBrush("#3E3E42");
        resources["AppMutedForegroundBrush"] = CreateBrush("#A7A7A7");
        resources["AppWarningForegroundBrush"] = CreateBrush("#FFB86C");
        resources["AppAccentBrush"] = CreateBrush("#4DA3FF");
        resources["AppButtonBackgroundBrush"] = CreateBrush("#2D2D30");
        resources["AppGridHeaderBrush"] = CreateBrush("#2D2D30");
        resources["AppGridRowBrush"] = CreateBrush("#252526");
        resources["AppGridAlternatingRowBrush"] = CreateBrush("#2A2A2A");
        resources["AppSelectionBrush"] = CreateBrush("#094771");
    }

    private static void ApplyHighContrastTheme(ResourceDictionary resources)
    {
        resources["AppBackgroundBrush"] = SystemColors.WindowBrush;
        resources["AppForegroundBrush"] = SystemColors.WindowTextBrush;
        resources["AppSurfaceBrush"] = SystemColors.WindowBrush;
        resources["AppBorderBrush"] = SystemColors.ActiveBorderBrush;
        resources["AppMutedForegroundBrush"] = SystemColors.GrayTextBrush;
        resources["AppWarningForegroundBrush"] = SystemColors.HotTrackBrush;
        resources["AppAccentBrush"] = SystemColors.HighlightBrush;
        resources["AppButtonBackgroundBrush"] = SystemColors.ControlBrush;
        resources["AppGridHeaderBrush"] = SystemColors.ControlBrush;
        resources["AppGridRowBrush"] = SystemColors.WindowBrush;
        resources["AppGridAlternatingRowBrush"] = SystemColors.WindowBrush;
        resources["AppSelectionBrush"] = SystemColors.HighlightBrush;
    }

    private static SolidColorBrush CreateBrush(string hexColor)
    {
        var color = (Color)ColorConverter.ConvertFromString(hexColor);
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
