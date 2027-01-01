using Falchion.Protocol;

namespace Falchion.Tests;

public class LayoutTests
{
    [Fact]
    public void EveryKeyHasOneDistinctLedAndPosition()
    {
        var keys = DeIsoLayout.Keys;
        Assert.Equal(69, keys.Count);
        Assert.Equal(Enumerable.Range(0, 69), keys.Select(key => key.LedIndex).Order());
        Assert.Equal(69, keys.DistinctBy(key => key.Label).Count());
        Assert.Equal(69, keys.DistinctBy(key => key.AuraCode).Count());
        Assert.Equal(68, keys.Where(key => key.HidUsage.HasValue).DistinctBy(key => key.HidUsage).Count());
        Assert.Equal("Fn", Assert.Single(keys, key => key.HidUsage is null).Label);
        Assert.Equal("Enter", Assert.Single(keys, key => key.RowSpan == 2).Label);
        var cells = keys.SelectMany(k => Enumerable.Range(k.Row, k.RowSpan).Select(r => (r, k.Column)));
        Assert.Equal(70, cells.Distinct().Count());
    }

    [Theory]
    [InlineData("Y", 0x1D, 11, 0x13)]
    [InlineData("Z", 0x1C, 31, 0x31)]
    [InlineData("Ü", 0x2F, 53, 0x59)]
    [InlineData("Ö", 0x33, 49, 0x52)]
    [InlineData("Ä", 0x34, 54, 0x5A)]
    [InlineData("ß", 0x2D, 47, 0x58)]
    [InlineData("<>|", 0x64, 6, 0x0B)]
    [InlineData("Enter", 0x28, 61, 0x6A)]
    public void MapsGermanIsoPositions(string label, byte usage, int index, byte code)
    {
        var key = Assert.Single(DeIsoLayout.Keys, k => k.Label == label);
        Assert.Equal(usage, key.HidUsage);
        Assert.Equal(index, key.LedIndex);
        Assert.Equal(code, key.AuraCode);
    }

    [Fact]
    public void EveryNonFnKeyHasUniqueCapturedFirmwareKeyCode()
    {
        var keys = DeIsoLayout.Keys;
        Assert.Equal("Fn", Assert.Single(keys, k => k.FirmwareKeyCode is null).Label);
        var codes = keys.Where(k => k.FirmwareKeyCode.HasValue).Select(k => k.FirmwareKeyCode!.Value).ToArray();
        Assert.Equal(68, codes.Length);
        Assert.Equal(68, codes.Distinct().Count());
    }

    [Theory]
    [InlineData("Esc", 0x6E)]
    [InlineData("1", 0x02)]
    [InlineData("Backspace", 0x0F)]
    [InlineData("Ins", 0x4B)]
    [InlineData("Z", 0x16)]
    [InlineData("Enter", 0x2B)]
    [InlineData("Del", 0x4C)]
    [InlineData("A", 0x1F)]
    [InlineData("S", 0x20)]
    [InlineData("PgUp", 0x55)]
    [InlineData("Shift L", 0x2C)]
    [InlineData("<>|", 0x2D)]
    [InlineData("Y", 0x2E)]
    [InlineData("C", 0x30)]
    [InlineData("B", 0x32)]
    [InlineData("Shift R", 0x39)]
    [InlineData("↑", 0x53)]
    [InlineData("PgDn", 0x56)]
    [InlineData("Ctrl L", 0x3A)]
    [InlineData("Win", 0x3B)]
    [InlineData("Alt", 0x3C)]
    [InlineData("Space", 0x3D)]
    [InlineData("AltGr", 0x3E)]
    [InlineData("Ctrl R", 0x40)]
    [InlineData("←", 0x4F)]
    [InlineData("↓", 0x54)]
    [InlineData("→", 0x59)]
    public void MatchesCapturedFirmwareKeyCodes(string label, byte expectedCode)
    {
        var key = Assert.Single(DeIsoLayout.Keys, k => k.Label == label);
        Assert.Equal(expectedCode, key.FirmwareKeyCode);
    }

    [Fact]
    public void BottomRowRightOrderMatchesVerifiedHardwareOrder()
    {
        var row4 = DeIsoLayout.Keys
            .Where(k => k.Row == 4)
            .OrderBy(k => k.Column)
            .Select(k => k.Label)
            .ToArray();

        Assert.Equal(
            ["Ctrl L", "Win", "Alt", "Space", "AltGr", "Fn", "Ctrl R", "←", "↓", "→"],
            row4);

        var viewKeys = Falchion.App.ViewModels.KeyCapViewModel.BuildDeIsoLayout();
        var row4X = viewKeys
            .Where(k => k.Key.Row == 4)
            .OrderBy(k => k.X)
            .Select(k => k.Label)
            .ToArray();

        Assert.Equal(row4, row4X);
    }

    [Fact]
    public void KeyCapShortLabelsLocalizeBetweenEnglishAndGerman()
    {
        var loc = new Falchion.App.Services.AppLocalizer { Language = "en" };
        var enKeys = Falchion.App.ViewModels.KeyCapViewModel.BuildDeIsoLayout(loc)
            .ToDictionary(k => k.Label, k => k.ShortLabel);
        Assert.Equal("Ctrl", enKeys["Ctrl L"]);
        Assert.Equal("Ctrl", enKeys["Ctrl R"]);
        Assert.Equal("Alt Gr", enKeys["AltGr"]);
        Assert.Equal("Ins", enKeys["Ins"]);
        Assert.Equal("Del", enKeys["Del"]);
        Assert.Equal("PgUp", enKeys["PgUp"]);
        Assert.Equal("PgDn", enKeys["PgDn"]);

        loc.Language = "de";
        var deKeys = Falchion.App.ViewModels.KeyCapViewModel.BuildDeIsoLayout(loc)
            .ToDictionary(k => k.Label, k => k.ShortLabel);
        Assert.Equal("Strg", deKeys["Ctrl L"]);
        Assert.Equal("Strg", deKeys["Ctrl R"]);
        Assert.Equal("Alt Gr", deKeys["AltGr"]);
        Assert.Equal("Einfg", deKeys["Ins"]);
        Assert.Equal("Entf", deKeys["Del"]);
        Assert.Equal("Bild↑", deKeys["PgUp"]);
        Assert.Equal("Bild↓", deKeys["PgDn"]);
        Assert.Equal("Leertaste", deKeys["Space"]);
    }
}
