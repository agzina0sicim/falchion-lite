using System.IO;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Falchion.App.ViewModels;

namespace Falchion.App.Views;

public sealed partial class PowerView : UserControl
{
    private MainViewModel? _vm;

    public PowerView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        SizeChanged += (_, _) => RenderBatteryChart();
        Loaded += OnLoaded;
        ActualThemeVariantChanged += OnActualThemeVariantChanged;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        RenderBatteryChart();
    }

    private void OnActualThemeVariantChanged(object? sender, EventArgs e)
    {
        RenderBatteryChart();
    }

    private void OnUnloaded(object? sender, RoutedEventArgs e)
    {
        ActualThemeVariantChanged -= OnActualThemeVariantChanged;
        Loaded -= OnLoaded;
        Unloaded -= OnUnloaded;
        DetachViewModel();
    }

    private IBrush ResolveBrush(string key, string fallbackHex)
    {
        var theme = ActualThemeVariant;
        if (this.TryFindResource(key, theme, out var res) && res is IBrush brush)
            return brush;
        if (Application.Current is not null && Application.Current.TryFindResource(key, theme, out var appRes) && appRes is IBrush appBrush)
            return appBrush;
        return new SolidColorBrush(Color.Parse(fallbackHex));
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        DetachViewModel();
        _vm = DataContext as MainViewModel;
        if (_vm is not null)
            _vm.BatteryHistoryChanged += RenderBatteryChart;

        RenderBatteryChart();
    }

    private void DetachViewModel()
    {
        if (_vm is not null)
        {
            _vm.BatteryHistoryChanged -= RenderBatteryChart;
            _vm = null;
        }
    }

    private void RenderBatteryChart()
    {
        BatteryChartCanvas.Children.Clear();
        ChartStartLabel.Text = string.Empty;
        ChartEndLabel.Text = string.Empty;

        var width = BatteryChartCanvas.Bounds.Width;
        var height = BatteryChartCanvas.Bounds.Height;
        if (width < 40 || height < 24)
            return;

        var guideBrush = ResolveBrush("ChartGridBrush", "#DDE3EC");
        var lineBrush = ResolveBrush("AccentBrush", "#2563EB");
        var fillBrush = ResolveBrush("ChartFillBrush", "#242563EB");
        var chargeDotBrush = ResolveBrush("SuccessBrush", "#16A34A");
        var labelBrush = ResolveBrush("ChartLabelBrush", "#646E7E");

        const double padLeft = 30;
        const double padRight = 6;
        const double padTop = 6;
        const double padBottom = 6;
        var plotW = width - padLeft - padRight;
        var plotH = height - padTop - padBottom;

        foreach (var pct in new[] { 100, 50, 0 })
        {
            var y = padTop + plotH * (1.0 - pct / 100.0);
            BatteryChartCanvas.Children.Add(new Line
            {
                StartPoint = new Point(padLeft, y),
                EndPoint = new Point(width - padRight, y),
                Stroke = guideBrush,
                StrokeThickness = 1
            });

            var lbl = new TextBlock
            {
                Text = $"{pct}%",
                FontSize = 9.5,
                Foreground = labelBrush
            };
            Canvas.SetLeft(lbl, 0);
            Canvas.SetTop(lbl, Math.Max(0, y - 6));
            BatteryChartCanvas.Children.Add(lbl);
        }

        if (_vm is null || _vm.BatterySamples.Count == 0)
            return;

        var samples = _vm.BatterySamples;
        var minTs = samples[0].TimestampUtcMs;
        var maxTs = samples[^1].TimestampUtcMs;
        var span = Math.Max(1L, maxTs - minTs);

        var linePoints = new List<Point>(samples.Count);
        var polyPoints = new List<Point>(samples.Count + 2);

        foreach (var s in samples)
        {
            var x = samples.Count == 1
                ? padLeft + plotW
                : padLeft + plotW * ((s.TimestampUtcMs - minTs) / (double)span);
            var y = padTop + plotH * (1.0 - Math.Clamp(s.Percent, (byte)0, (byte)100) / 100.0);
            linePoints.Add(new Point(x, y));
        }

        if (linePoints.Count >= 2)
        {
            polyPoints.Add(new Point(linePoints[0].X, padTop + plotH));
            polyPoints.AddRange(linePoints);
            polyPoints.Add(new Point(linePoints[^1].X, padTop + plotH));

            BatteryChartCanvas.Children.Add(new Polygon
            {
                Points = polyPoints,
                Fill = fillBrush
            });

            BatteryChartCanvas.Children.Add(new Polyline
            {
                Points = linePoints,
                Stroke = lineBrush,
                StrokeThickness = 1.75
            });
        }

        for (var i = 0; i < samples.Count; i++)
        {
            var pt = linePoints[i];
            var isCharging = samples[i].ChargeFlag == 1;
            if (!isCharging && samples.Count > 24 && i != 0 && i != samples.Count - 1)
                continue;

            var dot = new Ellipse
            {
                Width = isCharging ? 5 : 4,
                Height = isCharging ? 5 : 4,
                Fill = isCharging ? chargeDotBrush : lineBrush
            };
            Canvas.SetLeft(dot, pt.X - dot.Width / 2);
            Canvas.SetTop(dot, pt.Y - dot.Height / 2);
            BatteryChartCanvas.Children.Add(dot);
        }

        ChartStartLabel.Text = DateTimeOffset.FromUnixTimeMilliseconds(minTs).ToLocalTime().ToString("dd.MM HH:mm");
        ChartEndLabel.Text = DateTimeOffset.FromUnixTimeMilliseconds(maxTs).ToLocalTime().ToString("dd.MM HH:mm");
    }

    private async void OnExportProfilesClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm)
            return;

        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage is null)
            return;

        try
        {
            var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = vm.L["Common_Export"],
                SuggestedFileName = "falchion-lite-profiles.json",
                DefaultExtension = "json",
                FileTypeChoices = [new FilePickerFileType("JSON") { Patterns = ["*.json"] }]
            });
            if (file is null)
                return;

            await using var stream = await file.OpenWriteAsync();
            await using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            await writer.WriteAsync(vm.ExportProfilesToJson());
            vm.NotifyProfilesExported();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            vm.NotifyClipboardError(ex.Message);
        }
    }

    private async void OnImportProfilesClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm)
            return;

        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage is null)
            return;

        try
        {
            var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = vm.L["Common_Import"],
                AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("JSON") { Patterns = ["*.json"] }]
            });
            if (files.Count == 0)
                return;

            await using var stream = await files[0].OpenReadAsync();
            using var reader = new StreamReader(stream, Encoding.UTF8);
            var json = await reader.ReadToEndAsync();
            vm.ImportProfilesFromJson(json);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            vm.NotifyClipboardError(ex.Message);
        }
    }
}
