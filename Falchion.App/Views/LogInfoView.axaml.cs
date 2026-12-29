using System.IO;
using System.Text;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Falchion.App.ViewModels;

namespace Falchion.App.Views;

public sealed partial class LogInfoView : UserControl
{
    public LogInfoView()
    {
        InitializeComponent();
    }

    private async void OnCopyDiagnosticsClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm)
            return;

        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is null)
        {
            vm.NotifyClipboardError("Clipboard is not available.");
            return;
        }

        try
        {
            var report = vm.BuildDiagnosticsReportText();
            await clipboard.SetTextAsync(report);
            vm.NotifyDiagnosticsCopied();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        {
            vm.NotifyClipboardError($"Could not copy diagnostics: {ex.Message}");
        }
    }

    private async void OnExportReportClick(object? sender, RoutedEventArgs e)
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
                Title = "Export Diagnostics Report",
                SuggestedFileName = $"falchion-lite-diagnostics-{DateTime.Now:yyyyMMdd-HHmmss}.txt",
                DefaultExtension = "txt",
                FileTypeChoices =
                [
                    new FilePickerFileType("Text Report") { Patterns = ["*.txt"] }
                ]
            });

            if (file is null)
                return;

            var report = vm.BuildDiagnosticsReportText();
            await using var stream = await file.OpenWriteAsync();
            await using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            await writer.WriteAsync(report);
            vm.NotifyReportExported();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            vm.NotifyClipboardError($"Could not export report: {ex.Message}");
        }
    }

    private async void OnCopySentHexClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: LogEntryViewModel entry } && DataContext is MainViewModel vm)
            await CopyHexAsync(vm, entry.HexPayloadGrouped);
    }

    private async void OnCopyResponseHexClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: LogEntryViewModel entry } && DataContext is MainViewModel vm)
            await CopyHexAsync(vm, entry.ResponseHexGrouped);
    }

    private async void OnCopyCommitHexClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: LogEntryViewModel entry } && DataContext is MainViewModel vm)
            await CopyHexAsync(vm, entry.CommitResponseHexGrouped);
    }

    private async Task CopyHexAsync(MainViewModel vm, string hex)
    {
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is null || string.IsNullOrEmpty(hex))
            return;

        try
        {
            await clipboard.SetTextAsync(hex);
            vm.NotifyHexCopied();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        {
            vm.NotifyClipboardError($"Could not copy hex frame: {ex.Message}");
        }
    }
}
