using System.Runtime.InteropServices;

namespace UE4SS.Interop;

public sealed unsafe class NativeMethodTable : IDisposable
{
    private const int TypeInformationSlots = 1;

    private readonly nint* _instance;
    private readonly nint* _original;
    private readonly nint* _memory;
    private readonly int _methodCount;
    private readonly List<Delegate> _replacements = [];
    private bool _isDisposed;

    public NativeMethodTable(nint instance, int methodCount)
    {
        ArgumentOutOfRangeException.ThrowIfZero(instance);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(methodCount);
        _instance = (nint*)instance;
        _original = (nint*)*_instance;
        _methodCount = methodCount;
        var slots = methodCount + TypeInformationSlots;
        _memory = (nint*)NativeMemory.Alloc((nuint)slots, (nuint)sizeof(nint));
        new Span<nint>(_original - TypeInformationSlots, slots).CopyTo(new Span<nint>(_memory, slots));
        *_instance = (nint)Methods;
    }

    private nint* Methods => _memory + TypeInformationSlots;

    public nint this[int index] => _original[Verify(index)];

    public void Replace<T>(int index, T method) where T : Delegate
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        _replacements.Add(method);
        Methods[Verify(index)] = Marshal.GetFunctionPointerForDelegate(method);
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        if (*_instance != (nint)Methods)
        {
            throw new InvalidOperationException("The method table was replaced again and cannot be restored.");
        }

        *_instance = (nint)_original;
        NativeMemory.Free(_memory);
        _replacements.Clear();
    }

    private int Verify(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _methodCount);
        return index;
    }
}
