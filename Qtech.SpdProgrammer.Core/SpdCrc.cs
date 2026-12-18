using System.Security.Cryptography;

namespace Qtech.SpdProgrammer.Core;

public sealed record CrcSummary(
    ushort StoredBaseCrc,
    ushort CalculatedBaseCrc,
    bool BaseMatch,
    ushort StoredModuleCrc)
{
    public string ToDisplayString() =>
        $"Base CRC: stored 0x{StoredBaseCrc:X4} | calculated 0x{CalculatedBaseCrc:X4} | {(BaseMatch ? "MATCH" : "MISMATCH")}" +
        Environment.NewLine +
        $"Module region bytes 254–255: 0x{StoredModuleCrc:X4} (stored value only)";
}

public sealed record SpdStatistics(
    int TotalBytes,
    int TotalBits,
    int NonZeroBytes,
    int ZeroBytes,
    string Sha256);

public static class SpdCrc
{
    public static ushort ComputeCrc16Xmodem(ReadOnlySpan<byte> data)
    {
        ushort crc = 0x0000;
        foreach (byte b in data)
        {
            crc ^= (ushort)(b << 8);
            for (int bit = 0; bit < 8; bit++)
            {
                crc = (crc & 0x8000) != 0
                    ? (ushort)((crc << 1) ^ 0x1021)
                    : (ushort)(crc << 1);
            }
        }
        return crc;
    }

    public static CrcSummary InspectCrc(byte[] spd)
    {
        SpdConstants.ValidateSpdImage(spd);
        ushort calculatedBase = ComputeCrc16Xmodem(spd.AsSpan(0, 126));
        ushort storedBase = (ushort)(spd[126] | (spd[127] << 8));
        ushort storedModule = (ushort)(spd[254] | (spd[255] << 8));
        return new CrcSummary(storedBase, calculatedBase, storedBase == calculatedBase, storedModule);
    }

    public static SpdStatistics ComputeStatistics(byte[] spd)
    {
        SpdConstants.ValidateSpdImage(spd);
        int nonZero = spd.Count(b => b != 0);
        int zero = spd.Length - nonZero;
        string sha256 = Convert.ToHexStringLower(SHA256.HashData(spd));
        return new SpdStatistics(spd.Length, spd.Length * 8, nonZero, zero, sha256);
    }
}
