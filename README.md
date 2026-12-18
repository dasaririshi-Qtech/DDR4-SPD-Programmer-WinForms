# QTECH DDR4 16GB SPD EEPROM Programmer V2.0 (C# .NET WinForms)

Offline desktop engineering application for Q Technologies ? Firmware and Memory R&D.
This repository provides the native Windows C# WinForms companion to the Python PySide6 application (`dasaririshi-Qtech/DDR4-SPD-Programmer`) while reusing Engineer 1's native C# Encoder (`Encoder/CSharp/QTech.DDR4.Encoder.csproj`, parity-checked against Python `Encoder/src/encoder_api.py`) and Engineer 2's actual Python Decoder via a subprocess bridge without duplicating their algorithms.

## Safety & Authorization Notice
- **Mode:** Offline development and simulation only
- **Production Authorization:** `FALSE`
- **Physical Programming Authorization:** `FALSE`
- All physical serial/I2C controls (`SPD WRITE`, `SPD READ`, `Programmer` tab) are disabled until TM4C1294 firmware bring-up, UART protocol confirmation, and hardware qualification are approved.

## Hardware Reference Profile
- **Module:** DDR4 SO-DIMM | 16 GiB | 3200 MT/s | 1Rx8 | 8x 16 Gib DRAM | 64-bit non-ECC
- **Proposed DRAM:** `MT40A2G8SA-062E:F`
- **Proposed EEPROM:** `M34E04-FMC9TG` (512-byte SPD)
- **Proposed Controller:** `TM4C1294`

## Solution Architecture
- `Qtech.SpdProgrammer.Core` ? Protocol framing (`0x24`, LE length, `0x01`/`0x02`/`0x03`, XOR checksum), CRC-16/XMODEM, SPD comparison, Virtual EEPROM simulation with backup/write-protection gates, `NativeCSharpEncoderBridge` (calls Engineer 1's `QTech.DDR4.Encoder.EncoderApi` directly via `<ProjectReference>`), and `PythonEncoderBridge` (calls Engineer 1's Python Encoder for parity testing and Engineer 2's `Decoder/DDR4_spd_decoder/` via `GUI/decoder_bridge.py`).
- `Qtech.SpdProgrammer.WinForms` ? QTECH light-themed (`#FFFFFF`, `#1E4A45`, `#F4F7F6`, `#D6E2DF`) 7-tab desktop GUI:
  1. **SPD Workflow** ? Fixed reference profile separated from 59 editable draft fields, `Generate Reference SPD`, live Engineer 2 `Decode SPD` / `Validate CRC` / `Export Report` (JSON and complete 512-byte TXT), collapsible offline UART Packet Monitor.
  2. **SPD Viewer** ? 512-byte HEX + ASCII viewer and 0?511 address navigator.
  3. **Programmer** ? Locked physical workflow separated from simulation.
  4. **SPD Comparison** ? 512-byte diff table, bit-level XOR view, no-overwrite JSON report export.
  5. **System Integration** ? Static backend inspection of Encoder, Decoder, and UART without executing backend files.
  6. **Virtual EEPROM** ? Offline simulation (connect, read, memory/disk backup, write protection, program, readback verify, restore, JSON report).
  7. **SPD Memory Map** ? Interactive 16x32 matrix (green non-zero / gray zero), dynamic counts (`57 non-zero | 455 zero`), untruncated bytes 329?348 part number grid, Base CRC verification, and `Export 512-Byte TXT`.
- `Qtech.SpdProgrammer.Tests` ? xUnit regression suite covering protocol framing, Virtual EEPROM safeguards, CRC corruption detection, comparison/report safety, and live Encoder/Decoder bridge parity.

## Prerequisites
- Windows 10/11 with .NET SDK (`dotnet --version`)
- Python 3.12+ on `PATH`
- Companion repository cloned side-by-side at `C:\Users\admin\QTECH_Workspace\DDR4-SPD-Programmer` (required for the relative `ProjectReference` to `Encoder/CSharp/QTech.DDR4.Encoder.csproj` and for `PythonEncoderBridge`)

## Build, Test & Run
```powershell
dotnet test
dotnet build Qtech.SpdProgrammer.WinForms\Qtech.SpdProgrammer.WinForms.csproj
dotnet run --project Qtech.SpdProgrammer.WinForms\Qtech.SpdProgrammer.WinForms.csproj
```
