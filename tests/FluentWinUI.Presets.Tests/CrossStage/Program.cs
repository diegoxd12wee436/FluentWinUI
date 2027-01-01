using System.Security.Cryptography;
using FluentWinUI.Core;
using FluentWinUI.Skia;
using FluentWinUI.Presets;
using FluentWinUI.TextPresets;
using SkiaSharp;
using static FluentWinUI.Core.Fluent;

var scene=new RenderScene{Palette=FluentPalette.Dark};using var renderer=new SkiaRenderer();
using var text=new TextPresetStage();using var nav=new PresetStage(scene.Mount,()=>{},()=>new(360,120),()=>scene.Palette);
int a=0,b=0,checks=0;const string ink="#FFF1D2";
FluentElement Page(string label)=>VStack(text.Text(label,TextMotion.SplitHalves,700,id:"hero",look:new(Size:32,Color:ink))).Pad(12).Bg("#23453E");
FluentElement A(){a++;return Page("LUNA");}FluentElement B(){b++;return Page("COSTA");}
void Check(bool condition,string tag){if(!condition)throw new Exception(tag);checks++;Console.WriteLine("PASS "+tag);}
string PixelHash()
{
    using var surface=SKSurface.Create(new SKImageInfo(360,120,SKColorType.Rgba8888,SKAlphaType.Premul));
    surface.Canvas.Clear(SKColors.Transparent);scene.Arrange(360,120,renderer);renderer.Draw(surface.Canvas,scene);
    using var shot=surface.Snapshot();using var bytes=shot.Encode(SKEncodedImageFormat.Png,90);return Convert.ToHexString(SHA256.HashData(bytes.AsSpan()));
}
bool Named(string label){foreach(var box in scene.Boxes)if(box.Node.AutomationName==label&&!box.IsHidden)return true;return false;}
nav.Show(A);text.Advance(TimeSpan.FromMilliseconds(370));var before=PixelHash();
nav.Transition(B,PageMotion.CurvedWipe,300);var start=PixelHash();
Check(a==1 && b==1,"construct A/B once with shared hero ID");Check(start==before,"outgoing animated text frozen at exact mid-animation pixels before incoming ID replaces it");
text.Advance(TimeSpan.FromMilliseconds(700));nav.Advance(TimeSpan.FromMilliseconds(400));string final=PixelHash();
Check(Named("COSTA") && !Named("LUNA"),"incoming semantic label only");Check(final!=before && !nav.NeedsFrames&&!text.IsActive,"both clocks idle after completion");
nav.Transition(A,PageMotion.SoftWipe);nav.Advance(TimeSpan.FromMilliseconds(40));text.Advance(TimeSpan.FromMilliseconds(40));
nav.Transition(B,PageMotion.TornPaper);nav.ReducedMotion=true;text.ReducedMotion=true;string reduced=PixelHash();
Check(a==2 && b==2 && !nav.IsTransitioning && !text.IsActive,"rapid reversal, identical shared ID and reduced motion");Check(reduced==final && Named("COSTA"),"reduced motion lands on exact previous full-label image");
nav.ReducedMotion=false;nav.Transition(A,PageMotion.BlockWipe);
nav.Settled+=()=>{nav.Dispose();text.Dispose();};nav.Transition(B,PageMotion.CurvedWipe);
Check(b==2 && !nav.NeedsFrames && !text.IsActive,"closing both from reentrant settled callback cancels pending factory");
scene.Unmount();Console.WriteLine($"Cross-stage {checks}/{checks}.");
