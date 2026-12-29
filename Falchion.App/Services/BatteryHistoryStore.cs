using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Falchion.App.Services;

internal sealed record BatterySample(
    long TimestampUtcMs,
    byte Percent,
    byte ChargeFlag,
    bool LightingIsOff);

internal sealed record BatteryEstimate(
    bool HasEnoughData,
    bool IsCharging,
    double? RatePercentPerHour,
    TimeSpan? EstimatedDuration,
    double? DrainRateLightingOn,
    double? DrainRateLightingOff,
    int SampleCount);

internal static class BatteryAnalytics
{
    public static BatteryEstimate Analyze(IReadOnlyList<BatterySample> samples, byte currentPercent, byte currentChargeFlag)
    {
        if (samples.Count < 2)
            return new BatteryEstimate(false, currentChargeFlag == 1, null, null, null, null, samples.Count);

        var ordered = samples.OrderBy(s => s.TimestampUtcMs).ToArray();
        var isCharging = currentChargeFlag == 1;

        var currentRate = ComputeRecentRate(ordered, isCharging);
        TimeSpan? eta = null;
        if (currentRate is { } rate && rate > 0.05)
        {
            var remainingPercent = isCharging ? Math.Max(0, 100 - currentPercent) : (int)currentPercent;
            var hours = remainingPercent / rate;
            if (double.IsFinite(hours) && hours is >= 0 and <= 500)
                eta = TimeSpan.FromHours(hours);
        }

        var drainOn = ComputeDrainRateByLighting(ordered, lightingIsOff: false);
        var drainOff = ComputeDrainRateByLighting(ordered, lightingIsOff: true);

        return new BatteryEstimate(
            HasEnoughData: currentRate is not null || drainOn is not null || drainOff is not null,
            IsCharging: isCharging,
            RatePercentPerHour: currentRate,
            EstimatedDuration: eta,
            DrainRateLightingOn: drainOn,
            DrainRateLightingOff: drainOff,
            SampleCount: ordered.Length);
    }

    private static double? ComputeRecentRate(BatterySample[] ordered, bool isCharging)
    {
        // Walk backwards across the most recent contiguous run matching current charge state.
        var targetFlag = isCharging ? (byte)1 : (byte)0;
        var endIdx = ordered.Length - 1;
        while (endIdx >= 0 && ordered[endIdx].ChargeFlag != targetFlag)
            endIdx--;

        if (endIdx < 1)
            return null;

        var startIdx = endIdx;
        while (startIdx > 0 && ordered[startIdx - 1].ChargeFlag == targetFlag)
            startIdx--;

        var first = ordered[startIdx];
        var last = ordered[endIdx];
        var hours = (last.TimestampUtcMs - first.TimestampUtcMs) / 3_600_000.0;
        var minHours = isCharging ? 5.0 / 60.0 : 10.0 / 60.0;
        if (hours < minHours)
            return null;

        var delta = isCharging ? (last.Percent - first.Percent) : (first.Percent - last.Percent);
        if (delta < 1)
            return null;

        return delta / hours;
    }

    private static double? ComputeDrainRateByLighting(BatterySample[] ordered, bool lightingIsOff)
    {
        double totalDrop = 0;
        double totalHours = 0;

        for (var i = 1; i < ordered.Length; i++)
        {
            var prev = ordered[i - 1];
            var curr = ordered[i];
            if (prev.ChargeFlag != 0 || curr.ChargeFlag != 0)
                continue;
            if (prev.LightingIsOff != lightingIsOff || curr.LightingIsOff != lightingIsOff)
                continue;

            var hours = (curr.TimestampUtcMs - prev.TimestampUtcMs) / 3_600_000.0;
            // Ignore big gaps (PC asleep/offline > 6 h) and tiny steps or upward jumps.
            if (hours is <= 0 or > 6.0)
                continue;

            var drop = prev.Percent - curr.Percent;
            if (drop < 0)
                continue;

            totalDrop += drop;
            totalHours += hours;
        }

        if (totalHours < 0.25 || totalDrop < 1)
            return null;

        return totalDrop / totalHours;
    }

    public static string FormatDuration(TimeSpan duration, bool isGerman)
    {
        if (duration.TotalMinutes < 1)
            return isGerman ? "< 1 Min." : "< 1 min";

        var totalHours = (int)duration.TotalHours;
        var minutes = duration.Minutes;
        if (totalHours == 0)
            return isGerman ? $"~{minutes} Min." : $"~{minutes} min";

        return minutes > 0
            ? (isGerman ? $"~{totalHours} Std. {minutes} Min." : $"~{totalHours}h {minutes}m")
            : (isGerman ? $"~{totalHours} Std." : $"~{totalHours}h");
    }
}

internal sealed class BatteryHistoryStore(string directory)
{
    private const string FileName = "battery-history.json";
    private const int MaxSamples = 500;
    private static readonly TimeSpan Retention = TimeSpan.FromHours(72);
    private static readonly TimeSpan MinSampleSpacing = TimeSpan.FromMinutes(5);

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        WriteIndented = false
    };

    private readonly string _path = Path.Combine(directory, FileName);

    public static BatteryHistoryStore ForCurrentUser()
    {
        var root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrEmpty(root))
            throw new IOException("AppData folder is not available.");
        return new BatteryHistoryStore(Path.Combine(root, AppIdentity.AppDataFolderName));
    }

    public List<BatterySample> Load()
    {
        BatteryHistoryFile data;
        try
        {
            using var input = File.OpenRead(_path);
            data = JsonSerializer.Deserialize<BatteryHistoryFile>(input, Options)
                ?? throw new JsonException("Empty battery history.");
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return [];
        }

        if (data.Samples is null)
            throw new JsonException("Missing samples list.");

        return data.Samples
            .Where(s => s is not null && s.Percent <= 100 && s.TimestampUtcMs > 0)
            .OrderBy(s => s.TimestampUtcMs)
            .TakeLast(MaxSamples)
            .ToList();
    }

    public bool ShouldAppend(IReadOnlyList<BatterySample> existing, BatterySample candidate)
    {
        if (existing.Count == 0)
            return true;

        var last = existing[^1];
        if (last.ChargeFlag != candidate.ChargeFlag || last.Percent != candidate.Percent || last.LightingIsOff != candidate.LightingIsOff)
            return true;

        return candidate.TimestampUtcMs - last.TimestampUtcMs >= (long)MinSampleSpacing.TotalMilliseconds;
    }

    public List<BatterySample> Prune(IEnumerable<BatterySample> samples, DateTimeOffset nowUtc)
    {
        var cutoffMs = (nowUtc - Retention).ToUnixTimeMilliseconds();
        return samples
            .Where(s => s.TimestampUtcMs >= cutoffMs && s.Percent <= 100)
            .OrderBy(s => s.TimestampUtcMs)
            .TakeLast(MaxSamples)
            .ToList();
    }

    public void Save(IReadOnlyList<BatterySample> samples)
    {
        Directory.CreateDirectory(directory);
        var payload = new BatteryHistoryFile { Samples = samples.ToList() };

        var tempPath = Path.Combine(directory, Path.GetRandomFileName());
        var output = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (output)
                JsonSerializer.Serialize(output, payload, Options);
            File.Move(tempPath, _path, overwrite: true);
        }
        catch
        {
            File.Delete(tempPath);
            throw;
        }
    }

    public void Clear()
    {
        if (File.Exists(_path))
            File.Delete(_path);
    }

    private sealed record BatteryHistoryFile
    {
        public List<BatterySample>? Samples { get; init; }
    }
}
