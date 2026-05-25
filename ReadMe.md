## Overview

PCM Hammer Linux is a Linux port of [PcmHammer](https://github.com/PcmHammer/PcmHammer), providing a native command-line interface for reading, writing, and data logging with General Motors P01 and P59 Powertrain Control Modules (PCMs).

```
+---------+--------+-------+-------+
|PCM Type | Logging| Read  | Write |
+---------+--------+-------+-------+
|P01      | Yes    | Yes   | Yes   |
|P59      | Yes    | Yes   | Yes   |
+---------+--------+-------+-------+
```

Tested on: 2000 Chevrolet Corvette (P01, OSID 12593358)

## Hardware

An OBD2 interface that supports GM's VPW (Class 2) protocol is required. Cheap ELM327 clones typically do not support VPW and will not work.

Recommended:
- **OBDLink SX** (~$30 USD) — best value, USB, explicitly supported
- **AllPro Adapter** (~$100 USD) — most reliable option

## Installation

### Prerequisites

```bash
# Arch Linux
sudo pacman -S dotnet-sdk

# Ubuntu/Debian
sudo apt install dotnet-sdk-10.0

# Serial port access
sudo usermod -aG dialout $USER
# Log out and back in for this to take effect
```

### Build from source

```bash
git clone https://github.com/br1cks4t1ts/pcm-hammer-linux
cd pcm-hammer-linux/Apps/UI/Linux/PcmCli
dotnet publish -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true
# Binary: bin/Release/net10.0/linux-x64/publish/pcm-cli
```

### Kernel file (required for read/write)

Download `Kernel-P01.bin` from the latest [PcmHammer release](https://github.com/PcmHammer/PcmHammer/releases) and place it in the same directory as the `pcm-cli` binary.

## Usage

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
# Live data logging (18 default LS1 parameters streamed as CSV)
pcm-cli log --port /dev/ttyUSB0

# Log with a custom profile
pcm-cli log --port /dev/ttyUSB0 --profile my-profile.xml

# Read full PCM flash to file (always do this before writing)
pcm-cli read --port /dev/ttyUSB0 --output stock-backup.bin

# Write a modified tune back to the PCM
pcm-cli write --port /dev/ttyUSB0 --input modified.bin --confirm

# Test without hardware
pcm-cli log --mock
pcm-cli read --mock --output test.bin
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

## Building

```bash
cd Apps
dotnet build PcmApps.sln
```

## Project structure

```
Apps/
  PcmLibrary/       Core protocol library (verbatim from upstream PcmHammer)
  PcmLinuxApi/      Linux platform layer (analogous to PcmLibraryWindowsApi)
    Devices/        LinuxDeviceFactory
    Ports/          LinuxSerialPort
  UI/
    Linux/
      PcmCli/       Command-line interface
```

`PcmLibrary` is included verbatim from upstream [PcmHammer](https://github.com/PcmHammer/PcmHammer) and is not modified.

## Links

[PcmHammer (upstream)](https://github.com/PcmHammer/PcmHammer)

[Universal Patcher](https://universalpatcher.net/)

[pcmhacking.net forums](https://pcmhacking.net/forums/viewforum.php?f=42)
