namespace Qtech.SpdProgrammer.Core;

public sealed class VirtualEeprom
{
    private byte[] _memory;
    private byte[]? _backup;

    public bool Connected { get; private set; }
    public bool WriteProtected { get; private set; } = true;
    public bool HasBackup => _backup is not null;

    public VirtualEeprom(byte[] initialData)
    {
        SpdConstants.ValidateSpdImage(initialData);
        _memory = (byte[])initialData.Clone();
    }

    public static byte[] CreateDemonstrationImage()
    {
        byte[] data = new byte[SpdConstants.SpdSize];
        data[2] = SpdConstants.Ddr4MemoryType;
        data[329] = 0x4D;
        return data;
    }

    public void Connect()
    {
        Connected = true;
        WriteProtected = true;
        _backup = null;
    }

    public void Disconnect()
    {
        Connected = false;
        WriteProtected = true;
        _backup = null;
    }

    public void RequireConnection()
    {
        if (!Connected)
            throw new InvalidOperationException("Virtual EEPROM is disconnected.");
    }

    public byte[] ReadSpd()
    {
        RequireConnection();
        return (byte[])_memory.Clone();
    }

    public byte[] SaveBackup()
    {
        RequireConnection();
        _backup = (byte[])_memory.Clone();
        return (byte[])_backup.Clone();
    }

    public void SetWriteProtection(bool enabled)
    {
        RequireConnection();
        if (!enabled && _backup is null)
            throw new UnauthorizedAccessException("Backup required before disabling write protection.");
        WriteProtected = enabled;
    }

    public void WriteSpd(byte[] intended)
    {
        RequireConnection();
        SpdConstants.ValidateSpdImage(intended);
        if (_backup is null)
            throw new UnauthorizedAccessException("Original backup required before programming.");
        if (WriteProtected)
            throw new UnauthorizedAccessException("Virtual write protection is enabled.");

        try
        {
            _memory = (byte[])intended.Clone();
        }
        finally
        {
            WriteProtected = true;
        }
    }

    public ComparisonResult VerifySpd(byte[] expected)
    {
        RequireConnection();
        SpdConstants.ValidateSpdImage(expected);
        return SpdComparison.Compare(_memory, expected);
    }
}
