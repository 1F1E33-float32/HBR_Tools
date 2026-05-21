using AssetsTools.NET;
using AssetsTools.NET.Extra;
using HBR_Tools.LuaExtractor.Inferences;
using HBR_Tools.LuaExtractor.Models;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace HBR_Tools.LuaExtractor;

public sealed class LuaAssetExtractor : ILuaAssetExtractor
{
    private const string LuaContainerPrefix = "Assets/Lua";
    private const string LocalizeContainerPrefix = "Assets/Lua/Localize/";

    private readonly ILuaAssetDecryptor _decryptor;
    private readonly ILocalizeAssetDecoder _localizeDecoder;

    public LuaAssetExtractor(ILuaAssetDecryptor decryptor, ILocalizeAssetDecoder localizeDecoder)
    {
        _decryptor = decryptor;
        _localizeDecoder = localizeDecoder;
    }

    public MLuaExtractionResult Extract(string inputDirectory, string outputDirectory)
    {
        if (!Directory.Exists(inputDirectory))
        {
            throw new DirectoryNotFoundException(inputDirectory);
        }

        Directory.CreateDirectory(outputDirectory);

        MLuaExtractionResult result = new();
        foreach (string bundlePath in Directory.EnumerateFiles(inputDirectory, "*.bundle", SearchOption.AllDirectories))
        {
            result.BundleCount++;
            ExtractBundle(bundlePath, outputDirectory, result);
        }

        return result;
    }

    private void ExtractBundle(string bundlePath, string outputDirectory, MLuaExtractionResult result)
    {
        AssetsManager manager = new();

        try
        {
            BundleFileInstance bundle = manager.LoadBundleFile(bundlePath, true);
            for (int i = 0; i < bundle.file.BlockAndDirInfo.DirectoryInfos.Count; i++)
            {
                if (!IsSerializedAssetsFile(bundle, i))
                {
                    continue;
                }

                try
                {
                    AssetsFileInstance assetsFile = manager.LoadAssetsFileFromBundle(bundle, i, false);
                    ExtractAssetsFile(manager, assetsFile, bundlePath, outputDirectory, result);
                }
                catch (Exception ex)
                {
                    result.Failures.Add(new MLuaExtractionFailure
                    {
                        BundlePath = bundlePath,
                        Error = $"Failed to load assets file '{bundle.file.GetFileName(i)}': {ex.Message}"
                    });
                }
            }

            manager.UnloadBundleFile(bundle);
        }
        catch (Exception ex)
        {
            result.Failures.Add(new MLuaExtractionFailure
            {
                BundlePath = bundlePath,
                Error = ex.Message
            });
        }
        finally
        {
            manager.UnloadAll();
        }
    }

    private static bool IsSerializedAssetsFile(BundleFileInstance bundle, int index)
    {
        AssetBundleDirectoryInfo directoryInfo = bundle.file.BlockAndDirInfo.DirectoryInfos[index];
        if (!directoryInfo.IsSerialized)
        {
            return false;
        }

        if (!bundle.file.IsAssetsFile(index))
        {
            return false;
        }

        string fileName = bundle.file.GetFileName(index);
        return !fileName.EndsWith(".resS", StringComparison.OrdinalIgnoreCase);
    }

    private void ExtractAssetsFile(
        AssetsManager manager,
        AssetsFileInstance assetsFile,
        string bundlePath,
        string outputDirectory,
        MLuaExtractionResult result)
    {
        foreach (AssetFileInfo bundleInfo in assetsFile.file.GetAssetsOfType(AssetClassID.AssetBundle))
        {
            foreach (MLuaContainerEntry entry in EnumerateLuaContainers(assetsFile, bundleInfo))
            {
                result.LuaAssetCount++;
                ExtractLuaTextAsset(manager, assetsFile, bundlePath, outputDirectory, entry, result);
            }
        }
    }

    private void ExtractLuaTextAsset(
        AssetsManager manager,
        AssetsFileInstance assetsFile,
        string bundlePath,
        string outputDirectory,
        MLuaContainerEntry entry,
        MLuaExtractionResult result)
    {
        try
        {
            AssetsFileInstance textAssetFile = ResolveAssetFile(manager, assetsFile, entry);
            AssetFileInfo? textAssetInfo = TryResolveTextAssetInfo(textAssetFile, entry);
            if (textAssetInfo == null)
            {
                result.SkippedNonTextAssetCount++;
                return;
            }

            byte[] scriptBytes = ReadTextAssetScriptBytes(textAssetFile, textAssetInfo);

            byte[] plainBytes;
            string outputExtension;
            if (IsLocalizeContainer(entry.ContainerPath))
            {
                MLocalizeTableList localizeTableList = _localizeDecoder.Decode(scriptBytes);
                plainBytes = JsonSerializer.SerializeToUtf8Bytes(localizeTableList, new JsonSerializerOptions
                {
                    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                    WriteIndented = true
                });
                outputExtension = ".json";
                result.LocalizeAssetCount++;
                result.LocalizeDecodedCount++;
            }
            else
            {
                string cipherText = System.Text.Encoding.UTF8.GetString(scriptBytes);
                plainBytes = _decryptor.DecryptToBytes(cipherText);
                outputExtension = ".lua";
                result.DecryptedCount++;
            }

            string outputPath = BuildOutputPath(outputDirectory, entry.ContainerPath, outputExtension);
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
            File.WriteAllBytes(outputPath, plainBytes);
            result.ExtractedCount++;
        }
        catch (Exception ex)
        {
            result.Failures.Add(new MLuaExtractionFailure
            {
                BundlePath = bundlePath,
                ContainerPath = entry.ContainerPath,
                Error = ex.Message
            });
        }
    }

    private static AssetsFileInstance ResolveAssetFile(
        AssetsManager manager,
        AssetsFileInstance assetsFile,
        MLuaContainerEntry entry)
    {
        if (entry.FileId == 0)
        {
            return assetsFile;
        }

        AssetsFileInstance? dependency = assetsFile.GetDependency(manager, entry.FileId - 1);
        if (dependency == null)
        {
            throw new InvalidDataException($"Container PPtr dependency did not resolve: fileId={entry.FileId}, pathId={entry.PathId}.");
        }

        return dependency;
    }

    private static AssetFileInfo? TryResolveTextAssetInfo(AssetsFileInstance assetsFile, MLuaContainerEntry entry)
    {
        AssetFileInfo? assetInfo = assetsFile.file.GetAssetInfo(entry.PathId);
        if (assetInfo == null)
        {
            throw new InvalidDataException($"Container PPtr pathId did not resolve: fileId={entry.FileId}, pathId={entry.PathId}.");
        }

        int typeId = assetInfo.GetTypeId(assetsFile.file);
        if (typeId != (int)AssetClassID.TextAsset)
        {
            return null;
        }

        return assetInfo;
    }

    private static IEnumerable<MLuaContainerEntry> EnumerateLuaContainers(
        AssetsFileInstance assetsFile,
        AssetFileInfo bundleInfo)
    {
        AssetsFileReader reader = assetsFile.file.Reader;
        long assetOffset = bundleInfo.GetAbsoluteByteOffset(assetsFile.file);
        long assetEnd = assetOffset + bundleInfo.ByteSize;

        lock (assetsFile.LockReader)
        {
            long previousPosition = reader.Position;
            try
            {
                reader.Position = assetOffset;

                ReadAlignedString(reader, assetEnd); // m_Name
                SkipPPtrArray(reader, assetEnd); // m_PreloadTable

                int containerCount = ReadArraySize(reader, assetEnd, "AssetBundle.m_Container");
                for (int i = 0; i < containerCount; i++)
                {
                    string containerPath = ReadAlignedString(reader, assetEnd).Replace('\\', '/');
                    _ = ReadInt32WithinAsset(reader, assetEnd, "AssetInfo.m_PreloadIndex");
                    _ = ReadInt32WithinAsset(reader, assetEnd, "AssetInfo.m_PreloadSize");
                    MLuaPPtr asset = ReadPPtr(reader, assetEnd);

                    if (containerPath.StartsWith(LuaContainerPrefix, StringComparison.OrdinalIgnoreCase) && !asset.IsNull)
                    {
                        yield return new MLuaContainerEntry
                        {
                            ContainerPath = containerPath,
                            FileId = asset.FileId,
                            PathId = asset.PathId
                        };
                    }
                }
            }
            finally
            {
                reader.Position = previousPosition;
            }
        }
    }

    private static void SkipPPtrArray(AssetsFileReader reader, long assetEnd)
    {
        int count = ReadArraySize(reader, assetEnd, "AssetBundle.m_PreloadTable");
        for (int i = 0; i < count; i++)
        {
            ReadPPtr(reader, assetEnd);
        }
    }

    private static MLuaPPtr ReadPPtr(AssetsFileReader reader, long assetEnd)
    {
        int fileId = ReadInt32WithinAsset(reader, assetEnd, "PPtr.m_FileID");
        long pathId = ReadInt64WithinAsset(reader, assetEnd, "PPtr.m_PathID");
        return new MLuaPPtr(fileId, pathId);
    }

    private static int ReadArraySize(AssetsFileReader reader, long assetEnd, string fieldName)
    {
        int count = ReadInt32WithinAsset(reader, assetEnd, $"{fieldName}.size");
        if (count < 0)
        {
            throw new InvalidDataException($"{fieldName} has a negative size: {count}.");
        }

        return count;
    }

    private static int ReadInt32WithinAsset(AssetsFileReader reader, long assetEnd, string fieldName)
    {
        if (reader.Position + sizeof(int) > assetEnd)
        {
            throw new EndOfStreamException($"Unable to read {fieldName} beyond AssetBundle object data.");
        }

        return reader.ReadInt32();
    }

    private static long ReadInt64WithinAsset(AssetsFileReader reader, long assetEnd, string fieldName)
    {
        if (reader.Position + sizeof(long) > assetEnd)
        {
            throw new EndOfStreamException($"Unable to read {fieldName} beyond AssetBundle object data.");
        }

        return reader.ReadInt64();
    }

    private static string ReadAlignedString(AssetsFileReader reader, long fieldEnd)
    {
        return System.Text.Encoding.UTF8.GetString(ReadAlignedByteString(reader, fieldEnd));
    }

    private readonly record struct MLuaPPtr(int FileId, long PathId)
    {
        public bool IsNull => FileId == 0 && PathId == 0;
    }

    private static bool IsLocalizeContainer(string containerPath)
    {
        return containerPath.StartsWith(LocalizeContainerPrefix, StringComparison.OrdinalIgnoreCase);
    }

    private static byte[] ReadTextAssetScriptBytes(AssetsFileInstance assetsFile, AssetFileInfo assetInfo)
    {
        AssetsFileReader reader = assetsFile.file.Reader;
        long assetOffset = assetInfo.GetAbsoluteByteOffset(assetsFile.file);
        long assetEnd = assetOffset + assetInfo.ByteSize;

        lock (assetsFile.LockReader)
        {
            long previousPosition = reader.Position;
            try
            {
                reader.Position = assetOffset;
                ReadAlignedByteString(reader, assetEnd);
                return ReadAlignedByteString(reader, assetEnd);
            }
            finally
            {
                reader.Position = previousPosition;
            }
        }
    }

    private static byte[] ReadAlignedByteString(AssetsFileReader reader, long fieldEnd)
    {
        int length = reader.ReadInt32();
        if (length < 0 || reader.Position + length > fieldEnd)
        {
            throw new InvalidDataException($"Invalid TextAsset string length: {length}.");
        }

        byte[] value = reader.ReadBytes(length);
        reader.Align();
        return value;
    }

    private static string BuildOutputPath(string outputDirectory, string containerPath, string outputExtension)
    {
        string relativePath = containerPath.Replace('\\', '/').TrimStart('/');
        string[] segments = relativePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        string outputPath = outputDirectory;

        for (int i = 0; i < segments.Length; i++)
        {
            string segment = segments[i];
            if (i == segments.Length - 1)
            {
                segment = Path.ChangeExtension(segment, outputExtension);
            }

            outputPath = Path.Combine(outputPath, SanitizePathSegment(segment));
        }

        string fullOutputRoot = Path.GetFullPath(outputDirectory);
        string fullOutputPath = Path.GetFullPath(outputPath);
        if (!fullOutputPath.StartsWith(fullOutputRoot, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException($"Invalid container path: {containerPath}");
        }

        return fullOutputPath;
    }

    private static string SanitizePathSegment(string segment)
    {
        char[] invalidChars = Path.GetInvalidFileNameChars();
        char[] chars = segment.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            if (invalidChars.Contains(chars[i]))
            {
                chars[i] = '_';
            }
        }

        return new string(chars);
    }
}