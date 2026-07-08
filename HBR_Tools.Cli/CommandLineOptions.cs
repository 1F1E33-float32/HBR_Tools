namespace HBR_Tools.Cli;

public sealed class CommandLineOptions
{
    private readonly Dictionary<string, string> _values;

    private CommandLineOptions(Dictionary<string, string> values, IReadOnlyList<string> arguments, bool showHelp)
    {
        _values = values;
        Arguments = arguments;
        ShowHelp = showHelp;
    }

    public IReadOnlyList<string> Arguments { get; }

    public IReadOnlyDictionary<string, string> Values => _values;

    public bool ShowHelp { get; }

    public static CommandLineOptions Parse(string[] args)
    {
        Dictionary<string, string> values = new(StringComparer.OrdinalIgnoreCase);
        List<string> arguments = new();
        bool showHelp = false;

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            if (arg is "-h" or "--help")
            {
                showHelp = true;
                continue;
            }

            if (!arg.StartsWith("--", StringComparison.Ordinal))
            {
                arguments.Add(arg);
                continue;
            }

            string key;
            string value;
            int equalsIndex = arg.IndexOf('=', StringComparison.Ordinal);
            if (equalsIndex >= 0)
            {
                key = arg[2..equalsIndex];
                value = arg[(equalsIndex + 1)..];
            }
            else
            {
                key = arg[2..];
                if (i + 1 >= args.Length || args[i + 1].StartsWith("--", StringComparison.Ordinal))
                {
                    throw new ArgumentException($"Option '--{key}' requires a value.");
                }

                value = args[++i];
            }

            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("Option name cannot be empty.");
            }

            values[key] = value;
        }

        return new CommandLineOptions(values, arguments, showHelp);
    }

    public string? Get(string name)
    {
        return _values.TryGetValue(name, out string? value) ? value : null;
    }

    public string Get(string name, string fallback)
    {
        return Get(name) ?? fallback;
    }
}
