namespace HBR_Tools.LuaExtractor.Inferences;

public interface ILuaAssetDecryptor
{
    byte[] DecryptToBytes(string cipherText);
}
