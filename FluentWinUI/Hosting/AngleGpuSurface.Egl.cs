using System.Runtime.InteropServices;

namespace FluentWinUI.Hosting;

internal sealed partial class AngleGpuSurface
{
    private static class Egl
    {
        private const string Library = "libEGL.dll";
        private const DllImportSearchPath SearchPaths = DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories;
        internal const int None = 0x3038;
        internal const int Extensions = 0x3055;
        internal const int PlatformAngle = 0x3202;
        internal const int PlatformType = 0x3203;
        internal const int D3D11 = 0x3208;
        internal const int LuidHigh = 0x34A0;
        internal const int LuidLow = 0x34A1;
        internal const int Device = 0x322C;
        internal const int DeviceD3D11 = 0x33A1;
        internal const int Width = 0x3057;
        internal const int Height = 0x3056;
        internal const int RedSize = 0x3024;
        internal const int GreenSize = 0x3023;
        internal const int BlueSize = 0x3022;
        internal const int AlphaSize = 0x3021;
        internal const int StencilSize = 0x3026;
        internal const int SurfaceType = 0x3033;
        internal const int WindowBit = 4;
        internal const int RenderableType = 0x3040;
        internal const int OpenGles2Bit = 4;
        internal const int ClientVersion = 0x3098;
        internal const int OpenGlesApi = 0x30A0;

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        internal delegate nint GetPlatformDisplay(int platform, nint nativeDisplay, int[] attributes);

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        internal delegate uint QueryAttribute(nint handle, int attribute, out nint value);

        internal static T? Resolve<T>(string name) where T : Delegate
        {
            nint address = GetProcAddress(name);
            return address == 0 ? null : Marshal.GetDelegateForFunctionPointer<T>(address);
        }

        [DefaultDllImportSearchPaths(SearchPaths)]
        [DllImport(Library, EntryPoint = "eglGetProcAddress", ExactSpelling = true, CharSet = CharSet.Ansi)]
        internal static extern nint GetProcAddress(string name);
        [DefaultDllImportSearchPaths(SearchPaths)]
        [DllImport(Library, EntryPoint = "eglQueryString", ExactSpelling = true)]
        internal static extern nint QueryString(nint display, int name);
        [DefaultDllImportSearchPaths(SearchPaths)]
        [DllImport(Library, EntryPoint = "eglGetError", ExactSpelling = true)]
        internal static extern int GetError();
        [DefaultDllImportSearchPaths(SearchPaths)]
        [DllImport(Library, EntryPoint = "eglInitialize", ExactSpelling = true)]
        internal static extern uint Initialize(nint display, out int major, out int minor);
        [DefaultDllImportSearchPaths(SearchPaths)]
        [DllImport(Library, EntryPoint = "eglTerminate", ExactSpelling = true)]
        internal static extern uint Terminate(nint display);
        [DefaultDllImportSearchPaths(SearchPaths)]
        [DllImport(Library, EntryPoint = "eglBindAPI", ExactSpelling = true)]
        internal static extern uint BindApi(int api);
        [DefaultDllImportSearchPaths(SearchPaths)]
        [DllImport(Library, EntryPoint = "eglChooseConfig", ExactSpelling = true)]
        internal static extern uint ChooseConfig(nint display, int[] attributes, out nint config, int size, out int count);
        [DefaultDllImportSearchPaths(SearchPaths)]
        [DllImport(Library, EntryPoint = "eglCreateContext", ExactSpelling = true)]
        internal static extern nint CreateContext(nint display, nint config, nint sharedContext, int[] attributes);
        [DefaultDllImportSearchPaths(SearchPaths)]
        [DllImport(Library, EntryPoint = "eglDestroyContext", ExactSpelling = true)]
        internal static extern uint DestroyContext(nint display, nint context);
        [DefaultDllImportSearchPaths(SearchPaths)]
        [DllImport(Library, EntryPoint = "eglCreateWindowSurface", ExactSpelling = true)]
        internal static extern nint CreateWindowSurface(nint display, nint config, nint window, int[] attributes);
        [DefaultDllImportSearchPaths(SearchPaths)]
        [DllImport(Library, EntryPoint = "eglDestroySurface", ExactSpelling = true)]
        internal static extern uint DestroySurface(nint display, nint surface);
        [DefaultDllImportSearchPaths(SearchPaths)]
        [DllImport(Library, EntryPoint = "eglMakeCurrent", ExactSpelling = true)]
        internal static extern uint MakeCurrent(nint display, nint draw, nint read, nint context);
        [DefaultDllImportSearchPaths(SearchPaths)]
        [DllImport(Library, EntryPoint = "eglQuerySurface", ExactSpelling = true)]
        internal static extern uint QuerySurface(nint display, nint surface, int attribute, out int value);
        [DefaultDllImportSearchPaths(SearchPaths)]
        [DllImport(Library, EntryPoint = "eglSwapBuffers", ExactSpelling = true)]
        internal static extern uint SwapBuffers(nint display, nint surface);
    }
}
