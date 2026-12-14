namespace UE4SS.Hooks;

[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class HookAttribute(string functionPath, HookPhase phase = HookPhase.Before) : Attribute
{
    public string FunctionPath { get; } = functionPath;

    public HookPhase Phase { get; } = phase;
}
