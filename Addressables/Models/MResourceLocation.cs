namespace HBR_Tools.Addressables.Models;

public sealed class MResourceLocation
{
    public string InternalId { get; set; } = string.Empty;

    public string ProviderId { get; set; } = string.Empty;

    public object? DependencyKey { get; set; }

    public List<MResourceLocation>? Dependencies { get; set; }

    public object? Data { get; set; }

    public int DependencyHashCode { get; set; }

    public string PrimaryKey { get; set; } = string.Empty;

    public MSerializedType Type { get; set; } = new();

    public bool HasDependencies => Dependencies?.Count > 0 || DependencyKey is not null;
}
