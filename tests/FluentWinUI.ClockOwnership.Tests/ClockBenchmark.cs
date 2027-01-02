using System.Diagnostics;
using FluentWinUI.TextPresets;

internal static class ClockBenchmark
{
    // Measures only the clock's managed update path (not text drawing, XAML, UI fps, or process RAM).
    public static int Run()
    {
        Console.WriteLine($"runner_mvid={typeof(ClockBenchmark).Module.ModuleVersionId} text_mvid={typeof(TextPresetStage).Module.ModuleVersionId}");
        foreach(int n in new[]{32,256,1024})
        {
            using var stage=new TextPresetStage();
            for(int i=0;i<n;i++)stage.Text("Marca "+i,TextMotion.Wave,60000,id:"label"+i);
            var delta=TimeSpan.FromTicks(100); const int rounds=21,batch=300;
            for(int i=0;i<1000;i++)stage.Advance(delta);
            double[] times=new double[rounds];long bytes=GC.GetAllocatedBytesForCurrentThread();
            for(int r=0;r<rounds;r++){
                long start=Stopwatch.GetTimestamp();
                for(int i=0;i<batch;i++)stage.Advance(delta);
                times[r]=Stopwatch.GetElapsedTime(start).TotalNanoseconds/batch;
            }
            bytes=GC.GetAllocatedBytesForCurrentThread()-bytes;
            Array.Sort(times);
            Console.WriteLine($"labels={n} tick_ns_p50={times[rounds/2]:F2} tick_ns_p95={times[19]:F2} bytes_per_tick={bytes/(double)(rounds*batch):F3} active={stage.IsActive}");
        }
        return 0;
    }
}
