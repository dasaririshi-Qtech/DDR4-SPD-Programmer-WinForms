using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;

namespace Qtech.SpdProgrammer.Core;

public sealed record ByteDifference(
    int Address,
    string HexAddress,
    byte Original,
    byte Comparison,
    byte Xor,
    int[] ChangedBits);

public sealed record ComparisonResult(
    int TotalBytes,
    int TotalBits,
    int ChangedBytes,
    int UnchangedBytes,
    int ChangedBits,
    int UnchangedBits,
    bool Identical,
    string OriginalSha256,
    string ComparisonSha256,
    byte OriginalMemoryType,
    byte ComparisonMemoryType,
    IReadOnlyList<ByteDifference> Differences);

public static class SpdComparison
{
    public static byte[] ReadBinaryFile(string path, bool requireDdr4 = false)
    {
        byte[] data = File.ReadAllBytes(path);
        SpdConstants.ValidateSpdImage(data, requireDdr4);
        return data;
    }

    public static ComparisonResult Compare(byte[] original, byte[] modified)
    {
        SpdConstants.ValidateSpdImage(original);
        SpdConstants.ValidateSpdImage(modified);

        var diffs = new List<ByteDifference>();
        int totalChangedBits = 0;

        for (int addr = 0; addr < SpdConstants.SpdSize; addr++)
        {
            byte oldVal = original[addr];
            byte newVal = modified[addr];
            byte xor = (byte)(oldVal ^ newVal);
            if (xor == 0) continue;

            var bits = new List<int>();
            for (int bit = 7; bit >= 0; bit--)
            {
                if ((xor & (1 << bit)) != 0)
                    bits.Add(bit);
            }

            totalChangedBits += BitOperations.PopCount(xor);
            diffs.Add(new ByteDifference(addr, $"0x{addr:X3}", oldVal, newVal, xor, bits.ToArray()));
        }

        return new ComparisonResult(
            TotalBytes: 512,
            TotalBits: 4096,
            ChangedBytes: diffs.Count,
            UnchangedBytes: 512 - diffs.Count,
            ChangedBits: totalChangedBits,
            UnchangedBits: 4096 - totalChangedBits,
            Identical: diffs.Count == 0,
            OriginalSha256: Convert.ToHexStringLower(SHA256.HashData(original)),
            ComparisonSha256: Convert.ToHexStringLower(SHA256.HashData(modified)),
            OriginalMemoryType: original[2],
            ComparisonMemoryType: modified[2],
            Differences: diffs);
    }

    public static void ExportReportNoOverwrite(string path, string originalName, string comparisonName, ComparisonResult result)
    {
        if (File.Exists(path))
            throw new IOException($"Refusing to overwrite existing report: {path}");

        var payload = new
        {
            schema = "qtech-spd-comparison-v1",
            comparison_only = true,
            production_approved = false,
            original_file = originalName,
            comparison_file = comparisonName,
            result
        };

        string json = JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });
        using var fs = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using var writer = new StreamWriter(fs);
        writer.WriteLine(json);
    }
}
