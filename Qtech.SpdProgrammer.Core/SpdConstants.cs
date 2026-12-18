namespace Qtech.SpdProgrammer.Core;

public static class SpdConstants
{
    public const int SpdSize = 512;
    public const byte Ddr4MemoryType = 0x0C;

    public const string CompanyName = "Q TECHNOLOGIES";
    public const string ApplicationTitle = "QTECH SPD EEPROM Programmer V2.0 (WinForms)";
    public const string Department = "Firmware & Memory R&D";
    public const string TargetEeprom = "M34E04-FMC9TG";
    public const string TargetDram = "MT40A2G8SA-062E:F";
    public const string TargetController = "TM4C1294";
    public const bool ProductionAuthorized = false;
    public const bool PhysicalProgrammingAuthorized = false;

    public const string DefaultPythonRepoRoot = @"C:\Users\admin\QTECH_Workspace\DDR4-SPD-Programmer";

    public const string ColorBackground = "#FFFFFF";
    public const string ColorPrimary = "#1E4A45";
    public const string ColorPrimaryHover = "#2A625B";
    public const string ColorPanel = "#F4F7F6";
    public const string ColorBorder = "#D6E2DF";
    public const string ColorText = "#20332F";
    public const string ColorSecondaryText = "#546C65";
    public const string ColorSuccess = "#15803D";
    public const string ColorWarning = "#A16207";
    public const string ColorError = "#B91C1C";
    public const string ColorCellNonZero = "#28776A";
    public const string ColorCellZero = "#DDE4E3";
    public const string ColorDiffBackground = "#FEF3C7";
    public const string ColorDiffForeground = "#92400E";

    public static string FormatAscii(byte value) =>
        value is >= 32 and <= 126 ? $"'{(char)value}'" : "Non-printable";

    public static string FormatHexDump(ReadOnlySpan<byte> data)
    {
        var lines = new List<string>((data.Length + 15) / 16);
        for (int offset = 0; offset < data.Length; offset += 16)
        {
            int count = Math.Min(16, data.Length - offset);
            var slice = data.Slice(offset, count);
            string hex = string.Join(' ', slice.ToArray().Select(b => $"{b:X2}"));
            lines.Add($"{offset:X3}  {hex}");
        }
        return string.Join(Environment.NewLine, lines);
    }

    public static string FormatHexDumpWithAscii(ReadOnlySpan<byte> data)
    {
        var lines = new List<string> { "     00 01 02 03 04 05 06 07 08 09 0A 0B 0C 0D 0E 0F  ASCII" };
        for (int offset = 0; offset < data.Length; offset += 16)
        {
            int count = Math.Min(16, data.Length - offset);
            var slice = data.Slice(offset, count);
            string hex = string.Join(' ', slice.ToArray().Select(b => $"{b:X2}"));
            string ascii = new string(slice.ToArray().Select(b => b is >= 32 and <= 126 ? (char)b : '.').ToArray());
            lines.Add($"{offset:X3}  {hex,-47}  {ascii}");
        }
        return string.Join(Environment.NewLine, lines);
    }

    public static void ValidateSpdImage(byte[] data, bool requireDdr4 = false)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (data.Length != SpdSize)
            throw new ArgumentException($"Invalid SPD size ({data.Length} bytes). Exactly {SpdSize} bytes required.");
        if (requireDdr4 && data[2] != Ddr4MemoryType)
            throw new ArgumentException($"Unsupported memory type 0x{data[2]:X2}. DDR4 byte 2 must be 0x0C.");
    }
}
