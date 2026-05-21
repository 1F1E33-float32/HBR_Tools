using System.Text.Json.Serialization;

namespace HBR_Tools.LuaExtractor.Models;

public sealed class MLuaExtractionResult
{
    public int BundleCount { get; set; }

    public int LuaAssetCount { get; set; }

    public int LocalizeAssetCount { get; set; }

    public int ExtractedCount { get; set; }

    public int DecryptedCount { get; set; }

    public int LocalizeDecodedCount { get; set; }

    public int RawCount { get; set; }

    public int SkippedNonTextAssetCount { get; set; }

    public int FailedCount => Failures.Count;

    public List<MLuaExtractionFailure> Failures { get; } = new();
}

public sealed class MLuaExtractionFailure
{
    public string BundlePath { get; init; } = string.Empty;

    public string? ContainerPath { get; init; }

    public string Error { get; init; } = string.Empty;
}

public sealed class MLuaContainerEntry
{
    public string ContainerPath { get; init; } = string.Empty;

    public long PathId { get; init; }

    public int FileId { get; init; }
}

public sealed class MLocalizeTableList
{
    [JsonPropertyName("items")]
    public IReadOnlyList<MLocalizeTable> Items { get; init; } = Array.Empty<MLocalizeTable>();
}

public sealed class MLocalizeTable
{
    [JsonPropertyName("label")]
    public string Label { get; init; } = string.Empty;

    [JsonPropertyName("text")]
    public string Text { get; init; } = string.Empty;
}
