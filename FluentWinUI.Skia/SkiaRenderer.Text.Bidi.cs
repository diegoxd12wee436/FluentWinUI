using System.Runtime.InteropServices;

namespace FluentWinUI.Skia;

public sealed partial class SkiaRenderer
{
    // Use the OS ICU (already part of Windows 10 1903+ and .NET on mainstream
    // Linux). This is an optional capability, not a new native file distributed
    // by the package. Windows imports are restricted to System32. If unavailable,
    // retain the existing homogeneous text path.
    private sealed class BidiEngine
    {
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate IntPtr Open();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate void Close(IntPtr bidi);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate void SetPara(IntPtr bidi,
            IntPtr utf16, int length, byte level, IntPtr levels, ref int error);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int CountRuns(IntPtr bidi, ref int error);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int VisualRun(IntPtr bidi, int visualIndex,
            out int start, out int length);

        private readonly Open _open;
        private readonly Close _close;
        private readonly SetPara _set;
        private readonly CountRuns _count;
        private readonly VisualRun _run;

        private BidiEngine(IntPtr library, string suffix)
        {
            _open=Export<Open>("ubidi_open"); _close=Export<Close>("ubidi_close");
            _set=Export<SetPara>("ubidi_setPara"); _count=Export<CountRuns>("ubidi_countRuns");
            _run=Export<VisualRun>("ubidi_getVisualRun");
            T Export<T>(string name) where T:Delegate => Marshal.GetDelegateForFunctionPointer<T>(
                NativeLibrary.GetExport(library,name+suffix));
        }

        private static readonly Lazy<BidiEngine?> Instance = new(Load);

        private static BidiEngine? Load()
        {
            if (OperatingSystem.IsWindows())
            {
                if (NativeLibrary.TryLoad("icu.dll", typeof(SkiaRenderer).Assembly, DllImportSearchPath.System32, out var p))
                    return Bind(p, "");
                return null;
            }
            if (OperatingSystem.IsMacOS())
            {
                if (NativeLibrary.TryLoad("/usr/lib/libicucore.A.dylib", out var p)) return Bind(p, "");
                return null;
            }
            if (!OperatingSystem.IsLinux()) return null;
            // ICU's standard Unix soname and symbol version are paired. Search
            // known major versions instead of requiring a development symlink.
            for (int v=100;v>=60;v--)
                if (NativeLibrary.TryLoad($"libicuuc.so.{v}",out var p))
                {
                    var engine=Bind(p,"_"+v);
                    if (engine is not null) return engine;
                }
            return null;

            static BidiEngine? Bind(IntPtr library,string suffix)
            {
                try { return new(library,suffix); }
                catch (EntryPointNotFoundException) { NativeLibrary.Free(library); return null; }
                // Keep the successful reference for the lifetime of the static
                // delegates; no unmanaged handle is acquired per warm frame.
            }
        }

        public static bool TryGetRuns(string source,ReadOnlySpan<char> text, out BidiRun[] runs)
        {
            runs=[];
            var engine=Instance.Value;
            if (engine is null || text.IsEmpty) return false;
            if(!source.AsSpan().Overlaps(text,out int offset)){source=text.ToString();offset=0;}
            var pin=GCHandle.Alloc(source, GCHandleType.Pinned);
            IntPtr bidi=IntPtr.Zero;
            try
            {
                bidi=engine._open(); if(bidi==IntPtr.Zero) return false;
                int error=0;
                engine._set(bidi,IntPtr.Add(pin.AddrOfPinnedObject(),offset*2),text.Length,0xfe,IntPtr.Zero,ref error);
                if(error>0) return false; // ICU warnings are negative; zero is success.
                int count=engine._count(bidi,ref error);
                if(error>0 || count<=0 || count>text.Length) return false;
                var result=new BidiRun[count];
                for(int i=0;i<count;i++)
                {
                    int dir=engine._run(bidi,i,out int start,out int length);
                    if(dir is not (0 or 1) || start<0 || length<=0 || start>text.Length-length) return false;
                    result[i]=new(start,length,dir==1);
                }
                runs=result;return true;
            }
            finally
            {
                if(bidi!=IntPtr.Zero)engine._close(bidi);
                pin.Free();
            }
        }
    }

    private readonly record struct BidiRun(int Start,int Length,bool Rtl);
}
