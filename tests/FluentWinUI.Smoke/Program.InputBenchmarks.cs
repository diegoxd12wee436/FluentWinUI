using System.Diagnostics;
using System.Security.Cryptography;
using FluentWinUI.Core;

namespace FluentWinUI.Smoke;

internal static partial class Program
{
    private static RenderScene InputTable(Action<ElementPointerEvent>? events = null, Action<string>? gesture = null)
    {
        var scene = new RenderScene();
        var table = FluentElement.Panel("table").VStack(0);
        for (int y = 0; y < 40; y++)
        {
            var row = FluentElement.Panel($"row{y}").Size(800, 16).HStack(0);
            for (int x = 0; x < 50; x++)
            {
                int i = y * 50 + x;
                var cell = FluentElement.Button($"b{i}").Size(16, 16).TabIndex(i);
                if (i == 201)
                {
                    cell.OnDrag(_ => gesture?.Invoke("move"), _ => gesture?.Invoke("end"), () => gesture?.Invoke("cancel"))
                        .OnSwipe(SwipeDirection.Right, () => gesture?.Invoke("swipe"));
                    if (events != null) cell.OnPointer(events);
                }
                row.Child(cell);
            }
            table.Child(row);
        }
        table.Apply(scene);
        scene.Arrange(848, 688);
        return scene;
    }

    private static void BenchmarkInput()
    {
        var scene = InputTable();
        var first = FindBox(scene, "b201").Node;
        var last = FindBox(scene, "b1700").Node;
        scene.FocusNode(first);
        Run("tab", _ => scene.MoveFocus(false));
        scene.FocusNode(last);
        Run("reverse", _ => scene.MoveFocus(true));
        scene.FocusNode(first);
        Run("arrows", i => scene.MoveFocus(Direction(i)));
        Run("pointer", i => PointAt(scene, i * 37 % 2000));
        Run("drag", i =>
        {
            scene.PressPointer(48, 96);
            scene.MovePointer(90, 96);
            if (i % 2 == 0) scene.CancelPointer();
            else scene.ReleasePointer(90, 96);
        });
        scene.CancelPointer();
        Run("layout", i => scene.Arrange(848 + i % 2, 688), steps: 128);
        Run("rebuild", i =>
        {
            scene.ClearFocus();
            scene.MoveFocus(false);
            PointAt(scene, i * 37 % 2000);
            scene.LeavePointer();
        }, steps: 128, before: i => scene.Arrange(848 + i % 2, 688));
        Console.WriteLine($"M6 trace={InputTrace()}");

        static void Run(string name, Action<int> step, int steps = 1024, Action<int>? before = null)
        {
            long[] ticks = new long[steps];
            before?.Invoke(0);
            long initial = GC.GetAllocatedBytesForCurrentThread();
            long start = Stopwatch.GetTimestamp();
            step(0);
            double first = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
            long firstBytes = GC.GetAllocatedBytesForCurrentThread() - initial;
            for (int i = 1; i < 128; i++)
            {
                before?.Invoke(i);
                step(i);
            }
            long bytes = 0;
            for (int i = 0; i < steps; i++)
            {
                before?.Invoke(i);
                initial = GC.GetAllocatedBytesForCurrentThread();
                start = Stopwatch.GetTimestamp();
                step(i);
                ticks[i] = Stopwatch.GetTimestamp() - start;
                bytes += GC.GetAllocatedBytesForCurrentThread() - initial;
            }
            Array.Sort(ticks);
            double us = 1_000_000d / Stopwatch.Frequency;
            Console.WriteLine(FormattableString.Invariant(
                $"{name} first={first:F2} firstBytes={firstBytes} mean={ticks.Average()*us:F3} p95={ticks[(int)Math.Ceiling(.95*steps)-1]*us:F3} bytes={(double)bytes/steps:F2}"));
        }
    }

    private static FluentKey Direction(int i) => (i / 16 % 4) switch
    {
        0 => FluentKey.Right, 1 => FluentKey.Down, 2 => FluentKey.Left, _ => FluentKey.Up
    };

    private static void PointAt(RenderScene scene, int i) =>
        scene.MovePointer(32 + i % 50 * 16, 32 + i / 50 * 16);

    private static string InputTrace(bool rebuild = false)
    {
        using var stream = new MemoryStream();
        using var output = new BinaryWriter(stream);
        var scene = InputTable(e => output.Write($"{e.Kind}/{e.IsOver}"), output.Write);
        scene.FocusNode(FindBox(scene, "b201").Node);
        for (int i = 0; i < 512; i++)
        {
            if (rebuild) scene.Arrange(848, 688);
            bool moved = i < 256 ? scene.MoveFocus(i >= 128) : scene.MoveFocus(Direction(i));
            Require(moved, "Navigation stays inside the grid.");
            output.Write(scene.Focused!.Id);
            int cell = i * 37 % 2000;
            PointAt(scene, cell);
            Require(scene.Hovered?.Id == $"b{cell}", "Pointer reaches the expected cell.");
            output.Write(scene.Hovered!.Id);
        }
        for (int i = 0; i < 8; i++)
        {
            scene.PressPointer(48, 96);
            scene.MovePointer(90, 96);
            if (i % 2 == 0) scene.CancelPointer();
            else scene.ReleasePointer(90, 96);
        }
        output.Flush();
        return Convert.ToHexString(SHA256.HashData(stream.ToArray()));
    }
}
