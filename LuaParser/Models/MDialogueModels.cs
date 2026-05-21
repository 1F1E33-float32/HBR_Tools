namespace HBR_Tools.LuaParser.Models;

public sealed record MLuaDialogue(
    string File,
    int Line,
    string Method,
    string? Speaker,
    string? Text,
    string? Audio,
    string Source,
    bool HasUnresolved);

public sealed record MLuaParseFailure(string File, string Message);

public sealed class MLuaDialogueAnalysisResult
{
    public int FileCount { get; set; }

    public List<MLuaDialogue> Dialogues { get; } = new();

    public List<MLuaParseFailure> Failures { get; } = new();
}