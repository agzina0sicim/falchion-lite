using System.IO;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Falchion.App.Models;
using Falchion.App.Services;

namespace Falchion.App.ViewModels;

public sealed partial class MainViewModel
{
    private readonly List<BatterySample> _batteryHistory = [];

    public event Action? BatteryHistoryChanged;

    internal IReadOnlyList<BatterySample> BatterySamples => _batteryHistory;

    [ObservableProperty]
    private string _batteryEstimateText = string.Empty;

    [ObservableProperty]
    private string _batteryRateText = string.Empty;

    [ObservableProperty]
    private string _batteryLightingCompareText = string.Empty;

    [ObservableProperty]
    private string _batteryLightingOnEstimateText = string.Empty;

    [ObservableProperty]
    private string _batteryLightingOffEstimateText = string.Empty;

    [ObservableProperty]
    private bool _hasBatteryHistory;

    [ObservableProperty]
    private bool _hasBatteryComparison;

    private void LoadBatteryHistory()
    {
        if (_batteryHistoryStore is null)
            return;

        try
        {
            _batteryHistory.Clear();
            var loaded = _batteryHistoryStore.Load();
            _batteryHistory.AddRange(_batteryHistoryStore.Prune(loaded, DateTimeOffset.UtcNow));
            RefreshBatteryAnalytics();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            ShowBanner(BannerKind.Warning, "Could not load battery history");
        }
    }

    private void RecordBatterySampleIfNeeded(byte percent, byte chargeFlag)
    {
        if (_batteryHistoryStore is null)
            return;

        var now = DateTimeOffset.UtcNow;
        var sample = new BatterySample(now.ToUnixTimeMilliseconds(), Math.Clamp(percent, (byte)0, (byte)100), chargeFlag, LightingIsOff);
        if (!_batteryHistoryStore.ShouldAppend(_batteryHistory, sample))
            return;

        var pruned = _batteryHistoryStore.Prune(_batteryHistory.Append(sample), now);
        try
        {
            _batteryHistoryStore.Save(pruned);
            _batteryHistory.Clear();
            _batteryHistory.AddRange(pruned);
            RefreshBatteryAnalytics();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // Keep polling quiet on transient history save failures.
        }
    }

    private void RefreshBatteryAnalytics()
    {
        HasBatteryHistory = _batteryHistory.Count > 0;
        var estimate = BatteryAnalytics.Analyze(
            _batteryHistory,
            (byte)Math.Clamp(BatteryPercent, 0, 100),
            ChargeFlag);

        if (estimate.EstimatedDuration is { } eta && estimate.RatePercentPerHour is { } rate)
        {
            var durText = BatteryAnalytics.FormatDuration(eta, L.IsGerman);
            BatteryEstimateText = estimate.IsCharging
                ? L.Format("Power_BatEstimate_ToFull", durText)
                : L.Format("Power_BatEstimate_Remaining", durText);
            BatteryRateText = L.Format("Power_BatEstimate_Rate", rate);
        }
        else
        {
            BatteryEstimateText = L["Power_BatEstimate_NeedData"];
            BatteryRateText = string.Empty;
        }

        if (estimate.DrainRateLightingOn is not null || estimate.DrainRateLightingOff is not null)
        {
            HasBatteryComparison = true;
            var onText = estimate.DrainRateLightingOn is { } dOn ? $"{dOn:0.0}%/h" : "—";
            var offText = estimate.DrainRateLightingOff is { } dOff ? $"{dOff:0.0}%/h" : "—";
            BatteryLightingOnEstimateText = L.Format("Power_BatCompare_On", onText);
            BatteryLightingOffEstimateText = L.Format("Power_BatCompare_Off", offText);
            BatteryLightingCompareText = $"{BatteryLightingOnEstimateText}  ·  {BatteryLightingOffEstimateText}";
        }
        else
        {
            HasBatteryComparison = false;
            BatteryLightingOnEstimateText = string.Empty;
            BatteryLightingOffEstimateText = string.Empty;
            BatteryLightingCompareText = string.Empty;
        }

        BatteryHistoryChanged?.Invoke();
    }

    [RelayCommand(CanExecute = nameof(HasBatteryHistory))]
    private void ClearBatteryHistory()
    {
        try
        {
            _batteryHistoryStore?.Clear();
            _batteryHistory.Clear();
            RefreshBatteryAnalytics();
            ShowBanner(BannerKind.Info, L["Msg_BatteryHistoryCleared"]);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowBanner(BannerKind.Warning, ex.Message);
        }
    }
}
