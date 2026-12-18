using Qtech.SpdProgrammer.Core;
using Xunit;

namespace Qtech.SpdProgrammer.Tests;

public class CoreTests
{
    [Fact]
    public void Protocol_WriteReadPingFrames_MatchSpec()
    {
        byte[] spd = VirtualEeprom.CreateDemonstrationImage();

        byte[] writeReq = SpdProtocol.BuildWriteRequest(spd);
        Assert.Equal(517, writeReq.Length);
        Assert.Equal(0x24, writeReq[0]);
        Assert.Equal(0x02, writeReq[1]);
        Assert.Equal(0x02, writeReq[2]);
        Assert.Equal(0x01, writeReq[3]);
        var parsedWrite = SpdProtocol.ParsePacket(writeReq, PacketDirection.Request);
        Assert.Equal(spd, parsedWrite.Payload);

        byte[] readReq = SpdProtocol.BuildReadRequest();
        Assert.Equal(6, readReq.Length);
        Assert.Equal(0x02, readReq[3]);

        byte[] pingReq = SpdProtocol.BuildPingRequest();
        Assert.Equal(6, pingReq.Length);
        Assert.Equal(0x03, pingReq[3]);

        byte[] writeOk = SpdProtocol.BuildPacket(SpdProtocol.WriteId, [0x01], PacketDirection.Response);
        Assert.Equal("24 03 00 01 01 27", string.Join(' ', writeOk.Select(b => $"{b:X2}")));

        byte[] writeFail = SpdProtocol.BuildPacket(SpdProtocol.WriteId, [0x02], PacketDirection.Response);
        Assert.Equal("24 03 00 01 02 24", string.Join(' ', writeFail.Select(b => $"{b:X2}")));
    }

    [Fact]
    public void Protocol_RejectsCorruptedAndMalformedFrames()
    {
        byte[] readReq = SpdProtocol.BuildReadRequest();

        byte[] badStart = (byte[])readReq.Clone();
        badStart[0] = 0x55;
        Assert.Throws<ArgumentException>(() => SpdProtocol.ParsePacket(badStart, PacketDirection.Request));

        byte[] badChecksum = (byte[])readReq.Clone();
        badChecksum[^1] ^= 0xFF;
        Assert.Throws<ArgumentException>(() => SpdProtocol.ParsePacket(badChecksum, PacketDirection.Request));

        Assert.Throws<ArgumentException>(() => SpdProtocol.ParsePacket(readReq[..3], PacketDirection.Request));
        Assert.Throws<ArgumentException>(() => SpdProtocol.BuildWriteRequest(new byte[511]));
    }

    [Fact]
    public void VirtualEeprom_EnforcesSafeguardsAndVerifies()
    {
        var eeprom = new VirtualEeprom(VirtualEeprom.CreateDemonstrationImage());
        Assert.Throws<InvalidOperationException>(() => eeprom.ReadSpd());

        eeprom.Connect();
        byte[] original = eeprom.ReadSpd();
        Assert.Throws<UnauthorizedAccessException>(() => eeprom.SetWriteProtection(false));

        byte[] backup = eeprom.SaveBackup();
        Assert.Equal(original, backup);

        byte[] modified = (byte[])original.Clone();
        modified[329] = 0x51;

        Assert.Throws<UnauthorizedAccessException>(() => eeprom.WriteSpd(modified));

        eeprom.SetWriteProtection(false);
        eeprom.WriteSpd(modified);
        Assert.True(eeprom.WriteProtected);

        var verify = eeprom.VerifySpd(modified);
        Assert.True(verify.Identical);
        Assert.Equal(0, verify.ChangedBytes);
    }

    [Fact]
    public void SpdComparison_ComputesExactXorAndPreventsOverwrite()
    {
        byte[] orig = VirtualEeprom.CreateDemonstrationImage();
        byte[] mod = (byte[])orig.Clone();
        mod[329] = 0x51; // 0x4D ^ 0x51 = 0x1C (3 bits)

        var diff = SpdComparison.Compare(orig, mod);
        Assert.False(diff.Identical);
        Assert.Equal(1, diff.ChangedBytes);
        Assert.Equal(511, diff.UnchangedBytes);
        Assert.Equal(3, diff.ChangedBits);
        Assert.Equal((byte)0x1C, diff.Differences[0].Xor);

        string tempPath = Path.Combine(Path.GetTempPath(), $"qtech_cmp_{Guid.NewGuid():N}.json");
        try
        {
            SpdComparison.ExportReportNoOverwrite(tempPath, "orig.bin", "mod.bin", diff);
            Assert.True(File.Exists(tempPath));
            Assert.Throws<IOException>(() => SpdComparison.ExportReportNoOverwrite(tempPath, "orig.bin", "mod.bin", diff));
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }

    [Fact]
    public void Crc_DetectsBaseBlockCorruption()
    {
        var reference = PythonEncoderBridge.GenerateReference();
        Assert.True(SpdCrc.InspectCrc(reference.SpdData).BaseMatch);

        byte[] corrupted = (byte[])reference.SpdData.Clone();
        corrupted[18] ^= 0x01;
        Assert.False(SpdCrc.InspectCrc(corrupted).BaseMatch);
    }

    [Fact]
    public void PythonEncoderBridge_GeneratesExactReferenceProfile()
    {
        var result = PythonEncoderBridge.GenerateReference();

        Assert.Equal(512, result.SpdData.Length);
        Assert.Equal(0x0C, result.SpdData[2]);
        Assert.True(result.ReferenceMatch);
        Assert.Equal(35, result.TotalParameterChecks);
        Assert.False(result.ProductionAuthorized);
        Assert.False(result.PhysicalProgrammingAuthorized);

        var stats = SpdCrc.ComputeStatistics(result.SpdData);
        Assert.Equal(57, stats.NonZeroBytes);
        Assert.Equal(455, stats.ZeroBytes);
        Assert.Equal("ea602b3b3c9d9232e31c694d2908b8c479e1a9f50e3feabf089882e5883f89c3", stats.Sha256);

        var crc = SpdCrc.InspectCrc(result.SpdData);
        Assert.Equal((ushort)0x868F, crc.StoredBaseCrc);
        Assert.Equal((ushort)0x868F, crc.CalculatedBaseCrc);
        Assert.True(crc.BaseMatch);
    }

    [Fact]
    public void PythonDecoderBridge_DecodesReferenceAndMatchesCSharpCrc()
    {
        var reference = PythonEncoderBridge.GenerateReference();
        var decoded = PythonEncoderBridge.DecodeImage(reference.SpdData, "Reference SPD");

        Assert.True(decoded.BaseCrcValid);
        Assert.Equal((ushort)0x868F, decoded.BaseStoredCrc);
        Assert.Equal((ushort)0x868F, decoded.BaseCalculatedCrc);
        Assert.Equal(SpdCrc.InspectCrc(reference.SpdData).CalculatedBaseCrc, decoded.BaseCalculatedCrc);
        Assert.Contains("Memory type byte: 0x0C", decoded.FormattedReport);
        Assert.Contains("QTECH-DEV-16GB", decoded.FormattedReport);
        Assert.Contains("COMPLETE 512-BYTE TABLE (BYTES 0-511)", decoded.Complete512ByteTxtReport);
        Assert.Contains("000   0x000", decoded.Complete512ByteTxtReport);
        Assert.Contains("511   0x1FF", decoded.Complete512ByteTxtReport);
        Assert.Contains("Non-zero bytes: 57 | Zero-valued bytes: 455", decoded.Complete512ByteTxtReport);
    }

    [Fact]
    public void PythonDecoderBridge_DetectsCorruptedBaseCrc()
    {
        var reference = PythonEncoderBridge.GenerateReference();
        byte[] corrupted = (byte[])reference.SpdData.Clone();
        corrupted[12] ^= 0x01;

        var decoded = PythonEncoderBridge.DecodeImage(corrupted, "Corrupted SPD");
        Assert.False(decoded.BaseCrcValid);
    }

    [Fact]
    public void Fallback512ByteTxtReport_IncludesAll512Bytes()
    {
        byte[] demo = VirtualEeprom.CreateDemonstrationImage();
        string txt = PythonEncoderBridge.BuildFallback512ByteTxtReport(demo, "Demo");
        Assert.Contains("Non-zero bytes: 2 | Zero-valued bytes: 510", txt);
        Assert.Contains("000   0x000", txt);
        Assert.Contains("511   0x1FF", txt);
    }

    [Fact]
    public void StaticBackendInspection_DetectsActualEncoderAndDecoder()
    {
        var results = PythonEncoderBridge.InspectBackendsStatic();

        var encoder = results.Single(r => r.ModuleName == "Encoder");
        Assert.Equal("DECLARATIONS FOUND - ACTUAL ENCODER API", encoder.Status);
        Assert.Empty(encoder.MissingFunctions);

        var decoder = results.Single(r => r.ModuleName == "Decoder");
        Assert.Contains("DECLARATIONS FOUND", decoder.Status);
        Assert.Empty(decoder.MissingFunctions);
        Assert.True(decoder.FoundFunctions.ContainsKey("decode_spd"));
        Assert.True(decoder.FoundFunctions.ContainsKey("validate_spd"));
    }

    [Fact]
    public void NativeCSharpEncoder_MatchesPythonEncoderByteForByte()
    {
        var csharp = NativeCSharpEncoderBridge.GenerateReference();
        var python = PythonEncoderBridge.GenerateReference();

        Assert.Equal(512, csharp.SpdData.Length);
        Assert.Equal(python.SpdData, csharp.SpdData);
        Assert.Equal(
            "ea602b3b3c9d9232e31c694d2908b8c479e1a9f50e3feabf089882e5883f89c3",
            SpdCrc.ComputeStatistics(csharp.SpdData).Sha256);
        Assert.True(SpdCrc.InspectCrc(csharp.SpdData).BaseMatch);
        Assert.Equal((ushort)0x868F, SpdCrc.InspectCrc(csharp.SpdData).CalculatedBaseCrc);
        Assert.False(csharp.ProductionAuthorized);
        Assert.False(csharp.PhysicalProgrammingAuthorized);
    }
}
