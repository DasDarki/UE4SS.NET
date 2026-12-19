namespace UE4SS.Objects;

public interface IUnrealStruct<TSelf> where TSelf : UnrealStruct, IUnrealStruct<TSelf>
{
    static abstract string StructPath { get; }

    static abstract TSelf Create(StructLocation location);
}
