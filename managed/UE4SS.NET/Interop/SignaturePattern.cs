using System.Globalization;

namespace UE4SS.Interop;

public sealed class SignaturePattern
{
    private const string Wildcard = "??";

    private readonly byte?[] _bytes;
    private readonly byte[] _anchor;
    private readonly int _anchorOffset;

    public SignaturePattern(string pattern)
    {
        _bytes = [.. pattern.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Parse)];
        (_anchorOffset, _anchor) = FindAnchor(_bytes);
        if (_anchor.Length == 0)
        {
            throw new ArgumentException("The pattern contains no fixed bytes.", nameof(pattern));
        }
    }

    public IReadOnlyList<int> FindAll(ReadOnlySpan<byte> code)
    {
        var matches = new List<int>();
        for (var position = _anchorOffset; position < code.Length; position++)
        {
            var next = code[position..].IndexOf(_anchor);
            if (next < 0)
            {
                break;
            }

            position += next;
            if (Matches(code[(position - _anchorOffset)..]))
            {
                matches.Add(position - _anchorOffset);
            }
        }

        return matches;
    }

    private bool Matches(ReadOnlySpan<byte> code)
    {
        if (code.Length < _bytes.Length)
        {
            return false;
        }

        for (var index = 0; index < _bytes.Length; index++)
        {
            if (_bytes[index] is { } expected && expected != code[index])
            {
                return false;
            }
        }

        return true;
    }

    private static byte? Parse(string text) =>
        text == Wildcard ? null : byte.Parse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    private static (int Offset, byte[] Bytes) FindAnchor(byte?[] bytes)
    {
        var best = (Offset: 0, Bytes: Array.Empty<byte>());
        for (var start = 0; start < bytes.Length; start++)
        {
            byte[] run = [.. bytes.Skip(start).TakeWhile(value => value.HasValue).Select(value => value!.Value)];
            if (run.Length > best.Bytes.Length)
            {
                best = (start, run);
            }
        }

        return best;
    }
}
