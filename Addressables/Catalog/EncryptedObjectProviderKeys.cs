namespace HBR_Tools.Addressables.Catalog;

public static class EncryptedObjectProviderKeys
{
    public static byte[] DecodeKey(ReadOnlySpan<byte> saltBytes, ReadOnlySpan<byte> scrambledBytes)
    {
        if (saltBytes.Length != scrambledBytes.Length)
        {
            throw new ArgumentException("Salt and scrambled key lengths must match.");
        }

        byte[] result = new byte[scrambledBytes.Length];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = (byte)(saltBytes[i] ^ scrambledBytes[i]);
        }

        return result;
    }

    public static byte[] FromHex(string value)
    {
        return Convert.FromHexString(value.Replace(" ", string.Empty, StringComparison.Ordinal));
    }
}
