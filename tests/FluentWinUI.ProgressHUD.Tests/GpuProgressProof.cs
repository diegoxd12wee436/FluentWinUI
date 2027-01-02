using System.Runtime.InteropServices;
using FluentWinUI.Core;
using FluentWinUI.Skia;
using static FluentWinUI.Core.Fluent;
using SkiaSharp;

/// <summary>Optional Linux Mesa surfaceless EGL / GLES. Does not stand in for a physical Windows GPU.</summary>
static class GpuProgressProof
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
    public static object Run()
    {
        if(!OperatingSystem.IsLinux())throw new NotSupportedException("Use --gl with Mesa surfaceless EGL on Linux.");
        nint d=eglGetPlatformDisplay(0x31DD,0,0), win=0,cx=0;
        if(d==0||!eglInitialize(d,out _,out _))throw new Exception("Cannot initialize a surfaceless EGL display.");
        try{
            nint[] cfg=new nint[1];int[] attrs=[0x3033,1,0x3040,4,0x3024,8,0x3023,8,0x3022,8,0x3021,8,0x3038];
            if(!eglBindAPI(0x30A0)||!eglChooseConfig(d,attrs,cfg,1,out int count)||count<1)throw new Exception("EGL GLES2 config.");
            win=eglCreatePbufferSurface(d,cfg[0],[0x3057,4,0x3056,4,0x3038]);cx=eglCreateContext(d,cfg[0],0,[0x3098,2,0x3038]);
            if(win==0||cx==0||!eglMakeCurrent(d,win,win,cx))throw new Exception("EGL pbuffer/context.");
            string? device=Marshal.PtrToStringAnsi(glGetString(0x1F01));
            using var gl=GRGlInterface.CreateGles(eglGetProcAddress);using var gr=GRContext.CreateGl(gl)??throw new Exception("Skia Ganesh GLES.");
            int samples=0, exact=0;double worst=0;
            foreach(float scale in new[]{1f,1.25f,1.5f,2f})
            {
                var info=new SKImageInfo((int)Math.Ceiling(180*scale),(int)Math.Ceiling(140*scale),SKColorType.Rgba8888,SKAlphaType.Premul);
                using var gpu=SKSurface.Create(gr,false,info)??throw new Exception("GPU surface.");
                using var cpu=SKSurface.Create(info);
                using var gpuR=new SkiaRenderer();using var cpuR=new SkiaRenderer();using var b=new SKBitmap(info);
                gpu.Canvas.Scale(scale); cpu.Canvas.Scale(scale);
                var clock=new FakeClock(); var health=new State<double?>(.9);
                var cpuScene=new RenderScene(clock);var gpuScene=new RenderScene(clock);
                FluentElement Build()=>Overlay(
                    ProgressBar("v").Size(10,110).Place(10,10).Direction(ProgressDirection.BottomToTop)
                        .Segments(10,2).Progress(health).ProgressColors("#00FF00","#303030").Trail("#FF0000",300,100),
                    ProgressRing("r").Size(82).Place(38,14).Arc(15,-270,8).Segments(9,3)
                        .Progress(health).ProgressColors("#00FF00","#303030").Trail("#FF0000",300,100),
                    Panel("mask").Size(130,30).Place(40,108).Overlay().Mask(GroupMask.Ellipse)
                        .Child(ProgressBar("h").Size(130,16).Place(0,7).Direction(ProgressDirection.RightToLeft).Segments(8)
                            .Progress(health).ProgressColors("#00FF00","#303030").Trail("#FF0000",300,100))
                ).Size(180,140);
                cpuScene.Mount(Build());gpuScene.Mount(Build());
                byte[] Pixels(SKSurface s,RenderScene scene,SkiaRenderer renderer)
                {
                    scene.Arrange(180,140,renderer);
                    s.Canvas.Clear(SKColors.Transparent);renderer.Draw(s.Canvas,scene);s.Canvas.Flush();
                    if(!s.ReadPixels(info,b.GetPixels(),b.RowBytes,0,0)) throw new Exception("Readback.");
                    return b.Bytes;
                }
                foreach(var (value,ms,reduced) in new (double?,int,bool)[]{(.9,0,false),(.4,0,false),(.4,160,false),(.15,60,false),
                    (.15,400,false),(null,0,false),(null,600,false),(.8,0,false),(.2,30,true)})
                {
                    health.Value=value;clock.Advance(ms);
                    cpuScene.PaintMotionEnabled=gpuScene.PaintMotionEnabled=!reduced;
                    var x=Pixels(cpu,cpuScene,cpuR);var y=Pixels(gpu,gpuScene,gpuR);
                    if(cpuScene.HasActiveAnimations!=gpuScene.HasActiveAnimations)throw new Exception("Clock demand mismatch.");
                    long diff=0;for(int i=0;i<x.Length;i++)diff+=Math.Abs(x[i]-y[i]);
                    if(diff==0)exact++;
                    worst=Math.Max(worst,(double)diff/x.Length);samples++;
                }
                gpuScene.Unmount();cpuScene.Unmount();
            }
            if(worst>3)throw new Exception("GLES/Raster mean channel difference > 3/255: "+worst);
            return new{device,backend="Skia Ganesh GLES via EGL",samples,exact,worstMeanAbsoluteByte=worst};
        }finally{
            eglMakeCurrent(d,0,0,0);if(cx!=0)eglDestroyContext(d,cx);if(win!=0)eglDestroySurface(d,win);eglTerminate(d);
        }
    }
}
