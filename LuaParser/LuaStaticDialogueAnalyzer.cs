using HBR_Tools.LuaParser.Models;

namespace HBR_Tools.LuaParser;

public sealed class LuaStaticDialogueAnalyzer
{
    private static readonly Dictionary<string, DialogueSignature> DialogueSignatures = new(StringComparer.Ordinal)
    {
        ["Adv.talk"] = new(0, 1, 2),
        ["Adv.talkNoTap"] = new(0, 1, 2),
        ["Adv.talkWaitTap"] = new(0, 1, 2),
        ["Adv.talkAllIn"] = new(0, 2, 3),
        ["Adv.talkAllInParseTag"] = new(0, 2, 3),
        ["Adv.talkAllInMonolog"] = new(0, 2, 3),
        ["Adv.talkWithFacial"] = new(2, 3, 4),
        ["Adv.talkWithFacialParseTag"] = new(2, 3, 4),
        ["Adv.talkWithFacialInMonolog"] = new(2, 3, 4),
        ["Adv.talkWithFacialWithRadioSoundFx"] = new(2, 3, 4),
        ["Adv.talkWithIcon"] = new(0, 1, 2),
        ["Adv.talkWithIconNoBackLog"] = new(0, 1, 2),
        ["Adv.talkWithIconByPath"] = new(1, 2, 3),
        ["Adv.talkWithIconWaitTapVoice"] = new(0, 1, 2),
        ["Adv.talkWithIconAndNamePlate"] = new(0, 2, 3),
        ["Adv.talkWithIconMonolog"] = new(0, 1, 2),
        ["Adv.kayamoriTalk"] = new(ConstSpeaker: "RKayamori", TextIndex: 0, AudioIndex: 1),
        ["Adv.kayamoriTalkAsync"] = new(ConstSpeaker: "RKayamori", TextIndex: 0, AudioIndex: 1),
        ["Adv.kayamoriTalkMonolog"] = new(ConstSpeaker: "RKayamori", TextIndex: 0, AudioIndex: 1),
        ["Adv.playCutIn"] = new(0, 3, 4),
        ["Adv.playCutInNoSE"] = new(0, 3, 4),
        ["Adv.playCutInWithAct"] = new(2, 5, 6),
        ["Adv.showCutIn"] = new(0, 1, 2),
        ["Adv.showCutInV2"] = new(0, 1, 2),
        ["Adv.showMiniCutIn"] = new(0, 2, 3),
        ["Adv.showSpecialMiniCutIn"] = new(0, 1, 2),
        ["Adv.miniCutIn"] = new(0, 2, 3),
        ["Adv.specialMiniCutIn"] = new(0, 1, 2),
        ["Adv.bubbleTalk"] = new(0, 1, 4),
        ["Adv.bubbleTalkAsync"] = new(0, 1, 4),
        ["Adv.bubble_TALK"] = new(0, 1, 4),
        ["Adv.bubble_TALK_noWait"] = new(0, 1, 3),
        ["Adv.bubble_ANGRY"] = new(0, 1, 4),
        ["Adv.bubble_ANGRY_noWait"] = new(0, 1, 4),
        ["Adv.bubble_THINK"] = new(0, 1, 4),
        ["Adv.bubble_THINK_noWait"] = new(0, 1, 4),
        ["Adv.bubble_SPEAKER"] = new(0, 1, 3),
        ["Adv.bubble_SPEAKER_noWait"] = new(0, 1, 3),
        ["Adv.talkWithTextInMiddle"] = new(0, 1, 2),
        ["Adv.talkWithTextInMiddleWhiteEdge"] = new(0, 1, 2),
        ["Adv.talkWithTextInMiddleBlackEdge"] = new(0, 1, 2),
        ["Adv.talkWithTextInMiddleRemain"] = new(0, 1, 2),
        ["Adv.talkWithTextInMiddleShowWithVoice"] = new(1, 2, 3),
        ["Adv.talkWithTextInMiddleShowWithVoiceAlignLeft"] = new(1, 2, 3),
        ["Adv.talkWithTextInMiddleShowWithVoiceAlignLeftWaitTap"] = new(1, 2, 3),
        ["Adv.messageBoardTalk"] = new(0, 1, 2),
        ["Adv.subtitleMessage"] = new(null, 1, 2),
        ["Field.talkByGayaBalloon"] = new(0, 1, 6),
        ["Field.talkByGayaBalloonNoPlayable"] = new(0, 1, 6),
        ["Field.talkByGayaBalloonJustOnce"] = new(0, 1, 6),
        ["Field.setGayaBalloonText"] = new(0, 1, 2),
    };

    private static readonly HashSet<string> CharacterFactories = new(StringComparer.Ordinal)
    {
        "Adv.character",
        "Adv.characterAsync",
        "Adv.backCharacter",
        "Adv.backCharacterAsync",
        "Adv.mobCharacter",
        "Adv.mobCharacterAsync",
        "Adv.loadCutIn",
        "Adv.loadThunderCutIn",
        "CS.LuaMethod.AddTalkerIcon",
        "CS.LuaMethod.AddTalkerIconByPath",
        "Field.createGayaBalloon",
    };

    public MLuaDialogueAnalysisResult Analyze(string inputPath)
    {
        var result = new MLuaDialogueAnalysisResult();
        var files = File.Exists(inputPath)
            ? new[] { inputPath }
            : Directory.EnumerateFiles(inputPath, "*.lua", SearchOption.AllDirectories).ToArray();

        result.FileCount = files.Length;
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var file in files.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                AnalyzeFile(file, result.Dialogues, seen);
            }
            catch (Exception ex)
            {
                result.Failures.Add(new MLuaParseFailure(file, ex.Message));
            }
        }

        PreferResolvedDialogues(result.Dialogues);
        return result;
    }

    private static void PreferResolvedDialogues(List<MLuaDialogue> dialogues)
    {
        var resolvedKeys = dialogues
            .Where(x => !x.HasUnresolved)
            .Select(DialogueContentKey)
            .ToHashSet(StringComparer.Ordinal);

        for (var i = dialogues.Count - 1; i >= 0; i--)
        {
            if (dialogues[i].HasUnresolved && resolvedKeys.Contains(DialogueContentKey(dialogues[i])))
            {
                dialogues.RemoveAt(i);
            }
        }
    }

    private static string DialogueContentKey(MLuaDialogue dialogue)
    {
        return $"{dialogue.File}|{dialogue.Line}|{dialogue.Method}|{dialogue.Text}|{dialogue.Audio}";
    }

    private static void AnalyzeFile(string file, List<MLuaDialogue> output, HashSet<string> seen)
    {
        var text = File.ReadAllText(file);
        var tokens = MLuaTokenizer.Tokenize(text);
        var context = new AnalysisContext(file, tokens);
        context.IndexFunctions();
        context.AnalyzeRange(0, tokens.Count, new SymbolScope(null), output, seen, "static", 0);
    }

    private sealed class AnalysisContext
    {
        private readonly string _file;
        private readonly List<MLuaToken> _tokens;
        private readonly Dictionary<string, FunctionDef> _functions = new(StringComparer.Ordinal);
        private readonly HashSet<string> _expandedFunctionCalls = new(StringComparer.Ordinal);
        private readonly HashSet<string> _reachedFunctionNames = new(StringComparer.Ordinal);

        private readonly HashSet<string> _entryFunctionNames = new(StringComparer.Ordinal)
        {
            "init",
            "refresh",
            "main",
            "start",
            "preload",
            "OnStart",
            "OnInit",
            "OnRefresh",
        };

        public AnalysisContext(string file, List<MLuaToken> tokens)
        {
            _file = file;
            _tokens = tokens;
        }

        public void IndexFunctions()
        {
            for (var i = 0; i < _tokens.Count; i++)
            {
                if (IsKeyword(i, "function") && TryParseFunctionName(i + 1, out var name, out var openParen) && name is not null)
                {
                    var closeParen = FindMatching(openParen, "(", ")");
                    var end = FindBlockEnd(i);
                    if (closeParen > openParen && end > closeParen)
                    {
                        _functions[name] = new FunctionDef(name, ReadParameterNames(openParen, closeParen), closeParen + 1, end);
                    }
                }

                if (IsKeyword(i, "local") &&
                    IsKeyword(i + 1, "function") &&
                    i + 2 < _tokens.Count &&
                    _tokens[i + 2].Kind == MLuaTokenKind.Identifier &&
                    IsSymbol(i + 3, "("))
                {
                    var localFunctionName = _tokens[i + 2].Text;
                    var closeParen = FindMatching(i + 3, "(", ")");
                    var end = FindBlockEnd(i + 1);
                    if (closeParen > i + 3 && end > closeParen)
                    {
                        _functions[localFunctionName] = new FunctionDef(localFunctionName, ReadParameterNames(i + 3, closeParen), closeParen + 1, end);
                    }
                }

                if (IsIdentifierPath(i, out var assignedName, out var afterName) &&
                    afterName < _tokens.Count &&
                    IsSymbol(afterName, "=") &&
                    IsKeyword(afterName + 1, "function") &&
                    IsSymbol(afterName + 2, "("))
                {
                    var closeParen = FindMatching(afterName + 2, "(", ")");
                    var end = FindBlockEnd(afterName + 1);
                    if (closeParen > 0 && end > closeParen)
                    {
                        _functions[assignedName] = new FunctionDef(assignedName, ReadParameterNames(afterName + 2, closeParen), closeParen + 1, end);
                    }
                }
            }
        }

        public void AnalyzeRange(int start, int end, SymbolScope scope, List<MLuaDialogue> output, HashSet<string> seen, string source, int depth)
        {
            if (depth > 8)
            {
                return;
            }

            for (var i = start; i < end; i++)
            {
                if (IsKeyword(i, "function") && IsNamedFunctionDeclaration(i))
                {
                    var blockEnd = FindBlockEnd(i);
                    if (blockEnd > i)
                    {
                        i = blockEnd;
                    }

                    continue;
                }

                if (IsKeyword(i, "local") && TryReadNameList(i + 1, out var localNames, out var equalsIndex))
                {
                    var valueEnd = FindStatementEnd(equalsIndex + 1, end);
                    var valueRanges = SplitExpressionList(equalsIndex + 1, valueEnd);
                    AssignSymbols(scope, localNames, valueRanges);
                    i = Math.Max(i, FindFunctionExpressionEnd(valueRanges, valueEnd) - 1);
                    continue;
                }

                if (IsIdentifierPath(i, out var assignedName, out var afterAssigned) && afterAssigned < end && IsSymbol(afterAssigned, "="))
                {
                    var valueEnd = FindStatementEnd(afterAssigned + 1, end);
                    var valueRanges = SplitExpressionList(afterAssigned + 1, valueEnd);
                    if (valueRanges.Count > 0)
                    {
                        scope.Set(assignedName, ResolveValue(valueRanges[0].Start, valueRanges[0].End, scope));
                    }

                    i = Math.Max(i, FindFunctionExpressionEnd(valueRanges, valueEnd) - 1);
                    continue;
                }

                if (!TryReadCall(i, end, out var callName, out var openParen, out var closeParen))
                {
                    continue;
                }

                var args = SplitExpressionList(openParen + 1, closeParen);
                AnalyzeAnonymousFunctions(openParen + 1, closeParen, scope, output, seen, source, depth);
                HandleDialogueCall(callName, args, scope, output, seen, source);

                if (IsVoiceCueCall(callName))
                {
                    HandleSoundCue(callName, args, scope, output, seen, source);
                }

                ExpandDirectFunctionCall(callName, args, scope, output, seen, depth);
                ExpandFunctionReferenceArguments(args, scope, output, seen, depth);

                i = closeParen;
            }

            if (depth == 0)
            {
                ExpandEntryFunctions(scope, output, seen);
                ExpandUnreachedDialogueFunctions(scope, output, seen);
            }
        }

        private void ExpandEntryFunctions(SymbolScope scope, List<MLuaDialogue> output, HashSet<string> seen)
        {
            foreach (var functionDef in _functions.Values)
            {
                if (!_entryFunctionNames.Contains(functionDef.Name))
                {
                    continue;
                }

                ExpandFunction(functionDef, new List<TokenRange>(), scope, output, seen, "entry", 0);
            }
        }

        private void ExpandUnreachedDialogueFunctions(SymbolScope scope, List<MLuaDialogue> output, HashSet<string> seen)
        {
            foreach (var functionDef in _functions.Values)
            {
                if (_reachedFunctionNames.Contains(functionDef.Name) || !LooksLikeDialogueFunction(functionDef))
                {
                    continue;
                }

                ExpandFunction(functionDef, new List<TokenRange>(), scope, output, seen, "template", 0);
            }
        }

        private bool LooksLikeDialogueFunction(FunctionDef functionDef)
        {
            for (var i = functionDef.BodyStart; i < functionDef.BodyEnd; i++)
            {
                if (_tokens[i].Kind == MLuaTokenKind.String &&
                    _tokens[i].Value is { } value &&
                    LooksLikeVoiceCue(value))
                {
                    return true;
                }

                if (_tokens[i].Kind != MLuaTokenKind.Identifier)
                {
                    continue;
                }

                if (TryReadCall(i, functionDef.BodyEnd, out var callName, out _, out _) &&
                    (DialogueSignatures.ContainsKey(callName) || IsVoiceCueCall(callName)))
                {
                    return true;
                }
            }

            return false;
        }

        private void ExpandDirectFunctionCall(
            string callName,
            List<TokenRange> args,
            SymbolScope scope,
            List<MLuaDialogue> output,
            HashSet<string> seen,
            int depth)
        {
            if (!_functions.TryGetValue(callName, out var functionDef))
            {
                return;
            }

            ExpandFunction(functionDef, args, scope, output, seen, "expanded", depth);
        }

        private void ExpandFunctionReferenceArguments(
            List<TokenRange> args,
            SymbolScope scope,
            List<MLuaDialogue> output,
            HashSet<string> seen,
            int depth)
        {
            foreach (var arg in args)
            {
                if (arg.End != arg.Start + 1 || _tokens[arg.Start].Kind != MLuaTokenKind.Identifier)
                {
                    continue;
                }

                var name = _tokens[arg.Start].Text;
                if (!_functions.TryGetValue(name, out var functionDef))
                {
                    continue;
                }

                ExpandFunction(functionDef, new List<TokenRange>(), scope, output, seen, "callback", depth);
            }
        }

        private void ExpandFunction(
            FunctionDef functionDef,
            List<TokenRange> args,
            SymbolScope scope,
            List<MLuaDialogue> output,
            HashSet<string> seen,
            string source,
            int depth)
        {
            if (depth > 8)
            {
                return;
            }

            var childScope = new SymbolScope(scope);
            var keyParts = new List<string> { functionDef.Name, source };
            for (var p = 0; p < functionDef.Parameters.Count; p++)
            {
                var value = p < args.Count
                    ? ResolveValue(args[p].Start, args[p].End, scope)
                    : LuaValue.Parameter(functionDef.Parameters[p]);
                childScope.Set(functionDef.Parameters[p], value);
                keyParts.Add(value.Display ?? string.Empty);
            }

            var key = string.Join("|", keyParts);
            if (!_expandedFunctionCalls.Add(key))
            {
                return;
            }

            if (source != "template")
            {
                _reachedFunctionNames.Add(functionDef.Name);
            }

            AnalyzeRange(functionDef.BodyStart, functionDef.BodyEnd, childScope, output, seen, source, depth + 1);
        }

        private bool IsNamedFunctionDeclaration(int functionIndex)
        {
            return TryParseFunctionName(functionIndex + 1, out _, out _);
        }

        private void AnalyzeAnonymousFunctions(
            int start,
            int end,
            SymbolScope scope,
            List<MLuaDialogue> output,
            HashSet<string> seen,
            string source,
            int depth)
        {
            for (var i = start; i < end; i++)
            {
                if (!IsKeyword(i, "function") || IsNamedFunctionDeclaration(i))
                {
                    continue;
                }

                if (!IsSymbol(i + 1, "("))
                {
                    continue;
                }

                var closeParen = FindMatching(i + 1, "(", ")");
                var blockEnd = FindBlockEnd(i);
                if (closeParen <= i || blockEnd <= closeParen || blockEnd > end)
                {
                    continue;
                }

                var childScope = new SymbolScope(scope);
                foreach (var parameter in ReadParameterNames(i + 1, closeParen))
                {
                    childScope.Set(parameter, LuaValue.Parameter(parameter));
                }

                AnalyzeRange(closeParen + 1, blockEnd, childScope, output, seen, source, depth + 1);
                i = blockEnd;
            }
        }

        private void HandleDialogueCall(string callName, List<TokenRange> args, SymbolScope scope, List<MLuaDialogue> output, HashSet<string> seen, string source)
        {
            if (!DialogueSignatures.TryGetValue(callName, out var signature))
            {
                return;
            }

            var speaker = signature.ConstSpeaker is not null
                ? LuaValue.String(signature.ConstSpeaker)
                : ResolveArgument(args, signature.SpeakerIndex, scope);
            var text = ResolveArgument(args, signature.TextIndex, scope);
            var audio = ResolveArgument(args, signature.AudioIndex, scope);

            if (audio.Value is null || !LooksLikeVoiceCue(audio.Value))
            {
                return;
            }

            if (speaker.IsUnresolved && TryInferSpeakerFromVoiceCue(audio.Value, out var inferredSpeaker))
            {
                speaker = LuaValue.String(inferredSpeaker);
            }

            AddDialogue(output, seen, callName, _tokens[args.Count > 0 ? args[0].Start : 0].Line, speaker, text, audio, source);
        }

        private void HandleSoundCue(string callName, List<TokenRange> args, SymbolScope scope, List<MLuaDialogue> output, HashSet<string> seen, string source)
        {
            if (args.Count == 0)
            {
                return;
            }

            var audio = ResolveValue(args[0].Start, args[0].End, scope);
            if (audio.Value is null || !LooksLikeVoiceCue(audio.Value))
            {
                return;
            }

            AddDialogue(output, seen, callName, _tokens[args[0].Start].Line, LuaValue.Unknown(), LuaValue.Unknown(), audio, source);
        }

        private void AddDialogue(
            List<MLuaDialogue> output,
            HashSet<string> seen,
            string method,
            int line,
            LuaValue speaker,
            LuaValue text,
            LuaValue audio,
            string source)
        {
            var key = $"{_file}|{line}|{method}|{speaker.Display}|{text.Display}|{audio.Display}";
            if (!seen.Add(key))
            {
                return;
            }

            output.Add(new MLuaDialogue(
                _file,
                line,
                method,
                speaker.Display,
                text.Display,
                audio.Display,
                source,
                speaker.IsUnresolved || text.IsUnresolved || audio.IsUnresolved));
        }

        private LuaValue ResolveArgument(List<TokenRange> args, int? index, SymbolScope scope)
        {
            if (index is null || index.Value < 0 || index.Value >= args.Count)
            {
                return LuaValue.Unknown();
            }

            return ResolveValue(args[index.Value].Start, args[index.Value].End, scope);
        }

        private void AssignSymbols(SymbolScope scope, List<string> names, List<TokenRange> values)
        {
            for (var i = 0; i < names.Count; i++)
            {
                var value = i < values.Count ? ResolveValue(values[i].Start, values[i].End, scope) : LuaValue.Unknown();
                scope.Set(names[i], value);
            }
        }

        private LuaValue ResolveValue(int start, int end, SymbolScope scope)
        {
            if (start >= end || start >= _tokens.Count)
            {
                return LuaValue.Unknown();
            }

            var first = _tokens[start];
            if (first.Kind == MLuaTokenKind.String)
            {
                return LuaValue.String(first.Value ?? first.Text);
            }

            if (first.Kind == MLuaTokenKind.Keyword && first.Text == "nil")
            {
                return LuaValue.Null();
            }

            if (end == start + 1 && first.Kind == MLuaTokenKind.Identifier)
            {
                return scope.TryGet(first.Text, out var value) ? value : LuaValue.Identifier(first.Text);
            }

            if (TryReadCall(start, end, out var callName, out var openParen, out var closeParen))
            {
                var args = SplitExpressionList(openParen + 1, closeParen);
                if (CharacterFactories.Contains(callName) && args.Count > 0)
                {
                    return ResolveValue(args[0].Start, args[0].End, scope);
                }

                if (callName is "Domain.characterName" && args.Count > 0)
                {
                    return ResolveValue(args[0].Start, args[0].End, scope);
                }
            }

            var stringParts = new List<string>();
            var sawConcat = false;
            for (var i = start; i < end; i++)
            {
                if (_tokens[i].Kind == MLuaTokenKind.String)
                {
                    stringParts.Add(_tokens[i].Value ?? _tokens[i].Text);
                }
                else if (_tokens[i].Kind == MLuaTokenKind.Symbol && _tokens[i].Text == "..")
                {
                    sawConcat = true;
                }
                else if (_tokens[i].Kind == MLuaTokenKind.Identifier && scope.TryGet(_tokens[i].Text, out var value) && value.Value is not null)
                {
                    stringParts.Add(value.Value);
                }
                else if (_tokens[i].Kind is MLuaTokenKind.Identifier or MLuaTokenKind.Number)
                {
                    stringParts.Add($"${_tokens[i].Text}");
                }
            }

            if (sawConcat && stringParts.Count > 0)
            {
                return LuaValue.Unknown(string.Concat(stringParts));
            }

            return LuaValue.Unknown(TextOf(start, end));
        }

        private string TextOf(int start, int end)
        {
            return string.Concat(_tokens.Skip(start).Take(Math.Max(0, end - start)).Select(x => x.Text));
        }

        private bool TryReadCall(int start, int end, out string callName, out int openParen, out int closeParen)
        {
            callName = string.Empty;
            openParen = -1;
            closeParen = -1;

            if (!IsCallablePath(start, out callName, out var afterName) || afterName >= end || !IsSymbol(afterName, "("))
            {
                return false;
            }

            openParen = afterName;
            closeParen = FindMatching(openParen, "(", ")");
            return closeParen > openParen && closeParen < end;
        }

        private bool IsIdentifierPath(int start, out string path, out int next)
        {
            path = string.Empty;
            next = start;
            if (start >= _tokens.Count || _tokens[start].Kind != MLuaTokenKind.Identifier)
            {
                return false;
            }

            var parts = new List<string> { _tokens[start].Text };
            next = start + 1;
            while (next + 1 < _tokens.Count && IsSymbol(next, ".") && _tokens[next + 1].Kind == MLuaTokenKind.Identifier)
            {
                parts.Add(_tokens[next + 1].Text);
                next += 2;
            }

            path = string.Join(".", parts);
            return true;
        }

        private bool IsCallablePath(int start, out string path, out int next)
        {
            path = string.Empty;
            next = start;
            if (!IsIdentifierPath(start, out path, out next))
            {
                return false;
            }

            if (next + 1 < _tokens.Count && IsSymbol(next, ":") && _tokens[next + 1].Kind == MLuaTokenKind.Identifier)
            {
                path = $"{path}.{_tokens[next + 1].Text}";
                next += 2;
            }

            return true;
        }

        private bool TryParseFunctionName(int start, out string? name, out int openParen)
        {
            name = null;
            openParen = -1;
            if (!IsIdentifierPath(start, out var path, out var next))
            {
                return false;
            }

            name = path;
            if (next + 1 < _tokens.Count && IsSymbol(next, ":") && _tokens[next + 1].Kind == MLuaTokenKind.Identifier)
            {
                name = $"{name}.{_tokens[next + 1].Text}";
                next += 2;
            }

            openParen = next;
            return next < _tokens.Count && IsSymbol(next, "(");
        }

        private bool TryReadNameList(int start, out List<string> names, out int equalsIndex)
        {
            names = new List<string>();
            equalsIndex = -1;
            for (var i = start; i < _tokens.Count; i++)
            {
                if (_tokens[i].Kind == MLuaTokenKind.Identifier)
                {
                    names.Add(_tokens[i].Text);
                    continue;
                }

                if (IsSymbol(i, ","))
                {
                    continue;
                }

                if (IsSymbol(i, "="))
                {
                    equalsIndex = i;
                    return names.Count > 0;
                }

                return false;
            }

            return false;
        }

        private List<string> ReadParameterNames(int openParen, int closeParen)
        {
            var names = new List<string>();
            for (var i = openParen + 1; i < closeParen; i++)
            {
                if (_tokens[i].Kind == MLuaTokenKind.Identifier)
                {
                    names.Add(_tokens[i].Text);
                }
            }

            return names;
        }

        private List<TokenRange> SplitExpressionList(int start, int end)
        {
            var result = new List<TokenRange>();
            var depth = 0;
            var current = start;
            for (var i = start; i < end; i++)
            {
                if (depth == 0 && IsKeyword(i, "function"))
                {
                    var blockEnd = FindBlockEnd(i);
                    if (blockEnd > i && blockEnd < end)
                    {
                        i = blockEnd;
                        continue;
                    }
                }

                if (IsOpen(_tokens[i].Text))
                {
                    depth++;
                }
                else if (IsClose(_tokens[i].Text))
                {
                    depth--;
                }
                else if (depth == 0 && IsSymbol(i, ","))
                {
                    result.Add(new TokenRange(current, i));
                    current = i + 1;
                }
            }

            if (current < end)
            {
                result.Add(new TokenRange(current, end));
            }

            return result;
        }

        private int FindStatementEnd(int start, int maxEnd)
        {
            var depth = 0;
            for (var i = start; i < maxEnd; i++)
            {
                if (depth == 0 && IsKeyword(i, "function"))
                {
                    var blockEnd = FindBlockEnd(i);
                    if (blockEnd > i)
                    {
                        i = blockEnd;
                        continue;
                    }
                }

                if (_tokens[i].Kind == MLuaTokenKind.Keyword && depth == 0 && IsStatementBoundary(_tokens[i].Text))
                {
                    return i;
                }

                if (IsOpen(_tokens[i].Text))
                {
                    depth++;
                }
                else if (IsClose(_tokens[i].Text))
                {
                    depth--;
                }

                if (depth == 0 && i > start && _tokens[i].Line != _tokens[i - 1].Line)
                {
                    return i;
                }
            }

            return maxEnd;
        }

        private int FindFunctionExpressionEnd(List<TokenRange> ranges, int fallbackEnd)
        {
            var result = fallbackEnd;
            foreach (var range in ranges)
            {
                if (range.Start < range.End && IsKeyword(range.Start, "function"))
                {
                    var blockEnd = FindBlockEnd(range.Start);
                    if (blockEnd >= range.Start)
                    {
                        result = Math.Max(result, blockEnd + 1);
                    }
                }
            }

            return result;
        }

        private int FindMatching(int openIndex, string open, string close)
        {
            var depth = 0;
            for (var i = openIndex; i < _tokens.Count; i++)
            {
                if (_tokens[i].Text == open)
                {
                    depth++;
                }
                else if (_tokens[i].Text == close)
                {
                    depth--;
                    if (depth == 0)
                    {
                        return i;
                    }
                }
            }

            return -1;
        }

        private int FindBlockEnd(int start)
        {
            var stack = new Stack<BlockFrame>();
            for (var i = start; i < _tokens.Count; i++)
            {
                if (_tokens[i].Kind != MLuaTokenKind.Keyword)
                {
                    continue;
                }

                var keyword = _tokens[i].Text;
                if (keyword is "function" or "if")
                {
                    stack.Push(new BlockFrame(keyword, false));
                    continue;
                }

                if (keyword is "while" or "for")
                {
                    stack.Push(new BlockFrame(keyword, true));
                    continue;
                }

                if (keyword is "repeat")
                {
                    stack.Push(new BlockFrame(keyword, false));
                    continue;
                }

                if (keyword is "do")
                {
                    if (stack.TryPeek(out var top) && top.ExpectsDo && top.Kind is "while" or "for")
                    {
                        stack.Pop();
                        stack.Push(top with { ExpectsDo = false });
                    }
                    else
                    {
                        stack.Push(new BlockFrame(keyword, false));
                    }

                    continue;
                }

                if (keyword is "then")
                {
                    continue;
                }

                if (keyword is "until")
                {
                    if (stack.TryPeek(out var top) && top.Kind == "repeat")
                    {
                        stack.Pop();
                        if (stack.Count == 0)
                        {
                            return i;
                        }
                    }

                    continue;
                }

                if (keyword is "end")
                {
                    if (stack.Count > 0)
                    {
                        stack.Pop();
                        if (stack.Count == 0)
                        {
                            return i;
                        }
                    }

                    continue;
                }
            }

            return _tokens.Count - 1;
        }

        private bool IsKeyword(int index, string text)
        {
            return index >= 0 && index < _tokens.Count && _tokens[index].Kind == MLuaTokenKind.Keyword && _tokens[index].Text == text;
        }

        private bool IsSymbol(int index, string text)
        {
            return index >= 0 && index < _tokens.Count && _tokens[index].Kind == MLuaTokenKind.Symbol && _tokens[index].Text == text;
        }

        private static bool IsOpen(string text) => text is "(" or "{" or "[";

        private static bool IsClose(string text) => text is ")" or "}" or "]";

        private static bool IsStatementBoundary(string text) => text is "local" or "function" or "if" or "elseif" or "else" or "end" or "for" or "while" or "repeat" or "return";

        private static bool IsVoiceCueCall(string callName) => callName is "Sound.play" or "Sound.playEx" or "Sound.playEx2";

        private static bool LooksLikeVoiceCue(string value)
        {
            return value.StartsWith("VC_", StringComparison.Ordinal) || value.StartsWith("VP_", StringComparison.Ordinal);
        }

        private static bool TryInferSpeakerFromVoiceCue(string audio, out string speaker)
        {
            speaker = string.Empty;
            if (!LooksLikeVoiceCue(audio))
            {
                return false;
            }

            var parts = audio.Split('_', StringSplitOptions.RemoveEmptyEntries);
            for (var i = parts.Length - 1; i >= 0; i--)
            {
                var part = parts[i];
                if (part.Length == 0 ||
                    part.All(char.IsDigit) ||
                    (part.Length > 1 && part[0] is 'v' or 'V' && part.Skip(1).All(char.IsDigit)))
                {
                    continue;
                }

                if (part.Any(char.IsLetter))
                {
                    speaker = part;
                    return true;
                }
            }

            return false;
        }
    }

    private sealed record DialogueSignature(int? SpeakerIndex = null, int? TextIndex = null, int? AudioIndex = null, string? ConstSpeaker = null);

    private sealed record FunctionDef(string Name, List<string> Parameters, int BodyStart, int BodyEnd);

    private sealed record BlockFrame(string Kind, bool ExpectsDo);

    private readonly record struct TokenRange(int Start, int End);

    private sealed class SymbolScope
    {
        private readonly SymbolScope? _parent;
        private readonly Dictionary<string, LuaValue> _values = new(StringComparer.Ordinal);

        public SymbolScope(SymbolScope? parent)
        {
            _parent = parent;
        }

        public void Set(string name, LuaValue value)
        {
            _values[name] = value;
        }

        public bool TryGet(string name, out LuaValue value)
        {
            if (_values.TryGetValue(name, out var localValue))
            {
                value = localValue;
                return true;
            }

            if (_parent is not null)
            {
                return _parent.TryGet(name, out value);
            }

            value = LuaValue.Unknown();
            return false;
        }
    }

    private sealed record LuaValue(string? Value, string? Display, bool IsUnresolved)
    {
        public static LuaValue String(string value) => new(value, value, false);

        public static LuaValue Null() => new(null, null, false);

        public static LuaValue Identifier(string name) => new(null, $"${name}", true);

        public static LuaValue Parameter(string name) => new(null, $"${name}", true);

        public static LuaValue Unknown(string? display = null) => new(null, display, true);
    }
}