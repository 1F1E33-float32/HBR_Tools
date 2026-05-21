namespace HBR_Tools.Addressables.Models;

public sealed class MContentCatalogData
{
    private readonly Dictionary<object, List<MResourceLocation>> _resources = new Dictionary<object, List<MResourceLocation>>();

    public string LocatorId { get; set; } = string.Empty;

    public IReadOnlyDictionary<object, List<MResourceLocation>> Resources => _resources;

    internal Dictionary<object, List<MResourceLocation>> MutableResources => _resources;

    public IEnumerable<MResourceLocation> AllLocations()
    {
        return _resources.Values.SelectMany(static value => value);
    }

    public IEnumerable<MResourceLocation> FindByKey(string value, StringComparison comparison = StringComparison.OrdinalIgnoreCase)
    {
        foreach ((object key, List<MResourceLocation> locations) in _resources)
        {
            if (key.ToString()?.Contains(value, comparison) == true)
            {
                foreach (MResourceLocation location in locations)
                {
                    yield return location;
                }
            }
        }
    }
}
