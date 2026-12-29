using CommunityToolkit.Mvvm.ComponentModel;
using Falchion.App.Models;
using Falchion.Protocol;

namespace Falchion.App.ViewModels;

public sealed partial class TouchZoneViewModel : ObservableObject
{
    public TouchZoneViewModel(TouchZoneDefinition def)
    {
        SourceCode = def.SourceCode;
        Label = def.Label;
        IconKey = def.IconKey;
    }

    public byte SourceCode { get; }
    public string Label { get; }
    public string IconKey { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TargetLabel))]
    [NotifyPropertyChangedFor(nameof(IsModified))]
    [NotifyPropertyChangedFor(nameof(IsDisabled))]
    private byte? _currentTargetCode;

    [ObservableProperty]
    private bool _isSelected;

    public string TargetLabel => CurrentTargetCode switch
    {
        null => "Unknown",
        VerifiedCommands.TargetDisabled => "Disabled",
        { } code => AppCatalogs.GetTargetLabel(code)
    };

    public bool IsModified => CurrentTargetCode is { } code && code != VerifiedCommands.TargetDefault && !IsDisabled;
    public bool IsDisabled => CurrentTargetCode == VerifiedCommands.TargetDisabled;
}
