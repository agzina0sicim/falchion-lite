# Third-Party Notices & Attributions

This project (**Falchion Lite**, `falchion-lite`) is licensed under the **GNU General Public License v3.0 (GPL-3.0)** — see [LICENSE](LICENSE).

The tables below list all external GitHub repositories, libraries (NuGet packages), and specifications that are either referenced directly as dependencies or used as technical references for protocol and layout information.

---

## 1. Referenced GitHub Repositories (Protocol & Layout Knowledge)

No source code was copied verbatim from these projects; they were used as references to identify USB IDs, status queries, Windows HID report behavior, and the ISO matrix grid.

| Repository | License | Information / Areas Used | Referenced In |
| --- | --- | --- | --- |
| **[seerge/g-helper](https://github.com/seerge/g-helper)**<br>Commit `ddece35f5cb3b19b46ad88db1e06d3db036f511f` | GPL-3.0 | - [`Falchion.cs` (L3–L49)](https://github.com/seerge/g-helper/blob/ddece35f5cb3b19b46ad88db1e06d3db036f511f/app/Peripherals/Keyboard/Models/Falchion.cs#L3-L49): USB IDs (`0B05:193C` wired / `0B05:193E` 2.4 GHz receiver) and `Falchion.ParseBattery` behavior<br>- [`AsusKeyboard.cs` (L190–L208, L409–L440)](https://github.com/seerge/g-helper/blob/ddece35f5cb3b19b46ad88db1e06d3db036f511f/app/Peripherals/Keyboard/AsusKeyboard.cs#L409-L440): `ProbeInterface` detection (`MI_01`, Usage Page `0xFF00`) and `ReadBattery` status query (`12 01`)<br>- [`AuraKeyboardLayouts.cs` (L328–L329)](https://github.com/seerge/g-helper/blob/ddece35f5cb3b19b46ad88db1e06d3db036f511f/app/Peripherals/Keyboard/AuraKeyboardLayouts.cs#L328-L329): ISO layout cross-check | `Falchion.Protocol/StatusQuery.cs`<br>`Falchion.Protocol/FalchionDevice.cs`<br>`Falchion.Hid/HidCollection.cs`<br>`Falchion.Protocol/DeIsoLayout.cs` |
| **[CalcProgrammer1/OpenRGB](https://github.com/CalcProgrammer1/OpenRGB)**<br>Commit `04aeccb4a1ec3804a7f2699224f4b36e0670113d` | GPL-2.0-or-later | - [`AsusAuraKeyboardControllerDetect.cpp` (L81–L82)](https://github.com/CalcProgrammer1/OpenRGB/blob/04aeccb4a1ec3804a7f2699224f4b36e0670113d/Controllers/AsusAuraUSBController/AsusAuraKeyboardController/AsusAuraKeyboardControllerDetect.cpp#L81-L82): Device detection `0B05:193C` / `0B05:193E`<br>- [`AsusAuraKeyboardController.cpp` (L78–L119)](https://github.com/CalcProgrammer1/OpenRGB/blob/04aeccb4a1ec3804a7f2699224f4b36e0670113d/Controllers/AsusAuraUSBController/AsusAuraKeyboardController/AsusAuraKeyboardController.cpp#L78-L119): `GetVersion` status query (`12 00`)<br>- [`AsusAuraKeyboardLayouts.h` (L257–L264, L2851–L2945)](https://github.com/CalcProgrammer1/OpenRGB/blob/04aeccb4a1ec3804a7f2699224f4b36e0670113d/Controllers/AsusAuraUSBController/AsusAuraKeyboardController/AsusAuraKeyboardLayouts.h#L257-L264): ISO matrix column grid (including the two-row ISO Enter key with a single LED) and LED/Aura addresses | `Falchion.Protocol/DeIsoLayout.cs`<br>`Falchion.Protocol/StatusQuery.cs`<br>`Falchion.Protocol/FalchionDevice.cs` |
| **[libusb/hidapi](https://github.com/libusb/hidapi)**<br>Commit `2df47a9c5eb9e8d2ebd39aa2db9a64591eb2fff3` | GPL-3.0 / BSD-Style / orig. HIDAPI | - [`windows/hid.c` (L1240–L1250)](https://github.com/libusb/hidapi/blob/2df47a9c5eb9e8d2ebd39aa2db9a64591eb2fff3/windows/hid.c#L1240-L1250): Documentation/behavior of the leading `0x00` byte for unnumbered Windows HID reports (65 instead of 64 bytes) | `Falchion.Protocol/StatusQuery.cs`<br>`Falchion.Hid/HidSharpTransport.cs`<br>`Falchion.Hid/HidSharpCommandTransport.cs` |

> **License compatibility note:** All three referenced OpenRGB files carry the header `SPDX-License-Identifier: GPL-2.0-or-later`. Together with `seerge/g-helper` (`GPL-3.0`) and the selected license option of `libusb/hidapi` (`GPL-3.0`), publishing this project under **GPL-3.0** is fully compatible.

---

## 2. Direct Library Dependencies (NuGet Packages)

| Package | Version | License | Repository / Source | Used In |
| --- | --- | --- | --- | --- |
| `Avalonia` | `11.3.24` | MIT | [AvaloniaUI/Avalonia](https://github.com/AvaloniaUI/Avalonia/) | `Falchion.App` |
| `Avalonia.Desktop` | `11.3.24` | MIT | [AvaloniaUI/Avalonia](https://github.com/AvaloniaUI/Avalonia/) | `Falchion.App` |
| `Avalonia.Themes.Fluent` | `11.3.24` | MIT | [AvaloniaUI/Avalonia](https://github.com/AvaloniaUI/Avalonia/) | `Falchion.App` |
| `CommunityToolkit.Mvvm` | `8.4.2` | MIT | [CommunityToolkit/dotnet](https://github.com/CommunityToolkit/dotnet) | `Falchion.App` |
| `HidSharp` | `2.6.4` | Apache-2.0 (Copyright 2010–2025 James F. Bellinger) | [software.seekye.com/hidsharp](https://software.seekye.com/hidsharp) | `Falchion.Hid` |
| `Microsoft.NET.Test.Sdk` | `17.14.1` | MIT | [microsoft/vstest](https://github.com/microsoft/vstest) | `Falchion.Tests` |
| `xunit` | `2.9.3` | Apache-2.0 | [xunit/xunit](https://github.com/xunit/xunit) | `Falchion.Tests` |
| `xunit.runner.visualstudio` | `2.8.2` | Apache-2.0 | [xunit/visualstudio.xunit](https://github.com/xunit/visualstudio.xunit) | `Falchion.Tests` |

*(Transitive dependencies, e.g. from the Avalonia and .NET runtime dependency trees, are subject to their respective licenses inside their NuGet packages.)*

---

## 3. Original Measurements & Technical Specifications

- **Protocol commands (`0B05:193C`):** The write commands `50 55` (Commit), `51 0A` (Touch LED mode), `51 20` (key/touch remapping), `51 2C` (lighting), `51 38` (sleep timer), `51 39` (power-save mode), and `51 3A` (low-battery lighting warning), as well as the 68 `FirmwareKeyCode` values and 5 touch zones (`C1`–`C5`), were independently determined via local USBPcap captures on owned hardware. Raw captures and profile backups are not part of this repository.
- **Standards & documentation:**
  - [USB-IF HID Usage Tables 1.5](https://www.usb.org/sites/default/files/hut1_5.pdf)
  - [USBPcap Capture Format](https://desowin.org/usbpcap/captureformat.html) & [USBPcap Tour](https://desowin.org/usbpcap/tour.html)
  - [PCAPNG Draft (`draft-tuexen-opsawg-pcapng-05`)](https://www.ietf.org/archive/id/draft-tuexen-opsawg-pcapng-05.html)
  - Wireshark Display Filter Reference ([usb](https://www.wireshark.org/docs/dfref/u/usb.html), [usbhid](https://www.wireshark.org/docs/dfref/u/usbhid.html))
  - [ASUS ROG Falchion Product Specifications](https://rog.asus.com/de/keyboards/keyboards/aura-rgb/rog-falchion-model/spec/)
