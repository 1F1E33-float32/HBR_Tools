using System.IO.Compression;
using System.Text;
using HBR_Tools.LuaExtractor.Inferences;
using HBR_Tools.LuaExtractor.Models;

namespace HBR_Tools.LuaExtractor;

public sealed class LocalizeAssetDecoder : ILocalizeAssetDecoder
{
    private static readonly byte[] DataPackingAesKey =
        Convert.FromBase64String("mtQk0FryQqxCqWLsl4IjrURyQblAxxI/5VazlI2+VzE=");

    public MLocalizeTableList Decode(byte[] cipherBytes)
    {
        byte[] packedBytes = MasterPacker.Unpack(cipherBytes);
        byte[] brotliBytes = GameCryptograph.Decrypt(packedBytes, DataPackingAesKey);
        byte[] memoryPackBytes = DecompressBrotli(brotliBytes);

        MemoryPackReader reader = new(memoryPackBytes);
        return reader.ReadLuaToLocalizeTableList();
    }

    private static byte[] DecompressBrotli(byte[] bytes)
    {
        using MemoryStream input = new(bytes);
        using BrotliStream brotli = new(input, CompressionMode.Decompress);
        using MemoryStream output = new();
        brotli.CopyTo(output);
        return output.ToArray();
    }

    private sealed class MemoryPackReader
    {
        private readonly byte[] _bytes;
        private int _offset;

        public MemoryPackReader(byte[] bytes)
        {
            _bytes = bytes;
        }

        public MLocalizeTableList ReadLuaToLocalizeTableList()
        {
            int memberCount = ReadObjectMemberCount();
            if (memberCount == 0)
            {
                return new MLocalizeTableList();
            }

            int itemCount = ReadInt32();
            if (itemCount < 0)
            {
                return new MLocalizeTableList();
            }

            List<MLocalizeTable> items = new(itemCount);
            for (int i = 0; i < itemCount; i++)
            {
                items.Add(ReadLuaToLocalizeTable());
            }

            return new MLocalizeTableList { Items = items };
        }

        private MLocalizeTable ReadLuaToLocalizeTable()
        {
            int memberCount = ReadObjectMemberCount();
            string label = memberCount >= 1 ? ReadString() : string.Empty;
            string text = memberCount >= 2 ? ReadString() : string.Empty;

            for (int i = 2; i < memberCount; i++)
            {
                _ = ReadString();
            }

            return new MLocalizeTable
            {
                Label = label,
                Text = text
            };
        }

        private int ReadObjectMemberCount()
        {
            EnsureAvailable(1);
            byte value = _bytes[_offset++];
            if (value == 0xFF)
            {
                return 0;
            }

            return value;
        }

        private string ReadString()
        {
            int encodedByteLength = ReadInt32();
            if (encodedByteLength == -1)
            {
                return string.Empty;
            }

            int byteLength = encodedByteLength < 0 ? ~encodedByteLength : encodedByteLength;
            if (encodedByteLength < 0)
            {
                _ = ReadInt32();
            }

            EnsureAvailable(byteLength);
            string value = Encoding.UTF8.GetString(_bytes, _offset, byteLength);
            _offset += byteLength;
            return value;
        }

        private int ReadInt32()
        {
            EnsureAvailable(sizeof(int));
            int value = BitConverter.ToInt32(_bytes, _offset);
            _offset += sizeof(int);
            return value;
        }

        private void EnsureAvailable(int count)
        {
            if (count < 0 || _offset + count > _bytes.Length)
            {
                throw new InvalidDataException("Unexpected end of MemoryPack payload.");
            }
        }
    }
}