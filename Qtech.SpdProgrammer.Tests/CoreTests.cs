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
    public void StaticBackendInspection_DetectsActualEncoderApi()
    {
        var results = PythonEncoderBridge.InspectBackendsStatic();
        var encoder = results.Single(r => r.ModuleName == "Encoder");
        Assert.Equal("DECLARATIONS FOUND - ACTUAL ENCODER API", encoder.Status);
        Assert.Empty(encoder.MissingFunctions);
    }
}
