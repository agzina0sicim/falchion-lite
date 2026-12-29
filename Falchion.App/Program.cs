using Avalonia;
using Falchion.App.Services;

namespace Falchion.App;

internal static class Program
{
    internal static StartupOptions CurrentStartupOptions { get; private set; } = new(Models.AppSection.Keys, false, false);
    internal static SingleInstanceGuard? InstanceGuard { get; private set; }

    [STAThread]
    public static void Main(string[] args)
    {
        var options = StartupArguments.Parse(args);
        using var guard = SingleInstanceGuard.TryAcquire();

        if (!guard.IsPrimaryInstance)
        {
            if (!options.StartInTray)
                SingleInstanceGuard.SignalActivate();
            return;
        }

        CurrentStartupOptions = options;
        InstanceGuard = guard;
        try
        {
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        finally
        {
            InstanceGuard = null;
        }
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        var builder = AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .With(new Win32PlatformOptions
            {
                RenderingMode = [Win32RenderingMode.Software],
                CompositionMode = [Win32CompositionMode.RedirectionSurface],
                ShouldRenderOnUIThread = true
            });

#if DEBUG
        builder = builder.LogToTrace();
#endif

        return builder;
    }
}
