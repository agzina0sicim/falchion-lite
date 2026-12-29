<div align="center">

# Falchion Lite

**Control your ASUS ROG Falchion (DE-ISO) on Windows — lightweight, simple, no Armoury Crate.**

[![Release](https://img.shields.io/github/v/release/agzina0sicim/falchion-lite?style=flat-square&label=Release)](https://github.com/agzina0sicim/falchion-lite/releases)
[![Platform](https://img.shields.io/badge/Windows-10%2F11%20x64-0078D4?style=flat-square)](https://github.com/agzina0sicim/falchion-lite/releases)
[![License](https://img.shields.io/badge/License-GPL--3.0-blue?style=flat-square)](LICENSE)

[Download](https://github.com/agzina0sicim/falchion-lite/releases) · [Features](#features) · [Installation](#installation) · [Technical Details & Build](docs/Technical-and-Protocol.md)

</div>

---

Falchion Lite is a free, open-source Windows app for configuring lighting, keys, the touch bar, and power settings on the **ASUS ROG Falchion (DE-ISO)** — with no background services and no account required.

## Features

- **Keys** — Customize the DE-ISO layout across 105 verified remap targets, disable keys (`Fn` stays protected), or toggle optional host-side Gaming Mode (`Win`, `Alt+Tab`, `Alt+F4`).
- **Touch bar** — Configure all 5 zones and the LED mode (battery indicator or synced with keyboard lighting).
- **Lighting** — 10 effects with double color, 9 Rainbow directions, width, editable gradient stops (2–7), Quicksand direction/random, StarryNight/Quicksand/Raindrop speeds, Current/Raindrop background color, `LED Off`, and wired Per-Key RGB (`C0 81`) direct frames.
- **Power & system tray** — Battery level, sleep timer, power-saving mode, low-battery warning, and optional Windows startup.
- **Diagnostics** — Read-only device info, command log, and explicit 2-stage self-test (`12 00`/`12 01` + optional `50 55` echo check).
- **Auto-updater** — Checks GitHub Releases for new versions, verifies SHA-256 checksums, and installs updates in place (can be disabled in *Info*).
- **Minimal** — Runs locally, stores nothing in the cloud, and requires no administrator privileges.

## Installation

1. Download the latest **`FalchionLite-Setup-*-win-x64.exe`** from the **[Releases page](https://github.com/agzina0sicim/falchion-lite/releases)**.
2. Run the installer (per-user install, no admin rights required, includes Start Menu shortcut and optional autostart).
3. If Windows SmartScreen displays a warning: click *"More info" → "Run anyway"* (the binary is not commercially code-signed).

> **Note:** Configuration changes are currently written over the **USB cable** (`0B05:193C`). Over the **2.4 GHz receiver** (`0B05:193E`), the app currently operates in read-only mode.

## Safety & Privacy

- No Armoury Crate, no ASUS services, and no firmware flashing.
- Changes are only applied when you explicitly trigger them.
- Settings stay local in `%APPDATA%\Falchion-Lite\`.

## Documentation

- **[Technical Details, Build & Protocol](docs/Technical-and-Protocol.md)** — Project layout, build instructions, tests, diagnostics CLI, USB protocol, and open items
- **[Third-Party Notices](THIRD_PARTY_NOTICES.md)** — Referenced projects and NuGet packages

## License

Released under the **[GNU General Public License v3.0](LICENSE)**.
