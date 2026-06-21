using System.Windows;
using StartupCleaner.Services;

namespace StartupCleaner;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        SystemThemeService.ApplySystemTheme(this);
        SystemThemeService.StartWatching(this);

        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SystemThemeService.StopWatching();
        base.OnExit(e);
    }
}
