using System.Security.Cryptography;

namespace HBR_Tools.LuaExtractor;

internal static class GameCryptograph
{
    public static byte[] Decrypt(byte[] data, byte[] password)
    {
        if (data.Length < 32 || data.Length % 16 != 0)
        {
            throw new InvalidDataException("Encrypted data must be at least 32 bytes and 16-byte aligned.");
        }

        byte[] passwordHash = SHA256.HashData(password);

        byte[] salt = new byte[16];
        Buffer.BlockCopy(data, 16, salt, 0, salt.Length);

        byte[] cipher = new byte[data.Length - 16];
        Buffer.BlockCopy(data, 0, cipher, 0, 16);
        Buffer.BlockCopy(data, 32, cipher, 16, data.Length - 32);

        using Rfc2898DeriveBytes deriveBytes = new(passwordHash, salt, 10, HashAlgorithmName.SHA1);
        using Aes aes = Aes.Create();
        aes.KeySize = 256;
        aes.BlockSize = 128;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;
        aes.Key = deriveBytes.GetBytes(32);
        aes.IV = deriveBytes.GetBytes(16);

        using ICryptoTransform decryptor = aes.CreateDecryptor();
        byte[] decrypted = decryptor.TransformFinalBlock(cipher, 0, cipher.Length);
        if (decrypted.Length < 16)
        {
            throw new InvalidDataException("Decrypted data is missing the leading random block.");
        }

        byte[] payload = new byte[decrypted.Length - 16];
        Buffer.BlockCopy(decrypted, 16, payload, 0, payload.Length);
        return payload;
    }
}