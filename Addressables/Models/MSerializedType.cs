namespace HBR_Tools.Addressables.Models;

public sealed class MSerializedType : IEquatable<MSerializedType>
{
    public string AssemblyName { get; set; } = string.Empty;

    public string ClassName { get; set; } = string.Empty;

    internal string GetMatchName()
    {
        return $"{GetAssemblyShortName()}; {ClassName}";
    }

    private string GetAssemblyShortName()
    {
        int commaIndex = AssemblyName.IndexOf(',', StringComparison.Ordinal);
        return commaIndex >= 0 ? AssemblyName[..commaIndex] : AssemblyName;
    }

    public bool Equals(MSerializedType? other)
    {
        return other is not null && AssemblyName == other.AssemblyName && ClassName == other.ClassName;
    }

    public override bool Equals(object? obj)
    {
        return Equals(obj as MSerializedType);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(AssemblyName, ClassName);
    }
}
