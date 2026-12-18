namespace Qtech.SpdProgrammer.Core;

public enum PacketDirection
{
    Request,
    Response
}

public sealed record DecodedPacket(
    byte StartByte,
    ushort LengthField,
    byte MessageId,
    byte[] Payload,
    byte Checksum);

public static class SpdProtocol
{
    public const byte StartByte = 0x24;
    public const byte WriteId = 0x01;
    public const byte ReadId = 0x02;
    public const byte PingId = 0x03;

    public const int WriteRequestSize = 517;
    public const int WriteResponseSize = 6;
    public const int ReadRequestSize = 6;
    public const int ReadResponseSize = 517;
    public const int PingRequestSize = 6;
    public const int PingResponseSize = 6;

    public static byte ComputeXorChecksum(ReadOnlySpan<byte> bytes)
    {
        byte xor = 0;
        foreach (byte b in bytes)
            xor ^= b;
        return xor;
    }

    public static byte[] BuildPacket(byte messageId, byte[] payload, PacketDirection direction = PacketDirection.Request)
    {
        ArgumentNullException.ThrowIfNull(payload);
        ValidatePayload(messageId, payload, direction);

        ushort lengthField = checked((ushort)(1 + payload.Length + 1));
        byte[] frame = new byte[1 + 2 + lengthField];
        frame[0] = StartByte;
        frame[1] = (byte)(lengthField & 0xFF);
        frame[2] = (byte)((lengthField >> 8) & 0xFF);
        frame[3] = messageId;
        Buffer.BlockCopy(payload, 0, frame, 4, payload.Length);
        frame[^1] = ComputeXorChecksum(frame.AsSpan(0, frame.Length - 1));
        return frame;
    }

    public static byte[] BuildWriteRequest(byte[] spd)
    {
        SpdConstants.ValidateSpdImage(spd);
        return BuildPacket(WriteId, spd, PacketDirection.Request);
    }

    public static byte[] BuildReadRequest() =>
        BuildPacket(ReadId, [0x00], PacketDirection.Request);

    public static byte[] BuildPingRequest() =>
        BuildPacket(PingId, [0x00], PacketDirection.Request);

    public static DecodedPacket ParsePacket(byte[] frame, PacketDirection direction)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if (frame.Length < 5)
            throw new ArgumentException("Packet truncated.");
        if (frame[0] != StartByte)
            throw new ArgumentException($"Invalid start byte: 0x{frame[0]:X2}.");

        ushort lengthField = (ushort)(frame[1] | (frame[2] << 8));
        int expectedTotal = 3 + lengthField;
        if (frame.Length != expectedTotal)
            throw new ArgumentException($"Frame length mismatch: expected {expectedTotal}, got {frame.Length}.");

        byte expectedChecksum = ComputeXorChecksum(frame.AsSpan(0, frame.Length - 1));
        byte actualChecksum = frame[^1];
        if (expectedChecksum != actualChecksum)
            throw new ArgumentException($"Checksum mismatch: expected 0x{expectedChecksum:X2}, got 0x{actualChecksum:X2}.");

        byte messageId = frame[3];
        byte[] payload = frame[4..^1];
        ValidatePayload(messageId, payload, direction);

        return new DecodedPacket(frame[0], lengthField, messageId, payload, actualChecksum);
    }

    public static string DescribeOfflineFrame(string name, byte[] frame)
    {
        ushort length = (ushort)(frame[1] | (frame[2] << 8));
        int payloadLen = frame.Length - 5;
        return string.Join(Environment.NewLine, [
            name,
            $"Start: 0x{frame[0]:X2}",
            $"Length field: {length} (0x{length:X4})",
            $"Length bytes: {frame[1]:X2} {frame[2]:X2}",
            $"Message ID: 0x{frame[3]:X2}",
            $"Payload: {payloadLen} bytes",
            $"XOR checksum: 0x{frame[^1]:X2}",
            $"Total frame: {frame.Length} bytes",
            "OFFLINE PREVIEW - NOT TRANSMITTED",
            "",
            SpdConstants.FormatHexDump(frame)
        ]);
    }

    private static void ValidatePayload(byte messageId, byte[] payload, PacketDirection direction)
    {
        bool valid = (messageId, direction) switch
        {
            (WriteId, PacketDirection.Request) => payload.Length == SpdConstants.SpdSize,
            (WriteId, PacketDirection.Response) => payload.Length == 1 && payload[0] is 1 or 2,
            (ReadId, PacketDirection.Request) => payload.Length == 1 && payload[0] == 0,
            (ReadId, PacketDirection.Response) => payload.Length == SpdConstants.SpdSize,
            (PingId, PacketDirection.Request) => payload.Length == 1 && payload[0] == 0,
            (PingId, PacketDirection.Response) => payload.Length == 1,
            _ => false
        };

        if (!valid)
            throw new ArgumentException(
                $"Invalid payload for message 0x{messageId:X2} ({direction}), length {payload.Length}.");
    }
}
