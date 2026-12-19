namespace UE4SS.Objects;

public interface IObjectWatcher
{
    IDisposable OnCreated(string classPath, Action<UObject> handler);

    IDisposable OnCreated<T>(Action<T> handler) where T : UObject, IUnrealObject<T> =>
        OnCreated(T.ClassPath, instance => handler(instance.As<T>()));
}
