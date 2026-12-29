namespace Falchion.App.Services;

internal sealed record GamingModeConfig(
    bool Enabled = false,
    bool BlockAltTab = true,
    bool BlockAltF4 = false,
    bool BlockWin = true,
    bool FullscreenOnly = false)
{
    public bool HasAnyLock => BlockAltTab || BlockAltF4 || BlockWin;
    public bool ShouldInstallHook => Enabled && HasAnyLock;
}

internal sealed record GamingModeHookResult(bool IsHookActive, string? ErrorMessage = null);

internal interface IForegroundWindowChecker
{
    bool IsFullscreenWindowActive();
}

/// <summary>
/// Pure, stateless decision logic for host-side Gaming Mode key suppression.
/// Never logs, stores, or forwards keystroke contents.
/// </summary>
internal static class GamingModePolicy
{
    public const int VkTab = 0x09;
    public const int VkF4 = 0x73;
    public const int VkLWin = 0x5B;
    public const int VkRWin = 0x5C;

    public static bool ShouldBlockKeyDown(
        GamingModeConfig config,
        int vkCode,
        bool altDown,
        bool isInjected,
        Func<bool> isFullscreenForeground)
    {
        if (!config.Enabled || isInjected)
            return false;

        var candidate = vkCode switch
        {
            VkLWin or VkRWin => config.BlockWin,
            VkTab => config.BlockAltTab && altDown,
            VkF4 => config.BlockAltF4 && altDown,
            _ => false
        };

        if (!candidate)
            return false;

        return !config.FullscreenOnly || isFullscreenForeground();
    }
}

/// <summary>
/// Matches a suppressed key-down with its subsequent key-up so apps do not observe
/// stuck modifier/action keys. Keeps only four transient booleans (no key history or logs).
/// </summary>
internal sealed class GamingModeKeyTracker
{
    private bool _suppressTabUp;
    private bool _suppressF4Up;
    private bool _suppressLWinUp;
    private bool _suppressRWinUp;

    public bool Evaluate(
        GamingModeConfig config,
        bool isKeyDown,
        int vkCode,
        bool altDown,
        bool isInjected,
        Func<bool> isFullscreenForeground)
    {
        if (isKeyDown)
        {
            var block = GamingModePolicy.ShouldBlockKeyDown(config, vkCode, altDown, isInjected, isFullscreenForeground);
            if (block)
            {
                switch (vkCode)
                {
                    case GamingModePolicy.VkTab: _suppressTabUp = true; break;
                    case GamingModePolicy.VkF4: _suppressF4Up = true; break;
                    case GamingModePolicy.VkLWin: _suppressLWinUp = true; break;
                    case GamingModePolicy.VkRWin: _suppressRWinUp = true; break;
                }
            }
            return block;
        }

        // Key-up: only suppress if the corresponding key-down was suppressed by us.
        switch (vkCode)
        {
            case GamingModePolicy.VkTab when _suppressTabUp:
                _suppressTabUp = false;
                return true;
            case GamingModePolicy.VkF4 when _suppressF4Up:
                _suppressF4Up = false;
                return true;
            case GamingModePolicy.VkLWin when _suppressLWinUp:
                _suppressLWinUp = false;
                return true;
            case GamingModePolicy.VkRWin when _suppressRWinUp:
                _suppressRWinUp = false;
                return true;
            default:
                return false;
        }
    }

    public void Reset()
    {
        _suppressTabUp = false;
        _suppressF4Up = false;
        _suppressLWinUp = false;
        _suppressRWinUp = false;
    }
}

internal interface IGamingModeHookService : IDisposable
{
    bool IsHookActive { get; }
    string? LastError { get; }
    GamingModeHookResult Apply(GamingModeConfig config);
}

internal sealed class NullGamingModeHookService : IGamingModeHookService
{
    public static readonly NullGamingModeHookService Instance = new();

    public bool IsHookActive => false;
    public string? LastError => null;
    public GamingModeHookResult Apply(GamingModeConfig config) => new(false, null);
    public void Dispose() { }
}
