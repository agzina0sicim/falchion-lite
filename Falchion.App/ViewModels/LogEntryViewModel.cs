using Falchion.App.Models;
using Falchion.Hid;

namespace Falchion.App.ViewModels;

public sealed class LogEntryViewModel
{
    public LogEntryViewModel(CommandExecutionResult result)
    {
        Timestamp = DateTimeOffset.TryParse(result.TimestampUtc, out var dto)
            ? dto.ToLocalTime().ToString("HH:mm:ss")
            : result.TimestampUtc;
        CommandName = result.Command.Name;
        Description = AppCatalogs.FormatCommandSummary(result.Command);
        HexPayloadGrouped = AppCatalogs.FormatHexGrouped(result.Command.ToHexPayload());
        IsSuccess = result.Succeeded;
        HasError = !string.IsNullOrEmpty(result.Error);
        Error = result.Error ?? string.Empty;

        EchoSummary = result.EchoMatched ? "Echo OK" : "Echo Error";
        CommitSummary = !result.CommitSent
            ? "No Commit"
            : result.CommitEchoMatched
                ? "Commit OK"
                : "Commit Error";
    }

    public string Timestamp { get; }
    public string CommandName { get; }
    public string Description { get; }
    public string HexPayloadGrouped { get; }
    public bool IsSuccess { get; }
    public bool HasError { get; }
    public string Error { get; }
    public string EchoSummary { get; }
    public string CommitSummary { get; }
}
