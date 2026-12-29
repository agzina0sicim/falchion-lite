# Technical Documentation & Protocol Reference

This page collects all developer, build, and protocol details for **Falchion Lite** (`falchion-lite`). For the user overview, see [README](../README.md).

[Third-Party Notices & Attributions](../THIRD_PARTY_NOTICES.md)

## Projects

| Project | Purpose |
| --- | --- |
| [Falchion.App](../Falchion.App) | Minimalist Avalonia 11 desktop app (`11.3.24`, `CommunityToolkit.Mvvm 8.4.2`, dark theme): 69-key DE-ISO layout (including L-shaped ISO Enter, `Fn` protected), 5-zone touch bar & LED mode, lighting (10 preset effects + RGB color for `Static`/`Reactive` + brightness/speed/`LED Off`), power/sleep/low-battery warning, info/log view, GitHub Releases auto-updater, and system tray with 30–60 s read-only battery polling, single-instance guard, `--tray` startup, and synchronized Windows autostart toggle. Resource-optimized: software rendering (`Win32RenderingMode.Software`, `RedirectionSurface`, `ShouldRenderOnUIThread`), Windows system font (`Segoe UI Variable, Segoe UI` — without `Avalonia.Fonts.Inter`), `.LogToTrace()` only in Debug, workstation GC (`ConserveMemory=9`, `Concurrent=false`, `Server=false`), lazy views, and full `MainWindow` unloading while in tray. |
| [Falchion.Protocol](../Falchion.Protocol) | `StatusQuery` (including `FirmwareStatus.ParseInfo` with `Version` and `BatteryStatus.ParseInfo` with `SleepTimerRaw`), `DeIsoLayout` (69 keys, 68 measured `FirmwareKeyCode` values, `Fn` = `null`), `VerifiedCommands`, and `VerifiedCommand` (`internal` constructor, pre-validated 65-byte reports only). |
| [Falchion.Hid](../Falchion.Hid) | Read-only status path (`IHidTransport`, `HidSharpTransport`, `MockHidTransport`) and type-safe command path without any raw `byte[]` write API: `IFalchionCommandTransport`, `HidSharpCommandTransport` (wired `0B05:193C` only, echo check before `50 55` commit, wireless `193E` rejected), `MockCommandTransport` (single in-memory device state), and `DryRunCommandTransport` (`SupportsWrites = false`). |
| [Falchion.ProtocolProbe](../Falchion.ProtocolProbe) | Read-only CLI for device discovery, battery/firmware status queries, and offline analysis of USBPcap PCAPNG, Wireshark JSON, and hex dumps. No configuration or write commands. |
| [Falchion.Tests](../Falchion.Tests) | xUnit tests (`2.9.3`) without hardware access covering status parsers, layout, commands, transports, capture parsers, ViewModel, auto-updater, and local settings. |

## Safety Behavior in `Falchion.App`

- **Direct read-only startup (UI without `Mock`/`Dry-Run`):** On startup, `Falchion.App` directly uses `HidSharpCommandTransport(FalchionDevice.Wired)` with a read-only fallback to `FalchionDevice.Wireless` (`193E`). `MockCommandTransport` and `DryRunCommandTransport` remain in `Falchion.Hid` for unit tests and offline tooling.
- **Write protection.** Startup, tab switches, background polling, and shutdown never send configuration commands. `CanWrite` permits writes exclusively over a wired connection (`0B05:193C`) with a write-capable transport (`IsWiredConnected && _wiredTransport.SupportsWrites`). Before every write command, the app verifies firmware communication via `12 00`; a read error aborts the write. The 2.4 GHz receiver (`0B05:193E`) stays strictly read-only. There is no public raw-byte write function and no firmware flashing.
- **Status polling.** On startup and manual refresh, the app queries battery and firmware over USB cable. While in tray, it polls battery status every 30–60 seconds (default 45) via `12 01`. After switching to wired or after a failed firmware read, `12 00` is re-queried. On wireless or disconnect, firmware display is cleared. Only over USB cable is `12 01 [7]` applied to the sleep timer selection.
- **Local settings.** On user changes, the app saves low-battery warning enabled state, poll interval, warning threshold (5–50%), close-to-tray behavior, and automatic update checking in `%APPDATA%\Falchion-Lite\settings.json`. Confirmed touch zone bindings are stored separately in `%APPDATA%\Falchion-Lite\touch-state.json` and only read on startup (never automatically sent to the keyboard); unknown zones display as `Unknown` instead of `Default`. Both files are written atomically via a temporary file in the same directory. On load errors, existing files are left untouched. User inputs and logs are never stored there.
- **Auto-updater (GitHub Releases).** Optionally checks 5 seconds after startup (toggleable under *Info*) or manually against `https://api.github.com/repos/agzina0sicim/falchion-lite/releases/latest` (no separate repo or token required). Drafts and prereleases are skipped; downloads are restricted to HTTPS on GitHub hosts, verify file size and SHA-256 (`asset.digest` / `SHA256SUMS.txt`), and launch the matching `win-x64` installer with `/SILENT /CLOSEAPPLICATIONS /NORESTART /RELAUNCH=1`.

## Build, Test, and Publish

Requires a .NET SDK 8 or newer supporting `net8.0` (tested with SDK `10.0.403`). From the solution directory using a local cache under `.local\` (or your default NuGet configuration):

```powershell
$env:DOTNET_CLI_HOME = (Resolve-Path '.\.local').Path
$env:NUGET_PACKAGES = (Join-Path $env:DOTNET_CLI_HOME 'packages')
$env:NUGET_HTTP_CACHE_PATH = (Join-Path $env:DOTNET_CLI_HOME 'http-cache')

dotnet build .\Falchion.sln -c Release
dotnet test .\Falchion.sln -c Release --no-build

# Portable single-file app (Windows x64)
dotnet publish .\Falchion.App\Falchion.App.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
  -o .\artifacts\Falchion.App-win-x64

# Optional CLI diagnostics probe (Windows x64)
dotnet publish .\Falchion.ProtocolProbe\Falchion.ProtocolProbe.csproj -c Release -r win-x64 --self-contained true `
  -o .\artifacts\win-x64
```

Currently **212 of 212 xUnit tests** pass (Release build with `TreatWarningsAsErrors=true`, `0` warnings, `0` errors). `Falchion.App` supports optional `--tray` (starts minimized in the system tray with no main window and no writes), `--smoke-tab <0..4>` (opens directly on the specified tab with read-only USB detection), and `--smoke-tray` (briefly opens and unloads the window through the real tray path). A second instance without `--tray` brings the running window to the foreground and exits cleanly (`Local\Falchion-Lite.SingleInstance` / `Local\Falchion-Lite.Activate`).

## Installer & Autostart

The per-user installer (`installer/Falchion-Lite.iss`, `PrivilegesRequired=lowest`, no admin privileges required) installs the single-file app to `%LOCALAPPDATA%\Programs\Falchion Lite` on fresh installs (updates preserve the existing install directory):

```powershell
# Release publish + Inno Setup installer build
.\scripts\build-installer.ps1
```

- **Output path:** `artifacts\installer\FalchionLite-Setup-<Version>-win-x64.exe` (version is read automatically from `Directory.Build.props`; currently `1.0.0`). Requires [Inno Setup 6](https://jrsoftware.org/isinfo.php) (`winget install --id JRSoftware.InnoSetup -e --scope user`).
- **Single source of truth for autostart:** The installer, the "Start with Windows" toggle under *Power → System Tray*, and Windows Task Manager all share the exact same entry:
  - Registry: `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`
  - Value name: `Falchion-Lite`
  - Value: `"[InstallDir]\Falchion.App.exe" --tray`
  - **Displayed in Task Manager (*Startup apps*):** `Falchion Lite` (`ProductName` / `AssemblyTitle` of the EXE). If disabled there, the app reads `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run` and displays the state accordingly.
- **Updates:** Fixed `AppId` for clean in-place upgrades. A running instance is gracefully closed before update or uninstall via `Local\Falchion-Lite.Shutdown` (fallback: `AppMutex` / `CloseApplications`). On silent updates via the built-in updater (`/RELAUNCH=1`), the new version relaunches automatically afterward. The autostart checkbox reflects the actual registry state during updates (even if toggled inside the app) and updates the executable path if needed.
- **Uninstall:** Removes the "Apps & Features" entry, shortcuts, and the registry values under `Run` and `StartupApproved\Run` (even if autostart was enabled later inside the app). Personal app data in `%APPDATA%\Falchion-Lite\` (`settings.json`, `touch-state.json`) is not deleted automatically.
- **Windows SmartScreen note:** Releases are not commercially code-signed. Windows SmartScreen may show a warning on first run (*"More info" → "Run anyway"*). Verify downloads against the asset's SHA-256 digest on GitHub Releases.

## Diagnostics CLI (`Falchion.ProtocolProbe`)

```powershell
$probe = '.\artifacts\win-x64\Falchion.ProtocolProbe.exe'
& $probe --list-devices
& $probe --battery --mock
& $probe --battery
& $probe --firmware --pid 193C
& $probe --analyze-pcap .\samples\battery.hex
& $probe --analyze-pcap .\captures\01_remap_key.pcapng
```

- `--list-devices` reads HID descriptors for `0B05:193C` (wired) and `0B05:193E` (receiver).
- `--battery` and `--firmware` send exactly **one fixed output report** (`00 12 01` or `00 12 00`) to the validated `MI_01` collection (Usage Page `FF00`, unnumbered, 65-byte IN/OUT) and close the handle immediately afterward. `--mock` and `--analyze-pcap` run completely offline.
- Exit codes: `0` success, `1` device/file/format error, `2` unknown arguments, `3` no matching collections or no parsable reports.
- Supported analysis formats: **PCAPNG** (Little Endian, LinkType 249 / USBPcap, Enhanced Packet Blocks; convert classic `.pcap` beforehand with `editcap -F pcapng`), **Wireshark JSON** (UTF-8, e.g. `tshark -T json`, optionally with `--device BUS:ADDRESS` as decimal values), and **hex dumps** (`.hex`/`.txt`). Raw captures under `captures\` are excluded via `.gitignore`.

## Verified Protocol Data (`0B05:193C`, `MI_01` EP `0x03` / `0x83`)

The wired protocol (`0B05:193C`) is verified across 26 local USBPcap captures (raw captures remain outside the repo via `.gitignore`). All offsets in the table are **0-based payload indices** (64 bytes). On Windows with HidSharp, a leading zero byte (`report[0] = 0x00`) is prepended, so Windows indices are **+1**. Configuration commands are echoed byte-for-byte on endpoint `0x83`.

| Function | Payload (from byte 0, remainder `00`) | Verified Values / Bounds |
| --- | --- | --- |
| Read firmware | `12 00` | Reply `[4..6]` = `02 92 32` (`32.92.02`, bytes `[6,5,4]` in display order). |
| Read battery & sleep | `12 01` | Reply `[5]` gauge (`0..10`), `[6]` sleep (`02` = 3 min, `FF` = Never; 2 data points), `[8]` charge flag (`0` off, `1` charging), `[10]` percent (`0..100`). |
| Commit / Apply | `50 55` | Auto-save after setting changes (not sent between live color changes in `09a`). |
| Touch LED mode | `51 0A 00 00 <mode>` | `00` = sync with keyboard lighting, `01` = battery mode (`03c`). |
| Remap key / touch zone | `51 20 <src> 00 <dst>` | 68/68 DE-ISO source codes (1-based IBM-102/104 positions, see [DeIsoLayout.cs](../Falchion.Protocol/DeIsoLayout.cs)) + 5 touch zones (`C1`–`C5`). Verified targets: `00` Disabled, `1F` A, `30` C, `32` B, `B4`–`B7` media, `BB`/`BC` volume, `C7` zoom, `FF` default (`01`–`01f`, `03`/`03b`, `11`, `12`, `12c`). *(Note: `12c_keys_reset_all` also included `0x9F` during a full reset as a likely `Fn` candidate.)* |
| Lighting (basic effects) | `51 2C <eff> 00 <spd> <bri> 00 [7..8] <R> <G> <B> ...` | 10 effects `00`–`09` (`09b`), brightness `00`–`64` (`0`–`100%`), speed for `Reactive` `08`/`0F`/`16`, RGB `[9..11]` for single-color effects (`09a`). `LED Off` = `Static`, `100%`, `(0,0,0)`. |
| Sleep timer | `51 38 00 00 <preset>` | `00` = 1 min, `01` = 2 min, `02` = 3 min, `03` = 5 min, `04` = 10 min, `FF` = Never (`05`, `10`). |
| Power-save action | `51 39 00 00 <action>` | `00` = Off, `01` = Turn off keyboard LEDs, `02` = Dim keyboard LEDs (`05d`, `10`). |
| Battery lighting warning | `51 3A 00 00 <preset>` | `00` = Never, `01` = 10%, `02` = 20%, `03` = 30%, `04` = 40%, `05` = 50% (`05b`, `10`). |

### Known Open Items

- **2.4 GHz receiver (`0B05:193E`):** Firmware version, battery, and write packets over 2.4 GHz are not yet measured (`HidSharpCommandTransport` blocks `193E` writes).
- **Keyboard target codes & `Fn` layer:** All 68 source codes are verified; verified target codes currently include `A`/`B`/`C`, media/zoom, `00`, and `FF` (`Fn` layer and `0x9F` remain open).
- **Macros & per-key RGB (`Aura Creator`):** The corresponding Armoury Crate modules were not installed; internal semantics of payload bytes `[7..8]` (single-color), `[7..37]` (`Rainbow`/`Ripple`), and `[7..23]` (`Quicksand`) remain open.
- **Disable `Alt+Tab` / `Alt+F4`:** Only an empty `50 55 00` without a `51 xx` lock command was observed over USB (`02`, `02b`) — likely handled host-side.
- **Live hardware write test:** `HidSharpCommandTransport` has been verified against `Mock`/`DryRun`; an end-to-end live write test from `Falchion.App` is still pending.

## References & License

Full breakdown of all referenced repositories, commits, NuGet packages, and licenses: **[THIRD_PARTY_NOTICES.md](../THIRD_PARTY_NOTICES.md)**.

- G-Helper (`GPL-3.0`): [Falchion and FalchionWireless](https://github.com/seerge/g-helper/blob/ddece35f5cb3b19b46ad88db1e06d3db036f511f/app/Peripherals/Keyboard/Models/Falchion.cs#L3-L49), [AsusKeyboard.ReadBattery](https://github.com/seerge/g-helper/blob/ddece35f5cb3b19b46ad88db1e06d3db036f511f/app/Peripherals/Keyboard/AsusKeyboard.cs#L409-L440), and [ProbeInterface](https://github.com/seerge/g-helper/blob/ddece35f5cb3b19b46ad88db1e06d3db036f511f/app/Peripherals/Keyboard/AsusKeyboard.cs#L190-L208).
- OpenRGB (`GPL-2.0-or-later`): [Device detection](https://github.com/CalcProgrammer1/OpenRGB/blob/04aeccb4a1ec3804a7f2699224f4b36e0670113d/Controllers/AsusAuraUSBController/AsusAuraKeyboardController/AsusAuraKeyboardControllerDetect.cpp#L81-L82), [GetVersion](https://github.com/CalcProgrammer1/OpenRGB/blob/04aeccb4a1ec3804a7f2699224f4b36e0670113d/Controllers/AsusAuraUSBController/AsusAuraKeyboardController/AsusAuraKeyboardController.cpp#L78-L119), and [Windows hidapi (`libusb/hidapi`)](https://github.com/libusb/hidapi/blob/2df47a9c5eb9e8d2ebd39aa2db9a64591eb2fff3/windows/hid.c#L1240-L1250).
- [OpenRGB ISO Matrix](https://github.com/CalcProgrammer1/OpenRGB/blob/04aeccb4a1ec3804a7f2699224f4b36e0670113d/Controllers/AsusAuraUSBController/AsusAuraKeyboardController/AsusAuraKeyboardLayouts.h#L257-L264), [LED addresses](https://github.com/CalcProgrammer1/OpenRGB/blob/04aeccb4a1ec3804a7f2699224f4b36e0670113d/Controllers/AsusAuraUSBController/AsusAuraKeyboardController/AsusAuraKeyboardLayouts.h#L2851-L2945), [G-Helper ISO layout](https://github.com/seerge/g-helper/blob/ddece35f5cb3b19b46ad88db1e06d3db036f511f/app/Peripherals/Keyboard/AuraKeyboardLayouts.cs#L328-L329), [USB-IF Usage Tables](https://www.usb.org/sites/default/files/hut1_5.pdf), [USBPcap Format](https://desowin.org/usbpcap/captureformat.html), [PCAPNG](https://www.ietf.org/archive/id/draft-tuexen-opsawg-pcapng-05.html), and [ASUS Product Specifications](https://rog.asus.com/de/keyboards/keyboards/aura-rgb/rog-falchion-model/spec/).

Project source code is licensed under the **[GNU General Public License v3.0](../LICENSE)** (`GPL-3.0`).
