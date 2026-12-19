using System.Text;

namespace UE4SS.Generator;

internal sealed class SourceBuilder
{
    private readonly StringBuilder _text = new();
    private int _depth;

    public void Line(string text = "")
    {
        if (text.Length > 0)
        {
            _text.Append(' ', _depth * 4).Append(text);
        }

        _text.Append('\n');
    }

    public void Block(string header, Action body)
    {
        Line(header);
        Line("{");
        _depth++;
        body();
        _depth--;
        Line("}");
    }

    public static string Literal(string text)
    {
        var builder = new StringBuilder("\"");
        foreach (var character in text)
        {
            builder.Append(character is '"' or '\\' ? $"\\{character}" : char.IsControl(character) ? $"\\u{(int)character:x4}" : character.ToString());
        }

        return builder.Append('"').ToString();
    }

    public override string ToString() => _text.ToString();
}
