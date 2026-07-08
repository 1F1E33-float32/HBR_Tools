using HBR_Tools.Addressables.Interfaces;

using System.IO.Compression;
using System.Security.Cryptography;

using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.AddressableAssets.Utility;

namespace HBR_Tools.Addressables.Catalog;

public class EncryptedObjectProviderCatalogDecoder : ICatalogPayloadDecoder
{
    private readonly byte[] _aesKey;
    private readonly byte[] _aesIv;

    public EncryptedObjectProviderCatalogDecoder(byte[] aesKey, byte[] aesIv)
    {
        if (aesKey.Length != 16)
        {
            throw new ArgumentException("EncryptedObjectProvider uses a 16 byte AES key.", nameof(aesKey));
        }

        if (aesIv.Length != 16)
        {
            throw new ArgumentException("EncryptedObjectProvider uses a 16 byte AES IV.", nameof(aesIv));
        }

        _aesKey = aesKey;
        _aesIv = aesIv;
    }

    public object Decode(byte[] payload)
    {
        using Aes aes = Aes.Create();
        aes.BlockSize = 128;
        aes.KeySize = 128;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;
        aes.Key = _aesKey;
        aes.IV = _aesIv;

        using MemoryStream cipherStream = new(payload);
        using CryptoStream cryptoStream = new(cipherStream, aes.CreateDecryptor(), CryptoStreamMode.Read);
        using GZipStream gzipStream = new(cryptoStream, CompressionMode.Decompress);
        using MemoryStream plainObjectStream = new();
        gzipStream.CopyTo(plainObjectStream);

        byte[] binaryFormatterPayload = plainObjectStream.ToArray();
        object value = Deserialize(binaryFormatterPayload);
        return value switch
        {
            ContentCatalogData catalog => catalog,
            byte[] bytes => bytes,
            string text => System.Text.Encoding.UTF8.GetBytes(text),
            _ => throw new InvalidDataException($"Unsupported decrypted catalog object type '{value.GetType().FullName}'.")
        };
    }

#pragma warning disable SYSLIB0011
    internal static object Deserialize(byte[] payload)
    {
        using MemoryStream stream = new(payload);
        return SerializationUtilities.BinaryDeserialize(stream);
    }
#pragma warning restore SYSLIB0011
}