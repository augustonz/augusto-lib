using System;
using System.IO;
using System.Text;

namespace AugustoLib.Save
{
    /// <summary>Metadata about a stored save, readable without decoding the payload.</summary>
    public readonly struct SaveSlotInfo
    {
        public readonly string Slot;
        public readonly DateTime SavedAtUtc;
        public readonly int DataVersion;
        public readonly long SizeBytes;
        public readonly bool Compressed;
        public readonly bool Encrypted;
        public readonly string Location;

        public SaveSlotInfo(string slot, DateTime savedAtUtc, int dataVersion, long sizeBytes, bool compressed, bool encrypted, string location)
        {
            Slot = slot;
            SavedAtUtc = savedAtUtc;
            DataVersion = dataVersion;
            SizeBytes = sizeBytes;
            Compressed = compressed;
            Encrypted = encrypted;
            Location = location;
        }

        public override string ToString() => $"{Slot} v{DataVersion} @ {SavedAtUtc.ToLocalTime():g} ({SizeBytes} B)";
    }

    /// <summary>
    /// Binary container for a save:
    /// <c>magic "AGSV" | format (1B) | flags (1B) | data version (int) | saved at (ticks, long) | crc32 (uint) | length (int) | payload</c>.
    /// The CRC covers the stored (transformed) payload, so corruption is detected before decoding.
    /// </summary>
    public static class SaveFile
    {
        static readonly byte[] Magic = Encoding.ASCII.GetBytes("AGSV");
        public const byte FormatVersion = 1;

        public struct Header
        {
            public byte Flags;
            public int DataVersion;
            public DateTime SavedAtUtc;
            public uint Checksum;
            public int PayloadLength;
        }

        public static byte[] Write(byte[] payload, byte flags, int dataVersion, DateTime savedAtUtc)
        {
            using var stream = new MemoryStream(payload.Length + 32);
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
            {
                writer.Write(Magic);
                writer.Write(FormatVersion);
                writer.Write(flags);
                writer.Write(dataVersion);
                writer.Write(savedAtUtc.Ticks);
                writer.Write(Crc32.Compute(payload));
                writer.Write(payload.Length);
                writer.Write(payload);
            }
            return stream.ToArray();
        }

        public static bool TryReadHeader(byte[] file, out Header header)
        {
            header = default;
            if (file == null || file.Length < 26)
                return false;

            for (var i = 0; i < Magic.Length; i++)
                if (file[i] != Magic[i])
                    return false;

            using var reader = new BinaryReader(new MemoryStream(file));
            reader.ReadBytes(Magic.Length);
            var format = reader.ReadByte();
            if (format > FormatVersion)
                return false;

            header.Flags = reader.ReadByte();
            header.DataVersion = reader.ReadInt32();
            header.SavedAtUtc = new DateTime(reader.ReadInt64(), DateTimeKind.Utc);
            header.Checksum = reader.ReadUInt32();
            header.PayloadLength = reader.ReadInt32();
            return header.PayloadLength >= 0 && header.PayloadLength <= file.Length - 26;
        }

        /// <summary>Extracts and validates the stored payload. Returns false when the file is corrupted.</summary>
        public static bool TryRead(byte[] file, out Header header, out byte[] payload)
        {
            payload = null;
            if (!TryReadHeader(file, out header))
                return false;

            payload = new byte[header.PayloadLength];
            Buffer.BlockCopy(file, 26, payload, 0, header.PayloadLength);
            return Crc32.Compute(payload) == header.Checksum;
        }
    }
}
