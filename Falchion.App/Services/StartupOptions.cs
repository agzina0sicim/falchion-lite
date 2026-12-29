using Falchion.App.Models;

namespace Falchion.App.Services;

internal sealed record StartupOptions(
    AppSection InitialSection,
    bool StartInTray,
    bool SmokeTray,
    bool HasExplicitSection = false);

internal static class StartupArguments
{
    public const string TrayFlag = "--tray";
    public const string SmokeTabFlag = "--smoke-tab";
    public const string SmokeTrayFlag = "--smoke-tray";

    public static StartupOptions Parse(string[]? args)
    {
        var section = AppSection.Keys;
        var startInTray = false;
        var smokeTray = false;
        var hasExplicitSection = false;

        if (args is null)
            return new StartupOptions(section, startInTray, smokeTray, hasExplicitSection);

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (string.Equals(arg, TrayFlag, StringComparison.OrdinalIgnoreCase))
            {
                startInTray = true;
            }
            else if (string.Equals(arg, SmokeTabFlag, StringComparison.OrdinalIgnoreCase) &&
                     i + 1 < args.Length &&
                     int.TryParse(args[i + 1], out var idx) &&
                     Enum.IsDefined((AppSection)idx))
            {
                section = (AppSection)idx;
                hasExplicitSection = true;
                i++;
            }
            else if (string.Equals(arg, SmokeTrayFlag, StringComparison.OrdinalIgnoreCase))
            {
                smokeTray = true;
            }
        }

        return new StartupOptions(section, startInTray, smokeTray, hasExplicitSection);
    }
}
