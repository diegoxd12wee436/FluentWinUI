using FluentWinUI.Core;
using FluentWinUI.Skia;
using FluentWinUI.TextPresets;
using SkiaSharp;
using TextPresetGallery;

string output = args.FirstOrDefault() ?? "TextMotion-Galeria.png";
using var stage = new TextPresetStage(); using var renderer=new SkiaRenderer();
var scene=new RenderScene{Palette=FluentPalette.Dark};scene.Mount(TextGallery.Build(stage)); scene.Arrange(TextGallery.Width,TextGallery.Height,renderer);
stage.Advance(TimeSpan.FromMilliseconds(390));
using var surface=SKSurface.Create(new SKImageInfo(TextGallery.Width,TextGallery.Height));
surface.Canvas.Clear(SKColors.Transparent);renderer.Draw(surface.Canvas,scene);
using(var img=surface.Snapshot())using(var data=img.Encode(SKEncodedImageFormat.Png,100))using(var file=File.Create(output))data.SaveTo(file);
Console.WriteLine(output);
if(args.Length<2)return;
// Chronophotography: same genuine native scene sampled four times, with no platform font overlay.
const int w=720,row=140;
using var timeline=SKSurface.Create(new SKImageInfo(w,4*row));timeline.Canvas.Clear(new SKColor(18,23,26));
using var stages=new TextPresetStage();var t=new TextLook(76,TextWeight.Bold,"#D4F5A0",Align:TextAlignment.Center);
var s=new RenderScene{Palette=FluentPalette.Dark};var title=stages.Text("SPLIT",TextMotion.SplitHalves,1000,"hero",t).Size(454,100);
s.Mount(Fluent.Panel().Size(w,row).Overlay().Bg("#151B1D").Child(title.Place(left:235,top:19)));
long previous=0;
int[] times=[0,350,650,1000];for(int i=0;i<times.Length;i++){
    var time=times[i];stages.Advance(TimeSpan.FromMilliseconds(time-previous)); previous=time;
    var overlay=new RenderScene{Palette=FluentPalette.Dark};
    overlay.Mount(Fluent.Panel().Size(w,row).Overlay().Child(
        Fluent.Text("MOTION   /   " + (i+1).ToString("D2"),14,TextWeight.Bold,"#9FD778").Size(210,35).Place(left:24,top:12),
        Fluent.Text(time+" ms",34,TextWeight.Bold,"#F5F9F1").Size(215,51).Place(left:24,top:47),
        Fluent.Text("Split Halves",16,color:"#ACBCBD").Size(210,27).Place(left:24,top:99),
        Fluent.Panel().Size(w-48,1).Bg("#435053").Place(left:24,bottom:1)));
    s.Arrange(w,row,renderer);overlay.Arrange(w,row,renderer);
    int save=timeline.Canvas.Save(); timeline.Canvas.Translate(0,i*row);renderer.Draw(timeline.Canvas,s);renderer.Draw(timeline.Canvas,overlay);timeline.Canvas.RestoreToCount(save);
}
using(var img=timeline.Snapshot())using(var data=img.Encode(SKEncodedImageFormat.Png,100))using(var file=File.Create(args[1]))data.SaveTo(file);
Console.WriteLine(args[1]);

