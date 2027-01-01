using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using FluentWinUI.Core;
using FluentWinUI.Skia;
using SkiaSharp;
using static FluentWinUI.Core.Fluent;
var output=Environment.GetEnvironmentVariable("BLUR_MEASURE")??"";
var mode=Environment.GetEnvironmentVariable("BLUR_EXPECT")??"shared";
const int width=1100,height=655;
var process=Process.GetCurrentProcess();
using var renderer=new SkiaRenderer();
using var active=SKSurface.Create(new SKImageInfo(width,height,SKColorType.Bgra8888,SKAlphaType.Premul));
const BindingFlags priv=BindingFlags.Instance|BindingFlags.NonPublic; const BindingFlags fields=BindingFlags.Public|BindingFlags.Instance;
var slots=(Array)typeof(SkiaRenderer).GetField("_backdrops",priv)!.GetValue(renderer)!;
RenderScene Scene(bool blur,SkiaRenderer r,bool alternate=false){var s=new RenderScene();var root=Overlay(Panel("bg").Size(width,height).Gradient(alternate?"#87C8DD":"#284771",alternate?"#FFD34F":"#DD9761",51),Panel("paper").Size(255,140).Bg(alternate?"#DC7866":"#FBE67B").Place(left:160,top:160));if(blur){root.Child(Panel("g1").Size(425,235).Place(left:8,top:13).Glass(13,"#44557799"));root.Child(Panel("g2").Size(400,225).Place(left:430,top:160).Glass(17,"#33559977"));root.Child(Panel("g3").Size(416,215).Place(left:240,top:391).Glass(12,"#34665577"));}root.Apply(s);s.Arrange(width,height,r);return s;}
var flat=Scene(false,renderer);var glass=Scene(true,renderer);


var alt=Scene(true,renderer,true);
long same=0,distinct=0,num=0;
void Shared(){same=distinct=num=0;foreach(var x in slots){var result=x!.GetType().GetField("Output",fields)!.GetValue(x) as SKBitmap;var image=x.GetType().GetField("Image",fields)!.GetValue(x) as SKImage;if(result is null || image is null)continue;using var px=image.PeekPixels();if(px is null)throw new Exception("Raster image must expose its pixels");
long count=(long)result.RowBytes*result.Height;if(px.GetPixels()==result.GetPixels())same+=count;else distinct+=count;num++;}}
void Render(RenderScene page){active.Canvas.Clear(SKColors.White);renderer.Draw(active.Canvas,page);}
string Hash(){using var p=active.PeekPixels();return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(p.GetPixelSpan()));}
void Sample(long[] list){for(int k=0;k<list.Length;k++){Thread.Sleep(80);process.Refresh();list[k]=process.PrivateMemorySize64;}}
var images=new List<string>();var warm=new List<double>();var moving=new List<double>();var resume=new List<double>();var flatCosts=new List<double>();
for(int i=0;i<7;i++)Render(glass);Shared();if(num!=3)throw new Exception("Fixture: unable to warm three complete blur images");if(mode=="shared"&&(same==0||distinct!=0))throw new Exception("Expected real shared native addresses");if(mode=="separate"&&(distinct==0||same!=0))throw new Exception("Expected distinct native allocations");
long[] during=new long[12],after=new long[12];Sample(during);images.Add(Hash());
for(int i=0;i<60;i++){var t=Stopwatch.GetTimestamp();Render(glass);warm.Add(Stopwatch.GetElapsedTime(t).TotalMilliseconds);}
for(int i=0;i<15;i++){var t=Stopwatch.GetTimestamp();Render(flat);flatCosts.Add(Stopwatch.GetElapsedTime(t).TotalMilliseconds);}images.Add(Hash());Sample(after);
for(int i=0;i<28;i++){long t=Stopwatch.GetTimestamp();Render(glass);resume.Add(Stopwatch.GetElapsedTime(t).TotalMilliseconds);if(i is 0 or 1 or 5 or 27)images.Add(Hash());}
for(int i=0;i<60;i++){var page=i%6<3?alt:glass;long t=Stopwatch.GetTimestamp();Render(page);moving.Add(Stopwatch.GetElapsedTime(t).TotalMilliseconds);if(i<12||i%5==0)images.Add(Hash());}
var json=System.Text.Json.JsonSerializer.Serialize(new {num,same,distinct,during,after,warm,moving,resume,flatCosts,images});if(output.Length>0)File.WriteAllText(output,json);Console.WriteLine($"PASS, shared {same}, duplicate {distinct}; images {images.Count}");
