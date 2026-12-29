# Capture-Checkliste · Erweiterungen (Remapping & RGB)

Diese Checkliste deckt **Arbeitspaket 1 (Tastenziel-Codes `[4]`)** und **Arbeitspaket 3 (offene RGB-Effekt-Bytes & Per-Key-RGB)** ab.
Alle bisherigen Roh-Captures (`00_idle` bis `12c_keys_reset_all`, lokal unter `captures\`) wurden **offline** ausgewertet; es wurden keine unbestätigten Bytes in `VerifiedCommands` aufgenommen.

## Abschluss-Update (29.12.2026)

Alle Hauptserien (`13a`–`13j`, `14a`–`14k3`, insgesamt 51 Captures) wurden gemessen, offline ausgewertet und — soweit eindeutig belegt — in `Falchion.Protocol`, `Falchion.App`, `Falchion.ProtocolProbe` und `Falchion.Tests` übernommen (siehe [Technical-and-Protocol.md](Technical-and-Protocol.md)):
- **Tastenziel-Codes:** **105** verifizierte Zielcodes (inkl. `A`–`Z`, `0`–`9`, DE-Umlaute/Satzzeichen außer `,`/`.`, `F1`–`F12`, Navigation/Pfeile, Modifier außer `Alt`/`AltGr`/`RWin`, `Menu`, `Num Lock`, `Scroll Lock`, **Numpad `0`–`9` & `.`** bei `NumLock=ON` aus `13i`, Numpad-Operatoren, Medien/Vol/Zoom, `00`, `FF`).
- **Erweiterte RGB-Bytes (`51 2C`):** `[6]` Farbmodus (`00`/`01`/`10` + `RGB1`/`RGB2` `[9..14]`), **alle 9 Richtungen** `[7]` (`00`–`08` + `FF`, `14g`), `[8]` Dicke (`00`/`01`/`02`/`FF`, `14c`), `Rainbow`/`Ripple` Gradienten-Stops `[9]=2..7` + `[10..37]` (`14k2`/`14k3`), `Quicksand` `[8]=FF` + 5×RGB `[9..23]` (`[23]=02` ist Blau von Grün `#06FF02`, `14k2`), `Current`/`Raindrop` Hintergrund-RGB `[15..17]` bzw. `FF FF 00` Aus (`14a`/`14b`/`14j`/`14k2`), **alle Speed-Stufen** inkl. Fast bei `StarryNight` (`0A`) und `Raindrop` (`0E`, `14i`).
- **Per-Key-RGB (`C0 81` / `C0 82 90`):** Vollständig dekodiert aus `Aura Sync` (`14e`, `14f`; 10 Pakete à 15×4 B `(aura_addr, R, G, B)` für 144 Slots, Exit per regulärem `51 2C`). `Aura Creator 4.7.5.0` listete Falchion selbst nicht unter den verfügbaren Geräten.
- **Weiterhin offen:** `,` (`0x35`), `.` (`0x36`), `Alt` (`0x3C`), `AltGr` (`0x3E`), `RWin`, `PrintScr`, `Pause`, `0x9F` (auch per `KEYEVENTF_SCANCODE` in `13j` abgefangen/umgelenkt), `Makros`, sowie `0B05:193E` (2,4 GHz).

## Allgemeine Aufnahmeregeln (verbindlich)

- **Gerät & Schnittstelle:** ausschließlich kabelgebunden `0B05:193C`, `MI_01` (`INT 0x03` OUT / `INT 0x83` IN). `0B05:193E` (2,4 GHz) wird hier nicht beschrieben.
- **Profil:** **Profil 5** (Testslot). Nach Abschluss Profil 5 auf den Ausgangszustand zurückstellen und wieder auf **Profil 1** wechseln.
- **USBPcap-Filter:** Schnittstelle `USBPcap1`, **`--devices 1`**, `--capture-from-all-devices` **aus**, `--capture-from-new-devices` **aus**, `--inject-descriptors`, `--snaplen 65535` (~3 s Vorlauf). Falls klassisches `.pcap` erzeugt wird: `editcap -F pcapng <in.pcap> <out.pcapng>`.
- **Datenschutz:** Während laufender Aufnahmen **keine persönlichen Tastatureingaben** (`0x81`/`0x84`). Roh-Captures ausschließlich lokal unter `captures\` speichern (gitignored, niemals committen).
- **Ausgangs-Restore:** Nach jedem Block die geänderte Taste/Einstellung wieder auf `Standard` (bzw. `Reaktiv`, Gelb, `50 %`, mittel) zurücksetzen und im Protokoll vermerken.
- **Offline-Auswertung mit `Falchion.ProtocolProbe`:**
  - Remapping: `Falchion.ProtocolProbe --summarize-remaps .\captures\<datei>.pcapng`
  - RGB (nur Hypothesen!): `Falchion.ProtocolProbe --inspect-rgb .\captures\<datei>.pcapng`
  - Standard-Diff: `Falchion.ProtocolProbe --analyze-pcap .\captures\<datei>.pcapng`

---

## Teil A · Tastenziel-Codes (`51 20 <src> 00 <dst>`)

### Ist-Stand (belegt)
- Quellcode `[2]`: **68/68** DE-ISO-Positionen in `DeIsoLayout.cs` (`12_keys_de_iso.pcapng`, 1-basierte IBM-102/104-Positionen, `Fn` = `null`) + **5** Touch-Zonen (`C1`–`C5`).
- Zielcode `[4]`: bisher nur **12** Werte in `KnownTargetCodes` verifiziert: `00` (Aus), `1F` (A), `30` (C), `32` (B), `B4`–`B7` (Medien), `BB`/`BC` (Vol+/−), `C7` (Zoom), `FF` (Standard).
- Symmetrie `[2]` ↔ `[4]`: bisher nur für `A`/`B` (`01_remap_key`: `1F → 32` vs. `01f_remap_b_to_a`: `32 → 1F`) belegt.
- Aus `12c_keys_reset_all.pcapng`: `#271/#273` sendete `51 20 9F 00 FF` zwischen `AltGr` (`#267/#269`, `0x3E`) und `Ctrl R` (`#275/#277`, `0x40`) — wahrscheinlicher `Fn`-Kandidat, aber **unbestätigt**.

### Minimale Capture-Serie (immer feste Quelle, z. B. Taste `A = 0x1F`)

Alle Schritte setzen in Armoury Crate (Profil 5) **Taste `A` (`0x1F`)** nacheinander auf die genannte Ziel-Taste, warten auf Auto-Save (`50 55`), und stellen am Ende `A` → `Standard` (`0xFF`) zurück.

| Datei | Gruppe | Zu prüfende Ziel-Tasten (`dst` in `[4]`) | Erwarteter IBM-102/104-Kandidat *(nur Hypothese!)* | Besonderes Prüfkriterium |
| --- | --- | --- | --- | --- |
| `13a_targets_alpha_num.pcapng` | Buchstaben & Zahlen | `Y`, `Z`, `S`, `Q`, `M`, `1`, `0` | `Y=2E`, `Z=16`, `S=20`, `Q=11`, `M=34`, `1=02`, `0=0B` | Prüft DE-ISO-`Y`/`Z`-Zuordnung und Ziffernreihe |
| `13b_targets_de_punct.pcapng` | Umlaute & Satzzeichen | `ß`, `´`, `Ü`, `+`, `Ö`, `Ä`, `#`, `<>\|`, `,`, `.`, `-` | `ß=0C`, `´=0D`, `Ü=1B`, `+=1C`, `Ö=28`, `Ä=29`, `#=2A`, `<>\|=2D`, `,=35`, `.=36`, `-=37` | Prüft ISO-Sondertaste `<>\|` und deutsche Tasten |
| `13c_targets_nav.pcapng` | Navigation & Pfeile | `Ins`, `Del`, `PgUp`, `PgDn`, `←`, `↑`, `↓`, `→` | `Ins=4B`, `Del=4C`, `PgUp=55`, `PgDn=56`, `←=4F`, `↑=53`, `↓=54`, `→=59` | Prüft erweiterte Navigationscodes |
| `13d_targets_modifiers.pcapng` | Sondertasten & Modifier | `Esc`, `Tab`, `Caps Lock`, `Enter`, `Backspace`, `Space`, `Shift L`, `Shift R`, `Ctrl L`, `Ctrl R`, `Win`, `Alt`, `AltGr` | `Esc=6E`, `Tab=10`, `Caps=1E`, `Enter=2B`, `BS=0F`, `Space=3D`, `ShiftL=2C`, `ShiftR=39`, `CtrlL=3A`, `CtrlR=40`, `Win=3B`, `Alt=3C`, `AltGr=3E` | Prüft Links/Rechts-Unterscheidung (`Shift`, `Ctrl`, `Alt`/`AltGr`) und `0x9F` (taucht `0x9F` als Ziel auf?) |
| `13e_targets_fkeys.pcapng` *(optional)* | F-Tasten (falls in AC wählbar) | `F1`–`F12` (oder Stichprobe `F1`, `F5`, `F12`) | noch offen (nicht auf 65%-DE-ISO-Board vorhanden) | Falls Armoury Crate `F1`–`F12` anbietet, gesondert prüfen |
| `13f_targets_full_verify.pcapng` *(optional)* | Restliche Buchstaben + `0x9F`-Check | Übrige noch fehlende Buchstaben/Zahlen (`2`–`9`, `W`, `E`, `R`, `T`, `U`, `I`, `O`, `P`, `D`, `F`, `G`, `H`, `J`, `K`, `L`, `X`, `V`, `N`) + Prüfung, ob eine Option `0x9F` sendet oder `Fn`-Taste im UI-Reset wieder `#271` entspricht | Identisch mit `DeIsoLayout.FirmwareKeyCode` | Erst nach **vollständigem** Capture & Echo-`OK` in `KnownTargetCodes` übernehmen |

### Gegenprobe für `0x9F`
- In Armoury Crate prüfen, ob es eine Sondertaste/Funktion zwischen `AltGr` und `Ctrl R` (z. B. `Menü`/Kontext oder `Fn`) oder ein Ziel „Fn“ gibt.
- Falls nicht im UI wählbar: in `docs/Technical-and-Protocol.md` explizit als `unverified reset code (observed only in 12c_keys_reset_all #271/#273)` belassen.

---

## Teil B · RGB-Effekte & Per-Key-RGB (`51 2C ...`)

### Offline-Bestandsaufnahme der vorhandenen RGB-Captures (`07b`, `07c`, `09a`, `09b`)

Gemeinsamer Rahmen (0-basierte Payload-Offsets, Windows-Offsets sind `+1`):

| Offset | Beobachtete Werte | Status |
| --- | --- | --- |
| `[0..1]` | `51 2C` | **Belegt** (Beleuchtungsbefehl) |
| `[2]` | `00`–`09` (Statisch, Atmend, Farbwechsel, Reaktiv, Regenbogen, Welle, Sternennacht, Treibsand, Strömung, Regentropfen) | **Belegt** (`07c`, `09b`) |
| `[3]` | durchgehend `00` in allen 4 Captures | **Offen** (Zweck unbekannt; evtl. Zone/Layer/Sub-Modus) |
| `[4]` | Reaktiv: `08` (schnell), `0F` (normal), `16` (langsam); Statisch: `FF`; Atmend: `1E`; Farbwechsel: `1F`; Regenbogen: `3E`; Welle: `64`; Sternennacht: `0F`; Treibsand: `0F`; Strömung: `0A`; Regentropfen: `14` | **Teilweise belegt** (nur `Reactive`-Stufen variiert; Bereiche aller übrigen Effekte offen) |
| `[5]` | `00` (0 %), `19` (25 %), `32` (50 %), `4B` (75 %, `07b`), `64` (100 %) | **Belegt** (Stützpunkte 0/25/50/75/100 %) |
| `[6]` | durchgehend `00` in allen 4 Captures | **Offen** (Zweck unbekannt) |
| `[7..8]` (Einzelfarbe) | `FF FF` in `00`, `01`, `02`, `03`, `06`, `08`, `09` (`07b`, `07c`, `09a`, `09b`) | **Offen** (Konstante beobachtet; Bedeutung nicht geprüft — `MODE_DOUBLE`/`MODE_RANDOM` erzeugten in `09b` **0** Konfig-Frames!) |
| `[9..11]` (Einzelfarbe) | `R G B` belegt für `03` Reaktiv (`09a`: Rot, Grün, Blau, Gelb, `FF 00 A7`) sowie `00` Statisch mit `FF FF 00` (`07c`/`09b`) und `00 00 00` (`LED_OFF`, `09b #159`); `02` Farbwechsel sendet `00 00 00`; `01`, `06`, `08`, `09` nur mit `FF FF 00` gemessen | **Teilweise belegt** (Farbvariation für `00`/`01`/`06`/`08`/`09` noch offen) |
| `[7]` bei `04` Regenbogen / `05` Welle | `04`: `00` (`#103`); `05`: `FF` (`#111`) | **Offen** (Hypothese: Richtungs-/Startflag oder Modus; unbestätigt) |
| `[8..37]` bei `04` Regenbogen / `05` Welle | identisch in `#103` und `#111`: `02 07` gefolgt von 7×4 Bytes: `(0E, F5 00 FF)`, `(1D, 00 06 FF)`, `(2B, 00 FA FF)`, `(39, 01 FF 00)`, `(48, FF F6 00)`, `(56, FF 78 07)`, `(64, FF 00 0D)` | **Offen** (Hypothese: `[8]=02` Gradienten-/Palettenmodus, `[9]=07` Anzahl Stops, danach `pos` ≈ `round(100*k/7)` + `R G B`; unbestätigt!) |
| `[7..23]` bei `07` Treibsand | `02 FF FF 00 00 D1 00 DF 00 18 E7 00 E7 DA 06 FF 02` (`#127`) | **Offen** (Hypothese: `[7]=02` Untermodus/Richtung, `[8..22]` fünf RGB-Tripletts `FF FF 00`, `00 D1 00`, `DF 00 18`, `E7 00 E7`, `DA 06 FF`, `[23]=02` Abschluss-/Flag-Byte; unbestätigt!) |
| `[12..63]` bzw. `[38..63]` / `[24..63]` | durchgehend `00` | Belegt als Null-Padding in den gemessenen Fällen |

### Gezielte Capture-Testmatrix (offene Bytes)

Voraussetzung wie oben: Profil 5, `0B05:193C`, `USBPcap1 --devices 1`, keine persönlichen Eingaben.

| Datei | Testziel | Konkrete Änderung in Armoury Crate | Geprüfte Offsets |
| --- | --- | --- | --- |
| `14a_rgb_single_modes.pcapng` | `[7..8]`, `[9..11]` bei Einzelfarbe | Für `Statisch` (`00`), `Atmend` (`01`), `Sternennacht` (`06`), `Strömung` (`08`), `Regentropfen` (`09`): jeweils Farbe von Gelb auf Cyan (`#2EC4D6`) ändern; zusätzlich bei `Atmend`/`Sternennacht`/`Reaktiv` prüfen, ob „Doppelfarbe“ / „Zufällig“ nach Klick auf **Farbe** oder **Übernehmen** Frames erzeugt | `[3]`, `[6]`, `[7..8]`, `[9..11]` |
| `14b_rgb_speeds.pcapng` | Tempo-Bereiche (`[4]`) | Für **jeden** Effekt mit Tempo-Regler (`01`, `02`, `04`, `05`, `06`, `07`, `08`, `09`) jeweils: `langsam → normal → schnell` (3 Schritte, immer feste Helligkeit `50 %`) | `[4]` (und prüfen, ob `[3]`/`[6]` mitwandern) |
| `14c_rgb_rainbow_ripple.pcapng` | `Rainbow` (`04`) & `Ripple` (`05`) Struktur | Bei `Regenbogen` (`04`): (a) Richtung wechseln (links/rechts/hoch/runter, falls vorhanden), (b) eine einzelne Palette-/Stop-Farbe ändern, (c) Stop-Anzahl ändern (z. B. 2 Stops, 5 Stops, 7 Stops), (d) Stop-Position verschieben. Dasselbe 1× bei `Welle` (`05`). | `[7]` (`00` vs. `FF`?), `[8]` (`02`?), `[9]` (Anzahl Stops?), `[10..37]` (4-Byte-Stops?) |
| `14d_rgb_quicksand.pcapng` | `Quicksand` (`07`) Struktur | Bei `Treibsand` (`07`): (a) Richtung ändern (falls vorhanden), (b) nur Farbe #1 ändern, (c) nur letzte Farbe ändern, (d) Tempo/Helligkeit unverändert lassen | `[7]` (`02`?), `[8..22]` (5×RGB?), `[23]` (`02`?) |
| `14e_rgb_per_key_aura.pcapng` | Echtes Per-Key-RGB | **Eigene Voraussetzung (siehe unten):** `Aura Creator` installieren! Nur 1 Taste (`A`) auf Rot (`#FF0000`), alle anderen aus → dann Taste `S` auf Grün (`#00FF00`) | Separater Opcode erwartet (evtl. `51 2C`/`51 28`/Streaming über `0x03`) |

### Voraussetzung für echtes Per-Key-RGB (`Aura Creator`)
- In Armoury Crate 6.7.8.0 (ohne zusätzliches Modul) existiert unter den Grundeffekten **keine** Einzeltasten-Färbung (`07_rgb_per_key` blieb offen).
- Für echtes Per-Key-RGB muss **`Aura Creator`** separat über Armoury Crate installiert werden (Achtung: installiert weitere ASUS-Dienste; vorher Installationsinventar sichern).
- Erst wenn `14e_rgb_per_key_aura.pcapng` vorliegt, prüfen, ob die Tastatur Hardware-Per-Key-Konfiguration (`51 xx`) speichert oder kontinuierliches Host-Streaming nutzt. Keine spekulativen Decoder oder Write-Builder vor Vorliegen verifizierter Captures aktivieren!
