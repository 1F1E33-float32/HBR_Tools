namespace HBR_Tools.LuaParser.Models;

internal enum MLuaTokenKind
{
    Identifier,
    Keyword,
    String,
    Number,
    Symbol
}

internal sealed record MLuaToken(MLuaTokenKind Kind, string Text, int Line, string? Value = null);

internal static class MLuaTokenizer
{
    private static readonly HashSet<string> Keywords = new(StringComparer.Ordinal)
    {
        "and",
        "break",
        "do",
        "else",
        "elseif",
        "end",
        "false",
        "for",
        "function",
        "if",
        "in",
        "local",
        "nil",
        "not",
        "or",
        "repeat",
        "return",
        "then",
        "true",
        "until",
        "while"
    };

    public static List<MLuaToken> Tokenize(string text)
    {
        var tokens = new List<MLuaToken>();
        var i = 0;
        var line = 1;
        while (i < text.Length)
        {
            var ch = text[i];
            if (char.IsWhiteSpace(ch))
            {
                if (ch == '\n')
                {
                    line++;
                }

                i++;
                continue;
            }

            if (ch == '-' && i + 1 < text.Length && text[i + 1] == '-')
            {
                i += 2;
                if (i < text.Length && text[i] == '[' && TryReadLongBracket(text, i, out _, out var commentEnd, out var newLines))
                {
                    line += newLines;
                    i = commentEnd;
                    continue;
                }

                while (i < text.Length && text[i] != '\n')
                {
                    i++;
                }

                continue;
            }

            if (ch == '[' && TryReadLongBracket(text, i, out var value, out var end, out var stringNewLines))
            {
                tokens.Add(new MLuaToken(MLuaTokenKind.String, text[i..end], line, value));
                line += stringNewLines;
                i = end;
                continue;
            }

            if (ch is '\'' or '"')
            {
                var quote = ch;
                var startLine = line;
                var start = i++;
                var chars = new List<char>();
                while (i < text.Length)
                {
                    var c = text[i++];
                    if (c == '\n')
                    {
                        line++;
                    }

                    if (c == quote)
                    {
                        break;
                    }

                    if (c == '\\' && i < text.Length)
                    {
                        var escaped = text[i++];
                        chars.Add(escaped switch
                        {
                            'n' => '\n',
                            'r' => '\r',
                            't' => '\t',
                            _ => escaped
                        });
                    }
                    else
                    {
                        chars.Add(c);
                    }
                }

                tokens.Add(new MLuaToken(MLuaTokenKind.String, text[start..i], startLine, new string(chars.ToArray())));
                continue;
            }

            if (char.IsLetter(ch) || ch == '_')
            {
                var start = i++;
                while (i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] == '_'))
                {
                    i++;
                }

                var word = text[start..i];
                tokens.Add(new MLuaToken(Keywords.Contains(word) ? MLuaTokenKind.Keyword : MLuaTokenKind.Identifier, word, line));
                continue;
            }

            if (char.IsDigit(ch))
            {
                var start = i++;
                while (i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] is '.' or '_'))
                {
                    i++;
                }

                tokens.Add(new MLuaToken(MLuaTokenKind.Number, text[start..i], line));
                continue;
            }

            if (i + 1 < text.Length)
            {
                var two = text.Substring(i, 2);
                if (two is ".." or "==" or "~=" or "<=" or ">=")
                {
                    tokens.Add(new MLuaToken(MLuaTokenKind.Symbol, two, line));
                    i += 2;
                    continue;
                }
            }

            tokens.Add(new MLuaToken(MLuaTokenKind.Symbol, ch.ToString(), line));
            i++;
        }

        return tokens;
    }

    private static bool TryReadLongBracket(string text, int start, out string value, out int end, out int newLines)
    {
        value = string.Empty;
        end = start;
        newLines = 0;
        if (start >= text.Length || text[start] != '[')
        {
            return false;
        }

        var i = start + 1;
        while (i < text.Length && text[i] == '=')
        {
            i++;
        }

        if (i >= text.Length || text[i] != '[')
        {
            return false;
        }

        var equals = i - start - 1;
        var contentStart = i + 1;
        var close = "]" + new string('=', equals) + "]";
        var closeIndex = text.IndexOf(close, contentStart, StringComparison.Ordinal);
        if (closeIndex < 0)
        {
            return false;
        }

        value = text[contentStart..closeIndex];
        newLines = value.Count(c => c == '\n');
        end = closeIndex + close.Length;
        return true;
    }
}