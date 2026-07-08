using System.Security.Cryptography;

using HBR_Tools.LuaExtractor.Interfaces;

namespace HBR_Tools.LuaExtractor;

public sealed class LuaAssetDecryptor : ILuaAssetDecryptor
{
    private static readonly byte[] IvSalt = Convert.FromHexString("C2F1F861485445CECF74FEEF407C8326");
    private static readonly byte[] IvScrambled = Convert.FromHexString("B58DA9100264049CBA39AACA3329F354");
    private static readonly byte[] KeySalt = Convert.FromHexString("D280C240EB650217B1B283E77BD6154B");
    private static readonly byte[] KeyScrambled = Convert.FromHexString("83E7AB18D9046B36F091ED851CEC5C24");

    private static readonly byte[] Iv = DecodeKey(IvSalt, IvScrambled);
    private static readonly byte[] Key = DecodeKey(KeySalt, KeyScrambled);

    public byte[] DecryptToBytes(string cipherText)
    {
        byte[] cipherBytes = Convert.FromBase64String(cipherText);

        using Aes aes = Aes.Create();
        aes.BlockSize = 128;
        aes.KeySize = 128;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;
        aes.IV = Iv;
        aes.Key = Key;

        using ICryptoTransform decryptor = aes.CreateDecryptor(aes.Key, aes.IV);
        return decryptor.TransformFinalBlock(cipherBytes, 0, cipherBytes.Length);
    }

    private static byte[] DecodeKey(IReadOnlyList<byte> saltBytes, IReadOnlyList<byte> scrambledBytes)
    {
        if (saltBytes.Count != scrambledBytes.Count)
        {
            throw new InvalidDataException("Lua AES key source arrays must have the same length.");
        }

        byte[] result = new byte[scrambledBytes.Count];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = (byte)(saltBytes[i] ^ scrambledBytes[i]);
        }

        return result;
    }
}