using System.Collections.Frozen;
using System.Text;
using System.Text.RegularExpressions;

namespace UE4SS.Generator;

internal sealed partial class NameScope(params IEnumerable<string> reserved)
{
    private static readonly FrozenSet<string> Keywords = FrozenSet.ToFrozenSet(
    [
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const", "continue", "decimal", "default",
        "delegate", "do", "double", "else", "enum", "event", "explicit", "extern", "false", "finally", "fixed", "float", "for", "foreach", "goto",
        "if", "implicit", "in", "int", "interface", "internal", "is", "lock", "long", "namespace", "new", "null", "object", "operator", "out",
        "override", "params", "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed", "short", "sizeof", "stackalloc",
        "static", "string", "struct", "switch", "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort",
        "using", "virtual", "void", "volatile", "while"
    ]);

    private readonly HashSet<string> _names = [.. reserved];

    public string Add(string name)
    {
        var candidate = name;
        for (var number = 1; !_names.Add(candidate); number++)
        {
            candidate = number == 1 ? $"{name}_" : $"{name}_{number}";
        }

        return candidate;
    }

    public static string ToTypeName(string name)
    {
        var sanitized = Sanitize(name);
        return Keywords.Contains(sanitized) ? sanitized + "_" : sanitized;
    }

    public static string ToMemberName(string name)
    {
        var cleaned = BlueprintSuffix().Replace(name, "");
        if (cleaned.Length > 1 && cleaned[0] == 'b' && char.IsUpper(cleaned[1]))
        {
            cleaned = cleaned[1..];
        }

        var sanitized = Sanitize(cleaned);
        return char.IsLower(sanitized[0]) ? char.ToUpperInvariant(sanitized[0]) + sanitized[1..] : sanitized;
    }

    public static string ToParameterName(string name)
    {
        var member = ToMemberName(name).TrimStart('_');
        if (member.Length == 0 || char.IsDigit(member[0]))
        {
            member = "value" + member;
        }

        var upperCount = member.TakeWhile(char.IsUpper).Count();
        var prefixLength = upperCount <= 1 || upperCount == member.Length ? upperCount : upperCount - 1;
        var parameter = member[..prefixLength].ToLowerInvariant() + member[prefixLength..];
        return Keywords.Contains(parameter) ? "@" + parameter : parameter;
    }

    private static string Sanitize(string name)
    {
        var builder = new StringBuilder(name.Length);
        foreach (var character in name)
        {
            builder.Append(char.IsLetterOrDigit(character) || character == '_' ? character : '_');
        }

        if (builder.Length == 0 || char.IsDigit(builder[0]))
        {
            builder.Insert(0, '_');
        }

        return builder.ToString();
    }

    [GeneratedRegex("_[0-9]+_[0-9A-F]{32}$")]
    private static partial Regex BlueprintSuffix();
}
