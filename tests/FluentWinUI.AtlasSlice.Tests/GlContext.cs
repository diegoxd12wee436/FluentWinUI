using System.Runtime.InteropServices;
using SkiaSharp;

// Optional Linux Mesa/llvmpipe software GL proof. Not physical Windows GPU validation.
sealed class GlContext:IDisposable
{
    const string E="libEGL.so.1";
    [DllImport(E)]static extern nint eglGetPlatformDisplay(uint platform,nint display,nint attributes);
    [DllImport(E)]static extern bool eglInitialize(nint d,out int maj,out int min);
    [DllImport(E)]static extern bool eglBindAPI(int api);
    [DllImport(E)]static extern bool eglChooseConfig(nint d,int[] att,nint[] config,int cap,out int count);
    [DllImport(E)]static extern nint eglCreatePbufferSurface(nint d,nint config,int[] attrs);
    [DllImport(E)]static extern nint eglCreateContext(nint d,nint config,nint shared,int[] attrs);
    [DllImport(E)]static extern bool eglMakeCurrent(nint d,nint draw,nint read,nint ctx);
    [DllImport(E)]static extern bool eglDestroyContext(nint d,nint ctx);
    [DllImport(E)]static extern bool eglDestroySurface(nint d,nint surface);
    [DllImport(E)]static extern bool eglTerminate(nint d);
    [DllImport(E)]static extern nint eglGetProcAddress(string name);
    [DllImport("libGLESv2.so.2")]static extern nint glGetString(uint name);
    private nint d,win,cx;
    private GRGlInterface? gl;
    public GRContext Context { get; }
    public string? Device { get; }
    public GlContext()
    {
        if(!OperatingSystem.IsLinux())throw new NotSupportedException("Use --gl with EGL/Mesa on Linux.");
        d=eglGetPlatformDisplay(0x31DD,0,0);
        if(d==0||!eglInitialize(d,out _,out _))throw new InvalidOperationException("Cannot initialize EGL.");
        try
        {
            nint[] cfg=new nint[1];
            if(!eglBindAPI(0x30A0)||!eglChooseConfig(d,[0x3033,1,0x3040,4,0x3024,8,0x3023,8,0x3022,8,0x3021,8,0x3038],cfg,1,out int n)||n<1)
                throw new InvalidOperationException("No GLES2 config");
            win=eglCreatePbufferSurface(d,cfg[0],[0x3057,4,0x3056,4,0x3038]);cx=eglCreateContext(d,cfg[0],0,[0x3098,2,0x3038]);
            if(win==0||cx==0||!eglMakeCurrent(d,win,win,cx))throw new InvalidOperationException("Cannot create GLES2 context");
            Device=Marshal.PtrToStringAnsi(glGetString(0x1F01));
            gl=GRGlInterface.CreateGles(eglGetProcAddress);Context=GRContext.CreateGl(gl)??throw new InvalidOperationException("No Skia GL context");
        }
        catch{Dispose();throw;}
    }
    public void Dispose()
    {
        Context?.Dispose();gl?.Dispose();
        eglMakeCurrent(d,0,0,0);if(cx!=0)eglDestroyContext(d,cx);if(win!=0)eglDestroySurface(d,win);eglTerminate(d);
    }
}
