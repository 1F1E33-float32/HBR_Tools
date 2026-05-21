using System.IO.Compression;

namespace HBR_Tools.LuaExtractor;

internal static class MasterPacker
{
    private static readonly byte[] PartA = Convert.FromBase64String("HbmCnov2JAStxvja+2t8WOgiQ0QaPMON54Lqc5LPFus=");
    private static readonly byte[] PartB = Convert.FromBase64String("RC2+Q9/zP8RfqkLk1zS60rKljoE0WAx1JNp6ZrczneI=");

    public static byte[] Unpack(byte[] cipherBytes)
    {
        byte[] gzipBytes = GameCryptograph.Decrypt(cipherBytes, GetKey());

        using MemoryStream input = new(gzipBytes);
        using GZipStream gzip = new(input, CompressionMode.Decompress);
        using MemoryStream output = new();
        gzip.CopyTo(output);
        return output.ToArray();
    }

    private static byte[] GetKey()
    {
        if (PartA.Length != PartB.Length)
        {
            throw new InvalidDataException("Master packer key parts must have the same length.");
        }

        byte[] key = new byte[PartA.Length];
        for (int i = 0; i < key.Length; i++)
        {
            key[i] = (byte)(PartA[i] ^ PartB[key.Length - 1 - i] ^ 0x66);
        }

        return key;
    }
}