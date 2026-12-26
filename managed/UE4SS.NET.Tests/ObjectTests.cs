using UE4SS.Hooks;
using UE4SS.Objects;
using UE4SS.Runtime;
using Xunit;

namespace UE4SS.Tests;

public sealed class ObjectTests
{
    public ObjectTests() => FakeEngine.Reset();

    private static UObject Player => UObject.FromAddress(FakeEngine.Player)!;

    [Fact]
    public void ArrayIsALiveView()
    {
        var player = Player;
        player.Set("Scores", new[] { 1, 2, 3 });
        var scores = player.Get<UnrealArray<int>>("Scores");

        scores.Add(4);
        scores.Insert(0, 0);
        scores.RemoveAt(1);
        scores[1] = 20;

        Assert.Equal([0, 20, 3, 4], player.Get<int[]>("Scores"));
        Assert.Equal(4, scores.Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => scores[4]);
    }

    [Fact]
    public void ArrayRejectsTheWrongElementType()
    {
        Player.Set("Scores", new[] { 1 });

        Assert.Throws<InvalidCastException>(() => Player.Get<UnrealArray<float>>("Scores")[0]);
        Assert.Throws<InvalidCastException>(() => Player.Get<UnrealArray<string>>("Scores")[0]);
    }

    [Fact]
    public void ViewsOfDestroyedObjectsAreStale()
    {
        Player.Set("Scores", new[] { 1 });
        var scores = Player.Get<UnrealArray<int>>("Scores");
        var inventory = Player.Get<UnrealStruct>("Inventory");

        FakeEngine.DestroyPlayer();

        Assert.Throws<StaleObjectException>(() => scores[0]);
        Assert.Throws<StaleObjectException>(() => inventory.Get<int>("Coins"));
    }

    [Fact]
    public void StructIsALiveViewAndCopiesAreIndependent()
    {
        var inventory = Player.Get<Inventory>("Inventory");
        inventory.Coins = 5;
        var copy = inventory.CopyAs<Inventory>();
        inventory.Coins = 6;

        Assert.Equal(5, copy.Coins);
        Assert.Equal(6, Player.Get<UnrealStruct>("Inventory").Get<int>("Coins"));

        Player.Set("Inventory", copy);
        Assert.Equal(5, inventory.Coins);
    }

    [Fact]
    public void NewStructsCanBeCreated()
    {
        var inventory = UnrealStruct.New<Inventory>();
        inventory.Coins = 9;
        Player.Set("Inventory", inventory);

        Assert.Equal(9, Player.Get<Inventory>("Inventory").Coins);
        OwnedMemory.ReleasePending();
    }

    [Fact]
    public void ScopedMemoryIsInvalidAfterTheHook()
    {
        var scope = new CallbackScope();
        var location = new ValueLocation(scope, FakeEngine.Player);
        Assert.Equal(FakeEngine.Player, location.Address);

        scope.Dispose();

        Assert.Throws<InvalidOperationException>(() => location.Address);
    }

    [Fact]
    public void WatcherReportsNewObjectsUntilItIsDisposed()
    {
        var watcher = new ObjectWatcher(new Log("Test"));
        var created = new List<UObject>();
        var watch = watcher.OnCreated("/Script/Game.Player", created.Add);
        ObjectWatchDispatcher.ApplyPendingChanges();
        var token = Assert.Single(FakeEngine.Watches).Key;

        ObjectWatchDispatcher.Dispatch(token, FakeEngine.Player);
        watch.Dispose();
        ObjectWatchDispatcher.Dispatch(token, FakeEngine.Player);
        ObjectWatchDispatcher.ApplyPendingChanges();

        Assert.Equal(Player, Assert.Single(created));
        Assert.Empty(FakeEngine.Watches);
    }

    private sealed class Inventory(StructLocation location) : UnrealStruct(location), IUnrealStruct<Inventory>
    {
        static string IUnrealStruct<Inventory>.StructPath => "/Script/Game.Inventory";

        public int Coins
        {
            get => Get<int>("Coins");
            set => Set("Coins", value);
        }

        static Inventory IUnrealStruct<Inventory>.Create(StructLocation location) => new(location);
    }
}
