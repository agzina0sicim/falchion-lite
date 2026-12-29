using CommunityToolkit.Mvvm.ComponentModel;
using Falchion.App.Models;
using Falchion.App.Services;
using Falchion.Protocol;

namespace Falchion.App.ViewModels;

public sealed partial class TouchZoneViewModel : ObservableObject
{
    private readonly AppLocalizer _localizer;

    public TouchZoneViewModel(TouchZoneDefinition def, AppLocalizer? localizer = null)
    {
        SourceCode = def.SourceCode;
        Label = def.Label;
        IconKey = def.IconKey;
        _localizer = localizer ?? AppLocalizer.Shared;
    }

    public byte SourceCode { get; }
    public string Label { get; }
    public string DisplayLabel => _localizer.TranslateTouchZone(SourceCode);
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
        null => _localizer["Target_Unknown"],
        VerifiedCommands.TargetDisabled => _localizer["Target_Disabled"],
        { } code => _localizer.TranslateTarget(code)
    };

    public bool IsModified => CurrentTargetCode is { } code && code != VerifiedCommands.TargetDefault && !IsDisabled;
    public bool IsDisabled => CurrentTargetCode == VerifiedCommands.TargetDisabled;

    public void NotifyLanguageChanged()
    {
        OnPropertyChanged(nameof(DisplayLabel));
        OnPropertyChanged(nameof(TargetLabel));
    }
}
