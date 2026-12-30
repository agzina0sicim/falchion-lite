# Technical Documentation & Protocol Reference

This page collects all developer, build, and protocol details for **Falchion Lite** (`falchion-lite`). For the user overview, see [README](../README.md).

[Third-Party Notices & Attributions](../THIRD_PARTY_NOTICES.md)

## Projects

| Project | Purpose |
| --- | --- |
| [Falchion.App](../Falchion.App) | Minimalist Avalonia 11 desktop app (`11.3.24`, `CommunityToolkit.Mvvm 8.4.2`, dark theme): 69-key DE-ISO layout (including L-shaped ISO Enter, `Fn` protected, 105 verified remap targets, host-side Gaming Mode), 5-zone touch bar & LED mode, lighting (10 preset effects with double color, 9 Rainbow directions, width, 2–7 gradient stops, Quicksand random/direction, StarryNight/Quicksand/Raindrop speeds, Current/Raindrop background color, `LED Off`, and wired Per-Key RGB `C0 81` streaming), power/sleep/low-battery warning, info/log view with 2-stage self-test, GitHub Releases auto-updater, and system tray with 30–60 s read-only battery polling, single-instance guard, `--tray` startup, and synchronized Windows autostart toggle. Resource-optimized: software rendering (`Win32RenderingMode.Software`, `RedirectionSurface`, `ShouldRenderOnUIThread`), Windows system font (`Segoe UI Variable, Segoe UI` — without `Avalonia.Fonts.Inter`), `.LogToTrace()` only in Debug, workstation GC (`ConserveMemory=9`, `Concurrent=false`, `Server=false`), lazy views, and full `MainWindow` unloading while in tray. |
| [Falchion.Protocol](../Falchion.Protocol) | `StatusQuery` (including `FirmwareStatus.ParseInfo` with `Version` and `BatteryStatus.ParseInfo` with `SleepTimerRaw`, `PowerSaveActionRaw`, and `BatteryWarningRaw`), `DeIsoLayout` (69 keys, 68 measured `FirmwareKeyCode` values, `Fn` = `null`), `VerifiedCommands`, and `VerifiedCommand` (`internal` constructor, pre-validated 65-byte reports only). |
| [Falchion.Hid](../Falchion.Hid) | Read-only status path (`IHidTransport`, `HidSharpTransport`, `MockHidTransport`) and type-safe command path without any raw `byte[]` write API: `IFalchionCommandTransport`, `HidSharpCommandTransport` (wired `0B05:193C` only, echo check before `50 55` commit, wireless `193E` rejected), `MockCommandTransport` (single in-memory device state), and `DryRunCommandTransport` (`SupportsWrites = false`). |
| [Falchion.ProtocolProbe](../Falchion.ProtocolProbe) | Read-only CLI for device discovery, battery/firmware status queries, and offline analysis of USBPcap PCAPNG, Wireshark JSON, and hex dumps. No configuration or write commands. |
| [Falchion.Tests](../Falchion.Tests) | xUnit tests (`2.9.3`) without hardware access covering status parsers, layout, commands, transports, capture parsers, ViewModel, auto-updater, and local settings. |

## Safety Behavior in `Falchion.App`

- **Direct read-only startup (UI without `Mock`/`Dry-Run`):** On startup, `Falchion.App` directly uses `HidSharpCommandTransport(FalchionDevice.Wired)` with a read-only fallback to `FalchionDevice.Wireless` (`193E`). `MockCommandTransport` and `DryRunCommandTransport` remain in `Falchion.Hid` for unit tests and offline tooling.
- **Write protection.** Startup, tab switches, background polling, and shutdown never send configuration commands. `CanWrite` permits writes exclusively over a wired connection (`0B05:193C`) with a write-capable transport (`IsWiredConnected && _wiredTransport.SupportsWrites`). Before every write command, the app verifies firmware communication via `12 00`; a read error aborts the write. The 2.4 GHz receiver (`0B05:193E`) stays strictly read-only. There is no public raw-byte write function and no firmware flashing.
- **Status polling.** On startup and manual refresh, the app queries battery and firmware over USB cable. While in tray, it polls battery status every 30–60 seconds (default 45) via `12 01`. After switching to wired or after a failed firmware read, `12 00` is re-queried. On wireless or disconnect, firmware display is cleared. Only over USB cable are `12 01 [7]` (sleep timer), `[8]` (power-save mode), and `[10]` (battery warning) applied to the Power controls.
- **Local settings.** On user changes, the app saves low-battery warning enabled state, poll interval, warning threshold (5–50%), close-to-tray behavior, and automatic update checking in `%APPDATA%\Falchion-Lite\settings.json`. Confirmed touch zone bindings are stored separately in `%APPDATA%\Falchion-Lite\touch-state.json` and only read on startup (never automatically sent to the keyboard); unknown zones display as `Unknown` instead of `Default`. Both files are written atomically via a temporary file in the same directory. On load errors, existing files are left untouched. User inputs and logs are never stored there.
- **Host-side Gaming Mode (`Win`, `Alt+Tab`, `Alt+F4`).** Captures `02_winlock.pcapng` and `02b_altf4.pcapng` show Armoury Crate emits only an empty `50 55 00` without any `51 xx` lock opcode over USB. Falchion Lite therefore provides an optional, strictly **host-side** `WH_KEYBOARD_LL` keyboard lock (`Win32GamingModeHookService`). It sends no USB command, installs no kernel driver, and requires no administrator privileges. The master toggle always starts **off** on app launch (session-only; the four individual option preferences are persisted in `settings.json` with backward-compatible defaults). The hook is only installed while enabled with at least one lock active (zero hook overhead when off), stays active while minimized to tray, and is always released via `UnhookWindowsHookEx` on disable, error, or shutdown (including `Local\Falchion-Lite.Shutdown`). Keystrokes and window titles are never logged, stored, or transmitted; the optional "fullscreen apps only" check queries foreground geometry **on demand** only when a candidate blocked key is pressed (no polling). Because of Windows UIPI, a non-elevated hook cannot intercept keys sent to elevated (administrator) windows.
- **Manual Diagnostics Self-Test.** Inside *Info → Protocol & Diagnostics*, a button-triggered self-test (never automatic on startup, tab switches, or in tray) provides **Stage A (read-only)**: queries `12 00` (firmware) and `12 01` (battery/sleep) with roundtrip timing and length/header validation (works read-only on `0B05:193C` and `0B05:193E`, noting unverified 2.4 GHz fields). **Stage B (wired `0B05:193C` only, explicit inline confirmation)**: verifies `12 00` first, then sends a single `50 55` commit frame (`VerifiedCommands.CommitCommand()`, no configuration change) to verify echo integrity and timing (capture reference: ~70–75 ms for `50 55` echo, ~2–6 ms for config commands). Wireless `0B05:193E` is strictly blocked from Stage B. Results are shown inline, logged in the command log, and included in `DiagnosticsReportBuilder`.
- **Auto-updater (GitHub Releases).** Optionally checks 5 seconds after startup (toggleable under *Info*) or manually against `https://api.github.com/repos/agzina0sicim/falchion-lite/releases/latest` (no separate repo or token required). Drafts and prereleases are skipped; downloads are restricted to HTTPS on GitHub hosts, verify file size and SHA-256 via GitHub's `asset.digest` (with optional `SHA256SUMS.txt` cross-check/fallback when present; skipped only if neither is provided), and launch the matching `win-x64` installer with `/SILENT /CLOSEAPPLICATIONS /NORESTART /RELAUNCH=1`.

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

Currently **264 of 264 xUnit tests** pass (Release build with `TreatWarningsAsErrors=true`, `0` warnings, `0` errors). `Falchion.App` supports optional `--tray` (starts minimized in the system tray with no main window and no writes), `--smoke-tab <0..4>` (opens directly on the specified tab with read-only USB detection), and `--smoke-tray` (briefly opens and unloads the window through the real tray path). A second instance without `--tray` brings the running window to the foreground and exits cleanly (`Local\Falchion-Lite.SingleInstance` / `Local\Falchion-Lite.Activate`).

## Installer & Autostart

The per-user installer (`installer/Falchion-Lite.iss`, `PrivilegesRequired=lowest`, no admin privileges required) installs the single-file app to `%LOCALAPPDATA%\Programs\Falchion Lite` on fresh installs (updates preserve the existing install directory):

```powershell
# Release publish + Inno Setup installer build
.\scripts\build-installer.ps1
```

- **Output path:** `artifacts\installer\FalchionLite-Setup-<Version>-win-x64.exe` (version is read automatically from `Directory.Build.props`; currently `1.3.2`). Requires [Inno Setup 6](https://jrsoftware.org/isinfo.php) (`winget install --id JRSoftware.InnoSetup -e --scope user`).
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
& $probe --summarize-remaps .\captures\11_touch_all.pcapng
& $probe --inspect-rgb .\captures\09b_rgb_matrix.pcapng
```

- `--list-devices` reads HID descriptors for `0B05:193C` (wired) and `0B05:193E` (receiver).
- `--battery` and `--firmware` send exactly **one fixed output report** (`00 12 01` or `00 12 00`) to the validated `MI_01` collection (Usage Page `FF00`, unnumbered, 65-byte IN/OUT) and close the handle immediately afterward. `--mock`, `--analyze-pcap`, `--summarize-remaps`, and `--inspect-rgb` run completely offline (ignoring personal input endpoints `0x81`/`0x84`).
- `--summarize-remaps` prints a table of `51 20 <src> 00 <dst>` frames with echo status, anomalies, and newly observed target codes not yet in `VerifiedCommands.KnownTargetCodes`.
- `--inspect-rgb` dumps `51 2C` frames with clearly marked **offline hypotheses only** (never used for hardware writes).
- Exit codes: `0` success, `1` device/file/format error, `2` unknown arguments, `3` no matching collections or no parsable reports.
- Supported analysis formats: **PCAPNG** (Little Endian, LinkType 249 / USBPcap, Enhanced Packet Blocks; convert classic `.pcap` beforehand with `editcap -F pcapng`), **Wireshark JSON** (UTF-8, e.g. `tshark -T json`, optionally with `--device BUS:ADDRESS` as decimal values), and **hex dumps** (`.hex`/`.txt`). Raw captures under `captures\` are excluded via `.gitignore`.

## Verified Protocol Data (`0B05:193C`, `MI_01` EP `0x03` / `0x83`)

The wired protocol (`0B05:193C`) is verified across 51 local USBPcap captures (raw captures remain outside the repo via `.gitignore`). All offsets in the table are **0-based payload indices** (64 bytes). On Windows with HidSharp, a leading zero byte (`report[0] = 0x00`) is prepended, so Windows indices are **+1**. Configuration commands are echoed byte-for-byte on endpoint `0x83`.

| Function | Payload (from byte 0, remainder `00`) | Verified Values / Bounds |
| --- | --- | --- |
| Read firmware & active slot | `12 00` | Reply `[4..6]` = `02 92 32` (`32.92.02`, bytes `[6,5,4]` in display order), `[10]` active slot: `01` = Profile 1, `05` = Profile 5, `06` = Default. |
| Read battery & power state | `12 01` | Reply `[5]` gauge (`0..10`), `[6]` sleep (`00`..`04` = 1/2/3/5/10 min, `FF` = Never), `[7]` power-save action (`00` = Off, `01` = LEDs Off, `02` = Dim), `[8]` charge flag (`0` off, `1` charging), `[9]` battery warning (`00` = Never, `01`..`05` = 10%..50%), `[10]` percent (`0..100`). |
| Commit / Apply | `50 55` | Auto-save after setting changes (not sent between live color changes in `09a`). |
| Touch LED mode | `51 0A 00 00 <mode>` | `00` = sync with keyboard lighting, `01` = battery mode (`03c`). |
| Remap key / touch zone | `51 20 <src> 00 <dst>` | 68/68 DE-ISO source codes (1-based IBM-102/104 positions, see [DeIsoLayout.cs](../Falchion.Protocol/DeIsoLayout.cs)) + 5 touch zones (`C1`–`C5`). **105 verified targets** (`01`–`01f`, `03`/`03b`, `11`, `12`, `12c`, `13a`–`13i`): `00` Disabled, `FF` Default, `A`–`Z` (26/26), `0`–`9` (10/10), `ß`/`´`/`Ü`/`+`/`Ö`/`Ä`/`#`/`<>\|`/`-`, `F1`–`F12` (`70`–`7B`), Nav/Arrows (`4B`/`4C`/`4F`/`50`/`51`/`53`/`54`/`55`/`56`/`59`), Modifiers/Ctrl (`0F`/`10`/`1E`/`2B`/`2C`/`39`/`3A`/`3B`/`3D`/`40`/`41`/`6E`), Lock/Numpad (`5A`/`7D`, `Num 0`–`Num 9` = `63`/`5D`/`62`/`67`/`5C`/`61`/`66`/`5B`/`60`/`65`, `Num .` = `68`, `Num / * - +` = `5F`/`64`/`69`/`6A`), Media (`B4`–`B7`), Volume (`BB`/`BC`), Zoom (`C7`). *(Note: `12c_keys_reset_all` also included `0x9F` during a full reset as a likely `Fn` candidate.)* |
| Lighting (hardware effects) | `51 2C <eff> 00 <spd> <bri> <mode> <dir> <wid> ...` | 10 effects `00`–`09` (`09b`), brightness `00`–`64` (`0`–`100%`). Speed `[4]`: `Reactive` (`08`/`0F`/`16`), `Quicksand` (`0C`/`0F`/`14`), `StarryNight` (`0A`/`0F`/`19`, `14b`/`14i`), `Raindrop` (`0E`/`14`/`1B`, `14b`/`14i`). Color mode `[6]`: `00` Single/Pattern, `01` Random (`14d`), `10` Double (`14a`, `RGB1`=`[9..11]`, `RGB2`=`[12..14]`). Direction `[7]`: `00` Right, `01` UpLeft, `02` Down, `03` UpRight, `04` Left, `05` DownRight, `06` Up, `07` DownLeft, `08` Center/Split, `FF` None (`14c`, `14c2`, `14d`, `14g`). Width `[8]`: `00` Low, `01` Normal, `02` High, `FF` None (`14c`). `Rainbow`/`Ripple` stops: `[9]` count (`2..7`), `[10..10+4×N-1]` = `(pos%, R, G, B)` (`14k2`, `14k3`). `Quicksand` (`07`): `[8]=FF`, `[9..23]` = 5×RGB triplets (`[23]=02` is Blue of Green `#06FF02`, `14k2`). `Current`/`Raindrop` background: `[15..17]` = background RGB (`14j`) or `FF FF 00` when background is off (`14a`, `14b`, `14k2`). `LED Off` = `Static`, `100%`, `(0,0,0)`. |
| Per-key RGB direct streaming | `C0 81 <rem> 00 [<addr> <R> <G> <B>]×15` | 10 packets per frame (`<rem>` = `90, 81, 72, 63, 54, 45, 36, 27, 18, 09`; 144 slots = 18×8 `AuraCode` grid matching [DeIsoLayout.cs](../Falchion.Protocol/DeIsoLayout.cs); packet 10 zero-padded after `[39]`). Single ACK reply on `0x83`: `C0 82 90 00...` (~3 ms). Exit direct mode by sending any `51 2C` command (`14e`, `14f`). |
| Sleep timer | `51 38 00 00 <preset>` | `00` = 1 min, `01` = 2 min, `02` = 3 min, `03` = 5 min, `04` = 10 min, `FF` = Never (`05`, `10`). |
| Power-save action | `51 39 00 00 <action>` | `00` = Off, `01` = Turn off keyboard LEDs, `02` = Dim keyboard LEDs (`05d`, `10`). |
| Battery lighting warning | `51 3A 00 00 <preset>` | `00` = Never, `01` = 10%, `02` = 20%, `03` = 30%, `04` = 40%, `05` = 50% (`05b`, `10`). |

### Known Open Items

- **2.4 GHz receiver (`0B05:193E`):** Firmware version, battery, and write packets over 2.4 GHz are not yet measured (`HidSharpCommandTransport` blocks `193E` writes).
- **Remaining target codes & `Fn` layer:** **105** target codes are verified; comma (`0x35`), dot (`0x36`), `Alt` (`0x3C`), `AltGr` (`0x3E`), `RWin`, `PrintScr`, `Pause`, and `0x9F` (`Fn` reset candidate) remain unverified as targets (WebView2/OS intercepted or remapped synthetic events, confirmed again by scancode retry in `13j_targets_special_retry.pcapng`).
- **Macros & Aura Creator:** The Macros module was not installed; `Aura Creator 4.7.5.0` did not list Falchion under available devices (while `Aura Sync` streamed `C0 81` per-key frames directly in `14e`). All planned `51 2C` lighting fields (including 9 directions, stop counts `[9..37]`, `Quicksand` 5×RGB `[9..23]`, `StarryNight`/`Raindrop` fast speeds, and `Current`/`Raindrop` background RGB `[15..17]`) are now verified across `14a`–`14k3`.
- **Disable `Alt+Tab` / `Alt+F4`:** Only an empty `50 55 00` without a `51 xx` lock command was observed over USB (`02`, `02b`) — implemented host-side via optional `WH_KEYBOARD_LL` hook in `Falchion.App`.
- **Live hardware write test:** **Passed.** Stage A (`12 00` = 3–4 ms, `12 01` = 2 ms), Stage B (`50 55` commit echo = 75 ms), and reversible live `51 38` write/readback test on Profile 5 (`3 min → 5 min`: echo 3 ms, commit 77 ms, `12 01 [7]=0x03`; restored `5 min → 3 min`: echo 2 ms, commit 78 ms, `12 01 [7]=0x02`) all passed live against `0B05:193C` (FW `32.92.02`). Profile 5 and active slot `0x06` (`Default`) were restored cleanly.

## References & License

Full breakdown of all referenced repositories, commits, NuGet packages, and licenses: **[THIRD_PARTY_NOTICES.md](../THIRD_PARTY_NOTICES.md)**.

- G-Helper (`GPL-3.0`): [Falchion and FalchionWireless](https://github.com/seerge/g-helper/blob/ddece35f5cb3b19b46ad88db1e06d3db036f511f/app/Peripherals/Keyboard/Models/Falchion.cs#L3-L49), [AsusKeyboard.ReadBattery](https://github.com/seerge/g-helper/blob/ddece35f5cb3b19b46ad88db1e06d3db036f511f/app/Peripherals/Keyboard/AsusKeyboard.cs#L409-L440), and [ProbeInterface](https://github.com/seerge/g-helper/blob/ddece35f5cb3b19b46ad88db1e06d3db036f511f/app/Peripherals/Keyboard/AsusKeyboard.cs#L190-L208).
- OpenRGB (`GPL-2.0-or-later`): [Device detection](https://github.com/CalcProgrammer1/OpenRGB/blob/04aeccb4a1ec3804a7f2699224f4b36e0670113d/Controllers/AsusAuraUSBController/AsusAuraKeyboardController/AsusAuraKeyboardControllerDetect.cpp#L81-L82), [GetVersion](https://github.com/CalcProgrammer1/OpenRGB/blob/04aeccb4a1ec3804a7f2699224f4b36e0670113d/Controllers/AsusAuraUSBController/AsusAuraKeyboardController/AsusAuraKeyboardController.cpp#L78-L119), and [Windows hidapi (`libusb/hidapi`)](https://github.com/libusb/hidapi/blob/2df47a9c5eb9e8d2ebd39aa2db9a64591eb2fff3/windows/hid.c#L1240-L1250).
- [OpenRGB ISO Matrix](https://github.com/CalcProgrammer1/OpenRGB/blob/04aeccb4a1ec3804a7f2699224f4b36e0670113d/Controllers/AsusAuraUSBController/AsusAuraKeyboardController/AsusAuraKeyboardLayouts.h#L257-L264), [LED addresses](https://github.com/CalcProgrammer1/OpenRGB/blob/04aeccb4a1ec3804a7f2699224f4b36e0670113d/Controllers/AsusAuraUSBController/AsusAuraKeyboardController/AsusAuraKeyboardLayouts.h#L2851-L2945), [G-Helper ISO layout](https://github.com/seerge/g-helper/blob/ddece35f5cb3b19b46ad88db1e06d3db036f511f/app/Peripherals/Keyboard/AuraKeyboardLayouts.cs#L328-L329), [USB-IF Usage Tables](https://www.usb.org/sites/default/files/hut1_5.pdf), [USBPcap Format](https://desowin.org/usbpcap/captureformat.html), [PCAPNG](https://www.ietf.org/archive/id/draft-tuexen-opsawg-pcapng-05.html), and [ASUS Product Specifications](https://rog.asus.com/de/keyboards/keyboards/aura-rgb/rog-falchion-model/spec/).

Project source code is licensed under the **[GNU General Public License v3.0](../LICENSE)** (`GPL-3.0`).
