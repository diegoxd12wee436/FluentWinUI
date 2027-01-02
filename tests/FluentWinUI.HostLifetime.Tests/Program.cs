using System.Diagnostics;
using FluentWinUI.Core;
using FluentWinUI.Hosting;

int checks = 0;
void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
    checks++;
}

Exception? Worker(Action action)
{
    Exception? failure = null;
    var thread = new Thread(() =>
    {
        try { action(); }
        catch (Exception error) { failure = error; }
    });
    thread.Start();
    thread.Join();
    return failure;
}

RenderScene Mount(State<int> state, string id, Action observer)
{
    var scene = new RenderScene();
    scene.Mount(Fluent.Text(() => state.Value.ToString(), id: id));
    scene.Arrange(200, 100);
    scene.LayoutInvalidated += observer;
    return scene;
}

void Bench()
{
    var value = new State<int>(0);
    int notifications = 0;
    var scene = Mount(value, "bench", () => notifications++);
    for (int i = 0; i < 50_000; i++) value.Value = i + 1;
    for (int pair = 0; pair < 7; pair++)
    {
        int count = notifications;
        long before = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        for (int i = 0; i < 500_000; i++) value.Value = i + 1;
        double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        if (notifications - count != 500_000 || bytes != 0)
            throw new InvalidOperationException($"Unexpected notifications/allocations: {notifications - count}/{bytes}");
        Console.WriteLine($"State writes {pair}: {ms:F4}ms, {bytes}B, notifications={notifications - count}");
    }
    scene.Unmount();
}

if (args.SequenceEqual(new[] { "--bench" }))
{
    Bench();
    return;
}

// Portable host paint guard is the exact source used by WinUI, linked into
// this test. Nested vendor callbacks and an outer host frame both hold it.
var guard = new HostPaintDeferral();
Require(!guard.TryDefer(HostPaintWork.ResetTarget), "A normal backend change must be immediate.");
guard.Enter();
guard.Enter();
Require(guard.TryDefer(HostPaintWork.ResetTarget), "Changing backend during a nested paint must be deferred.");
Require(guard.TryDefer(HostPaintWork.Frame), "A request during paint must remember the next frame.");
Require(guard.TargetChangePending && !guard.TryBeginDrain(out _), "An active frame owns the target.");
guard.Exit();
Require(guard.Busy && !guard.TryBeginDrain(out _), "The vendor return cannot dispose the outer frame target.");
guard.Exit();
Require(!guard.Busy && guard.TargetChangePending && !guard.TryConsumeFrame(), "Target teardown must be drained before repaint.");
Require(guard.TryBeginDrain(out var reset) && reset == (HostPaintWork.ResetTarget | HostPaintWork.Frame), "Reset and next frame coalesced.");
Require(guard.Busy && !guard.TryBeginDrain(out _), "User callbacks cannot recursively drain cleanup.");
Require(guard.TryDefer(HostPaintWork.Frame), "A reset callback can request a subsequent repaint.");
guard.EndDrain();
Require(guard.TryConsumeFrame() && !guard.HasWork, "An ordinary repaint needs no separate cleanup dispatch.");

guard.Enter();
Require(guard.TryDefer(HostPaintWork.Frame) && guard.TryDefer(HostPaintWork.Unload), "Unload defers and cancels pending repaint.");
Require(guard.TryDefer(HostPaintWork.Load) && guard.TryDefer(HostPaintWork.ResetTarget), "A reload is ordered after one teardown.");
guard.Exit();
Require(guard.TryBeginDrain(out var reload) && reload ==
    (HostPaintWork.Unload | HostPaintWork.Load | HostPaintWork.ResetTarget), "Unload+reload coalesces and resets exactly once.");
Require(guard.TryDefer(HostPaintWork.Unload) && guard.TryDefer(HostPaintWork.Load) &&
    guard.TryDefer(HostPaintWork.Unload), "Reentrant unload supersedes a reload.");
guard.EndDrain();
Require(guard.TryBeginDrain(out var unload) && unload == HostPaintWork.Unload, "A stale load/frame does not survive latest unload.");
guard.EndDrain();
Require(!guard.HasWork && !guard.Busy, "Teardown ends without stale pending work.");

guard.Enter();
Require(guard.TryDefer(HostPaintWork.ReleaseHiddenResources), "Hiding during paint must not free live masks or shaders.");
guard.Exit();
Require(guard.TryBeginDrain(out var hidden) && hidden == HostPaintWork.ReleaseHiddenResources, "Hidden cleanup is deferred.");
guard.EndDrain();

// Hot path uses value fields only, no delegates or per-frame allocation.
for (int i = 0; i < 20_000; i++) { guard.Enter(); guard.Exit(); guard.TryConsumeFrame(); }
long guardBefore = GC.GetAllocatedBytesForCurrentThread();
for (int i = 0; i < 100_000; i++) { guard.Enter(); guard.Exit(); guard.TryConsumeFrame(); }
Require(GC.GetAllocatedBytesForCurrentThread() == guardBefore, "Normal lifetime transitions allocate no bytes.");

// Construction on a worker before mount is safe; the scene's subscription,
// not the construction thread, owns the state after arrangement.
State<int>? created = null;
Require(Worker(() => { created = new State<int>(0); created.Value = 1; }) is null, "A detached state can be constructed and set on a worker.");
var shared = created!;
int a = 0, b = 0;
var first = Mount(shared, "first", () => a++);
var second = Mount(shared, "second", () => b++);
shared.Value = 2;
Require(a == 1 && b == 1, "Two scenes may observe the same state on the same UI thread.");
Require(Worker(() => shared.Value = 3) is InvalidOperationException, "A worker update to an attached state must fail.");
Require(shared.Value == 2 && a == 1 && b == 1, "Rejected update leaves the value and observers unchanged.");
Require(Worker(() => shared.Value = 2) is InvalidOperationException, "Even an equal worker write is outside the attached contract.");

var fresh = new State<int>(10);
int freshCount = 0;
Exception? crossThread = Worker(() =>
{
    var other = new RenderScene();
    other.Mount(Fluent.VStack(Fluent.Text(() => fresh.Value.ToString(), id: "fresh"),
        Fluent.Text(() => shared.Value.ToString(), id: "shared")));
    try { other.Arrange(200, 100); }
    catch
    {
        // The first source may already have been claimed in the failed layout.
        // The next worker-owned update must not see any partial subscription.
        other.LayoutInvalidated += () => freshCount++;
        fresh.Value = 11;
        other.Unmount();
        throw;
    }
});
Require(crossThread is InvalidOperationException, "A second UI thread may not mount an attached state.");
Require(fresh.Value == 11 && freshCount == 0, "Failed cross-thread mount rolls back all new claims/subscriptions.");
fresh.Value = 12;
Require(fresh.Value == 12, "An unsuccessful mount does not retain ownership of an unbound state.");

first.Unmount();
Require(Worker(() => shared.Value = 3) is InvalidOperationException, "The other mounted scene still owns the state.");
shared.Value = 3;
Require(a == 1 && b == 2, "Unmount removes only that scene's observer.");

var reentrant = Mount(shared, "reentrant", () => { });
int reentered = 0;
reentrant.LayoutInvalidated += () =>
{
    reentered++;
    reentrant.Unmount();
};
shared.Value = 4;
Require(reentered == 1 && b == 3, "Notification may reentrantly detach its scene without skipping another observer.");
shared.Value = 5;
Require(reentered == 1 && b == 4, "Reentrant detach removes only the detached observer.");

second.SetActionsAttached(false);
Require(Worker(() => shared.Value = 6) is null, "The last detach permits handing a state to another thread.");
Require(shared.Value == 6 && b == 4, "Detached writes have no scene notification.");
Require(Worker(() =>
{
    var transferred = Mount(shared, "transferred", () => { });
    shared.Value = 7;
    transferred.Unmount();
}) is null, "After release a scene on a different UI thread may claim it.");
second.SetActionsAttached(true);
second.Arrange(200, 100);
shared.Value = 8;
Require(b == 5 && shared.Value == 8, "Reattaching restores binding ownership and notifications.");
second.Unmount();

Bench();
Console.WriteLine($"PASS {checks} host lifetime and State ownership assertions.");
