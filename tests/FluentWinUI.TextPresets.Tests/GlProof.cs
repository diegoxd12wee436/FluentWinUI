using System.Runtime.InteropServices;
using FluentWinUI.Core;
using FluentWinUI.Skia;
using FluentWinUI.TextPresets;
using SkiaSharp;

/// <summary>Optional Linux Mesa surfaceless EGL / GLES. Does not stand in for a physical Windows GPU.</summary>
static class GlProof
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
            var info=new SKImageInfo(240,76,SKColorType.Rgba8888,SKAlphaType.Premul);
            using var gpu=SKSurface.Create(gr,false,info)??throw new Exception("GPU surface.");using var cpu=SKSurface.Create(info);
            using var r=new SkiaRenderer();using var b=new SKBitmap(info);
            byte[] Pixels(SKSurface s,FluentElement element){
                var sc=new RenderScene{Palette=FluentPalette.Dark};sc.Mount(element.Size(240,76));sc.Arrange(240,76,r);
                s.Canvas.Clear(SKColors.Transparent);r.Draw(s.Canvas,sc);s.Canvas.Flush();
                if(!s.ReadPixels(info,b.GetPixels(),b.RowBytes,0,0))throw new Exception("GPU readback.");
                return b.Bytes;
            }
            int equal=0, samples=0; double worst=0;
            foreach(var effect in Enum.GetValues<TextMotion>()){
                using var stage=new TextPresetStage();var look=new TextLook(34,TextWeight.Bold,Align:TextAlignment.Center);
                string text=effect==TextMotion.NumberCountUp?"1200":"MAKE WAVES";
                var control=effect switch{TextMotion.StrikeReplace or TextMotion.RotatingWord=>stage.Replace("ANTES",text,effect,1000,"test",look),
                      _=>stage.Text(text,effect,1000,"test",look)};
                foreach(int ms in new[]{0,250,250,250,250}){
                    stage.Advance(TimeSpan.FromMilliseconds(ms));
                    var x=Pixels(cpu,control);var y=Pixels(gpu,control);long diff=0;
                    for(int i=0;i<x.Length;i++)diff+=Math.Abs(x[i]-y[i]);
                    worst=Math.Max(worst,(double)diff/x.Length);samples++;
                }
                var native=Fluent.Text(text,34,TextWeight.Bold).TextAlign(TextAlignment.Center);
                if(!Pixels(gpu,control).AsSpan().SequenceEqual(Pixels(gpu,native)))throw new Exception("GLES native endpoint: "+effect);
                equal++;
            }
            if(worst>5.0)throw new Exception("GLES/Raster mean channel difference > 5/255: "+worst);
            return new{device,backend="Skia Ganesh GLES via EGL",samples,gpuNativeEndpoints=equal,worstMeanAbsoluteByte=worst};
        }finally{
            eglMakeCurrent(d,0,0,0);if(cx!=0)eglDestroyContext(d,cx);if(win!=0)eglDestroySurface(d,win);eglTerminate(d);
        }
    }
}

