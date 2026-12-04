using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace AugustoLib.Save
{
    /// <summary>Reversible transformation applied to serialized save bytes (compression, encryption, ...).</summary>
    public interface IByteTransform
    {
        /// <summary>Bit set in the save header when this transform is applied. Must be unique per transform.</summary>
        byte Flag { get; }

        byte[] Encode(byte[] data);
        byte[] Decode(byte[] data);
    }

    /// <summary>GZip compression. Worth it for large saves (big worlds, many entities).</summary>
    public sealed class GZipTransform : IByteTransform
    {
        public const byte FlagValue = 1 << 0;
        public byte Flag => FlagValue;

        public byte[] Encode(byte[] data)
        {
            using var output = new MemoryStream();
            using (var gzip = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true))
                gzip.Write(data, 0, data.Length);
            return output.ToArray();
        }

        public byte[] Decode(byte[] data)
        {
            using var input = new MemoryStream(data);
            using var gzip = new GZipStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            gzip.CopyTo(output);
            return output.ToArray();
        }
    }

    /// <summary>
    /// AES-256-CBC encryption with a random IV per save. The key is derived from a passphrase.
    /// The key ships with the game, so this prevents casual save editing only.
    /// </summary>
    public sealed class AesTransform : IByteTransform
    {
        public const byte FlagValue = 1 << 1;
        static readonly byte[] Salt = Encoding.UTF8.GetBytes("AugustoLib.Save.v1");

        readonly byte[] _key;

        public byte Flag => FlagValue;

        public AesTransform(string passphrase)
        {
            if (string.IsNullOrEmpty(passphrase))
                throw new ArgumentException("Encryption passphrase cannot be empty.", nameof(passphrase));

            using var kdf = new Rfc2898DeriveBytes(passphrase, Salt, 10_000, HashAlgorithmName.SHA256);
            _key = kdf.GetBytes(32);
        }

        public byte[] Encode(byte[] data)
        {
            using var aes = Aes.Create();
            aes.Key = _key;
            aes.GenerateIV();

            using var encryptor = aes.CreateEncryptor();
            var cipher = encryptor.TransformFinalBlock(data, 0, data.Length);

            var result = new byte[aes.IV.Length + cipher.Length];
            Buffer.BlockCopy(aes.IV, 0, result, 0, aes.IV.Length);
            Buffer.BlockCopy(cipher, 0, result, aes.IV.Length, cipher.Length);
            return result;
        }

        public byte[] Decode(byte[] data)
        {
            using var aes = Aes.Create();
            aes.Key = _key;

            var iv = new byte[16];
            if (data.Length < iv.Length)
                throw new CryptographicException("Encrypted payload is too short.");

            Buffer.BlockCopy(data, 0, iv, 0, iv.Length);
            aes.IV = iv;

            using var decryptor = aes.CreateDecryptor();
            return decryptor.TransformFinalBlock(data, iv.Length, data.Length - iv.Length);
        }
    }

    /// <summary>CRC-32 (IEEE) used to detect corrupted saves.</summary>
    public static class Crc32
    {
        static readonly uint[] Table = BuildTable();

        static uint[] BuildTable()
        {
            var table = new uint[256];
            for (uint i = 0; i < 256; i++)
            {
                var c = i;
                for (var k = 0; k < 8; k++)
                    c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                table[i] = c;
            }
            return table;
        }

        public static uint Compute(byte[] data)
        {
            var crc = 0xFFFFFFFFu;
            foreach (var b in data)
                crc = Table[(crc ^ b) & 0xFF] ^ (crc >> 8);
            return crc ^ 0xFFFFFFFFu;
        }
    }
}
