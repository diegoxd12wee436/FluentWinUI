using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

internal static class Program
{
    private const int Width = 480, Height = 400, RowHeight = 38, Steps = 720, Warm = 30;
    private const uint Style = 0x00CF0000, PaintMessage = 0x000F, CloseMessage = 0x0010, DestroyMessage = 2, QuitMessage = 0x0012;
    private static readonly WindowProc Procedure = WindowMessage;
    private static int _step, _paintedStep=-1, _paintCount, _dpi=96;
    private static Exception? _paintFailure;
    private static nint _window;
    private static FluentContent? _content;

    [STAThread]
    private static int Main(string[] args)
    {
        string report=Environment.GetEnvironmentVariable("FLUENT_WIN32_FLOOR_REPORT") ??
            Path.Combine(Path.GetTempPath(), $"FluentWinUI-win32-floor-{Environment.ProcessId}.json");
        try
        {
            Open();
            if(args.Contains("--fluent",StringComparer.Ordinal))_content=new FluentContent(_dpi);
            var rows=Measure();
            File.WriteAllText(report,JsonSerializer.Serialize(rows));
            return 0;
        }
        catch(Exception error)
        {
            File.WriteAllText(report,JsonSerializer.Serialize(new { error=error.ToString() }));
            return 1;
        }
        finally
        {
            _content?.Dispose();_content=null;
            if(_window!=0 && IsWindow(_window)) DestroyWindow(_window);
        }
    }

    private static void Open()
    {
        var instance=GetModuleHandle(null);
        const string name="FluentWinUI.Win32Floor.Tests";
        var wc=new WndClass
        {
            Size=(uint)Marshal.SizeOf<WndClass>(), Procedure=Marshal.GetFunctionPointerForDelegate(Procedure),
            Instance=instance, Cursor=LoadCursor(0,32512), ClassName=name
        };
        if(RegisterClassEx(ref wc)==0)throw new System.ComponentModel.Win32Exception();
        _window=CreateWindowEx(0,name,"FluentWinUI R10 Win32/GDI floor",Style,
            unchecked((int)0x80000000),unchecked((int)0x80000000),720,540,0,0,instance,0);
        if(_window==0)throw new System.ComponentModel.Win32Exception();
        _dpi=checked((int)GetDpiForWindow(_window));
        if(_dpi<=0)throw new InvalidOperationException("DPI unavailable.");
        var rect=new Rect(0,0,Scale(Width+48),Scale(Height+48));
        if(!AdjustWindowRectExForDpi(ref rect,Style,false,0,(uint)_dpi)||
           !SetWindowPos(_window,0,0,0,rect.Right-rect.Left,rect.Bottom-rect.Top,0x0002|0x0004|0x0010))
            throw new System.ComponentModel.Win32Exception();
        ShowWindow(_window,5);
        UpdateWindow(_window);
        long until=Stopwatch.GetTimestamp()+Stopwatch.Frequency/2;
        while(Stopwatch.GetTimestamp()<until) { Pump();Thread.Sleep(5); }
        CheckWindow();
    }

    private static object Measure()
    {
        using var process=Process.GetCurrentProcess();
        var latencies=new long[Steps];
        var refreshes=new ulong[Steps];
        var current=Timing();
        for(int step=1;step<=Warm;step++)current=Advance(step,current,out _);
        current=Advance(0,current,out _);
        ulong refreshStart=current.Refresh;
        long start=Stopwatch.GetTimestamp(), previous=start;
        process.Refresh();
        TimeSpan cpu=process.TotalProcessorTime;
        long initial=process.PrivateMemorySize64, peak=initial, working=process.WorkingSet64;
        long alloc=GC.GetAllocatedBytesForCurrentThread();
        int paints=_paintCount, duplicates=0, missed=0;
        for(int step=1;step<=Steps;step++)
        {
            var next=Advance(step,current,out int extra);
            duplicates+=extra;
            missed+=checked((int)(next.Refresh-current.Refresh-1));
            long now=Stopwatch.GetTimestamp();
            latencies[step-1]=now-previous;previous=now;
            refreshes[step-1]=next.Refresh;
            current=next;
            if(step%60==0)
            {
                CheckWindow();process.Refresh();
                peak=Math.Max(peak,process.PrivateMemorySize64);
                working=Math.Max(working,process.WorkingSet64);
            }
        }
        double elapsed=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        double cpuMs=(process.TotalProcessorTime-cpu).TotalMilliseconds;
        long bytes=GC.GetAllocatedBytesForCurrentThread()-alloc;
        var sorted=(long[])latencies.Clone();Array.Sort(sorted);
        double Ms(long x)=>1000d*x/Stopwatch.Frequency;
        return new
        {
            mode=_content is null?"win32-gdi-floor":"win32-fluent-cpu-proof",synthetic=_content is null,viewportWidth=Width,viewportHeight=Height,scale=_dpi/96d,
            pixelProof=_content?.VerifyPixels(),
            steps=Steps,offset=Steps*RowHeight,first=Steps,last=(Steps*RowHeight+Height-1)/RowHeight,
            validated=Steps,actualPaints=_paintCount-paints,uniqueDwmRefreshes=refreshes.Distinct().Count(),
            actualRefreshHz=current.RateRefresh.Denominator==0?0:
                current.RateRefresh.Numerator/(double)current.RateRefresh.Denominator,
            refreshClockHz=(current.Refresh-refreshStart)/(elapsed/1000d),
            opportunitiesPerSecond=Steps/(elapsed/1000d),missedRefreshes=missed,duplicateFlushes=duplicates,
            elapsedMs=elapsed,cpuMs,uiBytes=bytes,privateInitialBytes=initial,privatePeakBytes=peak,
            workingSetPeakBytes=working,p50Ms=Ms(sorted[359]),p95Ms=Ms(sorted[683]),p99Ms=Ms(sorted[712]),
            stepMs=latencies.Select(Ms).ToArray(),dwmRefresh=refreshes
        };
    }

    private static TimingInfo Advance(int step, TimingInfo previous,out int duplicates)
    {
        Pump();
        _step=step;
        if(!InvalidateRect(_window,0,false)||!UpdateWindow(_window)||_paintedStep!=step||!GdiFlush())
            throw new InvalidOperationException("A paint did not complete.");
        if(_paintFailure is not null)throw _paintFailure;
        duplicates=0;
        while(true)
        {
            int hr=DwmFlush();if(hr<0)Marshal.ThrowExceptionForHR(hr);
            var next=Timing();
            if(next.Refresh>previous.Refresh)return next;
            if(++duplicates>8)throw new InvalidOperationException("No new DWM refresh.");
        }
    }

    private static TimingInfo Timing()
    {
        // Windows SDK 10.0.26100 um/dwmapi.h; global refresh counters, not per-HWND presents; dwmapi.h uses pshpack1.h.
        var info=new TimingInfo { Size=(uint)Marshal.SizeOf<TimingInfo>() };
        int hr=DwmGetCompositionTimingInfo(0,ref info);
        if(hr<0)Marshal.ThrowExceptionForHR(hr);
        return info;
    }

    private static void Pump()
    {
        while(PeekMessage(out var msg,0,0,0,1))
        {
            if(msg.Message==QuitMessage)throw new OperationCanceledException("Window closed.");
            TranslateMessage(ref msg);DispatchMessage(ref msg);
        }
        if(!IsWindow(_window))throw new OperationCanceledException("Window closed.");
    }

    private static int Scale(int dip)=>(int)Math.Round(dip*_dpi/96d,MidpointRounding.AwayFromZero);
    private static void CheckWindow()
    {
        if(IsIconic(_window)||!IsWindowVisible(_window)||GetDpiForWindow(_window)!=_dpi||
            !GetClientRect(_window,out var rect)||rect.Right!=Scale(Width+48)||rect.Bottom!=Scale(Height+48))
            throw new InvalidOperationException("Viewport/DPI/visibility changed.");
    }

    private static nint WindowMessage(nint hwnd,uint message,nuint wparam,nint lparam)
    {
        switch(message)
        {
            case PaintMessage:
                nint dc=BeginPaint(hwnd,out var ps);
                try
                {
                    if(dc==0)throw new InvalidOperationException("BeginPaint failed.");
                    if(_content is not null)
                    {
                        _content.PaintTo(dc,_step);
                        _paintedStep=_step;_paintCount++;return 0;
                    }
                    nint brush=GetStockObject(18); // DC_BRUSH, not owned
                    Fill(dc,brush,new Rect(0,0,Scale(Width+48),Scale(Height+48)),0xF8F8F8);
                    int left=Scale(24),top=Scale(24),right=Scale(24+Width),bottom=Scale(24+Height);
                    if(IntersectClipRect(dc,left,top,right,bottom)==0)throw new InvalidOperationException("Clip failed.");
                    for(int i=0;i<=(Height-1)/RowHeight;i++)
                    {
                        int index=_step+i,y=Scale(24+i*RowHeight),end=Scale(24+(i+1)*RowHeight);
                        Fill(dc,brush,new Rect(left,y,right,end),index%2==0?0xFFFFFFu:0xF2F2F2u);
                        uint marker=(uint)((32+index%224)|((32+index/224)<<8)|(190<<16));
                        Fill(dc,brush,new Rect(Scale(36),Scale(24+i*RowHeight+11),
                            Scale(52),Scale(24+i*RowHeight+27)),marker);
                    }
                    _paintedStep=_step;_paintCount++;
                }
                catch(Exception err){_paintFailure=err;}
                finally{EndPaint(hwnd,ref ps);}
                return 0;
            case 0x0014: return 1; // WM_ERASEBKGND, paint covers the client
            case CloseMessage: DestroyWindow(hwnd);return 0;
            case DestroyMessage: PostQuitMessage(0);return 0;
            default: return DefWindowProc(hwnd,message,wparam,lparam);
        }
    }

    private static void Fill(nint dc,nint brush,Rect bounds,uint color)
    {
        SetDCBrushColor(dc,color);
        if(FillRect(dc,ref bounds,brush)==0)throw new InvalidOperationException("FillRect failed.");
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate nint WindowProc(nint hwnd,uint message,nuint wparam,nint lparam);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    private struct WndClass
    {
        public uint Size,Style;public nint Procedure;public int ClassExtra,WindowExtra;
        public nint Instance,Icon,Cursor,Background;
        [MarshalAs(UnmanagedType.LPWStr)] public string? MenuName;
        [MarshalAs(UnmanagedType.LPWStr)] public string ClassName;public nint SmallIcon;
    }
    [StructLayout(LayoutKind.Sequential)]
    private record struct Rect(int Left,int Top,int Right,int Bottom);
    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct PaintStruct
    {
        public nint Dc;public int Erase;public Rect Paint;public int Restore,IncUpdate;
        public fixed byte Reserved[32];
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct Msg
    {
        public nint Hwnd;public uint Message;public nuint WParam;public nint LParam;
        public uint Time;public int X,Y;public uint Private;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct Ratio { public uint Numerator,Denominator; }
    [StructLayout(LayoutKind.Sequential,Pack=1)]
    private struct TimingInfo
    {
        public uint Size;public Ratio RateRefresh;public ulong QpcRefreshPeriod;public Ratio RateCompose;
        public ulong QpcVBlank,Refresh;public uint DxRefresh;public ulong QpcCompose,Frame;
        public uint DxPresent;public ulong RefreshFrame,FrameSubmitted;public uint DxPresentSubmitted;
        public ulong FrameConfirmed;public uint DxPresentConfirmed;public ulong RefreshConfirmed;
        public uint DxRefreshConfirmed;public ulong FramesLate;public uint FramesOutstanding;
        public ulong FrameDisplayed,QpcFrameDisplayed,RefreshFrameDisplayed,FrameComplete,QpcFrameComplete,
            FramePending,QpcFramePending,FramesDisplayed,FramesComplete,FramesPending,FramesAvailable,
            FramesDropped,FramesMissed,RefreshNextDisplayed,RefreshNextPresented,RefreshesDisplayed,
            RefreshesPresented,RefreshStarted,PixelsReceived,PixelsDrawn,BuffersEmpty;
    }

    [DllImport("kernel32.dll",EntryPoint="GetModuleHandleW",CharSet=CharSet.Unicode)] private static extern nint GetModuleHandle(string? name);
    [DllImport("user32.dll",EntryPoint="RegisterClassExW",CharSet=CharSet.Unicode,SetLastError=true)] private static extern ushort RegisterClassEx(ref WndClass wc);
    [DllImport("user32.dll",EntryPoint="CreateWindowExW",CharSet=CharSet.Unicode,SetLastError=true)] private static extern nint CreateWindowEx(uint ex,string cls,string title,uint style,int x,int y,int w,int h,nint parent,nint menu,nint instance,nint param);
    [DllImport("user32.dll",EntryPoint="DefWindowProcW")] private static extern nint DefWindowProc(nint hwnd,uint message,nuint wparam,nint lparam);
    [DllImport("user32.dll",EntryPoint="LoadCursorW")] private static extern nint LoadCursor(nint instance,nint name);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(nint hwnd);
    [DllImport("user32.dll",SetLastError=true)] private static extern bool AdjustWindowRectExForDpi(ref Rect rect,uint style,bool menu,uint ex,uint dpi);
    [DllImport("user32.dll",SetLastError=true)] private static extern bool SetWindowPos(nint hwnd,nint after,int x,int y,int w,int h,uint flags);
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint hwnd,int command);
    [DllImport("user32.dll")] private static extern bool UpdateWindow(nint hwnd);
    [DllImport("user32.dll")] private static extern bool InvalidateRect(nint hwnd,nint rect,bool erase);
    [DllImport("user32.dll")] private static extern bool GetClientRect(nint hwnd,out Rect rect);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint hwnd);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll")] private static extern bool IsWindow(nint hwnd);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(nint hwnd);
    [DllImport("user32.dll")] private static extern void PostQuitMessage(int exitCode);
    [DllImport("user32.dll",EntryPoint="PeekMessageW")] private static extern bool PeekMessage(out Msg msg,nint hwnd,uint min,uint max,uint remove);
    [DllImport("user32.dll")] private static extern bool TranslateMessage(ref Msg msg);
    [DllImport("user32.dll",EntryPoint="DispatchMessageW")] private static extern nint DispatchMessage(ref Msg msg);
    [DllImport("user32.dll")] private static extern nint BeginPaint(nint hwnd,out PaintStruct ps);
    [DllImport("user32.dll")] private static extern bool EndPaint(nint hwnd,ref PaintStruct ps);
    [DllImport("user32.dll")] private static extern int FillRect(nint dc,ref Rect rect,nint brush);
    [DllImport("gdi32.dll")] private static extern nint GetStockObject(int objectType);
    [DllImport("gdi32.dll")] private static extern uint SetDCBrushColor(nint dc,uint color);
    [DllImport("gdi32.dll")] private static extern int IntersectClipRect(nint dc,int left,int top,int right,int bottom);
    [DllImport("gdi32.dll")] private static extern bool GdiFlush();
    [DllImport("dwmapi.dll")] private static extern int DwmFlush();
    [DllImport("dwmapi.dll")] private static extern int DwmGetCompositionTimingInfo(nint hwnd,ref TimingInfo info);
}
