## Overview

PCM Hammer Linux is a Linux port of [PcmHammer](https://github.com/PcmHammer/PcmHammer), providing a native command-line interface and interactive TUI for reading, writing, live data logging, and real-time tuning of General Motors P01 and P59 Powertrain Control Modules (PCMs).

```
+---------+--------+-------+-------+--------+
|PCM Type | Logging| Read  | Write | TUI    |
+---------+--------+-------+-------+--------+
|P01      | Yes    | Yes   | Yes   | Yes    |
|P59      | Yes    | Yes   | Yes   | Yes    |
+---------+--------+-------+-------+--------+
```

Tested on: 2000 Chevrolet Corvette (P01, OSID 12593358)

## Hardware

An OBD2 interface that supports GM's VPW (Class 2) protocol is required. Cheap ELM327 clones typically do not support VPW and will not work.

Recommended:
- **OBDLink SX** (~$30 USD) — best value, USB, explicitly supported
- **AllPro Adapter** (~$100 USD) — most reliable option

## Installation

### Download binary release

Pre-built self-contained binaries for Linux x64 are available on the [Releases](../../releases) page. No .NET install required.

```bash
# Download and make executable
chmod +x pcm-cli pcm-tui

# Grant serial port access (if needed)
sudo usermod -aG dialout $USER
# Log out and back in for this to take effect
```

### Build from source

```bash
# Prerequisites (one of):
sudo pacman -S dotnet-sdk          # Arch Linux
sudo apt install dotnet-sdk-10.0   # Ubuntu/Debian

git clone https://github.com/br1cks4t1ts/pcm-hammer-linux
cd pcm-hammer-linux/Apps

# Build everything
dotnet build PcmApps.sln

# Publish self-contained binaries
dotnet publish UI/Linux/PcmCli/PcmCli.csproj  -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true
dotnet publish UI/Linux/PcmTui/PcmTui.csproj  -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true
```

### Kernel files (required for read/write)

Kernel binaries are included in the release and in the `Kernels/` directory of this repo. Place the appropriate file in the same directory as `pcm-cli`.

| PCM | Kernel file |
|-----|-------------|
| P01 / P59 | `Kernel-P01.bin` |
| P04 | `Kernel-P04.bin` |
| P05 | `Kernel-P05.bin` |
| P08 | `Kernel-P08.bin` |
| P10 | `Kernel-P10.bin` |
| P11 | `Kernel-P11.bin` |
| P12 | `Kernel-P12.bin` |

Kernels are sourced from [PcmHammer](https://github.com/PcmHammer/PcmHammer) and compiled for the PowerPC processors used in these GM PCMs.

---

## pcm-tui — Interactive TUI

`pcm-tui` is a full-screen terminal UI that shows live sensor data on the left and editable tune tables on the right.

```
┌ PCM Hammer Linux ───────────────────────────────────────────────────────────┐
│┌ Live Data ──────────┐┌ Tune Tables ────────────────────────────────────────┐│
││ Engine Speed  850rpm ││ [VE Table]  Spark Advance  AFR Target               ││
││ Throttle Pos    0.0% ││          400    800   1200   1600   2000   2400      ││
││ MAP Sensor    35 kPa ││   10     25.0   28.0   30.0   32.0   33.0   34.0    ││
││ MAF Sensor   4.2 g/s ││   20     35.0   40.0   44.0   47.0   50.0   52.0    ││
││ IAT Sensor      25°C ││   30     48.0   54.0  [59.0]  63.0   66.0   68.0    ││
│└─────────────────────┘│  ↑↓←→ navigate   Enter edit   Tab next table        ││
│ ● /dev/ttyUSB0  12.4 Hz   F1 Help   Q Quit                                  │
└─────────────────────────────────────────────────────────────────────────────┘
```

### Usage

```bash
pcm-tui --port /dev/ttyUSB0   # real OBDLink SX
pcm-tui --mock                # simulated PCM for testing
```

### Controls

| Key | Action |
|-----|--------|
| Arrow keys | Navigate tune table cells |
| Enter | Edit selected cell value |
| Tab | Switch between VE / Spark / AFR tables |
| Q | Quit |

---

## pcm-cli — Command-line interface

```
pcm-cli <command> [options]

Commands:
  log    Stream live data from the PCM to stdout as CSV
  read   Read the full PCM flash and save to a .bin file
  write  Write a .bin file to the PCM flash

Options:
  --port <path>      Serial port device (default: /dev/ttyUSB0)
  --output <file>    Output file path (read command)
  --input <file>     Input file path (write command)
  --profile <file>   Log profile XML (log command, optional)
  --verbose          Show debug output on stderr
  --confirm          Required for write command (safety interlock)
  --mock             Use simulated PCM instead of real hardware (for testing)
```

### Examples

```bash
# Interactive TUI with live data + tune tables
pcm-tui --port /dev/ttyUSB0

# Live data logging streamed as CSV
pcm-cli log --port /dev/ttyUSB0

# Read full PCM flash to file (always do this before writing)
pcm-cli read --port /dev/ttyUSB0 --output stock-backup.bin

# Write a modified tune back to the PCM
pcm-cli write --port /dev/ttyUSB0 --input modified.bin --confirm

# Test without hardware
pcm-tui --mock
pcm-cli log --mock
```

## Default log parameters

When no `--profile` is specified, the following parameters are logged:

| Parameter | Units |
|---|---|
| Engine Speed | RPM |
| Throttle Position | % |
| MAP Sensor | kPa |
| MAF Sensor | g/s |
| IAT Sensor | °C |
| ECT Sensor | °C |
| Engine Load | % |
| Ignition Timing | ° |
| Knock Retard Degrees | ° |
| Short Term FT Left Bank | % |
| Long Term FT Left Bank | % |
| Short Term FT Right Bank | % |
| Long Term FT Right Bank | % |
| O2 Left Upstream | V |
| O2 Right Upstream | V |
| Vehicle Speed Sensor | km/h |
| Fueling Mode | Raw |
| Injector PWM Left Bank Average | ms |

## Project structure

```
Apps/
  PcmLibrary/         Core protocol library (verbatim from upstream PcmHammer)
  PcmLinuxApi/        Linux platform layer (analogous to PcmLibraryWindowsApi)
    Devices/          LinuxDeviceFactory
    Ports/            LinuxSerialPort
  UI/
    Linux/
      PcmCli/         Command-line interface (log, read, write)
      PcmTui/         Interactive terminal UI (live data + tune tables)
```

`PcmLibrary` is included verbatim from upstream [PcmHammer](https://github.com/PcmHammer/PcmHammer) and is not modified.

## Credits

This project is a Linux port built on top of [PcmHammer](https://github.com/PcmHammer/PcmHammer) — all protocol and kernel work is theirs.

**PcmHammer contributors:**

| GitHub | Role |
|--------|------|
| [LegacyNsfw](https://github.com/LegacyNsfw) | Primary author, protocol & kernel |
| [antuspcm](https://github.com/antuspcm) | Contributor |
| [Gampyg28](https://github.com/Gampyg28) | Contributor |
| [crowbarmaster](https://github.com/crowbarmaster) | Contributor |
| [Loud160](https://github.com/Loud160) | Contributor |
| [Tazzi3](https://github.com/Tazzi3) | Contributor |
| [ddub07](https://github.com/ddub07) | Contributor |
| [dzidaV8](https://github.com/dzidaV8) | Contributor |
| [patrickmcquay](https://github.com/patrickmcquay) | Contributor |
| [joukoy](https://github.com/joukoy) | Contributor, UniversalPatcher |
| [turbo-v6](https://github.com/turbo-v6) | Contributor |
| [Eagle5x](https://github.com/Eagle5x) | Contributor |
| [zack4200](https://github.com/zack4200) | Contributor |
| [anthonysymons](https://github.com/anthonysymons) | Contributor |

**Linux port:** [br1cks4t1ts](https://github.com/br1cks4t1ts)

**Protocol library copyright:** 2018–2024 PcmHacking.Net

## Links

- [PcmHammer (upstream)](https://github.com/PcmHammer/PcmHammer)
- [Universal Patcher](https://github.com/joukoy/UniversalPatcher)
- [pcmhacking.net forums](https://pcmhacking.net/forums/viewforum.php?f=42)
