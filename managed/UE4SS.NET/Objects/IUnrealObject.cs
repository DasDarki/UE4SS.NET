namespace UE4SS.Objects;

public interface IUnrealObject<TSelf> where TSelf : UObject, IUnrealObject<TSelf>
{
    static abstract string ClassPath { get; }

    static abstract TSelf Create(ObjectHandle handle);
}
