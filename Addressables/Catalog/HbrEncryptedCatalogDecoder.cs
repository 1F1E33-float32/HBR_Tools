namespace HBR_Tools.Addressables.Catalog;

public sealed class HbrEncryptedCatalogDecoder : EncryptedObjectProviderCatalogDecoder
{
    private const string AesIvHex = "4C2E213979614E4A792E617B6C467746";
    private const string AesKeyHex = "784F3F4E726B28782E2B494349354B21";

    public HbrEncryptedCatalogDecoder()
        : base(EncryptedObjectProviderKeys.FromHex(AesKeyHex), EncryptedObjectProviderKeys.FromHex(AesIvHex))
    {
    }
}
