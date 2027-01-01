using FluentWinUI.Hosting;
using System.Diagnostics;

int assertions = 0;
void Check(bool test, string name)
{
    assertions++;
    if (!test) throw new InvalidOperationException(name);
}
const long Ticks = TimeSpan.TicksPerSecond;
long FrameAt(long i, int numerator, int denominator) =>
    (long)((Int128)i * Ticks * denominator / numerator);

foreach (var (num, den) in new[] { (30, 1), (60, 1), (120, 1), (144, 1), (240, 1),
    (60000,1001), (120000,1001), (144000,1001), (240000,1001), (24,1), (48,1), (75,1), (165,1) })
{
    var fast = new FramePacer();
    var saver = new FramePacer();
    int opportunities = 0, admitted = 0, latest = -1;
    for (long i = 0; FrameAt(i,num,den) < Ticks * 30; i++)
    {
        long tick = FrameAt(i,num,den);
        Check(fast.ShouldRender(tick,false,true), "Performance lost compositor opportunity.");
        Check(!fast.ShouldRender(tick,false,true), "Performance duplicated timestamp.");
        if (saver.ShouldRender(tick,true,true))
        {
            Check(latest < i,"Battery duplicated timestamp.");
            latest = (int)i; admitted++;
            if (den == 1 && num % 30 == 0)
                Check(i % (num / 30) == 0, "Uneven cadence on integral refresh multiple.");
        }
        Check(!saver.ShouldRender(tick,true,true), "Battery duplicated timestamp.");
        opportunities++;
    }
    int expected = Math.Min(opportunities, 900);
    Check(Math.Abs(admitted - expected) <= 1, $"Battery phase drift at {num}/{den}: {admitted} != {expected}.");
    Console.WriteLine($"Refresh {num}/{den} Hz: Performance {opportunities}/{opportunities}; BatterySaver {admitted}/{opportunities} on 30 s timeline.");
}

var move = new FramePacer();
long at = 0; long total = 0; int kept = 0;
foreach (var (num, den) in new[] { (60,1), (240,1), (120000,1001), (144,1), (48,1), (120,1), (240,1), (60,1) })
{
    for (long i = 1; FrameAt(i,num,den) < Ticks * 5; i++)
    {
        long tick = at + FrameAt(i,num,den);
        total++;
        if (move.ShouldRender(tick,true,true)) kept++;
        Check(!move.ShouldRender(tick,true,true),"Moved monitor repeated opportunity.");
    }
    at += Ticks * 5;
}
Check(Math.Abs(kept - 1200) <= 2, $"Monitor move phase: {kept} admitted of {total}.");
// VRR-style changing gaps, pauses, mode and timestamp-domain changes.
var vrr = new FramePacer();
Check(!vrr.ShouldRender(-1,false,true),"Negative timestamp accepted.");
Check(vrr.ShouldRender(0,false,true),"Initial frame.");
Check(!vrr.ShouldRender(0,true,true),"Profile switch must not duplicate an opportunity.");
Check(vrr.ShouldRender(41666,true,true),"Profile switch should pick next available opportunity.");
Check(!vrr.ShouldRender(91666,true,true),"Still within same battery slot.");
Check(vrr.ShouldRender(41666+333333,true,true),"Battery slot precision.");
Check(vrr.ShouldRender(10*Ticks,true,true),"Resume after long gap.");
Check(!vrr.ShouldRender(10*Ticks+41666,true,true),"No catch-up burst.");
Check(vrr.ShouldRender(10*Ticks+41667,false,true),"Performance resumes immediately.");
Check(vrr.ShouldRender(10,false,true),"Backward clock epoch resets.");
Check(vrr.ShouldRender(0,false,false),"Fallback clock epoch.");
vrr.Reset(); Check(vrr.ShouldRender(0,false,false),"Resubscription after idle.");
vrr.Reset(); Check(vrr.ShouldRender(long.MaxValue-1,true,true),"Large clock.");
Check(!vrr.ShouldRender(long.MaxValue,true,true),"Large clock interval.");
vrr.Reset(); Check(vrr.ShouldRender(0,true,true),"Overflow start.");
Check(vrr.ShouldRender(long.MaxValue,true,true),"Overflow-safe new slot.");

Check((int)FluentRenderProfile.Auto==0 && (int)FluentRenderProfile.Performance==1 &&
    (int)FluentRenderProfile.BatterySaver==2,"Existing enum numeric ABI changed.");

foreach (bool blur in new[] { false, true })
foreach (bool hardwareCard in new[] { false, true })
{
    Check(RenderBackendPolicy.UseGpu(FluentRenderBackend.Auto,blur,hardwareCard) == (blur || hardwareCard), "Auto policy.");
    Check(RenderBackendPolicy.UseGpu(FluentRenderBackend.Gpu,blur,hardwareCard),"Explicit GPU ignored.");
    Check(!RenderBackendPolicy.UseGpu(FluentRenderBackend.Raster,blur,hardwareCard),"Explicit Raster ignored.");
}

var perf = new FramePacer();
void Loop(int n)
{
    perf.Reset();
    for(int i=0;i<n;i++) perf.ShouldRender(FrameAt(i,240,1),true,true);
}
Loop(100_000);
long before=GC.GetAllocatedBytesForCurrentThread();
var start=Stopwatch.GetTimestamp();
Loop(500_000);
double ms=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
long bytes=GC.GetAllocatedBytesForCurrentThread()-before;
Check(bytes==0,"Pacer hot path allocated managed memory.");
Console.WriteLine($"PASS {assertions} assertions; 500,000 opportunities {ms:F2} ms / {bytes} B managed (pure scheduler only).");
